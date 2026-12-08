using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 郭沫若广场：雕像交互（只有 JSON 带 statue 的地图才会出现）。
    ///
    ///  · 撞到雕像 → 弹开 + 雕像抖动 + 侧面气泡台词
    ///  · 每次触发后 10 秒冷却，冷却期间雕像脚下有一圈黄色光圈（表示打不动）
    ///  · 第 3 次 → 雕像本体变成 BOSS（地图上不再有装饰雕像）
    /// </summary>
    [DefaultExecutionOrder(1500)]
    public sealed class StatueMechanic : MonoBehaviour
    {
        private const string SpritePath = "Art/Props/statue_guo";
        private const float CooldownSeconds = 10f;

        private static StatueMechanic instance;

        private static MapStatue statue;
        private static int bumps;
        private static bool bossSpawned;

        private static GameObject statueGo;

        private PlayerController player;
        private SpriteRenderer ring;
        private Sprite art;

        private Vector3 home;
        private float statueScale = 1f;
        private float shakeUntil;
        private float cooldownUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatic()
        {
            DestroyLeftovers();
            statue = null;
            bumps = 0;
            bossSpawned = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle()
        {
            RunLifecycle.RegisterReset(ResetStatic);
        }

        public static void Build(MapStatue data)
        {
            RunLifecycle.EnsureRunScoped(ref instance, "[StatueMechanic]");

            // 换图时把残留的雕像/气泡全部清掉（含场景里同名的孤儿）
            DestroyLeftovers();

            statue = data;
            bumps = 0;
            bossSpawned = false;
            instance.cooldownUntil = 0f;
            instance.shakeUntil = 0f;

            if (data == null) return;

            // 硬性限定：只有郭沫若广场才允许出现雕像
            var mgr = MapManager.Instance;

            if (mgr != null && mgr.CurrentMapId != "guo_moruo_plaza")
            {
                statue = null;
                return;
            }

            instance.SpawnStatue(data);
        }

        private static void DestroyLeftovers()
        {
            if (statueGo != null)
            {
                statueGo.SetActive(false);
                Object.Destroy(statueGo);
                statueGo = null;
            }
        }

        private void Awake()
        {
            instance = this;
        }

        private void OnDestroy()
        {
            DestroyLeftovers();
            statue = null;
            bumps = 0;
            bossSpawned = false;
            if (instance == this) instance = null;
        }

        private void SpawnStatue(MapStatue data)
        {
            art = Resources.Load<Sprite>(SpritePath);

            statueGo = new GameObject("PlazaStatue");

            var sr = statueGo.AddComponent<SpriteRenderer>();
            sr.sprite = art != null ? art : SpriteFactory.Circle;

            if (art == null) sr.color = new Color(0.35f, 0.38f, 0.55f, 0.9f);

            sr.sortingOrder = 960;

            float targetHeight = data.height > 0.2f ? data.height : 4f;
            float spriteHeight = art != null ? Mathf.Max(0.01f, art.bounds.size.y) : 1f;
            float scale = targetHeight / spriteHeight;

            statueScale = Mathf.Max(0.0001f, scale);
            statueGo.transform.localScale = new Vector3(statueScale, statueScale, 1f);
            statueGo.transform.position = new Vector3(data.x, data.y + targetHeight * 0.5f, 0f);

            // 挂到地图根节点：换图时随地图一起销毁，绝不会残留到别的图
            var mgr = MapManager.Instance;

            if (mgr != null && mgr.MapRoot != null)
            {
                statueGo.transform.SetParent(mgr.MapRoot, true);
            }

            home = statueGo.transform.position;

            // 冷却用的黄色光圈（平时隐藏；补偿父节点缩放以对齐世界米）
            var ringGo = new GameObject("StatueRing");
            ringGo.transform.SetParent(statueGo.transform, false);
            ringGo.transform.localPosition = new Vector3(0f, -targetHeight * 0.5f / statueScale, 0f);

            ring = ringGo.AddComponent<SpriteRenderer>();
            ring.sprite = SpriteFactory.Ring;
            ring.sortingOrder = 955;
            ring.color = new Color(1f, 0.85f, 0.3f, 0f);
            ring.transform.localScale = Vector3.one * ((data.radius * 3.4f) / statueScale);
        }

        private void Update()
        {
            if (statue == null || statueGo == null) return;

            if (player == null) player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return;

            // 抖动
            if (Time.time < shakeUntil)
            {
                float k = Mathf.Sin(Time.time * 55f) * 0.07f;
                statueGo.transform.position = home + new Vector3(k, Mathf.Abs(k) * 0.4f, 0f);
            }
            else
            {
                statueGo.transform.position = home;
            }

            // 冷却期间的黄色光圈：呼吸 + 旋转
            if (ring != null)
            {
                bool cooling = Time.time < cooldownUntil;
                float target = cooling ? 0.55f + 0.25f * Mathf.Sin(Time.time * 6f) : 0f;

                var c = ring.color;
                c.a = Mathf.MoveTowards(c.a, target, Time.deltaTime * 4f);
                ring.color = c;

                ring.transform.Rotate(0f, 0f, 90f * Time.deltaTime);

                float s = statue.radius * 3.4f * (1f + 0.05f * Mathf.Sin(Time.time * 4f));
                ring.transform.localScale = Vector3.one * (s / statueScale);
            }

            if (Time.time < cooldownUntil) return;

            Vector2 p = player.Position;
            Vector2 center = new Vector2(statue.x, statue.y + 0.6f);

            float reach = Mathf.Max(0.8f, statue.radius) + player.Radius + 0.2f;

            if ((p - center).sqrMagnitude > reach * reach) return;

            Bump(p, center);
        }

        /// <summary>
        /// 把玩家往 push 方向推开：按 0.2 米一步试着走，
        /// 哪一步会进墙就停在上一步，避免被弹进建筑里卡死。
        /// </summary>
        private void PushOut(Vector2 center, Vector2 push)
        {
            float targetDist = Mathf.Max(0.9f, statue.radius) + player.Radius + 0.9f;
            float startDist = Mathf.Max(0.2f, Vector2.Distance(player.Position, center));
            float step = 0.2f;

            Vector2 safe = player.Position;

            for (float d = startDist + step; d <= targetDist + 0.01f; d += step)
            {
                float clamped = Mathf.Min(d, targetDist);
                Vector2 candidate = center + push * clamped;

                if (!MapManager.IsWalkable(candidate, player.Radius)) break;

                safe = candidate;
            }

            player.transform.position = new Vector3(safe.x, safe.y, 0f);
        }

        private void Bump(Vector2 playerPos, Vector2 center)
        {
            cooldownUntil = Time.time + CooldownSeconds;
            shakeUntil = Time.time + 0.5f;

            Vector2 push = playerPos - center;

            if (push.sqrMagnitude < 0.0001f) push = Vector2.down;

            push = push.normalized;

            PushOut(center, push);

            FxKit.Sparks(playerPos, 10, 3.2f, new Color(1f, 0.86f, 0.5f), new Color(0.75f, 0.68f, 0.5f),
                0.1f, 0.32f, push, 70f);

            bumps++;

            if (statue.lines != null && bumps <= statue.lines.Length)
            {
                ShowBubble(statue.lines[bumps - 1]);
                return;
            }

            if (bossSpawned || RunDirector.HasAnyAliveBoss() || RunProgress.IsDefeated("guo_moruo_plaza") || RunDirector.IsEndlessMode) return;

            if (Summon())
            {
                ShowBubble("既然如此，接受考验吧！");
            }
        }

        /// <summary>
        /// 供 RunDirector 调用：4 分钟到点时直接激活地图上那座雕像。
        /// 返回 true 表示"这局由雕像本体出任 BOSS"，外层就不要再刷一只新的了。
        /// </summary>
        public static bool ForceSummon()
        {
            if (instance == null || statue == null) return false;

            if (bossSpawned || RunDirector.HasAnyAliveBoss()) return true;   // 已经被提前触发过

            return instance.Summon(isEarly: false);
        }

        /// <summary>当前广场雕像基座坐标（无尽模式刷新雕像 BOSS 优先落点）。</summary>
        public static Vector2? StatuePosition => statue != null ? new Vector2(statue.x, statue.y) : (Vector2?)null;

        /// <summary>无尽模式刷新郭沫若雕像 BOSS 时：套用雕像贴图并移除尚未唤醒的装饰雕像。</summary>
        public static void PrepareEndlessBoss(EnemyAI boss)
        {
            if (boss != null)
            {
                var sprite = instance != null && instance.art != null
                    ? instance.art
                    : Resources.Load<Sprite>(SpritePath);
                float height = statue != null && statue.height > 0.2f ? statue.height : 4f;
                boss.ApplyCustomSprite(sprite, height);
            }

            bossSpawned = true;
            DestroyLeftovers();
            if (instance != null) instance.ring = null;
        }

        /// <summary>第三次：雕像本体变成 BOSS（装饰雕像移除）。isEarly=false 表示 4:00 定时唤醒，不计入提前击杀双倍奖励。</summary>
        private bool Summon(bool isEarly = true)
        {
            if (statue == null) return false;

            Vector2 at = new Vector2(statue.x, statue.y);
            string toast = isEarly ? "雕像苏醒了，BOSS 提前登场！" : "雕像苏醒了，BOSS 降临！";

            if (!RunDirector.SummonBossFromMechanic(
                "guo_moruo_plaza",
                at,
                toast,
                new Color(1f, 0.45f, 0.3f),
                3.4f,
                4f,
                statue.bossId,
                isEarlyMechanic: isEarly))
            {
                return false;
            }

            bossSpawned = true;

            // 把刚生成的 BOSS 换成雕像贴图，并让装饰雕像消失
            var boss = FindNearest(at, 3f);

            if (boss != null)
            {
                boss.ApplyCustomSprite(art, statue.height > 0.2f ? statue.height : 4f);
            }

            if (statueGo != null)
            {
                Object.Destroy(statueGo);
                statueGo = null;
                ring = null;
            }

            return true;
        }

        private static EnemyAI FindNearest(Vector2 point, float maxDistance)
        {
            EnemyAI best = null;
            float bestDist = maxDistance * maxDistance;

            var list = EnemyAI.Active;

            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];

                if (e == null || !e.IsAlive) continue;

                float d = (e.Position - point).sqrMagnitude;

                if (d <= bestDist)
                {
                    bestDist = d;
                    best = e;
                }
            }

            return best;
        }

        /// <summary>气泡：贴在雕像右侧，字大一点。</summary>
        private void ShowBubble(string text)
        {
            var go = new GameObject("StatueBubble");
            RunLifecycle.AttachTransient(go, false);
            go.transform.position = new Vector3(
                statue.x + statue.radius * 1.8f + 1.6f,
                statue.y + statue.height * 0.45f - 0.9f, 0f);   // 下移：保证整块气泡都在屏幕内

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 4000;
            canvas.worldCamera = Camera.main;

            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(560f, 150f);
            go.transform.localScale = Vector3.one * 0.008f;

            var bgGo = new GameObject("Bg");
            bgGo.transform.SetParent(go.transform, false);

            var bg = bgGo.AddComponent<Image>();
            bg.color = new Color(0.15f, 0.19f, 0.25f, 0.95f);
            bg.raycastTarget = false;

            var bgRt = bg.rectTransform;
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(go.transform, false);

            var label = textGo.AddComponent<Text>();
            label.text = text;
            label.fontSize = 54;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(1f, 0.96f, 0.9f);
            label.font = UiFonts.Default;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;

            var textRt = label.rectTransform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(18f, 12f);
            textRt.offsetMax = new Vector2(-18f, -12f);

            go.AddComponent<BubbleFade>().Init(label, bg, 2.8f);
        }

        public sealed class BubbleFade : MonoBehaviour
        {
            private Text label;
            private Image bg;
            private float life;
            private float age;

            public void Init(Text text, Image background, float lifetime)
            {
                label = text;
                bg = background;
                life = Mathf.Max(0.6f, lifetime);
            }

            private void Update()
            {
                age += Time.deltaTime;

                float t = Mathf.Clamp01((age - (life - 0.7f)) / 0.7f);

                if (label != null)
                {
                    var c = label.color;
                    c.a = 1f - t;
                    label.color = c;
                }

                if (bg != null)
                {
                    var c = bg.color;
                    c.a = 0.95f * (1f - t);
                    bg.color = c;
                }

                if (age >= life) Destroy(gameObject);
            }
        }
    }
}
