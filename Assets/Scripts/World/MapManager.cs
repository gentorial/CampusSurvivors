using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 多地图管理器。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【职责】
    ///  1. 按 Assets/Resources/Maps/&lt;id&gt;.json 加载地图背景
    ///  2. 维护不可行走矩形列表，给 PlayerController 做静态查询
    ///  3. 按 JSON 生成传送门，检测玩家进入并换图
    ///  4. 换图后清场（敌人回池）、摆正玩家、相机立即吸附
    ///  5. 相机跟随的边界 clamp（在 GameBootstrap.LateUpdate 之后执行）
    ///
    /// 【为什么是单例 + 静态查询】
    ///  PlayerController 的移动是纯 Transform 计算，没有 Rigidbody2D，
    ///  每帧都要问「这个坐标能不能走」。走 MapManager.IsWalkable 静态入口，
    ///  玩家不需要持有地图引用；地图还没创建时返回 true，开局不会卡死。
    ///
    /// 【执行顺序】
    ///  [DefaultExecutionOrder(1000)] 保证 LateUpdate 排在 GameBootstrap（默认 0）之后：
    ///  先让相机平滑跟随玩家，再把相机夹回地图边界，边界才是最终结果。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)]
    public sealed class MapManager : MonoBehaviour
    {
        public static MapManager Instance { get; private set; }

        /// <summary>没有配置/找不到 json 时的默认地图 id</summary>
        public const string DefaultMapId = "sakura_avenue";

        /// <summary>换图冷却（秒）：防止刚落地又踩到另一扇门来回弹</summary>
        private const float WarpCooldown = 3f;

        /// <summary>背景排序层：压在地面特效/敌人/玩家下面</summary>
        private const int BackgroundSortingOrder = -1000;

        /// <summary>
        /// 静态不可行走矩形（世界坐标）。
        /// 放静态是因为 PlayerController 每帧查询，走实例属性会多一次判空；
        /// 反正同一时刻只有一张地图。
        /// </summary>
        private static readonly List<Rect> blockers = new List<Rect>(32);

        /// <summary>线段墙（可斜）：(a, b, 半厚)。判定用点到线段距离，所以斜线也是"一条"墙。</summary>
        private static readonly List<(Vector2 a, Vector2 b, float half)> wallSegments =
            new List<(Vector2, Vector2, float)>(128);

        /// <summary>地图半宽 / 半高（米）。32x32 米的地图就是 16 / 16</summary>
        private static float boundsHalfWidth = 16f;
        private static float boundsHalfHeight = 16f;

        private GameConfig config;
        private Camera cam;

        /// <summary>当前地图的背景根节点（名字 Map_&lt;id&gt;）</summary>
        private GameObject mapRoot;

        /// <summary>传送门根节点：独立于背景，避免背景归一化缩放影响 Collider 尺寸</summary>
        private GameObject portalRoot;

        /// <summary>F1 调试碰撞框根节点</summary>
        private GameObject debugRoot;

        private readonly List<MapPortal> portals = new List<MapPortal>(8);

        /// <summary>上一次从哪张图、哪扇门过来（用于生成回程门）</summary>
        private string pendingFromId;
        private Vector2 pendingFromPos;

        /// <summary>当前地图的遮挡层（树冠），切图时整组销毁重建</summary>
        private readonly List<MapOccluderLayer> occluders = new List<MapOccluderLayer>(64);

        private MapData current;

        private bool debugCollidersVisible;
        private float warpCooldownUntil;

        /// <summary>锁定提示的节流时间（避免每帧弹提示）。</summary>
        private float lockedHintUntil;

        /// <summary>刚落地就站在门里：必须先离开门区，才允许再次触发传送。</summary>
        private bool ignorePortalUntilExit;

        /// <summary>正在传送：防止 LoadMap 过程中再次触发 WarpTo 形成递归。</summary>
        private bool warpInProgress;

        private Vector2 pendingSpawn;
        private bool hasPendingSpawn;

        private string toastText;
        private float toastUntil;
        private GUIStyle toastStyle;
        private static Material debugWallMat;

        // ── 对外只读 ──────────────────────────────
        public MapData CurrentMap => current;

        /// <summary>当前地图根节点：换图时会被整体销毁，挂上去的东西自动清掉。</summary>
        public Transform MapRoot => mapRoot != null ? mapRoot.transform : null;
        public string CurrentMapId => current != null ? current.id : null;
        public string CurrentDisplayName =>
            current != null
                ? (string.IsNullOrEmpty(current.displayName) ? current.id : current.displayName)
                : "";
        public bool IsWarping => Time.time < warpCooldownUntil;

        // ════════════════════════════════════════════════════
        //  创建
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 由 GameBootstrap 在玩家创建之后调用。
        /// AddComponent 会同步执行 Awake，所以这里返回时首张地图已经加载完毕。
        /// </summary>
        public static MapManager Create(Transform parent)
        {
            var go = new GameObject("[MapManager]");

            if (parent != null) go.transform.SetParent(parent, false);

            return go.AddComponent<MapManager>();
        }

        private void Awake()
        {
            Instance = this;

            config = GameBootstrap.Instance != null ? GameBootstrap.Instance.Config : null;

            cam = GameBootstrap.Instance != null ? GameBootstrap.Instance.MainCamera : Camera.main;

            string startMapId = config != null && !string.IsNullOrEmpty(config.startMapId)
                ? config.startMapId
                : DefaultMapId;

            LoadMap(startMapId, null, true);
        }

        private void OnDestroy()
        {
            if (Instance != this) return;

            Instance = null;

            // 静态列表不跟着对象走：重开/换场景时必须手动清，
            // 否则新地图会继承上一张图的墙。
            blockers.Clear();
            wallSegments.Clear();
            boundsHalfWidth = 16f;
            boundsHalfHeight = 16f;
            BossFightActive = false;
        }

        // ════════════════════════════════════════════════════
        //  静态行走查询
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 这个位置（玩家中心）能不能站：地图边界内、且不在任何障碍矩形外扩 radius 之后。
        ///
        /// 【为什么矩形要外扩 radius】
        ///  玩家是一个圆，用「圆心不许进入 障碍矩形 + 半径」的判定，
        ///  得到的就是「圆不碰矩形」的保守近似。斜角处会略微偏严，
        ///  但对 2D 俯视撤离/幸存者玩法完全够用，且是 O(障碍数) 的纯数学。
        ///
        /// 【地图未创建时返回 true】
        ///  PlayerController 的移动检查每帧都会调到这里，
        ///  如果此时 MapManager 还没 Awake，返回 false 会让玩家开局动不了。
        /// </summary>
        /// <summary>某个世界坐标是不是水面（水鸟移动限制用）。</summary>
        public static bool IsWater(Vector2 worldPos)
        {
            var map = Instance != null ? Instance.current : null;

            if (map == null || map.water == null) return false;

            for (int i = 0; i < map.water.Length; i++)
            {
                var w = map.water[i];

                if (w == null) continue;

                if (worldPos.x >= w.x && worldPos.x <= w.x + w.w &&
                    worldPos.y >= w.y && worldPos.y <= w.y + w.h)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsWalkable(Vector2 worldPos, float radius)
        {
            var mgr = Instance;

            if (mgr == null || mgr.current == null) return true;

            radius = Mathf.Max(0f, radius);

            // ── 地图边界 ──
            if (worldPos.x - radius < -boundsHalfWidth ||
                worldPos.x + radius > boundsHalfWidth ||
                worldPos.y - radius < -boundsHalfHeight ||
                worldPos.y + radius > boundsHalfHeight)
            {
                return false;
            }

            // ── 障碍矩形（外扩 radius 后判点）──
            for (int i = 0; i < blockers.Count; i++)
            {
                var r = blockers[i];

                if (worldPos.x > r.xMin - radius && worldPos.x < r.xMax + radius &&
                    worldPos.y > r.yMin - radius && worldPos.y < r.yMax + radius)
                {
                    return false;
                }
            }

            // ── 线段墙（斜线也精确）──
            for (int i = 0; i < wallSegments.Count; i++)
            {
                var seg = wallSegments[i];

                if (DistanceToSegment(worldPos, seg.a, seg.b) < seg.half + radius) return false;
            }

            return true;
        }

        /// <summary>
        /// 统一安全落点查找器：当目标点落在墙体/图外时，依次沿 fallbackOrigin → 地图出生点回退，
        /// 并进行多圈环形螺旋搜索，保证返回玩家可抵达的行走位置。
        /// </summary>
        public static Vector2 FindNearestWalkable(
            Vector2 desired, float radius, Vector2 fallbackOrigin, float baseAngle = 0f)
        {
            if (IsWalkable(desired, radius)) return desired;

            var mgr = Instance;
            Vector2 mapCenter = mgr != null && mgr.current != null
                ? mgr.current.SpawnPoint
                : Vector2.zero;

            for (int step = 1; step <= 8; step++)
            {
                Vector2 candidate = Vector2.Lerp(desired, fallbackOrigin, step / 8f);
                if (IsWalkable(candidate, radius)) return candidate;
            }

            for (int step = 1; step <= 10; step++)
            {
                Vector2 candidate = Vector2.Lerp(desired, mapCenter, step / 10f);
                if (IsWalkable(candidate, radius)) return candidate;
            }

            float[] radii = { 1.5f, 2.5f, 3.5f, 4.5f, 6f };

            for (int rIdx = 0; rIdx < radii.Length; rIdx++)
            {
                for (int k = 0; k < 16; k++)
                {
                    float a = baseAngle + k * (Mathf.PI * 2f / 16f);
                    Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));

                    Vector2 c1 = fallbackOrigin + dir * radii[rIdx];
                    if (IsWalkable(c1, radius)) return c1;

                    Vector2 c2 = mapCenter + dir * radii[rIdx];
                    if (IsWalkable(c2, radius)) return c2;
                }
            }

            if (IsWalkable(fallbackOrigin, radius)) return fallbackOrigin;

            return mapCenter;
        }

        /// <summary>点到线段的最短距离。</summary>
        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;

            if (len2 <= 0.000001f) return Vector2.Distance(p, a);

            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);

            return Vector2.Distance(p, a + ab * t);
        }

        // ════════════════════════════════════════════════════
        //  加载 / 卸载
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 加载一张地图。spawnOverride 为空时用 json 里的 spawn。
        /// 换图、开局、重开都走这里，保证背景/碰撞/传送门三者总是一起重建。
        /// </summary>
        private void LoadMap(string mapId, Vector2? spawnOverride, bool snapCamera)
        {
            if (string.IsNullOrEmpty(mapId)) mapId = DefaultMapId;

            ClearMap();

            current = LoadMapData(mapId);

            if (current == null)
            {
                // json 缺失也要能跑：造一张没有障碍/传送门的空图。
                // 这样美术/布局文件还没产出时，游戏不会黑屏或卡在旧世界上。
                current = new MapData
                {
                    id = mapId,
                    displayName = mapId,
                    spawn = new MapPoint { x = 0f, y = -12.5f },
                    portals = new MapPortalData[0],
                    colliders = new MapRect[0],
                    notes = new string[0]
                };
            }

            boundsHalfWidth = Mathf.Max(1f, current.WidthMeters * 0.5f);
            boundsHalfHeight = Mathf.Max(1f, current.HeightMeters * 0.5f);

            CreateMapRoot();

            BuildBackground(current);
            BuildWalls(current);
            TablePlateMechanic.Build(current.tableZones);
            SakuraTreeMechanic.Build(current.treeZones);
            TrackLapMechanic.Build(current.track);
            StatueMechanic.Build(current.statue);
            KtxLabMechanic.Build(current.diagnosticStations);
            BuildBlockers(current);
            BuildPortals(current);
            BuildOccluders(current);
            ClearTransientObjects();

            RefreshPortalLocks();

            // 遮挡淡出区：角色走进树冠/建筑范围时整体半透明
            ActorFadeZones.Build(current.fadeZones);

            RebuildDebugColliders();

            Vector2 spawnAt = spawnOverride ?? current.SpawnPoint;

            // 出生点落在墙里只警告，不强行修改布局数据：
            // 位置是美术/策划给的，替他猜一个近点反而更难排查。
            var player = PlayerController.Instance;

            if (player != null && !IsWalkable(spawnAt, player.Radius))
            {
                Debug.LogWarning(
                    $"[地图] {mapId} 的出生点 ({spawnAt.x:0.0}, {spawnAt.y:0.0}) 不可行走，" +
                    "请检查 spawn/spawnAt 或 colliders。", this);
            }

            ApplyPlayerSpawn(spawnAt, snapCamera);

            // 先把玩家放到目标落点，再检测是否压在传送门框里并推到门外
            PushOutOfPortals(spawnAt, snapCamera);

            Debug.Log(
                $"[地图] 已加载 {current.id}（{CurrentDisplayName}） " +
                $"尺寸 {current.WidthMeters:0}x{current.HeightMeters:0}m " +
                $"障碍 {blockers.Count} 传送门 {portals.Count}", this);
        }

        /// <summary>销毁当前地图的所有运行时物体，并清空静态碰撞列表</summary>
        private void ClearMap()
        {
            portals.Clear();
            blockers.Clear();
            wallSegments.Clear();
            occluders.Clear();

            if (mapRoot != null) Destroy(mapRoot);
            if (portalRoot != null) Destroy(portalRoot);
            if (debugRoot != null) Destroy(debugRoot);

            mapRoot = null;
            portalRoot = null;
            debugRoot = null;
        }

        /// <summary>从 Resources/Maps/&lt;id&gt;.json 读布局</summary>
        private static MapData LoadMapData(string mapId)
        {
            var asset = Resources.Load<TextAsset>("Maps/" + mapId);

            if (asset == null)
            {
                Debug.LogWarning(
                    $"[地图] 找不到 Assets/Resources/Maps/{mapId}.json，已退化为空地图。", null);
                return null;
            }

            try
            {
                var data = JsonUtility.FromJson<MapData>(asset.text);

                if (data == null)
                {
                    Debug.LogError($"[地图] {mapId}.json 解析结果为空。");
                    return null;
                }

                // id 以文件名为准：两个文件互相写错 id 时，
                // 传送门 target 找的是文件名，不是内容里的 id。
                // 背景的缺省路径也按文件名找（Art/Maps/<id>）。
                data.id = mapId;

                // 旧/手写 json 漏字段时的兜底：宽高/像素为 0 会让地图边界退化成 1 米
                if (data.widthTiles <= 0) data.widthTiles = 32;
                if (data.heightTiles <= 0) data.heightTiles = 32;
                if (data.tilePixels <= 0) data.tilePixels = 32;

                return data;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[地图] {mapId}.json 解析失败：{e.Message}");
                return null;
            }
        }

        private void CreateMapRoot()
        {
            mapRoot = new GameObject("Map_" + current.id);
            mapRoot.transform.SetParent(transform, false);
            mapRoot.transform.position = Vector3.zero;
        }

        // ════════════════════════════════════════════════════
        //  背景
        // ════════════════════════════════════════════════════

        private void BuildBackground(MapData data)
        {
            string path = string.IsNullOrEmpty(data.background)
                ? "Art/Maps/" + data.id
                : data.background;

            // 优先按 Sprite 读（导入设置已经是 Sprite 的情况）
            var sprite = Resources.Load<Sprite>(path);

            // 没有 .meta / 按 Default 导入时读不到 Sprite：拿原始贴图自己切一张。
            // 这里明确用 32 PPU，和「32px = 1 米」的约定一致。
            if (sprite == null)
            {
                var texture = Resources.Load<Texture2D>(path);

                if (texture != null)
                {
                    sprite = Sprite.Create(
                        texture,
                        new Rect(0f, 0f, texture.width, texture.height),
                        new Vector2(0.5f, 0.5f),
                        MapData.PixelsPerMeter);

                    sprite.name = data.id + "(运行时)";
                }
            }

            if (sprite == null)
            {
                Debug.LogWarning(
                    $"[地图] {data.id} 找不到背景图 Resources/{path}（Sprite/Texture2D 都没有），" +
                    "只加载碰撞与传送门。", this);
                return;
            }

            var sr = mapRoot.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = BackgroundSortingOrder;

            // 归一化到「地图宽高（米）」：
            //   sprite 的世界宽度 = rect.width / pixelsPerUnit
            //   PPU=32 且图 1024 时，scale 正好是 1；PPU 不对也会被拉回 32 米。
            //   （等价于需求里的 32*32/rect.width，但额外兼容 PPU 不是 32 的图）
            float spriteWorldWidth = sprite.rect.width / Mathf.Max(0.01f, sprite.pixelsPerUnit);
            float spriteWorldHeight = sprite.rect.height / Mathf.Max(0.01f, sprite.pixelsPerUnit);

            float scaleX = spriteWorldWidth > 0.001f ? data.WidthMeters / spriteWorldWidth : 1f;
            float scaleY = spriteWorldHeight > 0.001f ? data.HeightMeters / spriteWorldHeight : 1f;

            mapRoot.transform.localScale = new Vector3(scaleX, scaleY, 1f);

            // 双保险：即使 sprite 的 pivot 不是中心，也把背景摆到地图中心
            mapRoot.transform.position = Vector3.zero;
        }

        private void BuildWalls(MapData data)
        {
            if (data.walls == null) return;

            var doorRects = CollectPortalRects(data);

            for (int i = 0; i < data.walls.Length; i++)
            {
                var w = data.walls[i];

                if (w == null) continue;

                float half = Mathf.Max(0.05f, w.thickness * 0.5f);

                var pieces = new List<(Vector2 a, Vector2 b)>(4) { (w.A, w.B) };

                // 与 BuildBlockers 对齐：若线段墙横穿传送门区域，自动按门洞切开，防止墙体封死传送门
                for (int d = 0; d < doorRects.Count; d++)
                {
                    if (pieces.Count == 0) break;

                    var next = new List<(Vector2 a, Vector2 b)>(pieces.Count + 2);

                    for (int k = 0; k < pieces.Count; k++)
                    {
                        CarveWallByDoor(pieces[k].a, pieces[k].b, doorRects[d], next);
                    }

                    pieces = next;
                }

                for (int k = 0; k < pieces.Count; k++)
                {
                    wallSegments.Add((pieces[k].a, pieces[k].b, half));
                }
            }
        }

        private static List<Rect> CollectPortalRects(MapData data)
        {
            var doorRects = new List<Rect>(4);

            if (data == null || data.portals == null) return doorRects;

            for (int i = 0; i < data.portals.Length; i++)
            {
                var p = data.portals[i];
                if (p == null || p.rect == null) continue;

                var door = p.rect.ToRect();
                if (door.width > 0.001f && door.height > 0.001f) doorRects.Add(door);
            }

            return doorRects;
        }

        /// <summary>Liang-Barsky 线段-矩形裁剪：从线段墙中切掉穿过门洞的那一段。</summary>
        private static void CarveWallByDoor(Vector2 a, Vector2 b, Rect door, List<(Vector2 a, Vector2 b)> into)
        {
            Vector2 d = b - a;
            float t0 = 0f;
            float t1 = 1f;

            if (!ClipEdge(-d.x, a.x - door.xMin, ref t0, ref t1)
                || !ClipEdge(d.x, door.xMax - a.x, ref t0, ref t1)
                || !ClipEdge(-d.y, a.y - door.yMin, ref t0, ref t1)
                || !ClipEdge(d.y, door.yMax - a.y, ref t0, ref t1)
                || t1 <= t0 + 0.001f)
            {
                into.Add((a, b));
                return;
            }

            if (t0 > 0.001f)
            {
                into.Add((a, Vector2.Lerp(a, b, t0)));
            }

            if (t1 < 0.999f)
            {
                into.Add((Vector2.Lerp(a, b, t1), b));
            }
        }

        private static bool ClipEdge(float p, float q, ref float t0, ref float t1)
        {
            if (Mathf.Abs(p) < 0.000001f) return q >= 0f;

            float r = q / p;

            if (p < 0f)
            {
                if (r > t1) return false;
                if (r > t0) t0 = r;
            }
            else
            {
                if (r < t0) return false;
                if (r < t1) t1 = r;
            }

            return true;
        }

        private void BuildBlockers(MapData data)
        {
            if (data.colliders == null) return;

            var raw = new List<Rect>(data.colliders.Length);

            for (int i = 0; i < data.colliders.Length; i++)
            {
                var c = data.colliders[i];

                if (c == null) continue;

                var rect = c.ToRect();

                if (rect.width <= 0.001f || rect.height <= 0.001f)
                {
                    Debug.LogWarning(
                        $"[地图] {data.id} 第 {i} 个 collider 宽或高为 0，已忽略。", this);
                    continue;
                }

                raw.Add(rect);
            }

            // ── 兼容「中心点 + 宽高」的旧数据 ──
            // 约定上 collider 的 x/y 是左下角。但早期的地图生成器
            // （Tools/MapPipeline/layout/layout.py 的 blocked_rects）
            // 输出的是中心点 + 宽高；直接按左下角读，食堂外墙会整体偏到地图右半边。
            // 判定方式：只要有一条矩形按左下角解释会越出地图、按中心解释却能完整落在图内，
            // 就认为整张图用的是中心坐标，统一换算一次。
            if (UsesCenterPivot(raw))
            {
                for (int i = 0; i < raw.Count; i++)
                {
                    var r = raw[i];
                    raw[i] = new Rect(
                        r.x - r.width * 0.5f,
                        r.y - r.height * 0.5f,
                        r.width,
                        r.height);
                }

                Debug.LogWarning(
                    $"[地图] {data.id} 的 colliders 是「中心点 + 宽高」格式，已自动换算成左下角。" +
                    "建议把生成器改成输出左下角，避免依赖这条兼容逻辑。", this);
            }

            // ── 传送门处自动留门洞 ──
            // 美术的墙经常是一整条矩形，门只是画在墙上的一个洞：
            // 如果墙的 collider 横穿门，玩家会被墙挡在门前 1 米，永远踩不到传送门。
            // 这里按「门覆盖的横向/纵向条带」把墙切成两段，门的位置自然就成了通道。
            // 例：食堂南墙 x=-16..16、门 x=-2..2 → 切成 x=-16..-2 和 x=2..16。
            var doorRects = new List<Rect>(4);

            if (data.portals != null)
            {
                for (int i = 0; i < data.portals.Length; i++)
                {
                    var p = data.portals[i];

                    if (p == null || p.rect == null) continue;

                    var door = p.rect.ToRect();

                    if (door.width > 0.001f && door.height > 0.001f) doorRects.Add(door);
                }
            }

            for (int i = 0; i < raw.Count; i++)
            {
                var pieces = new List<Rect>(4) { raw[i] };

                for (int d = 0; d < doorRects.Count; d++)
                {
                    if (pieces.Count == 0) break;

                    var next = new List<Rect>(pieces.Count + 2);

                    for (int k = 0; k < pieces.Count; k++)
                    {
                        CarveDoor(pieces[k], doorRects[d], next);
                    }

                    pieces = next;
                }

                for (int k = 0; k < pieces.Count; k++) blockers.Add(pieces[k]);
            }
        }

        /// <summary>
        /// 判断整张图的 colliders 是否误用了「中心点 + 宽高」。
        /// 只在「按左下角会越界、按中心却正好在图内」时才返回 true，
        /// 避免把正常的左下角数据误判。
        /// </summary>
        private static bool UsesCenterPivot(List<Rect> rects)
        {
            if (rects.Count == 0) return false;

            const float eps = 0.01f;

            bool foundOutOfBounds = false;

            for (int i = 0; i < rects.Count; i++)
            {
                var r = rects[i];

                bool outside =
                    r.xMin < -boundsHalfWidth - eps || r.xMax > boundsHalfWidth + eps ||
                    r.yMin < -boundsHalfHeight - eps || r.yMax > boundsHalfHeight + eps;

                if (!outside) continue;

                foundOutOfBounds = true;

                float centeredX = r.x - r.width * 0.5f;
                float centeredY = r.y - r.height * 0.5f;

                bool fitsWhenCentered =
                    centeredX >= -boundsHalfWidth - eps &&
                    centeredX + r.width <= boundsHalfWidth + eps &&
                    centeredY >= -boundsHalfHeight - eps &&
                    centeredY + r.height <= boundsHalfHeight + eps;

                if (!fitsWhenCentered) return false;
            }

            return foundOutOfBounds;
        }

        /// <summary>
        /// 从一堵墙里切掉门所在的条带。
        /// 横墙（宽 ≥ 高）切左右两段，竖墙切上下两段；
        /// 和门不相交的墙原样返回。
        /// </summary>
        private static void CarveDoor(Rect wall, Rect door, List<Rect> into)
        {
            if (!wall.Overlaps(door))
            {
                into.Add(wall);
                return;
            }

            if (wall.width >= wall.height)
            {
                float leftWidth = door.xMin - wall.xMin;

                if (leftWidth > 0.001f)
                {
                    into.Add(new Rect(wall.xMin, wall.yMin, leftWidth, wall.height));
                }

                float rightWidth = wall.xMax - door.xMax;

                if (rightWidth > 0.001f)
                {
                    into.Add(new Rect(door.xMax, wall.yMin, rightWidth, wall.height));
                }
            }
            else
            {
                float bottomHeight = door.yMin - wall.yMin;

                if (bottomHeight > 0.001f)
                {
                    into.Add(new Rect(wall.xMin, wall.yMin, wall.width, bottomHeight));
                }

                float topHeight = wall.yMax - door.yMax;

                if (topHeight > 0.001f)
                {
                    into.Add(new Rect(wall.xMin, door.yMax, wall.width, topHeight));
                }
            }
        }

        // ════════════════════════════════════════════════════
        //  传送门
        // ════════════════════════════════════════════════════

        /// <summary>清掉不属于地图根节点的临时物件（所有临时危害体/特效均挂在 RunLifecycle.TransientRoot 下，一行 O(1) 清理）。</summary>
        private void ClearTransientObjects()
        {
            PickupItem.ClearAll();
            BoomerangShot.ClearAll();
            C4Charge.ClearAll();
            RunLifecycle.ClearTransients();
        }

        private void BuildPortals(MapData data)
        {
            if (data.portals == null || data.portals.Length == 0) return;

            portalRoot = new GameObject("Portals");
            portalRoot.transform.SetParent(transform, false);

            for (int i = 0; i < data.portals.Length; i++)
            {
                var p = data.portals[i];

                if (p == null) continue;

                if (string.IsNullOrEmpty(p.target))
                {
                    Debug.LogWarning($"[地图] {data.id} 第 {i} 个传送门没有 target，已忽略。", this);
                    continue;
                }

                if (p.rect == null)
                {
                    Debug.LogWarning(
                        $"[地图] {data.id} 的传送门 {p.target} 缺少 rect，已忽略。", this);
                    continue;
                }

                var rect = p.rect.ToRect();

                if (rect.width <= 0.001f || rect.height <= 0.001f)
                {
                    Debug.LogWarning(
                        $"[地图] {data.id} 的传送门 {p.target} rect 宽或高为 0，已忽略。", this);
                    continue;
                }

                Vector2 spawnAt = p.spawnAt != null ? p.spawnAt.ToVector2() : Vector2.zero;

                var go = new GameObject($"Portal_{p.target}_{i}");
                go.transform.SetParent(portalRoot.transform, false);
                go.transform.position = new Vector3(rect.center.x, rect.center.y, 0f);

                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(rect.width, rect.height);

                var portal = go.AddComponent<MapPortal>();
                portal.Init(p.target, spawnAt, p.label, rect);

                // 门框 + 粒子：颜色按目标地图难度
                PortalVisual.Attach(go, p.tier, p.target);

                portals.Add(portal);
            }
        }

        /// <summary>
        /// 大块遮挡（比如整列樱花树 11×26 米）拆成 6×6 米的小格，
        /// 这样敌人走出某一格就立刻恢复，不会被整列"锁"在半透明里。
        /// </summary>
        private static System.Collections.Generic.List<MapOccluder> SplitOccluder(MapOccluder src)
        {
            var list = new System.Collections.Generic.List<MapOccluder>();

            if (src == null) return list;

            const float Cell = 6f;

            int nx = Mathf.Max(1, Mathf.CeilToInt(src.w / Cell));
            int ny = Mathf.Max(1, Mathf.CeilToInt(src.h / Cell));

            if (nx * ny == 1)
            {
                list.Add(src);
                return list;
            }

            float cw = src.w / nx;
            float ch = src.h / ny;

            float left = src.x - src.w * 0.5f;
            float bottom = src.y - src.h * 0.5f;

            for (int iy = 0; iy < ny; iy++)
            {
                for (int ix = 0; ix < nx; ix++)
                {
                    list.Add(new MapOccluder
                    {
                        sprite = src.sprite,
                        x = left + cw * (ix + 0.5f),
                        y = bottom + ch * (iy + 0.5f),
                        w = cw,
                        h = ch,
                    });
                }
            }

            return list;
        }

        private void BuildOccluders(MapData data)
        {
            if (data.occluders == null || data.occluders.Length == 0) return;

            for (int i = 0; i < data.occluders.Length; i++)
            {
                var layer = MapOccluderLayer.Create(mapRoot.transform, data.occluders[i]);

                if (layer != null) occluders.Add(layer);
            }
        }

        /// <summary>入口：给 MapPortal / 外部脚本调用</summary>
        /// <summary>
        /// 落地后如果人就站在某扇门里，直接把人推到门外：
        ///  之前只加了"必须先离开才触发"的门闩，但只要门与落点重叠得比较深，
        ///  玩家一抬手就又被判定进门 → 看起来像卡死。
        /// </summary>
        private void PushOutOfPortals(Vector2 spawnAt, bool snapCamera = false)
        {
            var player = PlayerController.Instance;

            if (player == null) return;

            Vector2 pos = player.Position;

            for (int i = 0; i < portals.Count; i++)
            {
                var portal = portals[i];

                if (portal == null || !portal.Contains(pos)) continue;

                Vector2 away = pos - portal.area.center;
                if (away.sqrMagnitude < 0.0001f) away = Vector2.up;
                away = away.normalized;

                Vector2[] dirs =
                {
                    away,
                    Vector2.up,
                    Vector2.down,
                    Vector2.right,
                    Vector2.left,
                    new Vector2(0.707f, 0.707f),
                    new Vector2(-0.707f, 0.707f),
                    new Vector2(0.707f, -0.707f),
                    new Vector2(-0.707f, -0.707f),
                };

                bool moved = false;

                for (int dirIdx = 0; dirIdx < dirs.Length && !moved; dirIdx++)
                {
                    Vector2 dir = dirs[dirIdx];

                    for (float d = 0.4f; d <= 4.0f; d += 0.2f)
                    {
                        Vector2 candidate = pos + dir * d;

                        if (IsInsideAnyPortal(candidate)) continue;
                        if (!IsWalkable(candidate, player.Radius)) continue;

                        player.transform.position = new Vector3(candidate.x, candidate.y, 0f);
                        pos = candidate;
                        moved = true;

                        if (snapCamera) SnapCamera(candidate);

                        break;
                    }
                }
            }
        }

        /// <summary>按当前进度刷新每扇门的锁定外观。</summary>
        /// <summary>玩家是否站在任意传送门区域里。</summary>
        private bool IsInsideAnyPortal(Vector2 pos)
        {
            for (int i = 0; i < portals.Count; i++)
            {
                var portal = portals[i];

                if (portal != null && portal.Contains(pos)) return true;
            }

            return false;
        }

        /// <summary>BOSS 战期间把传送门锁上，避免玩家误传。</summary>
        public static bool BossFightActive { get; set; }

        public void RefreshPortalLocks()
        {
            for (int i = 0; i < portals.Count; i++)
            {
                var portal = portals[i];

                if (portal == null) continue;

                var visual = portal.GetComponent<PortalVisual>();

                bool locked = BossFightActive || !RunProgress.CanEnter(portal.target);

            if (visual != null) visual.ApplyLock(locked);
            }
        }

        public void TryWarp(MapPortal portal)
        {
            if (portal == null) return;

            if (BossFightActive)
            {
                ShowToast("BOSS 战期间无法离开", 1.6f);
                return;
            }

            WarpTo(portal.target, portal.spawnAt, portal.label);
        }

        /// <summary>
        /// 传送到另一张地图。
        ///
        /// 顺序：冷却 → 清敌人（回池）→ 重建地图 → 玩家落点/相机吸附 → 提示。
        /// 冷却在函数最前面就上锁，避免同一帧 OnTriggerEnter2D 与 Update 区域检测
        /// 各触发一次，出现「刚到达又被传走」。
        /// </summary>
        public void WarpTo(string mapId, Vector2 spawnAt)
        {
            WarpTo(mapId, spawnAt, null);
        }

        public void WarpTo(string mapId, Vector2 spawnAt, string label)
        {
            if (warpInProgress) return;

            if (Time.time < warpCooldownUntil) return;

            if (string.IsNullOrEmpty(mapId))
            {
                Debug.LogWarning("[地图] WarpTo 的 mapId 为空，已忽略。", this);
                return;
            }

            warpCooldownUntil = Time.time + WarpCooldown;

        Sfx.Play(Sfx.Teleport, 0.7f, 0.05f);

        // 落地后必须先走出门区，门才会再次响应
        ignorePortalUntilExit = true;

            warpInProgress = true;
            EnemySpawner.WarpBlocked = true;

            float t0 = Time.realtimeSinceStartup;

            try
            {
                ClearEnemies();

                float t1 = Time.realtimeSinceStartup;

                LoadMap(mapId, spawnAt, true);

                // 建图后再清一次：上一张图的死亡回调 / 机制可能在切图过程中
                // 又刷出一批怪（食堂套娃最常见），不清就会"带图跨国"
                ClearEnemies();

                Debug.Log($"[地图] 传送耗时：清场 {(t1 - t0) * 1000f:0} ms，" +
                          $"建图 {(Time.realtimeSinceStartup - t1) * 1000f:0} ms → {mapId}");
            }
            catch (System.Exception e)
            {
                Debug.LogError("[地图] 传送过程中异常：" + e);
            }
            finally
            {
                EnemySpawner.WarpBlocked = false;
                warpInProgress = false;
            }


            ShowToast($"已到达：{CurrentDisplayName}", 1.6f);

            Debug.Log(
                $"[地图] 传送 {(string.IsNullOrEmpty(label) ? "" : label + " → ")}" +
                $"{mapId}，落点 ({spawnAt.x:0.0}, {spawnAt.y:0.0})", this);
        }

        /// <summary>
        /// 双向传送门的"回程门"：在落点旁边生成一扇门，目标 = 上一张图，
        /// 落点 = 来时的门口中心。这样每张图都是"原地有门可回"。
        /// 位置往地图中心方向挪 2 米，避免玩家落地就站在门里被弹回去。
        /// </summary>
        private void BuildReturnPortal(string fromMapId, Vector2 fromPos, Vector2 arrival)
        {
            if (string.IsNullOrEmpty(fromMapId) || current == null) return;

            if (fromMapId == current.id) return;

            Vector2 dir = arrival.sqrMagnitude > 0.01f ? -arrival.normalized : Vector2.down;

            Vector2 pos = arrival + dir * 2.0f;

            pos.x = Mathf.Clamp(pos.x, -boundsHalfWidth + 1.2f, boundsHalfWidth - 1.2f);
            pos.y = Mathf.Clamp(pos.y, -boundsHalfHeight + 1.2f, boundsHalfHeight - 1.2f);

            var go = new GameObject("Portal_return_" + fromMapId);

            go.transform.SetParent(portalRoot != null ? portalRoot.transform : transform, false);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);

            var rect = new Rect(pos.x - 0.95f, pos.y - 0.95f, 1.9f, 1.9f);

            var portal = go.AddComponent<MapPortal>();
            portal.Init(fromMapId, fromPos, "返回", rect);

            PortalVisual.Attach(go, GetMapTier(fromMapId), fromMapId);

            portals.Add(portal);
        }

        private static int GetMapTier(string mapId)
        {
            var asset = Resources.Load<TextAsset>("Maps/" + mapId);

            if (asset == null) return 1;

            var data = JsonUtility.FromJson<MapData>(asset.text);

            return data != null ? Mathf.Clamp(data.tier, 1, 3) : 1;
        }

        /// <summary>
        /// 清空同屏敌人。走 EnemySpawner 的公开清理接口（把敌人还回对象池），
        /// 绝不用 Destroy —— 池对象被销毁后，池里会留下空引用，
        /// 之后取出来就是 MissingReference。
        /// </summary>
        private void ClearEnemies()
        {
            var spawner = EnemySpawner.Instance;

            if (spawner != null)
            {
                spawner.ClearAll();
                return;
            }

            // 刷怪器还没创建（比如手工摆 MapManager）时的兜底：
            // 直接遍历 Active，同样只回池不销毁。
            var snapshot = new List<EnemyAI>(EnemyAI.Active);

            for (int i = 0; i < snapshot.Count; i++)
            {
                var enemy = snapshot[i];

                if (enemy != null) enemy.Recycle();
            }
        }

        // ════════════════════════════════════════════════════
        //  玩家出生 / 相机
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 先禁用玩家、移动、再启用。
        /// 禁用是为了让「移动」和「下一帧移动输入」之间不夹一帧旧位置逻辑
        /// （尤其是传送门触发器和相机都在读玩家位置）。
        /// </summary>
        private void ApplyPlayerSpawn(Vector2 spawnAt, bool snapCamera)
        {
            ApplyPlayerSpawnInternal(spawnAt, snapCamera);

            // 落地特效：渐透明的蓝圈
            SpawnRingFx.Play(spawnAt, 1.2f);
        }

        private void ApplyPlayerSpawnInternal(Vector2 spawnAt, bool snapCamera)
        {
            var player = PlayerController.Instance;

            if (player == null)
            {
                // 手工摆 MapManager 时玩家可能还没创建：记下来，Update 里补。
                pendingSpawn = spawnAt;
                hasPendingSpawn = true;
                return;
            }

            hasPendingSpawn = false;

            player.enabled = false;

            Vector3 p = player.transform.position;
            player.transform.position = new Vector3(spawnAt.x, spawnAt.y, p.z);

            player.enabled = true;

            // 2.5D 表现：玩家和敌人统一按 Y 排序（敌人由 EnemyAI 自己挂）。
            // 不挂的话敌人 sortingOrder 会按 Y 跑到 1000±，
            // 而玩家还停在固定的 400，被围住时玩家会被敌人盖住。
            YSort2D.Ensure(player.gameObject, 4, player.Radius, false);   // 主角不再画脚下黑影

            if (snapCamera) SnapCamera(spawnAt);
        }

        /// <summary>相机立即吸附（不 Lerp），换图时不能从旧地图飞过来</summary>
        private void SnapCamera(Vector2 target)
        {
            if (cam == null) cam = Camera.main;

            if (cam == null) return;

            float z = cam.transform.position.z;

            cam.transform.position = new Vector3(target.x, target.y, z);
            ClampCamera();
        }

        private void LateUpdate()
        {
            // 排在 GameBootstrap.LateUpdate（平滑跟随）之后执行，
            // 所以这里 clamp 完就是本帧相机最终位置。
            if (current == null) return;

            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            ClampCamera();
        }

        /// <summary>
        /// 相机边界：
        ///   相机半高 = orthographicSize
        ///   相机半宽 = orthographicSize × aspect
        ///   x ∈ [-地图半宽 + 相机半宽, 地图半宽 - 相机半宽]
        ///   y ∈ [-地图半高 + 相机半高, 地图半高 - 相机半高]
        /// 地图比相机还小时（极端情况）直接居中，避免 min > max 来回跳。
        /// </summary>
        private void ClampCamera()
        {
            if (cam == null) return;

            float halfHeight = cam.orthographicSize;
            float halfWidth = halfHeight * Mathf.Max(0.01f, cam.aspect);

            float minX = -boundsHalfWidth + halfWidth;
            float maxX = boundsHalfWidth - halfWidth;

            float minY = -boundsHalfHeight + halfHeight;
            float maxY = boundsHalfHeight - halfHeight;

            Vector3 pos = cam.transform.position;

            pos.x = minX > maxX ? 0f : Mathf.Clamp(pos.x, minX, maxX);
            pos.y = minY > maxY ? 0f : Mathf.Clamp(pos.y, minY, maxY);

            cam.transform.position = pos;
        }

        // ════════════════════════════════════════════════════
        //  每帧：玩家补位 / 传送门区域检测 / F1 调试
        // ════════════════════════════════════════════════════

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1)) ToggleDebugColliders();

            var player = PlayerController.Instance;

            if (player == null) return;

            if (hasPendingSpawn)
            {
                hasPendingSpawn = false;
                ApplyPlayerSpawn(pendingSpawn, true);
            }

            if (!player.IsAlive) return;

            // 冷却期内不检测门：刚落地时可能正站在另一扇门里
            if (Time.time < warpCooldownUntil) return;

            // 落地时就在门里：等玩家走出去再恢复触发
            if (ignorePortalUntilExit)
            {
                if (IsInsideAnyPortal(player.Position)) return;

                ignorePortalUntilExit = false;
            }

            Vector2 pos = player.Position;

            for (int i = 0; i < portals.Count; i++)
            {
                var portal = portals[i];

                if (portal == null) continue;

                // 玩家没有 Collider2D，不能指望 OnTriggerEnter2D：
                // 这里按「玩家中心点是否在 rect 内」做检测，行为一致且零物理开销。
                if (!portal.Contains(pos)) continue;

                // ── 进度闸门：BOSS 没打完不让去更高难度 ──
                if (!RunProgress.CanEnter(portal.target))
                {
                    if (Time.time >= lockedHintUntil)
                    {
                        lockedHintUntil = Time.time + 1.5f;

                        ShowToast("打完本图 BOSS 即可解锁下一地图", 2f);
                    }

                    continue;
                }

                TryWarp(portal);
                break;
            }
        }

        // ════════════════════════════════════════════════════
        //  调试
        // ════════════════════════════════════════════════════

        /// <summary>F1 开关碰撞框可视化（默认不生成任何 BoxCollider2D）</summary>
        private void ToggleDebugColliders()
        {
            debugCollidersVisible = !debugCollidersVisible;

            RebuildDebugColliders();

            Debug.Log($"[地图] F1 碰撞框可视化：{(debugCollidersVisible ? "开" : "关")}", this);
        }

        private void RebuildDebugColliders()
        {
            if (debugRoot != null) Destroy(debugRoot);

            debugRoot = null;

            if (!debugCollidersVisible || current == null) return;

            debugRoot = new GameObject("MapDebugColliders");
            debugRoot.transform.SetParent(transform, false);

            // 用实际生效的 blockers（已经按传送门切过门洞），
            // 而不是原始 json 的 colliders —— 否则 F1 看到的墙和实际碰撞不一致。
            for (int i = 0; i < wallSegments.Count; i++)
            {
                var seg = wallSegments[i];

                var lineGo = new GameObject("DebugWall_" + i);
                lineGo.transform.SetParent(debugRoot.transform, false);

                var lr = lineGo.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.useWorldSpace = true;
                lr.startWidth = seg.half * 2f;
                lr.endWidth = seg.half * 2f;
                lr.SetPosition(0, seg.a);
                lr.SetPosition(1, seg.b);
                if (debugWallMat == null)
                {
                    var shader = Shader.Find("Sprites/Default");
                    if (shader != null) debugWallMat = new Material(shader);
                }

                if (debugWallMat != null) lr.sharedMaterial = debugWallMat;
                lr.startColor = new Color(1f, 0.35f, 0.35f, 0.8f);
                lr.endColor = new Color(1f, 0.35f, 0.35f, 0.8f);
            }

            for (int i = 0; i < blockers.Count; i++)
            {
                var rect = blockers[i];

                if (rect.width <= 0.001f || rect.height <= 0.001f) continue;

                var go = new GameObject("DebugCollider_" + i);
                go.transform.SetParent(debugRoot.transform, false);
                go.transform.position = new Vector3(rect.center.x, rect.center.y, 0f);

                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(rect.width, rect.height);
            }
        }

        /// <summary>极简 OnGUI 提示（Debug 用，正式 HUD 做好后可删）</summary>
        private float toastSize = 34f;
        private bool toastBold;

        public void ShowToast(string text, float duration = 1.5f)
        {
            ShowToast(text, duration, 34f);
        }

        /// <summary>带字号的提示：BOSS 降临这类关键播报用大字 + 描边。</summary>
        public void ShowToast(string text, float duration, float size)
        {
            toastText = text;
            toastUntil = Time.time + Mathf.Max(0.1f, duration);
            toastSize = Mathf.Max(16f, size);
            toastBold = size >= 40f;
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(toastText) || Time.time >= toastUntil) return;

            if (toastStyle == null)
            {
                toastStyle = new GUIStyle(GUI.skin.label)
                {
                    font = UiFonts.Default,
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold
                };

                toastStyle.normal.textColor = Color.white;
            }
            else if (toastStyle.font == null)
            {
                toastStyle.font = UiFonts.Default;
            }

            toastStyle.fontSize = Mathf.Max(14, Mathf.RoundToInt(Screen.height * 0.035f * (toastSize / 34f)));

            // BOSS 提示往上一点、给足高度，不和计数提示挤在一起
            float top = toastBold ? 0.30f : 0.18f;

            var rect = new Rect(0f, Screen.height * top, Screen.width, toastStyle.fontSize * 1.8f);

            // 黑色描边：浅色背景图上白字也能看清
            var oldColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), toastText, toastStyle);
            GUI.color = oldColor;

            GUI.Label(rect, toastText, toastStyle);
        }
    }
}




