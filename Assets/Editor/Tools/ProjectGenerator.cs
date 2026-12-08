using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Campus.EditorTools
{
    /// <summary>
    /// 一键生成数据资产 / 自动搭建场景 / 工程自检。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么必须有这个工具】
    ///
    ///  本工程的运行期是完全自动装配的：即使没有任何资产、场景里空无一物，
    ///  按 Play 也能玩（GameBootstrap 会用内存默认值兜底）。
    ///
    ///  但「能跑」和「能调」是两回事。要调数值就必须有真正的 .asset 文件。
    ///  而手动 Create → 填一堆字段 → 建场景 → 拖引用，
    ///  中间任何一步漏掉，表现都是"改了没效果"，又要回到猜的阶段。
    ///
    ///  所以这里把三件事做成菜单：
    ///    1. 在 Assets/Data 下生成默认数据资产
    ///    2. 新建场景并把资产自动绑到 GameBootstrap 上
    ///    3. 自检：缺什么、错什么，一次性列清楚
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public static class ProjectGenerator
    {
        private const string DataFolder = "Assets/Data";
        private const string SceneFolder = "Assets/Scenes";
        private const string ScenePath = SceneFolder + "/Main.unity";
        private const string ConfigPath = DataFolder + "/GameConfig.asset";

        // ════════════════════════════════════════════════════
        //  1. 生成数据资产
        // ════════════════════════════════════════════════════

        [MenuItem("Campus/1. 生成默认数据资产", priority = 1)]
        public static void GenerateData()
        {
            EnsureFolder(DataFolder);
            EnsureFolder(DataFolder + "/Enemies");
            EnsureFolder(DataFolder + "/Weapons");
            EnsureFolder(DataFolder + "/Skills");

            var config = CreateOrReplace(DefaultContent.CreateGameConfig(), ConfigPath);

            if (config == null)
            {
                Debug.LogError("[生成] 创建 GameConfig 失败。");
                return;
            }

            // ── 敌人 ──
            var enemies = DefaultContent.CreateEnemies();
            var enemyPaths = new List<string>(enemies.Length);
            var enemyIds = new HashSet<string>();

            for (int i = 0; i < enemies.Length; i++)
            {
                enemyIds.Add(enemies[i].enemyId);
                string path = $"{DataFolder}/Enemies/{enemies[i].enemyId}.asset";

                CreateOrReplace(enemies[i], path);

                enemyPaths.Add(path);
            }

            DeleteOrphans<EnemyConfig>(DataFolder + "/Enemies", enemyIds);

            // ── 武器 ──
            var weapons = DefaultContent.CreateWeapons();
            var weaponPaths = new List<string>(weapons.Length);
            var weaponIds = new HashSet<string>();

            for (int i = 0; i < weapons.Length; i++)
            {
                weaponIds.Add(weapons[i].weaponId);
                string path = $"{DataFolder}/Weapons/{weapons[i].weaponId}.asset";

                CreateOrReplace(weapons[i], path);

                weaponPaths.Add(path);
            }

            DeleteOrphans<WeaponConfig>(DataFolder + "/Weapons", weaponIds);

            // ── 技能 ──
            var skills = DefaultContent.CreateSkills();
            var skillPaths = new List<string>(skills.Length);
            var skillIds = new HashSet<string>();

            for (int i = 0; i < skills.Length; i++)
            {
                skillIds.Add(skills[i].skillId);
                string path = $"{DataFolder}/Skills/{skills[i].skillId}.asset";

                CreateOrReplace(skills[i], path);

                skillPaths.Add(path);
            }

            DeleteOrphans<SkillConfig>(DataFolder + "/Skills", skillIds);

            // ── 天赋树 ──
            var tree = CreateOrReplace(DefaultContent.CreateTalentTree(),
                DataFolder + "/TalentTree_Frost.asset");

            var fireTree = CreateOrReplace(DefaultContent.CreateFireTalentTree(),
                DataFolder + "/TalentTree_Fire.asset");

            var poisonTree = CreateOrReplace(DefaultContent.CreatePoisonTalentTree(),
                DataFolder + "/TalentTree_Poison.asset");

            var electricTree = CreateOrReplace(DefaultContent.CreateElectricTalentTree(),
                DataFolder + "/TalentTree_Electric.asset");

            // ── 武器配件 ──
            if (!AssetDatabase.IsValidFolder(DataFolder + "/Parts"))
            {
                AssetDatabase.CreateFolder(DataFolder, "Parts");
            }

            var parts = DefaultContent.CreateWeaponParts();

            var partIds = new System.Collections.Generic.HashSet<string>();

            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];

                partIds.Add(part.partId);

                CreateOrReplace(part, $"{DataFolder}/Parts/{part.partId}.asset");
            }

            DeleteOrphans<WeaponPartConfig>(DataFolder + "/Parts", partIds);

            AssetDatabase.SaveAssets();
            // ── 套用命名覆盖表 ──
            // 用户在「Campus/6. 命名总表」里改过的显示名，生成之后要再盖一遍，
            // 否则重新生成会把自定义名字冲回默认值。
            var naming = AssetDatabase.LoadAssetAtPath<NamingOverride>(DataFolder + "/NamingOverride.asset");

            int renamed = 0;

            if (naming != null && naming.entries != null && naming.entries.Count > 0)
            {
                var trees = new[] { tree, fireTree, poisonTree, electricTree };

                naming.ApplyTo(trees, weapons, parts);

                renamed = naming.entries.Count;

                AssetDatabase.SaveAssets();
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            int nodeCount = tree != null && tree.nodes != null ? tree.nodes.Length : 0;
            int fireNodeCount = fireTree != null && fireTree.nodes != null ? fireTree.nodes.Length : 0;

            Debug.Log(
                "════════ 数据资产已就绪 ════════\n" +
                $"  配置：{ConfigPath}\n" +
                $"  敌人：{enemies.Length} 种 → {DataFolder}/Enemies\n" +
                $"  武器：{weapons.Length} 把 → {DataFolder}/Weapons\n" +
                $"  技能：{skills.Length} 个 → {DataFolder}/Skills\n" +
                $"  冰 / 火 / 毒 / 电 天赋：各 {nodeCount} 个节点 → {DataFolder}/TalentTree_*.asset\n" +
                    $"  武器配件：{parts.Length} 个 → {DataFolder}/Parts\n" +
                $"  命名覆盖：{renamed} 条（来自 NamingOverride.asset）\n" +
                "\n  ⚠ 这些是「按表重建」，原有手改数值会被覆盖。\n" +
                "  想调数值：改完别再点生成，直接 Play 即可。\n" +
                "  想改名字：用「Campus/6. 命名总表」，重新生成也不会丢。\n" +
                "  接着运行「Campus/2. 自动搭建场景」把资产绑进场景。");

            Selection.activeObject = config;
        }

        /// <summary>
        /// 用工厂产出的对象覆盖路径上的资产，**保持 GUID 不变**。
        ///
        /// 【为什么不能先删再建】
        ///  删了重建会分配新 GUID，而场景文件里记的是旧 GUID ——
        ///  于是所有引用变成 null。这个 bug 表现极隐蔽：
        ///  场景里数组长度还是 23（槽位都在），但每一项都是空，
        ///  运行时读出来「配件池 23 个，可用 0 个」。
        ///  我自己就这么踩了一次：生成器跑完看着"资产都在"，其实场景已经废了。
        ///
        /// 【为什么改 CopySerialized 也安全】
        ///  它按序列化数据整体拷贝，源对象上有什么字段就写什么，
        ///  包括这次新加的字段（不会因为旧资产没有该字段就跳过）。
        /// </summary>
        private static T CreateOrReplace<T>(T source, string path) where T : ScriptableObject
        {
            if (source == null) return null;

            var existing = AssetDatabase.LoadAssetAtPath<T>(path);

            if (existing != null)
            {
                EditorUtility.CopySerialized(source, existing);
                EditorUtility.SetDirty(existing);

                // 源对象只是中转，拷完就丢，避免内存里留一堆孤立资产
                Object.DestroyImmediate(source);

                return existing;
            }

            AssetDatabase.CreateAsset(source, path);

            return AssetDatabase.LoadAssetAtPath<T>(path);
        }

        /// <summary>
        /// 删掉目录里「这次没有生成」的旧资产（例如 id 改名后留下的孤儿）。
        /// 按 id 判断而不是清空整个目录 —— 清空会连带换 GUID。
        /// </summary>
        private static void DeleteOrphans<T>(string folder, System.Collections.Generic.HashSet<string> keepIds)
            where T : Object
        {
            foreach (string guid in AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);

                var asset = AssetDatabase.LoadAssetAtPath<T>(path);

                if (asset == null) continue;

                // 用资产名（去掉扩展名）和 id 对照：生成时文件名就是 id
                string name = System.IO.Path.GetFileNameWithoutExtension(path);

                if (keepIds.Contains(name)) continue;

                Debug.Log($"[生成] 删除孤儿资产：{path}");

                AssetDatabase.DeleteAsset(path);
            }
        }

        // ════════════════════════════════════════════════════
        //  2. 自动搭建场景
        // ════════════════════════════════════════════════════

        [MenuItem("Campus/2. 自动搭建场景", priority = 2)]
        public static void BuildScene()
        {
            // 有未保存的改动先问一下，别把用户的工作冲掉
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            GenerateData();

            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);

            var enemies = new List<EnemyConfig>();

            foreach (string guid in AssetDatabase.FindAssets("t:EnemyConfig", new[] { DataFolder }))
            {
                var e = AssetDatabase.LoadAssetAtPath<EnemyConfig>(AssetDatabase.GUIDToAssetPath(guid));

                if (e != null) enemies.Add(e);
            }

            var weapons = LoadAllInFolder<WeaponConfig>(DataFolder + "/Weapons");
            var skills = LoadAllInFolder<SkillConfig>(DataFolder + "/Skills");

            var tree = AssetDatabase.LoadAssetAtPath<TalentTreeConfig>(
                DataFolder + "/TalentTree_Frost.asset");

            var fireTree = AssetDatabase.LoadAssetAtPath<TalentTreeConfig>(
                DataFolder + "/TalentTree_Fire.asset");

            var poisonTree = AssetDatabase.LoadAssetAtPath<TalentTreeConfig>(
                DataFolder + "/TalentTree_Poison.asset");

            var electricTree = AssetDatabase.LoadAssetAtPath<TalentTreeConfig>(
                DataFolder + "/TalentTree_Electric.asset");

                        var weaponParts = LoadAllInFolder<WeaponPartConfig>(DataFolder + "/Parts");

            // 空场景：不留相机、不留光源。
            // 相机由 GameBootstrap 创建，避免出现两台相机互相覆盖。
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var go = new GameObject("[GameBootstrap]");
            var bootstrap = go.AddComponent<GameBootstrap>();

            AssignReferences(bootstrap, config, enemies.ToArray(), weapons, skills, tree, fireTree, poisonTree, electricTree, weaponParts);

            EnsureFolder(SceneFolder);

            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);

            AddSceneToBuildSettings(ScenePath);

            Selection.activeGameObject = go;

            if (saved)
            {
                Debug.Log(
                    "════════ 场景已搭建 ════════\n" +
                    $"  路径：{ScenePath}\n" +
                    "  已挂 [GameBootstrap]，并自动绑好配置资产\n" +
                    "  已加入 Build Settings\n" +
                    "\n  直接按 Play 即可。");
            }
            else
            {
                Debug.LogError($"[搭建] 保存场景失败：{ScenePath}");
            }
        }

        /// <summary>把资产引用写进 GameBootstrap 的私有序列化字段</summary>
        private static void AssignReferences(
            GameBootstrap bootstrap, GameConfig config, EnemyConfig[] enemies,
            WeaponConfig[] weapons, SkillConfig[] skills, TalentTreeConfig tree,
            TalentTreeConfig fireTree, TalentTreeConfig poisonTree, TalentTreeConfig electricTree, WeaponPartConfig[] weaponParts)
        {
            var so = new SerializedObject(bootstrap);

            var configProp = so.FindProperty("config");

            if (configProp != null) configProp.objectReferenceValue = config;
            else Debug.LogError("[搭建] GameBootstrap 上找不到字段 config，引用没绑上。");

            AssignArray(so, "enemyTypes", enemies);
            AssignArray(so, "weaponTypes", weapons);
            AssignArray(so, "skillTypes", skills);

            var treeProp = so.FindProperty("talentTree");

            if (treeProp != null) treeProp.objectReferenceValue = tree;
            else Debug.LogError("[搭建] GameBootstrap 上找不到字段 talentTree，引用没绑上。");

            var fireProp = so.FindProperty("fireTalentTree");

            if (fireProp != null) fireProp.objectReferenceValue = fireTree;
            else Debug.LogError("[搭建] GameBootstrap 上找不到字段 fireTalentTree，引用没绑上。");

            var poisonProp = so.FindProperty("poisonTalentTree");

            if (poisonProp != null) poisonProp.objectReferenceValue = poisonTree;
            else Debug.LogError("[搭建] GameBootstrap 上找不到字段 poisonTalentTree，引用没绑上。");

            var electricProp = so.FindProperty("electricTalentTree");

            if (electricProp != null) electricProp.objectReferenceValue = electricTree;
            else Debug.LogError("[搭建] GameBootstrap 上找不到字段 electricTalentTree，引用没绑上。");

                AssignArray(so, "weaponParts", weaponParts);

            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(bootstrap);
        }

        private static void AssignArray<T>(SerializedObject so, string field, T[] items) where T : UnityEngine.Object
        {
            var prop = so.FindProperty(field);

            if (prop == null)
            {
                Debug.LogError($"[搭建] GameBootstrap 上找不到字段 {field}，引用没绑上。");
                return;
            }

            int count = items != null ? items.Length : 0;

            prop.arraySize = count;

            for (int i = 0; i < count; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        private static T[] LoadAllInFolder<T>(string folder) where T : UnityEngine.Object
        {
            if (!AssetDatabase.IsValidFolder(folder)) return new T[0];

            var guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder });

            var result = new List<T>(guids.Length);

            for (int i = 0; i < guids.Length; i++)
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[i]));

                if (asset != null) result.Add(asset);
            }

            return result.ToArray();
        }

        /// <summary>
        /// 生成点自检：不进 Play，直接把 ComputeSpawnPosition 的数学算一遍。
        ///
        /// 【为什么需要这个】
        ///  「敌人从固定位置刷出」这个现象我改了两次都没修好，
        ///  因为只能靠用户描述来猜。与其继续猜，不如把公式的输入输出
        ///  直接打出来：半径多少、角度分布多散、离玩家多远。
        ///  数字不对就是代码错，数字对就是别的地方错。
        /// </summary>
        [MenuItem("Campus/5. 生成点自检", priority = 5)]
        public static void DiagnoseSpawnPoints()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Data/GameConfig.asset");

            if (config == null)
            {
                Debug.LogError("[自检] 找不到 Assets/Data/GameConfig.asset，先跑「1. 生成默认数据资产」。");
                return;
            }

            // 场景里的相机是 GameBootstrap 在 Play 时才创建的，
            // 编辑器里打开场景根本看不到相机。所以这里不能靠 Camera.main，
            // 只能用配置里的 cameraSize + 当前 Game 视图的宽高比来推。
            var cam = Camera.main;

            float halfHeight = cam != null && cam.orthographic
                ? cam.orthographicSize
                : config.cameraSize;

            float aspect = cam != null && cam.aspect > 0.01f ? cam.aspect : 16f / 9f;

            // Game 视图没最大化时 aspect 可能很窄，这里把两种情形都算出来，
            // 让结论对「窗口化」和「全屏」都成立。
            float narrowAspect = 9f / 16f;

            float halfWidth = halfHeight * Mathf.Max(0.1f, aspect);
            float diagonal = Mathf.Sqrt(halfWidth * halfWidth + halfHeight * halfHeight);

            float narrowHalfWidth = halfHeight * narrowAspect;
            float narrowDiagonal = Mathf.Sqrt(
                narrowHalfWidth * narrowHalfWidth + halfHeight * halfHeight);

            float safe = Mathf.Max(1f, config.spawnSafeRadius);

            float baseRadius = Mathf.Max(
                diagonal + 1f + Mathf.Max(0.2f, config.spawnMargin), safe);

            // 模拟连续生成，观察角度分布和半径
            Vector2 player = Vector2.zero;

            float minAngleGap = float.MaxValue;
            float lastAngle = float.NaN;

            float minR = float.MaxValue;
            float maxR = 0f;

            var sample = new System.Text.StringBuilder();

            const int Samples = 24;

            // 和运行时一致：黄金角递推
            float ang = 0f;
            const float GoldenAngle = 2.39996323f;

            for (int i = 0; i < Samples; i++)
            {
                ang += GoldenAngle;

                if (ang > Mathf.PI * 2f) ang -= Mathf.PI * 2f;

                if (!float.IsNaN(lastAngle))
                {
                    float gap = Mathf.Abs(Mathf.DeltaAngle(lastAngle * Mathf.Rad2Deg, ang * Mathf.Rad2Deg));

                    if (gap < minAngleGap) minAngleGap = gap;
                }

                lastAngle = ang;

                float deg = ang * Mathf.Rad2Deg;

                string dir =
                    deg >= 337.5f || deg < 22.5f ? "右"
                    : deg < 67.5f ? "右上"
                    : deg < 112.5f ? "上"
                    : deg < 157.5f ? "左上"
                    : deg < 202.5f ? "左"
                    : deg < 247.5f ? "左下"
                    : deg < 292.5f ? "下"
                    : "右下";

                sample.Append(dir).Append(' ');

                // 半径抖动区间
                if (baseRadius < minR) minR = baseRadius;

                if (baseRadius * 1.15f > maxR) maxR = baseRadius * 1.15f;
            }

            // 最坏情况按「窄窗口」算：只要窄窗口也安全，全屏必然安全
            bool visibleRisk = baseRadius <= narrowDiagonal;

            float playerSpeed = config.playerMoveSpeed;

            Debug.Log(
                "════════ 生成点自检 ════════\n" +
                $"  Game 视图 aspect（当前） = {aspect:0.00}   半高 {halfHeight:0.0}  半宽 {halfWidth:0.0}\n" +
                $"  可见对角线半径: 当前 {diagonal:0.00} 米 / 窄窗口(9:16) {narrowDiagonal:0.00} 米\n" +
                $"  配置 spawnSafeRadius = {safe:0.0} 米   spawnMargin = {config.spawnMargin:0.0} 米\n" +
                $"  → 实际生成半径 = {minR:0.00} ~ {maxR:0.00} 米\n" +
                $"  → 是否可能出现在屏幕内: {(visibleRisk ? "★是（有风险）" : "否")}\n" +
                $"  连续 24 次方位分布: {sample}\n" +
                $"  相邻两次最小夹角 = {minAngleGap:0}°（越大越散）\n" +
                $"  普通怪移动到屏幕边缘约需 {safe / Mathf.Max(0.1f, playerSpeed * 0.75f):0.0} 秒");

            if (visibleRisk)
            {
                Debug.LogWarning(
                    "[自检] 生成半径没有超过可见对角线，" +
                    $"把 GameConfig.spawnSafeRadius 提高到 {narrowDiagonal * 1.2f:0} 以上。");
            }
        }

        /// <summary>
        /// 校验场景引用：把 Main.unity 打开，逐项数一遍 GameBootstrap 上
        /// 到底绑了几个对象，并且真的把每个资产加载出来确认不是 null。
        ///
        /// 【为什么需要这个】
        ///  Unity 里「引用丢失」是这样的：Inspector 显示 None，
        ///  运行时字段是 null，代码走兜底逻辑，游戏**照样能玩** ——
        ///  于是你以为资产生效了，其实一直是默认值。
        ///  唯一的区别就是"改了 asset 没反应"。这种问题只能靠数数发现。
        /// </summary>
        [MenuItem("Campus/4. 校验场景引用", priority = 4)]
        public static void ValidateScene()
        {
            if (!System.IO.File.Exists(ScenePath))
            {
                Debug.LogError($"[校验] 场景不存在：{ScenePath}\n  先运行「Campus/2. 自动搭建场景」");
                return;
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var boot = UnityEngine.Object.FindAnyObjectByType<GameBootstrap>();

            if (boot == null)
            {
                Debug.LogError("[校验] 场景里找不到 GameBootstrap。");
                return;
            }

            var so = new SerializedObject(boot);

            int configRefs = CountSingle(so, "config");
            int enemyRefs = CountNonNull(so, "enemyTypes");
            int weaponRefs = CountNonNull(so, "weaponTypes");
            int skillRefs = CountNonNull(so, "skillTypes");
            int treeRefs = CountSingle(so, "talentTree");
            int fireTreeRefs = CountSingle(so, "fireTalentTree");
            int poisonTreeRefs = CountSingle(so, "poisonTalentTree");
            int electricTreeRefs = CountSingle(so, "electricTalentTree");
                int partRefs = CountNonNull(so, "weaponParts");

            var missing = new List<string>();

            CheckArrayNulls(so, "enemyTypes", missing);
            CheckArrayNulls(so, "weaponTypes", missing);
            CheckArrayNulls(so, "skillTypes", missing);
                CheckArrayNulls(so, "weaponParts", missing);

            bool ok = configRefs == 1 && enemyRefs > 0 && weaponRefs > 0 && skillRefs > 0
                      && treeRefs == 1 && fireTreeRefs == 1 && poisonTreeRefs == 1 && electricTreeRefs == 1 && partRefs > 0
                      && missing.Count == 0;

            string summary =
                $"config={configRefs} enemies={enemyRefs} weapons={weaponRefs} " +
                $"skills={skillRefs} tree={treeRefs} fireTree={fireTreeRefs} poisonTree={poisonTreeRefs} electricTree={electricTreeRefs} parts={partRefs}";

            if (ok)
            {
                Debug.Log($"VALIDATION OK  {summary}\n  场景引用全部有效，资产版可用。");
            }
            else
            {
                Debug.LogError(
                    $"VALIDATION FAILED  {summary}\n" +
                    $"  空引用：{(missing.Count == 0 ? "无" : string.Join(", ", missing))}\n" +
                    "  修法：重新运行「Campus/2. 自动搭建场景」。");
            }
        }

        private static int CountSingle(SerializedObject so, string field)
        {
            var prop = so.FindProperty(field);

            return prop != null && prop.objectReferenceValue != null ? 1 : 0;
        }

        private static int CountNonNull(SerializedObject so, string field)
        {
            var prop = so.FindProperty(field);

            if (prop == null || !prop.isArray) return 0;

            int count = 0;

            for (int i = 0; i < prop.arraySize; i++)
            {
                if (prop.GetArrayElementAtIndex(i).objectReferenceValue != null) count++;
            }

            return count;
        }

        private static void CheckArrayNulls(SerializedObject so, string field, List<string> missing)
        {
            var prop = so.FindProperty(field);

            if (prop == null || !prop.isArray) return;

            for (int i = 0; i < prop.arraySize; i++)
            {
                if (prop.GetArrayElementAtIndex(i).objectReferenceValue == null)
                {
                    missing.Add($"{field}[{i}]");
                }
            }
        }

        private static void AddSceneToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);

            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == path)
                {
                    scenes[i].enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    return;
                }
            }

            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ════════════════════════════════════════════════════
        //  3. 工程自检
        // ════════════════════════════════════════════════════

        [MenuItem("Campus/3. 工程自检", priority = 3)]
        public static void Diagnostics()
        {
            var sb = new System.Text.StringBuilder();

            sb.AppendLine("════════ 校园幸存者 工程自检 ════════");

            // 脚本
            CheckType("GameBootstrap", typeof(GameBootstrap), sb);
            CheckType("PlayerController", typeof(PlayerController), sb);
            CheckType("EnemyAI", typeof(EnemyAI), sb);
            CheckType("Projectile", typeof(Projectile), sb);
            CheckType("MeleeSweep", typeof(MeleeSweep), sb);
            CheckType("WeaponController", typeof(WeaponController), sb);
            CheckType("PickupItem", typeof(PickupItem), sb);
            CheckType("EnemySpawner", typeof(EnemySpawner), sb);
            CheckType("HUDController", typeof(HUDController), sb);

            sb.AppendLine();

            // 数据资产
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);

            sb.AppendLine(config != null
                ? $"  游戏配置   : ✓ {ConfigPath}"
                : $"  游戏配置   : ⚠ 不存在（运行时会用内存默认值）→ 运行 Campus/1");

            int enemyCount = AssetDatabase.FindAssets("t:EnemyConfig", new[] { DataFolder }).Length;

            sb.AppendLine(enemyCount > 0
                ? $"  敌人配置   : ✓ {enemyCount} 种"
                : "  敌人配置   : ⚠ 没有（运行时会用内存默认值 3 种）→ 运行 Campus/1");

            sb.AppendLine();

            // 场景
            bool sceneExists = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null;

            sb.AppendLine(sceneExists
                ? $"  主场景     : ✓ {ScenePath}"
                : $"  主场景     : ⚠ 不存在 → 运行 Campus/2");

            bool inBuild = false;

            foreach (var s in EditorBuildSettings.scenes)
            {
                if (s.path == ScenePath && s.enabled) inBuild = true;
            }

            sb.AppendLine(inBuild ? "  Build 列表 : ✓ 已包含主场景" : "  Build 列表 : ⚠ 主场景未启用");

            sb.AppendLine();

            // 当前场景里的 bootstrap
            var inScene = Object.FindAnyObjectByType<GameBootstrap>();

            sb.AppendLine(inScene != null
                ? $"  当前场景   : ✓ 有 GameBootstrap（{inScene.gameObject.name}）"
                : "  当前场景   : ⚠ 没有 GameBootstrap —— 不过按 Play 会自动创建，不影响运行");

            if (inScene != null)
            {
                var so = new SerializedObject(inScene);
                var cfg = so.FindProperty("config");
                var types = so.FindProperty("enemyTypes");

                bool cfgBound = cfg != null && cfg.objectReferenceValue != null;
                int boundTypes = types != null ? types.arraySize : 0;

                // 分成两步写，不嵌套插值字符串 —— 嵌套写法在部分 C# 版本上有争议，
                // 为了省两个变量去赌编译不值得。
                string configState = cfgBound ? "✓" : "⚠ 空（用默认值）";
                string typeState = boundTypes > 0 ? "✓ " + boundTypes + " 种" : "⚠ 空（用默认值）";

                sb.AppendLine($"  └ 已绑配置 : {configState}   敌人 {typeState}");
            }

            sb.AppendLine();
            sb.AppendLine("  提示：即使上面全是 ⚠，直接按 Play 也能跑（运行时有兜底）。");
            sb.Append("  工具只是为了让数值可调。");

            Debug.Log(sb.ToString());
        }

        private static void CheckType(string label, System.Type type, System.Text.StringBuilder sb)
        {
            sb.AppendLine(type != null
                ? $"  脚本 {label,-18} : ✓"
                : $"  脚本 {label,-18} : ✗ 找不到类型");
        }

        // ════════════════════════════════════════════════════
        //  工具函数
        // ════════════════════════════════════════════════════

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);

            // 已存在就绝不覆盖 —— 用户可能已经调过数值
            if (existing != null) return existing;

            var asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);

            return asset;
        }

        private static EnemyConfig LoadOrCreateEnemy(
            string fileName, string displayName, Color color,
            float size, float hp, float speed, float damage, float interval,
            float xp, float weight)
        {
            string path = $"{DataFolder}/{fileName}.asset";

            var existing = AssetDatabase.LoadAssetAtPath<EnemyConfig>(path);

            if (existing != null) return existing;

            var asset = ScriptableObject.CreateInstance<EnemyConfig>();

            asset.displayName = displayName;
            asset.color = color;
            asset.sizeMeters = size;
            asset.maxHealth = hp;
            asset.moveSpeed = speed;
            asset.contactDamage = damage;
            asset.contactInterval = interval;
            asset.xpReward = xp;
            asset.spawnWeight = weight;

            AssetDatabase.CreateAsset(asset, path);

            return asset;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;

            string[] parts = folder.Split('/');
            string current = parts[0];

            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];

                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);

                current = next;
            }
        }
    }
}
