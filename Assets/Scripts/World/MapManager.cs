using System;
using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 多地图管理器：加载 JSON 地图布局、委托 MapCollision 维护碰撞与滑动、
    /// 生成传送门与遮挡层、处理切图流程、广播 MapChanged 事件并执行全局唯一相机夹边。
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)]
    public sealed class MapManager : MonoBehaviour
    {
        public static MapManager Instance { get; private set; }

        /// <summary>没有配置/找不到 json 时的默认地图 id</summary>
        public const string DefaultMapId = MapCatalog.DefaultMapId;

        /// <summary>地图加载/切换完成时触发：(prevMapId, newMapId)。</summary>
        public static event Action<string, string> MapChanged;

        /// <summary>BOSS 战期间把传送门锁上，避免玩家误传。</summary>
        public static bool BossFightActive { get; set; }

        private const float WarpCooldown = 3f;
        private const int BackgroundSortingOrder = -1000;

        private GameConfig config;
        private Camera cam;

        private GameObject mapRoot;
        private GameObject portalRoot;
        private GameObject debugRoot;

        private readonly List<MapPortal> portals = new List<MapPortal>(8);
        private readonly List<MapOccluderLayer> occluders = new List<MapOccluderLayer>(64);

        private MapData current;
        private bool debugCollidersVisible;
        private float warpCooldownUntil;
        private float lockedHintUntil;
        private bool ignorePortalUntilExit;
        private bool warpInProgress;

        private Vector2 pendingSpawn;
        private bool hasPendingSpawn;

        private static Material debugWallMat;

        public MapData CurrentMap => current;
        public Transform MapRoot => mapRoot != null ? mapRoot.transform : null;
        public string CurrentMapId => current != null ? current.id : null;
        public string CurrentDisplayName =>
            current != null
                ? (string.IsNullOrEmpty(current.displayName) ? current.id : current.displayName)
                : "";
        public bool IsWarping => Time.time < warpCooldownUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatic()
        {
            MapChanged = null;
            BossFightActive = false;
            MapCollision.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle()
        {
            RunLifecycle.RegisterReset(ResetStatic);
        }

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
            MapCollision.Clear();
            BossFightActive = false;
        }

        // ════════════════════════════════════════════════════
        //  静态行走 / 水域 / 滑动查询（委托给 MapCollision）
        // ════════════════════════════════════════════════════

        public static bool IsWater(Vector2 worldPos)
        {
            var map = Instance != null ? Instance.current : null;
            return MapCollision.IsWater(map, worldPos);
        }

        public static bool IsWalkable(Vector2 worldPos, float radius)
        {
            var mgr = Instance;
            return MapCollision.IsWalkable(worldPos, radius, mgr != null && mgr.current != null);
        }

        public static bool IsReachable(Vector2 worldPos, float radius)
        {
            var mgr = Instance;
            return MapCollision.IsReachable(worldPos, radius, mgr != null && mgr.current != null);
        }

        public static Vector2 FindNearestWalkable(
            Vector2 desired, float radius, Vector2 fallbackOrigin, float baseAngle = 0f)
        {
            var mgr = Instance;
            bool hasMap = mgr != null && mgr.current != null;
            Vector2 mapCenter = hasMap ? mgr.current.SpawnPoint : Vector2.zero;
            return MapCollision.FindNearestWalkable(desired, radius, fallbackOrigin, mapCenter, hasMap, baseAngle);
        }

        public static Vector2 FindNearestReachable(
            Vector2 desired, float radius, Vector2 fallbackOrigin, bool avoidWater = false, float baseAngle = 0f)
        {
            var mgr = Instance;
            var map = mgr != null ? mgr.current : null;
            bool hasMap = map != null;
            Vector2 mapCenter = hasMap ? map.SpawnPoint : Vector2.zero;
            return MapCollision.FindNearestReachable(
                desired, radius, fallbackOrigin, mapCenter, hasMap, map, avoidWater, baseAngle);
        }

        /// <summary>统一贴墙滑动位移（供 PlayerController / EnemyAI / KtxBoss 复用）。</summary>
        public Vector2 MoveWithSlide(Vector2 pos, Vector2 delta, float radius, bool waterOnly = false)
        {
            return MapCollision.MoveWithSlide(pos, delta, radius, waterOnly, current);
        }

        // 保留给 RootCauseRegressionTests.RC7 的静态入口转发
        private static void CarveWallByDoor(Vector2 a, Vector2 b, Rect door, List<(Vector2 a, Vector2 b)> into)
            => MapCollision.CarveWallByDoor(a, b, door, into);

        // ════════════════════════════════════════════════════
        //  加载 / 卸载
        // ════════════════════════════════════════════════════

        private void LoadMap(string mapId, Vector2? spawnOverride, bool snapCamera)
        {
            if (string.IsNullOrEmpty(mapId)) mapId = DefaultMapId;

            string prevMapId = current != null ? current.id : null;

            ClearMap();

            current = LoadMapData(mapId);

            if (current == null)
            {
                current = new MapData
                {
                    id = mapId,
                    displayName = mapId,
                    spawn = new MapPoint { x = 0f, y = -12.5f },
                    portals = new MapPortalData[0],
                    colliders = new MapRect[0],
                    notes = new string[0],
                };
            }

            float reachRadius = config != null ? Mathf.Max(0.05f, config.playerRadius) : MapCollision.DefaultReachRadius;
            MapCollision.Rebuild(current, reachRadius, this);

            CreateMapRoot();
            BuildBackground(current);

            VisitZonesMechanic.Build(current);
            TrackLapMechanic.Build(current.track);
            StatueMechanic.Build(current.statue);
            KtxLabMechanic.Build(current.diagnosticStations);

            BuildPortals(current);
            BuildOccluders(current);
            ClearTransientObjects();
            RefreshPortalLocks();
            ActorFadeZones.Build(current.fadeZones);
            RebuildDebugColliders();

            Vector2 spawnAt = spawnOverride ?? current.SpawnPoint;

            var player = PlayerController.Instance;
            if (player != null && !IsWalkable(spawnAt, player.Radius))
            {
                Debug.LogWarning(
                    $"[地图] {mapId} 的出生点 ({spawnAt.x:0.0}, {spawnAt.y:0.0}) 不可行走，" +
                    "请检查 spawn/spawnAt 或 colliders。", this);
            }

            ApplyPlayerSpawn(spawnAt, snapCamera);
            PushOutOfPortals(spawnAt, snapCamera);

            MapChanged?.Invoke(prevMapId, current.id);

            Debug.Log(
                $"[地图] 已加载 {current.id}（{CurrentDisplayName}） " +
                $"尺寸 {current.WidthMeters:0}x{current.HeightMeters:0}m " +
                $"障碍 {MapCollision.Blockers.Count} 传送门 {portals.Count}", this);
        }

        private void ClearMap()
        {
            portals.Clear();
            occluders.Clear();
            MapCollision.Clear();

            if (mapRoot != null) Destroy(mapRoot);
            if (portalRoot != null) Destroy(portalRoot);
            if (debugRoot != null) Destroy(debugRoot);

            mapRoot = null;
            portalRoot = null;
            debugRoot = null;
        }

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

                data.id = mapId;
                if (data.widthTiles <= 0) data.widthTiles = 32;
                if (data.heightTiles <= 0) data.heightTiles = 32;
                if (data.tilePixels <= 0) data.tilePixels = 32;

                return data;
            }
            catch (Exception e)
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

        private void BuildBackground(MapData data)
        {
            string path = string.IsNullOrEmpty(data.background)
                ? "Art/Maps/" + data.id
                : data.background;

            var sprite = Resources.Load<Sprite>(path);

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

            float spriteWorldWidth = sprite.rect.width / Mathf.Max(0.01f, sprite.pixelsPerUnit);
            float spriteWorldHeight = sprite.rect.height / Mathf.Max(0.01f, sprite.pixelsPerUnit);

            float scaleX = spriteWorldWidth > 0.001f ? data.WidthMeters / spriteWorldWidth : 1f;
            float scaleY = spriteWorldHeight > 0.001f ? data.HeightMeters / spriteWorldHeight : 1f;

            mapRoot.transform.localScale = new Vector3(scaleX, scaleY, 1f);
            mapRoot.transform.position = Vector3.zero;
        }

        // ════════════════════════════════════════════════════
        //  传送门 / 遮挡
        // ════════════════════════════════════════════════════

        private void ClearTransientObjects()
        {
            PickupItem.ClearAll();
            BoomerangShot.ClearAll();
            C4Charge.ClearAll();
            WaterCupLob.ClearAll();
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
                    Debug.LogWarning($"[地图] {data.id} 的传送门 {p.target} 缺少 rect，已忽略。", this);
                    continue;
                }

                var rect = p.rect.ToRect();
                if (rect.width <= 0.001f || rect.height <= 0.001f)
                {
                    Debug.LogWarning($"[地图] {data.id} 的传送门 {p.target} rect 宽或高为 0，已忽略。", this);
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

                PortalVisual.Attach(go, p.tier, p.target);
                portals.Add(portal);
            }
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

        private bool IsInsideAnyPortal(Vector2 pos)
        {
            for (int i = 0; i < portals.Count; i++)
            {
                var portal = portals[i];
                if (portal != null && portal.Contains(pos)) return true;
            }

            return false;
        }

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

        private float nextBossPortalToastAt;

        public void TryWarp(MapPortal portal)
        {
            if (portal == null) return;

            if (BossFightActive)
            {
                if (Time.time >= nextBossPortalToastAt)
                {
                    nextBossPortalToastAt = Time.time + 1.8f;
                    ShowToast("BOSS 战期间无法离开", 1.6f);
                }
                return;
            }

            WarpTo(portal.target, portal.spawnAt, portal.label);
        }

        public void WarpTo(string mapId, Vector2 spawnAt) => WarpTo(mapId, spawnAt, null);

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
            ignorePortalUntilExit = true;

            warpInProgress = true;
            EnemySpawner.WarpBlocked = true;

            float t0 = Time.realtimeSinceStartup;

            try
            {
                ClearEnemies();
                float t1 = Time.realtimeSinceStartup;

                LoadMap(mapId, spawnAt, true);
                ClearEnemies();

                Debug.Log($"[地图] 传送耗时：清场 {(t1 - t0) * 1000f:0} ms，" +
                          $"建图 {(Time.realtimeSinceStartup - t1) * 1000f:0} ms → {mapId}");
            }
            catch (Exception e)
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

        private void ClearEnemies()
        {
            var spawner = EnemySpawner.Instance;
            if (spawner != null)
            {
                spawner.ClearAll();
                return;
            }

            var snapshot = new List<EnemyAI>(EnemyAI.Active);
            for (int i = 0; i < snapshot.Count; i++)
            {
                var enemy = snapshot[i];
                if (enemy != null) enemy.Recycle();
            }
        }

        // ════════════════════════════════════════════════════
        //  玩家出生 / 唯一相机夹边
        // ════════════════════════════════════════════════════

        private void ApplyPlayerSpawn(Vector2 spawnAt, bool snapCamera)
        {
            ApplyPlayerSpawnInternal(spawnAt, snapCamera);
            SpawnRingFx.Play(spawnAt, 1.2f);
        }

        private void ApplyPlayerSpawnInternal(Vector2 spawnAt, bool snapCamera)
        {
            var player = PlayerController.Instance;

            if (player == null)
            {
                pendingSpawn = spawnAt;
                hasPendingSpawn = true;
                return;
            }

            hasPendingSpawn = false;
            player.enabled = false;

            Vector3 p = player.transform.position;
            player.transform.position = new Vector3(spawnAt.x, spawnAt.y, p.z);

            player.enabled = true;
            YSort2D.Ensure(player.gameObject, 4, player.Radius, false);

            if (snapCamera) SnapCamera(spawnAt);
        }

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
            if (current == null) return;

            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            ClampCamera();
        }

        private void ClampCamera()
        {
            if (cam == null) return;

            float halfHeight = cam.orthographicSize;
            float halfWidth = halfHeight * Mathf.Max(0.01f, cam.aspect);

            float minX = -MapCollision.BoundsHalfWidth + halfWidth;
            float maxX = MapCollision.BoundsHalfWidth - halfWidth;

            float minY = -MapCollision.BoundsHalfHeight + halfHeight;
            float maxY = MapCollision.BoundsHalfHeight - halfHeight;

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
            if (Time.time < warpCooldownUntil) return;

            if (ignorePortalUntilExit)
            {
                if (IsInsideAnyPortal(player.Position)) return;
                ignorePortalUntilExit = false;
            }

            Vector2 pos = player.Position;

            for (int i = 0; i < portals.Count; i++)
            {
                var portal = portals[i];
                if (portal == null || !portal.Contains(pos)) continue;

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
        //  调试 / Toast 转发
        // ════════════════════════════════════════════════════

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

            var walls = MapCollision.WallSegments;
            for (int i = 0; i < walls.Count; i++)
            {
                var seg = walls[i];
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

            var rects = MapCollision.Blockers;
            for (int i = 0; i < rects.Count; i++)
            {
                var rect = rects[i];
                if (rect.width <= 0.001f || rect.height <= 0.001f) continue;

                var go = new GameObject("DebugCollider_" + i);
                go.transform.SetParent(debugRoot.transform, false);
                go.transform.position = new Vector3(rect.center.x, rect.center.y, 0f);

                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(rect.width, rect.height);
            }
        }

        public void ShowToast(string text, float duration = 1.5f) => ToastOverlay.Show(text, duration, 34f);

        public void ShowToast(string text, float duration, float size) => ToastOverlay.Show(text, duration, size);
    }
}
