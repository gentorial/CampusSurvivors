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

        public static readonly Color OrbColor = new Color(0.55f, 1f, 0.65f, 1f);

        private SpriteRenderer visualSr;
        private Transform visual;

        private float xpValue;
        private bool active;
        private float bobPhase;
        private float magnetSpeed;

        // 掉进水域/障碍/孤立空洞时的平滑“挤出来”抛物线位移
        private bool ejecting;
        private Vector2 ejectStart;
        private Vector2 ejectTarget;
        private float ejectElapsed;
        private float ejectDuration;
        private float ejectArcHeight;

        /// <summary>经验球最终落点（若正在从水域/墙内挤出，返回目标岸边坐标）。</summary>
        public Vector2 LandingPosition => ejecting ? ejectTarget : (Vector2)transform.position;

        /// <summary>当前是否正在执行从水域/障碍挤出到岸边的动画。</summary>
        public bool IsEjecting => ejecting;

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
            var snap = new List<PickupItem>(Active);
            for (int i = 0; i < snap.Count; i++)
            {
                if (snap[i] != null) snap[i].Recycle();
            }
        }

        public void Drop(Vector2 position, float xp)
        {
            if (visualSr == null) BuildVisual();

            xpValue = Mathf.Max(0.01f, xp);
            active = true;
            magnetSpeed = 0f;
            bobPhase = Random.Range(0f, Mathf.PI * 2f);

            transform.position = new Vector3(position.x, position.y, 0f);

            Vector2 landing = ResolveDropPosition(position);
            float ejectDist = Vector2.Distance(position, landing);
            if (ejectDist > 0.05f)
            {
                ejecting = true;
                ejectStart = position;
                ejectTarget = landing;
                ejectElapsed = 0f;
                ejectDuration = Mathf.Clamp(0.20f + ejectDist * 0.045f, 0.22f, 0.45f);
                ejectArcHeight = Mathf.Clamp(0.28f + ejectDist * 0.08f, 0.28f, 0.95f);
            }
            else
            {
                ejecting = false;
                ejectStart = position;
                ejectTarget = position;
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

            visual.localScale = Vector3.one * 0.36f;

            // 菱形占位图是正方形旋转 45° 得来的；真美术图不该被硬转
            visual.localRotation = hasCustomArt
                ? Quaternion.identity
                : Quaternion.Euler(0f, 0f, 45f);

            visualSr.enabled = true;

            if (!Active.Contains(this)) Active.Add(this);
        }

        public void OnSpawned() { }

        public void OnDespawned()
        {
            active = false;
            ejecting = false;

            Active.Remove(this);

            if (visualSr != null) visualSr.enabled = false;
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

            if (player == null || !player.IsAlive || ejecting) return;

            Vector2 self = transform.position;
            Vector2 toPlayer = player.Position - self;
            float dist = toPlayer.magnitude;

            // 进入拾取半径 → 加速吸附（单步不超过剩余距离，防止低帧率越过玩家来回震荡）
            if (dist <= pickupRadius && dist > 0.0001f)
            {
                magnetSpeed = Mathf.Min(magnetSpeed + 26f * dt, 18f);

                float step = Mathf.Min(dist, magnetSpeed * dt);
                transform.position += (Vector3)((toPlayer / dist) * step);

                dist = Vector2.Distance(transform.position, player.Position);
            }

            // 贴身 → 拾取
            if (dist <= 0.45f) Collect(player);
        }

        private void Collect(PlayerController player)
        {
            active = false;

            Active.Remove(this);

            player.AddExperience(xpValue);

            Recycle();
        }

        private void Recycle()
        {
            if (ObjectPoolManager.Instance != null) ObjectPoolManager.Instance.Release(this);
            else gameObject.SetActive(false);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active.Clear();
        }
    }
}
