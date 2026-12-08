using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 经验球（黄色菱形）。
    ///
    /// 行为：慢慢上下浮动；玩家靠近到拾取半径内会被"吸"过去；
    /// 贴身后加经验并回收。
    ///
    /// 拾取判定同样是距离遍历，不依赖 Trigger。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PickupItem : MonoBehaviour, IPoolable
    {
        /// <summary>场上所有未拾取的经验球</summary>
        public static readonly List<PickupItem> Active = new List<PickupItem>(128);

        private const int SortingOrder = 150;
        private const float CollectRadius = 0.45f;
        private const float CollectRadiusSqr = CollectRadius * CollectRadius;

        /// <summary>单颗未合并经验球的基础视觉缩放</summary>
        public const float BaseVisualScale = 0.36f;

        /// <summary>合并后视觉缩放倍率上界（极限为 2 倍，永不超过）</summary>
        public const float MaxScaleMultiplier = 2f;

        /// <summary>双曲缩放半程参数：合并 9 颗（n-1 = 8）时达到 1.5 倍</summary>
        public const float ScaleHalfStep = 8f;

        /// <summary>掉落/脱离磁吸时的就近合并半径（米）</summary>
        public const float MergeRadius = 1.2f;

        public static readonly Color OrbColor = new Color(0.55f, 1f, 0.65f, 1f);

        private SpriteRenderer visualSr;
        private Transform visual;

        private float xpValue;
        private int mergeCount = 1;
        private bool active;
        private int activeIndex = -1;
        private float bobPhase;
        private float magnetSpeed;
        private Vector2 landingPos;

        // 掉进水域/障碍/孤立空洞时的平滑“挤出来”抛物线位移
        private bool ejecting;
        private Vector2 ejectStart;
        private Vector2 ejectTarget;
        private float ejectElapsed;
        private float ejectDuration;
        private float ejectArcHeight;

        /// <summary>当前经验球累计经验值</summary>
        public float XpValue => xpValue;

        /// <summary>当前经验球由多少颗经验球合并而成（未合并为 1）</summary>
        public int MergeCount => mergeCount;

        /// <summary>当前视觉缩放倍率（范围 [1, 2]，极限为 2）</summary>
        public float ScaleMultiplier => ComputeScaleMultiplier(mergeCount);

        /// <summary>经验球最终落点（若正在从水域/墙内挤出，返回目标岸边坐标）。</summary>
        public Vector2 LandingPosition => ejecting ? ejectTarget : landingPos;

        /// <summary>当前是否正在执行从水域/障碍挤出到岸边的动画。</summary>
        public bool IsEjecting => ejecting;

        /// <summary>
        /// 按合并颗数计算视觉缩放倍率：f(n) = 2 - c / (c + n - 1)（c = ScaleHalfStep）。
        /// n = 1 时为 1.0；随 n 严格递增，n → ∞ 时极限为 2.0 且永不超过 2.0。
        /// 相比指数衰减，双曲函数在 32 位 float 下能保持数千次合并仍严格递增。
        /// </summary>
        public static float ComputeScaleMultiplier(int count)
        {
            if (count <= 1) return 1f;
            double k = count - 1;
            double c = ScaleHalfStep;
            double mult = 2.0 - c / (c + k);
            return mult >= MaxScaleMultiplier ? MaxScaleMultiplier : (float)mult;
        }

        /// <summary>
        /// 尝试把新掉落（或脱离磁吸）的经验合并到 landingPosition 附近 MergeRadius 内最近的静止经验球。
        /// 只增加经验与缩放，不改动颜色，不做同屏硬上限裁剪。
        /// </summary>
        public static bool TryMergeNearby(Vector2 landingPosition, float xp, int count = 1, PickupItem exclude = null)
        {
            if (xp <= 0f || Active.Count == 0) return false;

            float bestDistSqr = MergeRadius * MergeRadius;
            PickupItem best = null;

            for (int i = 0; i < Active.Count; i++)
            {
                var candidate = Active[i];
                if (candidate == null || candidate == exclude || !candidate.active) continue;
                if (candidate.magnetSpeed > 0f) continue;

                float dx = candidate.landingPos.x - landingPosition.x;
                float dy = candidate.landingPos.y - landingPosition.y;
                float distSqr = dx * dx + dy * dy;
                if (distSqr <= bestDistSqr)
                {
                    bestDistSqr = distSqr;
                    best = candidate;
                }
            }

            if (best == null) return false;

            best.Absorb(xp, count);
            return true;
        }

        /// <summary>吸收额外经验球（只累加经验与合并数并刷新缩放，保持原颜色不变）。</summary>
        public void Absorb(float extraXp, int extraCount = 1)
        {
            if (extraXp <= 0f) return;

            xpValue += extraXp;
            if (extraCount > 0)
            {
                mergeCount = mergeCount > int.MaxValue - extraCount ? int.MaxValue : mergeCount + extraCount;
            }

            ApplyVisualScale();
        }

        private void ApplyVisualScale()
        {
            if (visual == null) return;
            visual.localScale = Vector3.one * (BaseVisualScale * ComputeScaleMultiplier(mergeCount));
        }

        private void AddToActive()
        {
            if (activeIndex >= 0 && activeIndex < Active.Count && Active[activeIndex] == this) return;
            activeIndex = Active.Count;
            Active.Add(this);
        }

        private void RemoveFromActive()
        {
            int idx = activeIndex;
            activeIndex = -1;
            if (idx < 0 || idx >= Active.Count || Active[idx] != this) return;

            int lastIdx = Active.Count - 1;
            if (idx != lastIdx)
            {
                var swapped = Active[lastIdx];
                Active[idx] = swapped;
                if (swapped != null) swapped.activeIndex = idx;
            }

            Active.RemoveAt(lastIdx);
        }

        /// <summary>
        /// 计算经验球的安全落点：若原始位置不可达或处于水域内，挤出到最近的玩家可达陆地。
        /// </summary>
        public static Vector2 ResolveDropPosition(Vector2 rawPosition)
        {
            var mgr = MapManager.Instance;
            var map = mgr != null ? mgr.CurrentMap : null;
            if (map == null) return rawPosition;

            var player = PlayerController.Instance;
            float checkRadius = player != null ? player.Radius : MapCollision.DefaultReachRadius;
            Vector2 fallback = (player != null && player.IsAlive && MapCollision.IsReachable(player.Position, checkRadius, true))
                ? player.Position
                : map.SpawnPoint;

            return ResolveDropPosition(rawPosition, fallback, checkRadius, map);
        }

        public static Vector2 ResolveDropPosition(
            Vector2 rawPosition, Vector2 fallbackOrigin, float checkRadius, MapData map)
        {
            if (map == null) return rawPosition;

            float r = Mathf.Max(0.05f, checkRadius);
            if (MapCollision.IsReachable(rawPosition, r, true) && !MapCollision.IsWater(map, rawPosition))
            {
                return rawPosition;
            }

            return MapCollision.FindNearestReachable(
                rawPosition, r, fallbackOrigin, map.SpawnPoint,
                hasLoadedMap: true, waterMap: map, avoidWater: true);
        }

        public static PickupItem CreateEmpty(Transform parent)
        {
            var root = new GameObject("ExpOrb");
            root.transform.SetParent(parent, false);

            var item = root.AddComponent<PickupItem>();
            item.BuildVisual();

            return item;
        }

        private void BuildVisual()
        {
            visualSr = SpriteFactory.CreateVisual(
                "Visual", transform, SpriteFactory.Diamond, OrbColor, SortingOrder);

            visual = visualSr.transform;
        }

        /// <summary>经验球是否用了美术贴图（决定要不要保留 45° 旋转）</summary>
        private bool hasCustomArt;

        /// <summary>从池里取出并投放到指定位置</summary>
        private static Sprite cachedOrbSprite;
        private static bool orbSpriteLoaded;

        public static void ClearAll()
        {
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var item = Active[i];
                if (item == null)
                {
                    Active.RemoveAt(i);
                    continue;
                }

                item.Recycle();
                if (i < Active.Count && Active[i] == item)
                {
                    item.RemoveFromActive();
                }
            }
        }

        public void Drop(Vector2 position, float xp)
        {
            DropResolved(position, ResolveDropPosition(position), xp);
        }

        /// <summary>使用调用方已算好的安全落点投放经验球，避免重复执行 ResolveDropPosition。</summary>
        public void DropResolved(Vector2 position, Vector2 landing, float xp)
        {
            if (visualSr == null) BuildVisual();

            xpValue = Mathf.Max(0.01f, xp);
            mergeCount = 1;
            active = true;
            magnetSpeed = 0f;
            bobPhase = Random.Range(0f, Mathf.PI * 2f);

            transform.position = new Vector3(position.x, position.y, 0f);

            float ejectDist = Vector2.Distance(position, landing);
            if (ejectDist > 0.05f)
            {
                ejecting = true;
                ejectStart = position;
                ejectTarget = landing;
                landingPos = landing;
                ejectElapsed = 0f;
                ejectDuration = Mathf.Clamp(0.20f + ejectDist * 0.045f, 0.22f, 0.45f);
                ejectArcHeight = Mathf.Clamp(0.28f + ejectDist * 0.08f, 0.28f, 0.95f);
            }
            else
            {
                ejecting = false;
                ejectStart = position;
                ejectTarget = position;
                landingPos = position;
                ejectElapsed = 0f;
                ejectDuration = 0f;
                ejectArcHeight = 0f;
            }

            // 美术图可选：配置或 Resources 有图就不旋转 45°
            var cfg = GameBootstrap.Instance != null ? GameBootstrap.Instance.Config : null;

            var art = cfg != null ? cfg.xpOrbSprite : null;

            if (art == null)
            {
                if (!orbSpriteLoaded)
                {
                    cachedOrbSprite = Resources.Load<Sprite>("Art/Pickups/xp_orb");
                    orbSpriteLoaded = true;
                }
                art = cachedOrbSprite;
            }

            hasCustomArt = art != null;

            ArtResolver.Apply(visualSr, art, SpriteFactory.Diamond, OrbColor, SortingOrder);

            ApplyVisualScale();

            // 菱形占位图是正方形旋转 45° 得来的；真美术图不该被硬转
            visual.localRotation = hasCustomArt
                ? Quaternion.identity
                : Quaternion.Euler(0f, 0f, 45f);

            visualSr.enabled = true;

            AddToActive();
        }

        public void OnSpawned() { }

        public void OnDespawned()
        {
            active = false;
            ejecting = false;
            magnetSpeed = 0f;
            mergeCount = 1;

            RemoveFromActive();

            if (visualSr != null) visualSr.enabled = false;
        }

        private void OnDestroy()
        {
            RemoveFromActive();
        }

        // ════════════════════════════════════════════════════
        //  每帧
        // ════════════════════════════════════════════════════

        private void Update()
        {
            if (!active) return;

            var player = PlayerController.Instance;
            var config = GameBootstrap.Instance != null ? GameBootstrap.Instance.Config : null;

            float dt = Time.deltaTime;
            float baseRadius = config != null ? config.pickupRadius : 2.6f;
            float pickupRadius = player != null ? baseRadius * player.PickupRadiusScale : baseRadius;

            // 从水域/障碍平滑弹射挤出到最近可达岸边；弹起瞬间后若已进入玩家拾取圈，直接切入磁吸
            float arcOffset = 0f;
            if (ejecting)
            {
                bool playerInRange = player != null && player.IsAlive
                    && ejectElapsed >= 0.08f
                    && ((Vector2)transform.position - player.Position).sqrMagnitude <= pickupRadius * pickupRadius;

                if (playerInRange)
                {
                    ejecting = false;
                    // 即使本帧 dt=0 也能进入后续 magnetSpeed>0 分支，玩家离开时若仍在水域/障碍内会重新弹射回岸
                    magnetSpeed = Mathf.Max(magnetSpeed, 0.01f);
                }
                else
                {
                    ejectElapsed += dt;
                    float t = ejectDuration > 0.0001f ? Mathf.Clamp01(ejectElapsed / ejectDuration) : 1f;
                    float inv = 1f - t;
                    float ease = 1f - inv * inv * inv;
                    Vector2 pos = Vector2.Lerp(ejectStart, ejectTarget, ease);
                    transform.position = new Vector3(pos.x, pos.y, 0f);
                    arcOffset = 4f * t * inv * ejectArcHeight;

                    if (t >= 1f)
                    {
                        ejecting = false;
                        transform.position = new Vector3(ejectTarget.x, ejectTarget.y, 0f);
                    }
                }
            }

            // 上下浮动（用 localPosition，避免影响根节点的世界坐标判定）
            bobPhase += dt * 3f;
            visual.localPosition = new Vector3(0f, arcOffset + Mathf.Sin(bobPhase) * 0.06f, 0f);

            if (player == null || !player.IsAlive)
            {
                if (!ejecting && magnetSpeed > 0f)
                {
                    magnetSpeed = 0f;
                    TryResumeEjectIfInvalid(transform.position, ejectTarget);
                }
                return;
            }

            if (ejecting) return;

            Vector2 self = transform.position;
            Vector2 toPlayer = player.Position - self;
            float distSqr = toPlayer.sqrMagnitude;
            float pickupRadiusSqr = pickupRadius * pickupRadius;

            // 贴身 → 优先拾取（避免 distSqr <= 1e-8f 落入 else if 分支被错误合并销毁）
            if (distSqr <= CollectRadiusSqr)
            {
                Collect(player);
                return;
            }

            // 进入拾取半径 → 加速吸附（单步不超过剩余距离，防止低帧率越过玩家来回震荡）
            if (distSqr <= pickupRadiusSqr)
            {
                float dist = Mathf.Sqrt(distSqr);
                magnetSpeed = Mathf.Min(magnetSpeed + 26f * dt, 18f);

                float step = Mathf.Min(dist, magnetSpeed * dt);
                self += (toPlayer / dist) * step;
                transform.position = new Vector3(self.x, self.y, 0f);
                if (IsDryReachable(self)) landingPos = self;

                toPlayer = player.Position - self;
                distSqr = toPlayer.sqrMagnitude;
            }
            else if (magnetSpeed > 0f)
            {
                // 玩家离开拾取圈：若经验球停在水域或障碍内，重新弹射回最近可达岸边，避免永久滞留水中
                magnetSpeed = 0f;
                if (TryResumeEjectIfInvalid(self, player.Position)) return;

                landingPos = self;
                if (TryMergeNearby(self, xpValue, mergeCount, exclude: this))
                {
                    active = false;
                    RemoveFromActive();
                    Recycle();
                    return;
                }
            }

            // 贴身 → 拾取
            if (distSqr <= CollectRadiusSqr) Collect(player);
        }

        private static bool IsDryReachable(Vector2 pos)
        {
            var map = MapManager.Instance != null ? MapManager.Instance.CurrentMap : null;
            if (map == null) return true;
            return !MapCollision.IsWater(map, pos) && MapCollision.IsReachable(pos, 0.32f, true);
        }

        private bool TryResumeEjectIfInvalid(Vector2 self, Vector2 anchor)
        {
            var map = MapManager.Instance != null ? MapManager.Instance.CurrentMap : null;
            if (map == null) return false;
            if (!MapCollision.IsWater(map, self) && MapCollision.IsReachable(self, 0.32f, true)) return false;

            Vector2 safe = ResolveDropPosition(self, anchor, 0.32f, map);
            float ejectDist = Vector2.Distance(self, safe);
            if (ejectDist <= 0.05f) return false;

            ejecting = true;
            ejectStart = self;
            ejectTarget = safe;
            landingPos = safe;
            ejectElapsed = 0f;
            ejectDuration = Mathf.Clamp(0.20f + ejectDist * 0.045f, 0.22f, 0.45f);
            ejectArcHeight = Mathf.Clamp(0.28f + ejectDist * 0.08f, 0.28f, 0.95f);
            return true;
        }

        private void Collect(PlayerController player)
        {
            active = false;

            RemoveFromActive();

            player.AddExperience(xpValue);

            Recycle();
        }

        private void Recycle()
        {
            if (ObjectPoolManager.Instance != null) ObjectPoolManager.Instance.Release(this);
            else
            {
                OnDespawned();
                gameObject.SetActive(false);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active.Clear();
        }
    }
}
