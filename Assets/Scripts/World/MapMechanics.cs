using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 每张地图的专属机制（按 MapManager.CurrentMapId 切换）。
    ///
    /// 樱花大道：
    ///   1) 道路上少量刷新上下穿行的电瓶车，撞到玩家/敌人造成伤害并击退；
    ///   2) 从樱花树下经过会掉樱花瓣，捡到回 5% 最大生命。
    ///   3) 操场（sports_field）：持续移动每秒 +5% 移速，停下清空，上限 +50%，独立乘区。
    ///   4) 水上报告厅：两个喷泉每 8 秒喷发，清掉范围内敌人子弹，并把范围内敌人震浮空 2 秒。
    /// </summary>
    [DefaultExecutionOrder(1400)]
    public sealed class MapMechanics : MonoBehaviour
    {
        private const float CartSpeed = 4.2f;
        private const float CartRadius = 0.95f;
        private const float FieldStepPerSecond = 0.05f;
        private const float FieldMax = 0.50f;
        private const float FountainInterval = 8f;
        private const float FountainRadius = 3.4f;
        private const float FloatSeconds = 2f;

        private static readonly List<EnemyAI> EnemyBuffer = new List<EnemyAI>(64);
        private static readonly List<EnemyProjectile> BulletBuffer = new List<EnemyProjectile>(32);

        public static MapMechanics Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatic()
        {
            EnemyBuffer.Clear();
            BulletBuffer.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle()
        {
            RunLifecycle.RegisterReset(ResetStatic);
        }

        private PlayerController player;
        private string mapId = string.Empty;

        private readonly List<Cart> carts = new List<Cart>(4);
        private readonly List<Petal> petals = new List<Petal>(32);
        private readonly Dictionary<int, float> treeCooldown = new Dictionary<int, float>();

        private float cartTimer;
        private float petalScanTimer;

        // 背景飘落的花瓣（纯装饰）
        private readonly List<GameObject> fallingPetals = new List<GameObject>(80);
        private float petalRainTimer;
        private Sprite petalSprite;
        private float fountainTimer;
        private float fieldStack;
        private Vector3 lastPlayerPos;

        // 水上报告厅两处喷泉的世界坐标（由布局 11.5,12.5 与 20,18 换算）
        // 与 FountainDecor / 抠图圆心保持一致（45×25.5 米地图上的世界坐标）
        private static readonly Vector2[] Fountains =
        {
            new Vector2(-6.06f, 1.50f),
            new Vector2(8.44f, 0.56f),
        };

        private sealed class Cart
        {
            public GameObject Go;
            public float Dir;
            public readonly Dictionary<EnemyAI, float> HitUntil = new Dictionary<EnemyAI, float>(16);
        }

        private sealed class Petal
        {
            public GameObject Go;
            public float Life;
        }

        public static MapMechanics Create(Transform parent)
        {
            if (Instance != null) return Instance;

            var go = new GameObject("MapMechanics");
            go.transform.SetParent(parent, false);

            return go.AddComponent<MapMechanics>();
        }

        private void Awake()
        {
            Instance = this;
            MapManager.MapChanged += HandleMapChanged;

            if (MapManager.Instance != null)
            {
                HandleMapChanged(null, MapManager.Instance.CurrentMapId);
            }
        }

        private void OnDestroy()
        {
            MapManager.MapChanged -= HandleMapChanged;
            if (Instance == this) Instance = null;
        }

        private void HandleMapChanged(string prevMapId, string newMapId)
        {
            string id = newMapId ?? string.Empty;
            if (id == mapId) return;

            mapId = id;
            ResetForMap();
        }

        private void Update()
        {
            if (MapManager.Instance == null) return;

            player = PlayerController.Instance;

            string id = MapManager.Instance.CurrentMapId ?? string.Empty;
            if (id != mapId) HandleMapChanged(mapId, id);

            if (player == null || !player.IsAlive)
            {
                if (PlayerController.ExtraMoveMultiplier != 1f) PlayerController.ExtraMoveMultiplier = 1f;
                return;
            }

            float dt = Time.deltaTime;

            switch (mapId)
            {
                case "sakura_avenue":
                    TickSakura(dt);
                    break;
                case "sports_field":
                    TickField(dt);
                    break;
                case "water_hall":
                    TickFountains(dt);
                    break;
            }

            lastPlayerPos = player.transform.position;
        }

        private void ResetForMap()
        {
            for (int i = 0; i < carts.Count; i++)
            {
                if (carts[i].Go != null) Destroy(carts[i].Go);
            }

            carts.Clear();

            for (int i = 0; i < petals.Count; i++)
            {
                if (petals[i].Go != null) Destroy(petals[i].Go);
            }

            petals.Clear();
            treeCooldown.Clear();

            for (int i = 0; i < fallingPetals.Count; i++)
            {
                if (fallingPetals[i] != null) Destroy(fallingPetals[i]);
            }

            fallingPetals.Clear();
            petalRainTimer = 0f;

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child != null && child.name == "FountainRing") Destroy(child.gameObject);
            }

            cartTimer = 3f;
            petalScanTimer = 0f;
            fountainTimer = FountainInterval;
            fieldStack = 0f;
            PlayerController.ExtraMoveMultiplier = 1f;

            if (player != null) lastPlayerPos = player.transform.position;
        }

        // ---------------- 樱花大道 ----------------

        private void TickSakura(float dt)
        {
            TickCarts(dt);
            TickPetals(dt);
            TickPetalRain(dt);
        }

        /// <summary>
        /// 樱花瓣雨：从画面上方持续飘落，带左右摇摆和自转，
        /// 落到地面附近淡出消失。纯视觉，不参与拾取。
        /// </summary>
        private void TickPetalRain(float dt)
        {
            if (petalSprite == null) petalSprite = Resources.Load<Sprite>("Art/Pickups/petal");

            if (petalSprite == null) return;

            var map = MapManager.Instance;

            if (map == null) return;

            float halfH = 24f;

            // 上限保护：怪多时也不会把帧率拖垮
            if (fallingPetals.Count < 70)
            {
                petalRainTimer -= dt;

                if (petalRainTimer <= 0f)
                {
                    petalRainTimer = Random.Range(0.05f, 0.14f);

                    var go = new GameObject("Petal");

                    go.transform.SetParent(transform, false);

                    // 樱花树在道路两侧：中间是空地，所以只在两条带上生成
                    float band = Random.value < 0.5f ? Random.Range(-0.86f, -0.66f) : Random.Range(0.66f, 0.86f);
                    float x = band * 16f;          // 地图半宽 16 米
                    float y = halfH - Random.Range(0f, 22f);

                    go.transform.position = new Vector3(x, y, 0f);

                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = petalSprite;
                    sr.sortingOrder = 900;
                    sr.color = new Color(1f, 1f, 1f, Random.Range(0.7f, 1f));

                    float sc = Random.Range(0.22f, 0.42f);
                    go.transform.localScale = new Vector3(sc, sc, 1f);

                    var flake = go.AddComponent<SakuraPetal>();
                    flake.Setup(Random.Range(0.9f, 1.6f), Random.Range(-18f, 18f), Random.Range(0.15f, 0.35f));

                    fallingPetals.Add(go);
                }
            }

            for (int i = fallingPetals.Count - 1; i >= 0; i--)
            {
                if (fallingPetals[i] == null) fallingPetals.RemoveAt(i);
            }
        }

        private void TickCarts(float dt)
        {
            cartTimer -= dt;

            if (cartTimer <= 0f && carts.Count < 2)
            {
                SpawnCart();
                cartTimer = Random.Range(8f, 13f);
            }

            Vector2 pp = player.transform.position;

            for (int i = carts.Count - 1; i >= 0; i--)
            {
                var cart = carts[i];

                if (cart.Go == null)
                {
                    carts.RemoveAt(i);
                    continue;
                }

                Vector3 pos = cart.Go.transform.position;
                pos.y += cart.Dir * CartSpeed * dt;
                cart.Go.transform.position = pos;

                if (pos.y > 19f || pos.y < -19f)
                {
                    Destroy(cart.Go);
                    carts.RemoveAt(i);
                    continue;
                }

                Vector2 cp = pos;

                // 撞玩家
                if (!player.IsInvulnerable && Vector2.Distance(cp, pp) < CartRadius + player.Radius)
                {
                    var info = new DamageInfo
                    {
                        Amount = 8f,
                        Element = ElementType.Physical,
                        Type = DamageType.Physical,
                        HitPoint = cp,
                        KnockbackDirection = new Vector2(pp.x - cp.x, cart.Dir).normalized,
                        KnockbackForce = 7f,
                        Source = cart.Go,
                        IsEnvironment = true,
                    };

                    player.TakeDamage(in info);
                }

                // 撞敌人（单辆电瓶车对同一敌人设 0.6s 命中冷却，避免 60Hz 瞬秒）
                EnemyBuffer.Clear();
                EnemyAI.CollectInRadius(cp, CartRadius + 0.4f, EnemyBuffer);
                float now = Time.time;

                for (int e = 0; e < EnemyBuffer.Count; e++)
                {
                    var enemy = EnemyBuffer[e];

                    if (enemy == null || !enemy.IsAlive) continue;

                    if (cart.HitUntil.TryGetValue(enemy, out float until) && now < until) continue;

                    cart.HitUntil[enemy] = now + 0.6f;

                    Vector2 kb = (Vector2)enemy.transform.position - cp;
                    kb = kb.sqrMagnitude > 0.0001f ? kb.normalized : new Vector2(1f, cart.Dir).normalized;

                    var einfo = new DamageInfo
                    {
                        Amount = 14f,
                        Element = ElementType.Physical,
                        Type = DamageType.Physical,
                        HitPoint = cp,
                        KnockbackDirection = kb,
                        KnockbackForce = 9f,
                        Source = cart.Go,
                    };

                    enemy.TakeDamage(in einfo);
                    enemy.ApplyInterrupt(0.6f);
                }
            }
        }

        private void SpawnCart()
        {
            float lane = Random.value < 0.5f ? -3.2f : 3.2f;
            float dir = Random.value < 0.5f ? -1f : 1f;
            float y = dir > 0f ? -18f : 18f;

            var go = new GameObject("ElectricCart");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(lane, y, 0f);

            // 往上开 = 看到车尾；往下开 = 看到车头
            string art = dir > 0f ? "Art/Props/cart_back" : "Art/Props/cart_front";

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteLoader.Load(art, 32f);
            sr.sortingOrder = 1100;
            // 玩家要求：电瓶车贴图 ×300%（原 0.85 → 2.55）
            sr.transform.localScale = new Vector3(2.55f, 2.55f, 1f);

            if (sr.sprite == null)
            {
                sr.sprite = SpriteFactory.Square;
                sr.color = new Color(0.82f, 0.45f, 0.38f);
                sr.transform.localScale = new Vector3(3.0f, 5.1f, 1f);
            }

            carts.Add(new Cart { Go = go, Dir = dir });
        }

        private void TickPetals(float dt)
        {
            petalScanTimer -= dt;
            Vector2 pp = player.transform.position;

            if (petalScanTimer <= 0f)
            {
                petalScanTimer = 0.35f;

                var map = MapManager.Instance.CurrentMap;

                if (map != null && map.occluders != null)
                {
                    for (int i = 0; i < map.occluders.Length; i++)
                    {
                        var occ = map.occluders[i];
                        if (occ == null) continue;

                        Rect r = occ.ToRect();
                        Vector2 c = r.center;

                        if (pp.x < r.xMin - 0.6f || pp.x > r.xMax + 0.6f
                            || pp.y < r.yMin - 0.6f || pp.y > r.yMax + 0.6f)
                            continue;

                        float cd;

                        if (treeCooldown.TryGetValue(i, out cd) && cd > Time.time) continue;

                        treeCooldown[i] = Time.time + 6f;
                        SpawnPetal(c + new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(-0.5f, 0.2f)));
                    }
                }
            }

            for (int i = petals.Count - 1; i >= 0; i--)
            {
                var p = petals[i];

                if (p.Go == null)
                {
                    petals.RemoveAt(i);
                    continue;
                }

                p.Life -= dt;

                if (p.Life <= 0f)
                {
                    Destroy(p.Go);
                    petals.RemoveAt(i);
                    continue;
                }

                if (Vector2.Distance(p.Go.transform.position, pp) < 0.65f)
                {
                    float heal = Mathf.Max(1f, player.MaxHealth * 0.05f);
                    player.Heal(heal);
                    Destroy(p.Go);
                    petals.RemoveAt(i);
                }
            }
        }

        private void SpawnPetal(Vector2 at)
        {
            var go = new GameObject("SakuraPetal");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(at.x, at.y, 0f);

            var sr = SpriteFactory.CreateVisual("Petal", go.transform, SpriteFactory.Diamond,
                new Color(1f, 0.72f, 0.84f), 1050);
            sr.transform.localScale = new Vector3(0.34f, 0.34f, 1f);

            petals.Add(new Petal { Go = go, Life = 14f });
        }

        // ---------------- 操场 ----------------

        private void TickField(float dt)
        {
            var map = MapManager.Instance;
            var track = map != null && map.CurrentMap != null ? map.CurrentMap.track : null;

            Vector2 pp = player.transform.position;

            // 1000 米跑只认跑道：不在跑道环带里就不叠加速度
            if (track != null && !track.Contains(pp))
            {
                fieldStack = 0f;
                PlayerController.ExtraMoveMultiplier = 1f;
                return;
            }

            bool moving = ((Vector2)lastPlayerPos - pp).sqrMagnitude > 0.000002f;

            if (moving)
            {
                fieldStack = Mathf.Min(FieldMax, fieldStack + FieldStepPerSecond * dt);
            }
            else
            {
                fieldStack = 0f;
            }

            PlayerController.ExtraMoveMultiplier = 1f + fieldStack;
        }

        // ---------------- 水上报告厅 ----------------

        private void TickFountains(float dt)
        {
            // 喷泉现在是常驻护区：每一帧都把范围内的敌方子弹清掉
            for (int i = 0; i < Fountains.Length; i++)
            {
                ClearBulletsInFountain(Fountains[i]);
            }

            fountainTimer -= dt;

            if (fountainTimer > 0f) return;

            fountainTimer = FountainInterval;

            // 浮空打断仍然按间隔来，不然敌人会被永久控死
            for (int i = 0; i < Fountains.Length; i++)
            {
                FloatEnemies(Fountains[i]);
            }
        }

        /// <summary>永久清除喷泉范围内的敌方子弹（直接读 EnemyProjectile.Active，零全场景扫描）。</summary>
        private void ClearBulletsInFountain(Vector2 center)
        {
            EnemyProjectile.SnapshotActive(BulletBuffer);

            float maxSqr = FountainRadius * FountainRadius;

            for (int i = 0; i < BulletBuffer.Count; i++)
            {
                var proj = BulletBuffer[i];

                if (proj == null || !proj.gameObject.activeInHierarchy) continue;

                if (((Vector2)proj.transform.position - center).sqrMagnitude <= maxSqr) proj.Recycle();
            }
        }

        private void FloatEnemies(Vector2 center)
        {
            // 清掉范围内敌人子弹
            ClearBulletsInFountain(center);

            // 范围内敌人浮空（打断 + 短暂定身）
            EnemyBuffer.Clear();
            EnemyAI.CollectInRadius(center, FountainRadius, EnemyBuffer);

            for (int i = 0; i < EnemyBuffer.Count; i++)
            {
                var enemy = EnemyBuffer[i];

                if (enemy == null || !enemy.IsAlive) continue;

                enemy.ApplyInterrupt(FloatSeconds);
            }

            // 喷发视觉：一圈扩散的水环（挂在 TransientRoot 下，换图自动清）
            var ring = new GameObject("FountainRing");
            RunLifecycle.AttachTransient(ring, false);
            ring.transform.position = center;

            var sr = SpriteFactory.CreateVisual("Ring", ring.transform, SpriteFactory.Ring,
                new Color(0.85f, 0.95f, 1f, 0.9f), 1200);
            ring.AddComponent<RingFx>().Init(sr, FountainRadius);
        }
    }

    /// <summary>樱花花瓣：缓慢下落 + 左右摇摆 + 自转，接近地面淡出。</summary>
    public sealed class SakuraPetal : MonoBehaviour
    {
        private SpriteRenderer sr;
        private float fallSpeed;
        private float swaySpeed;
        private float swayAmp;
        private float spin;
        private float t;
        private float baseX;

        public void Setup(float fall, float sway, float amp)
        {
            sr = GetComponent<SpriteRenderer>();
            fallSpeed = fall;
            swaySpeed = sway;
            swayAmp = amp;
            spin = Random.Range(-90f, 90f);
            baseX = transform.position.x;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            t += dt;

            Vector3 pos = transform.position;
            pos.y -= fallSpeed * dt;
            pos.x = baseX + Mathf.Sin(t * swaySpeed * 2f) * swayAmp;

            transform.position = pos;
            transform.Rotate(0f, 0f, spin * dt);

            if (sr != null && pos.y < -22f)
            {
                var c = sr.color;
                c.a -= dt * 1.8f;
                sr.color = c;

                if (c.a <= 0.02f) Destroy(gameObject);
            }
            else if (pos.y < -26f)
            {
                Destroy(gameObject);
            }
        }
    }

    /// <summary>喷泉水环：2 秒内放大到半径并淡出。</summary>
    public sealed class RingFx : MonoBehaviour
    {
        private SpriteRenderer sr;
        private float radius;
        private float t;

        public void Init(SpriteRenderer renderer, float r)
        {
            sr = renderer;
            radius = r;
        }

        private void Update()
        {
            t += Time.deltaTime;

            float k = Mathf.Clamp01(t / 0.9f);
            transform.localScale = Vector3.one * (0.3f + radius * 2f * k);

            if (sr != null)
            {
                var c = sr.color;
                c.a = 0.9f * (1f - k);
                sr.color = c;
            }

            if (t > 1f) Destroy(gameObject);
        }
    }
}
