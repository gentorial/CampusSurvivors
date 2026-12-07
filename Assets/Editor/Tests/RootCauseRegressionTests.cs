using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Campus.EditorTests
{
    /// <summary>
    /// 架构级根因回归测试（纯逻辑 / 静态守卫，EditMode）。
    /// 验证 7 类系统性根因已在结构层被彻底消除。
    /// </summary>
    [TestFixture]
    public class RootCause_EditModeTests
    {
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        [Test]
        public void RC4_TimedMaxStat_NeverInheritsExpiredHigherValue()
        {
            var stat = new TimedMaxStat();
            stat.ApplyMax(0.8f, 2f, 10f);
            Assert.That(stat.Active(11f), Is.EqualTo(0.8f).Within(0.0001f));

            // 未过期时来一个更弱且更短的减益：不应拉低强度也不应缩短原到期时间
            stat.ApplyMax(0.3f, 0.5f, 11f);
            Assert.That(stat.Active(11.8f), Is.EqualTo(0.8f).Within(0.0001f));

            // 超过原到期时间（12f）后自动归零
            Assert.That(stat.Active(12.5f), Is.EqualTo(0f).Within(0.0001f));

            // 过期后再施加较低强度的新减益：绝不能继承已过期的 0.8f
            stat.ApplyMax(0.2f, 3f, 12.5f);
            Assert.That(stat.Active(13f), Is.EqualTo(0.2f).Within(0.0001f));
            Assert.That(stat.Active(15.6f), Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void RC6_UiModalStack_FocusOrder_EscapeConsumption_AndDestroyedOwnerPruning()
        {
            GamePause.Clear();
            UiModalStack.Clear();

            var a = new GameObject("ModalA");
            var b = new GameObject("ModalB");

            try
            {
                UiModalStack.Push(a, isSubModal: false, pausesGame: true);
                Assert.That(UiModalStack.IsAnyOpen, Is.True);
                Assert.That(UiModalStack.IsAnySubModalOpen, Is.False);
                Assert.That(UiModalStack.IsTop(a), Is.True);
                Assert.That(GamePause.IsPaused, Is.True);

                UiModalStack.Push(b, isSubModal: true, pausesGame: true);
                Assert.That(UiModalStack.IsAnySubModalOpen, Is.True);
                Assert.That(UiModalStack.IsTop(b), Is.True);
                Assert.That(UiModalStack.IsTop(a), Is.False);

                // 同帧消费 Esc 后，空闲检测与其它面板不得再次消费
                UiModalStack.ConsumeEscape();
                Assert.That(UiModalStack.WasEscapeConsumedThisFrame, Is.True);
                Assert.That(UiModalStack.TryConsumeEscapeWhenIdle(), Is.False);

                // 模拟二级面板未 Pop 即被外部销毁：栈与暂停必须自动剔除死引用
                UnityEngine.Object.DestroyImmediate(b);
                b = null;

                Assert.That(UiModalStack.IsAnySubModalOpen, Is.False);
                Assert.That(UiModalStack.IsTop(a), Is.True);
                Assert.That(GamePause.IsPaused, Is.True);

                UiModalStack.Pop(a);
                Assert.That(UiModalStack.IsAnyOpen, Is.False);
                Assert.That(GamePause.IsPaused, Is.False);
                Assert.That(Time.timeScale, Is.EqualTo(1f).Within(0.001f));
            }
            finally
            {
                if (a != null) UnityEngine.Object.DestroyImmediate(a);
                if (b != null) UnityEngine.Object.DestroyImmediate(b);
                GamePause.Clear();
            }
        }

        [Test]
        public void RC7_MapManager_CarveWallByDoor_OpensWallSegmentCrossingPortal()
        {
            var carveMethod = typeof(MapManager).GetMethod("CarveWallByDoor", AnyStatic);
            Assert.That(carveMethod, Is.Not.Null, "MapManager.CarveWallByDoor 应存在。");

            var results = new List<(Vector2 a, Vector2 b)>();
            var door = new Rect(-2f, -1f, 4f, 2f);
            carveMethod.Invoke(null, new object[] { new Vector2(-10f, 0f), new Vector2(10f, 0f), door, results });

            Assert.That(results.Count, Is.EqualTo(2), "穿过门洞的墙线段应被切为左右两段。");
            Assert.That(results[0].a.x, Is.EqualTo(-10f).Within(0.01f));
            Assert.That(results[0].b.x, Is.EqualTo(-2f).Within(0.01f));
            Assert.That(results[1].a.x, Is.EqualTo(2f).Within(0.01f));
            Assert.That(results[1].b.x, Is.EqualTo(10f).Within(0.01f));
        }

        [Test]
        public void RC_StaticArchitectureGuard_NoZombieDontDestroyOrBulletSceneScans()
        {
            string scriptsRoot = Path.Combine(Application.dataPath, "Scripts");
            string[] files = Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories);

            var violations = new List<string>();

            foreach (var file in files)
            {
                string rel = file.Replace('\\', '/');
                string src = File.ReadAllText(file);

                if (src.Contains("DontDestroyOnLoad(") && !rel.EndsWith("/Core/RunLifecycle.cs"))
                {
                    violations.Add($"发现越权 DontDestroyOnLoad: {rel}");
                }

                if (src.Contains("FindObjectsByType<EnemyProjectile>") || src.Contains("FindObjectsByType<Projectile>"))
                {
                    violations.Add($"发现每帧全场景子弹扫描 FindObjectsByType: {rel}");
                }

                if ((src.Contains("playerCritChance") || src.Contains("playerCritMultiplier"))
                    && !rel.EndsWith("/Data/GameConfig.cs")
                    && !rel.EndsWith("/Player/PlayerController.cs")
                    && !rel.EndsWith("/Combat/WeaponDamage.cs"))
                {
                    violations.Add($"发现绕过 PlayerController/WeaponDamage 裸读暴击配置: {rel}");
                }

                if ((src.Contains("GetBuiltinResource<Font>") || src.Contains("CreateDynamicFontFromOSFont"))
                    && !rel.EndsWith("/UI/UiFonts.cs"))
                {
                    violations.Add($"发现绕过 UiFonts.Default 的散落字体加载: {rel}");
                }
            }

            Assert.That(violations, Is.Empty, string.Join("\n", violations));
        }

        [Test]
        public void RC8_UiFonts_SourceHanSansSC_HasChineseAndSymbolGlyphs_AndIncludesFontData()
        {
            var font = Resources.Load<Font>(UiFonts.ResourcePath);
            Assert.That(font, Is.Not.Null, $"Resources/{UiFonts.ResourcePath} 思源黑体资产应存在。");
            Assert.That(UiFonts.Default, Is.SameAs(font), "UiFonts.Default 应返回内置思源黑体。");

            const string probe = "思源黑体校园幸存者圣遗物●○■「」—×123ABC";
            font.RequestCharactersInTexture(probe, 32, FontStyle.Normal);

            char[] required = { '思', '源', '●', '○', '■', '「' };
            foreach (char ch in required)
            {
                Assert.That(font.HasCharacter(ch), Is.True, $"思源黑体缺少关键字符 '{ch}' (U+{(int)ch:X4})。");
            }

            string metaPath = Path.Combine(Application.dataPath, "Resources/Fonts/SourceHanSansSC.ttf.meta");
            Assert.That(File.Exists(metaPath), Is.True, "SourceHanSansSC.ttf.meta 应存在。");

            string meta = File.ReadAllText(metaPath);
            Assert.That(meta, Does.Contain("includeFontData: 1"),
                "思源黑体导入设置必须开启 includeFontData: 1，才能在 WebGL / Linux 等端正确内嵌字体数据。");
        }

        [Test]
        public void RC9_WebGLAndGitHubPagesReadiness_ConfigVideoAndWorkflowValid()
        {
            Assert.That(PlayerSettings.WebGL.decompressionFallback, Is.True,
                "GitHub Pages 静态托管不默认回传 Content-Encoding: br，必须开启 PlayerSettings.WebGL.decompressionFallback。");

            string streamingVideo = Path.Combine(Application.streamingAssetsPath, "Video/menu_loop.mp4");
            string duplicateResourcesVideo = Path.Combine(Application.dataPath, "Resources/Video/menu_loop.mp4");

            Assert.That(File.Exists(streamingVideo), Is.True,
                $"WebGL 视频应位于 StreamingAssets：{streamingVideo}");
            Assert.That(File.Exists(duplicateResourcesVideo), Is.False,
                $"旧 Resources 视频仍存在会导致 WebGL.data 重复膨胀：{duplicateResourcesVideo}");

            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? ".";
            string workflowPath = Path.Combine(projectRoot, ".github/workflows/build-and-deploy.yml");
            Assert.That(File.Exists(workflowPath), Is.True, "GitHub Actions 工作流文件应存在。");

            string yml = File.ReadAllText(workflowPath);
            Assert.That(yml, Does.Contain("StandaloneWindows64"));
            Assert.That(yml, Does.Contain("WebGL"));
            Assert.That(yml, Does.Contain("actions/upload-pages-artifact@v3"));
            Assert.That(yml, Does.Contain("actions/deploy-pages@v4"));
            Assert.That(yml, Does.Contain(".nojekyll"));
        }

        [Test]
        public void RC10_AllMapJsons_HaveNoDuplicateTopLevelKeys_AndAllPortalsReachable()
        {
            string mapsDir = Path.Combine(Application.dataPath, "Resources/Maps");
            string[] files = Directory.GetFiles(mapsDir, "*.json", SearchOption.TopDirectoryOnly);
            Assert.That(files.Length, Is.GreaterThanOrEqualTo(6));

            var issues = new List<string>();
            try
            {
                foreach (var file in files)
                {
                    string name = Path.GetFileName(file);
                    string raw = File.ReadAllText(file);
                    var dupKeys = FindDuplicateTopLevelJsonKeys(raw);
                    if (dupKeys.Count > 0)
                    {
                        issues.Add($"{name} 存在重复顶层键: {string.Join(", ", dupKeys)}");
                    }

                    var data = JsonUtility.FromJson<MapData>(raw);
                    Assert.That(data, Is.Not.Null, $"{name} 解析失败");
                    if (name == "water_hall.json")
                    {
                        int waterLen = data.water != null ? data.water.Length : 0;
                        if (waterLen < 2) issues.Add($"water_hall.json water 区域数量异常: {waterLen}");
                    }

                    MapCollision.Rebuild(data, MapCollision.DefaultReachRadius);
                    if (!MapCollision.IsReachable(data.SpawnPoint, MapCollision.DefaultReachRadius, true))
                    {
                        issues.Add($"{name} 出生点 {data.SpawnPoint} 不可达");
                    }

                    if (data.portals != null)
                    {
                        foreach (var p in data.portals)
                        {
                            if (p == null || p.rect == null) continue;
                            Vector2 center = p.rect.Center;
                            if (!MapCollision.IsReachable(center, MapCollision.DefaultReachRadius, true))
                            {
                                issues.Add($"{name} 传送门 {p.target} 中心 {center} 不可达");
                            }
                        }
                    }
                }
            }
            finally
            {
                MapCollision.Clear();
            }

            Assert.That(issues, Is.Empty, string.Join("\n", issues));
        }

        [Test]
        public void RC11_MapCollision_And_StatueBoss_RejectUnreachableHollowPockets()
        {
            var asset = Resources.Load<TextAsset>("Maps/guo_moruo_plaza");
            Assert.That(asset, Is.Not.Null);
            var data = JsonUtility.FromJson<MapData>(asset.text);

            try
            {
                MapCollision.Rebuild(data, MapCollision.DefaultReachRadius);

                // 花坛北侧灌木孤岛：局部 IsWalkable 为 true，但玩家无法跨过花坛到达
                Vector2 pocketRight = new Vector2(3.71f, 12.64f);
                Vector2 pocketLeft = new Vector2(-1.31f, 13.91f);
                Assert.That(MapCollision.IsWalkable(pocketRight, 0.35f, true), Is.True);
                Assert.That(MapCollision.IsReachable(pocketRight, 0.32f, true), Is.False, "花坛后右侧孤岛应被 BFS 判为不可达。");
                Assert.That(MapCollision.IsReachable(pocketLeft, 0.32f, true), Is.False, "花坛后左侧孤岛应被 BFS 判为不可达。");

                Vector2 playerAnchor = new Vector2(0.1f, 8.5f);
                Assert.That(MapCollision.IsReachable(playerAnchor, 0.32f, true), Is.True);

                // 模拟雕像在原位 & 穿墙进入花坛北侧两种场景下的全部 3 个阶段地砖召唤
                Vector2[] bossPositions = { new Vector2(data.statue.x, data.statue.y), new Vector2(0.1f, 12.0f) };
                foreach (var bossPos in bossPositions)
                {
                    Vector2 ringCenter = MapCollision.IsReachable(bossPos, 0.4f, true)
                        ? bossPos
                        : MapCollision.FindNearestReachable(bossPos, 0.4f, playerAnchor, data.SpawnPoint, true, data, avoidWater: true);

                    for (int stage = 0; stage < 3; stage++)
                    {
                        int count = stage == 0 ? 2 : stage == 1 ? 4 : 6;
                        float ringRadius = 4.5f + stage * 1.2f;
                        var placed = new List<Vector2>(count);

                        for (int i = 0; i < count; i++)
                        {
                            float ang = Mathf.PI * 2f * i / count + stage * 0.4f;
                            Vector2 desired = ringCenter + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * ringRadius;
                            Vector2 spot = StatueBoss.ComputeTileSpot(
                                desired, ringCenter, playerAnchor, data.SpawnPoint, true, data, ang, ringRadius, placed);
                            placed.Add(spot);

                            Assert.That(MapCollision.IsReachable(spot, 0.32f, true), Is.True,
                                $"boss={bossPos} stage={stage} i={i} 地砖落点 {spot} 不可达，会软锁 BOSS 战。");
                        }
                    }
                }
            }
            finally
            {
                MapCollision.Clear();
            }
        }

        [Test]
        public void RC12_PickupItem_ResolveDropPosition_EjectsOutOfWaterAndObstacles()
        {
            var waterAsset = Resources.Load<TextAsset>("Maps/water_hall");
            var plazaAsset = Resources.Load<TextAsset>("Maps/guo_moruo_plaza");
            Assert.That(waterAsset, Is.Not.Null);
            Assert.That(plazaAsset, Is.Not.Null);

            try
            {
                var waterMap = JsonUtility.FromJson<MapData>(waterAsset.text);
                MapCollision.Rebuild(waterMap, MapCollision.DefaultReachRadius);

                Vector2 bridgePlayer = new Vector2(0.2f, 0f);
                Vector2[] wetDrops = { new Vector2(-8f, 0f), new Vector2(10f, 0f), new Vector2(10f, -5f) };
                foreach (var raw in wetDrops)
                {
                    Vector2 landed = PickupItem.ResolveDropPosition(raw, bridgePlayer, 0.32f, waterMap);
                    Assert.That(MapCollision.IsWater(waterMap, landed), Is.False, $"水域掉落 {raw} 挤出后 {landed} 仍在水中。");
                    Assert.That(MapCollision.IsReachable(landed, 0.32f, true), Is.True, $"水域掉落 {raw} 挤出后 {landed} 不可达。");
                }

                // 正常干燥可达落点保持原位
                Vector2 drySpot = PickupItem.ResolveDropPosition(bridgePlayer, bridgePlayer, 0.32f, waterMap);
                Assert.That(Vector2.Distance(drySpot, bridgePlayer), Is.LessThan(0.001f));

                var plazaMap = JsonUtility.FromJson<MapData>(plazaAsset.text);
                MapCollision.Rebuild(plazaMap, MapCollision.DefaultReachRadius);

                Vector2 frontPlayer = new Vector2(2f, 8.5f);
                Vector2 bushDrop = new Vector2(3.71f, 12.64f);
                Vector2 ejected = PickupItem.ResolveDropPosition(bushDrop, frontPlayer, 0.32f, plazaMap);
                Assert.That(MapCollision.IsReachable(ejected, 0.32f, true), Is.True, $"花坛孤岛掉落 {bushDrop} 挤出后 {ejected} 不可达。");
                Assert.That(ejected.y, Is.LessThan(9.5f), $"花坛孤岛掉落应挤出到花坛南侧可达区，实际 {ejected}。");
            }
            finally
            {
                MapCollision.Clear();
            }
        }

        [Test]
        public void RC13_PortalVisual_LockedOnLoad_KeepsFullGateScale_AndCenteredLockIcon()
        {
            var go = new GameObject("TestPortal_SportsField");
            try
            {
                PortalVisual.Attach(go, 3, "sports_field");
                var visual = go.GetComponent<PortalVisual>();
                Assert.That(visual, Is.Not.Null);

                // 复现 MapManager.LoadMap 顺序：BuildPortals 后首帧立刻 ApplyLock(true)，不先跑 LateUpdate
                visual.ApplyLock(true);

                var gateTr = go.transform.Find("Gate");
                Assert.That(gateTr, Is.Not.Null);
                Assert.That(gateTr.localScale.x, Is.EqualTo(4f).Within(0.01f), "初始锁定传送门 Gate 宽度不应缩为 1×。");
                Assert.That(gateTr.localScale.y, Is.EqualTo(4f).Within(0.01f), "初始锁定传送门 Gate 高度不应缩为 1×。");

                var lockTr = go.transform.Find("Lock");
                Assert.That(lockTr, Is.Not.Null);
                Assert.That(lockTr.gameObject.activeSelf, Is.True);
                Assert.That(lockTr.localPosition.y, Is.InRange(-0.5f, 1.0f), "锁图标应居中叠在门体上，避免被顶部血条裁切。");

                var gateSr = gateTr.GetComponent<SpriteRenderer>();
                Assert.That(gateSr, Is.Not.Null);
                var grayShader = Resources.Load<Shader>("Shaders/SpriteGrayscale");
                if (grayShader != null)
                {
                    Assert.That(gateSr.sharedMaterial.shader.name, Is.EqualTo("Campus/SpriteGrayscale"));
                }

                // 解锁后隐藏锁图标并恢复非灰度材质
                visual.ApplyLock(false);
                Assert.That(lockTr.gameObject.activeSelf, Is.False);
                if (grayShader != null && gateSr.sharedMaterial != null)
                {
                    Assert.That(gateSr.sharedMaterial.shader.name, Is.Not.EqualTo("Campus/SpriteGrayscale"));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static List<string> FindDuplicateTopLevelJsonKeys(string json)
        {
            var seen = new HashSet<string>();
            var dups = new List<string>();
            int objDepth = 0;
            int arrDepth = 0;
            bool inString = false;
            int strStart = -1;

            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (inString)
                {
                    if (ch == '\\') { i++; continue; }
                    if (ch == '"')
                    {
                        string token = json.Substring(strStart, i - strStart);
                        inString = false;

                        if (objDepth == 1 && arrDepth == 0)
                        {
                            int j = i + 1;
                            while (j < json.Length && char.IsWhiteSpace(json[j])) j++;
                            if (j < json.Length && json[j] == ':')
                            {
                                if (!seen.Add(token) && !dups.Contains(token)) dups.Add(token);
                            }
                        }
                    }
                    continue;
                }

                switch (ch)
                {
                    case '"': inString = true; strStart = i + 1; break;
                    case '{': objDepth++; break;
                    case '}': objDepth--; break;
                    case '[': arrDepth++; break;
                    case ']': arrDepth--; break;
                }
            }

            return dups;
        }
    }

    /// <summary>
    /// 架构级根因回归测试（真实 PlayMode 集成验证）。
    /// </summary>
    [TestFixture]
    public class RootCause_PlayModeTests
    {
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private sealed class DummyEnemyAttachment : MonoBehaviour, IEnemyAttachment
        {
            public bool DespawnCallbackFired;
            public void OnEnemyDespawn() => DespawnCallbackFired = true;
        }

        [UnitySetUp]
        public IEnumerator SetUpPlayMode()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return new EnterPlayMode();
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDownPlayMode()
        {
            if (EditorApplication.isPlaying)
            {
                GamePause.Clear();
                yield return new ExitPlayMode();
            }
        }

        private static void DismissMenuAndPauseSpawner()
        {
            if (GameMenu.Instance != null)
            {
                typeof(GameMenu).GetMethod("CloseTitle", AnyInstance)?.Invoke(GameMenu.Instance, null);
            }

            var backdrop = UnityEngine.Object.FindAnyObjectByType<MenuBackdrop>();
            if (backdrop != null)
            {
                typeof(MenuBackdrop).GetMethod("HideAll", AnyInstance)?.Invoke(backdrop, null);
            }

            GamePause.Clear();
            EnemySpawner.Instance?.Pause();
            EnemySpawner.Instance?.ClearAll();

            if (RunDirector.Instance != null) RunDirector.Instance.enabled = false;
            if (WeaponController.Instance != null) WeaponController.Instance.enabled = false;
        }

        private static EnemyAI SpawnDummyEnemy(Vector2 pos, float hp = 500f)
        {
            var cfg = ScriptableObject.CreateInstance<EnemyConfig>();
            cfg.enemyId = "RC_Test_Enemy";
            cfg.displayName = "根因测试怪";
            cfg.maxHealth = hp;
            cfg.defense = 0f;
            cfg.moveSpeed = 0f;
            cfg.contactDamage = 0f;

            var enemy = EnemyAI.CreateEmpty(null);
            enemy.Spawn(cfg, pos, EnemySpawner.Instance);
            return enemy;
        }

        [UnityTest]
        public IEnumerator RC1_WeaponDamage_UnifiedPipeline_AppliesCritAndXp()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var player = PlayerController.Instance;
            Assert.That(player, Is.Not.Null);

            // 通过圣遗物 r09 与满暴击饰品把暴击率拉到 100%，验证 WeaponDamage 单一管线
            RelicState.Reset();
            var r09 = Array.Find(RelicState.All, r => r.id == "r09");
            RelicState.Acquire(r09);
            player.Trinkets.CritChanceFlat += 0.9f; // 确保 100% 暴击

            var weapon = ScriptableObject.CreateInstance<WeaponConfig>();
            weapon.weaponId = "RC_W_01";
            weapon.damageMultiplier = 1f;
            weapon.triggerFactor = 1f;

            var part = ScriptableObject.CreateInstance<WeaponPartConfig>();
            part.partId = "RC_P_XP";
            part.xpPerHit = 2f;

            var rt = new WeaponRuntime(weapon);
            rt.TryAddPart(part);

            var enemy = SpawnDummyEnemy(player.Position + new Vector2(2f, 0f), 1000f);
            int levelBefore = player.Level;
            float xpBefore = player.IntoLevel;
            float hpBefore = enemy.MaxHealth * enemy.HealthRatio;

            WeaponDamage.ApplyDirectHit(enemy, 100f, player.gameObject, enemy.Position, weapon, rt, Vector2.right);

            float hpAfter = enemy.MaxHealth * enemy.HealthRatio;
            float dealt = hpBefore - hpAfter;
            float expectedCritMul = player.CritMultiplier; // 1.5 + 0.3 = 1.8

            Assert.That(dealt, Is.GreaterThanOrEqualTo(100f * expectedCritMul - 1f),
                $"统一管线 WeaponDamage 应生效玩家暴击倍率 ({expectedCritMul}x)，实测伤害={dealt:0.##}");
            Assert.That(player.Level > levelBefore || player.IntoLevel >= xpBefore + 1.9f, Is.True,
                $"统一管线 WeaponDamage 应结算配件 XpPerHit 命中经验（before Lv.{levelBefore}/{xpBefore:0.#}, after Lv.{player.Level}/{player.IntoLevel:0.#}）。");

            rt.Dispose();
            enemy.Recycle();
            UnityEngine.Object.DestroyImmediate(weapon);
            UnityEngine.Object.DestroyImmediate(part);
        }

        [UnityTest]
        public IEnumerator RC2_EnemyAI_FireProjectiles_TravelsFullSkillRange_AndTracksActive()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var enemy = SpawnDummyEnemy(Vector2.zero, 500f);
            var skill = ScriptableObject.CreateInstance<SkillConfig>();
            skill.skillId = "RC_Skill_Range";
            skill.count = 1;
            skill.angle = 0f;
            skill.speed = 6f;
            skill.range = 12f;
            skill.color = Color.red;
            skill.projectileSize = 0.45f;

            EnemyProjectile.Active.Clear();
            var fireMethod = typeof(EnemyAI).GetMethod("FireProjectiles", AnyInstance);
            fireMethod.Invoke(enemy, new object[] { skill, Vector2.zero, Vector2.right, 10f });

            Assert.That(EnemyProjectile.Active.Count, Is.EqualTo(1),
                "发射的敌方子弹必须登记到 EnemyProjectile.Active。");

            var proj = EnemyProjectile.Active[0];
            float expectedTravel = proj.ActualSpeed * proj.LifeLeft;

            Assert.That(expectedTravel, Is.GreaterThanOrEqualTo(skill.range - 0.05f),
                $"EnemyAI.FireProjectiles 应经 LifetimeForRange 补偿 0.75 倍速以飞满 {skill.range}m，实测 {expectedTravel:0.##}m");

            proj.Recycle();
            Assert.That(EnemyProjectile.Active.Contains(proj), Is.False,
                "敌方子弹 Recycle() 后必须立即从 EnemyProjectile.Active 移除。");

            enemy.Recycle();
            UnityEngine.Object.DestroyImmediate(skill);
        }

        [UnityTest]
        public IEnumerator RC2_PlayerProjectile_ActiveList_TracksSpawnAndRecycle()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var weapon = ScriptableObject.CreateInstance<WeaponConfig>();
            weapon.weaponId = "RC_Bullet";
            weapon.projectileSpeed = 10f;
            weapon.range = 10f;

            var proj = Projectile.Launch(Vector2.zero, Vector2.right, weapon, 10f, PlayerController.Instance.gameObject);
            Assert.That(proj, Is.Not.Null);
            Assert.That(Projectile.Active.Contains(proj), Is.True, "玩家子弹 Launch 后应进入 Projectile.Active。");

            proj.Recycle();
            Assert.That(Projectile.Active.Contains(proj), Is.False, "玩家子弹 Recycle 后应立刻移出 Projectile.Active。");

            UnityEngine.Object.DestroyImmediate(weapon);
        }

        [UnityTest]
        public IEnumerator RC3_CustomIEnemyAttachment_AutoDespawnsWithoutHardcodedList()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var enemy = SpawnDummyEnemy(Vector2.zero, 500f);
            var rootAtt = enemy.gameObject.AddComponent<DummyEnemyAttachment>();

            var visualTr = typeof(EnemyAI).GetField("visual", AnyInstance)?.GetValue(enemy) as Transform;
            var childAtt = visualTr != null && visualTr != enemy.transform
                ? visualTr.gameObject.AddComponent<DummyEnemyAttachment>()
                : null;

            enemy.Recycle();

            Assert.That(rootAtt.DespawnCallbackFired, Is.True, "自定义 IEnemyAttachment 应在回池时收到 OnEnemyDespawn()。");
            if (childAtt != null)
            {
                Assert.That(childAtt.DespawnCallbackFired, Is.True, "挂在 Visual 子节点上的 IEnemyAttachment 也应收到回调。");
            }

            var remaining = enemy.GetComponentsInChildren<DummyEnemyAttachment>(true);
            Assert.That(remaining.Length, Is.EqualTo(0),
                "EnemyAI.OnDespawned 应同步移除所有未硬编码的 IEnemyAttachment，杜绝池化串台。");
        }

        [UnityTest]
        public IEnumerator RC5_RunLifecycle_ClearsTransientsOnMapSwitch_AndParentsMechanicsUnderBootstrap()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            // 1) 挂入一个自定义名字的临时危害体（故意不匹配任何历史字符串前缀）
            var customHazard = new GameObject("FutureBossLaser_NoPrefixMatch");
            RunLifecycle.AttachTransient(customHazard, false);
            Assert.That(customHazard.activeInHierarchy, Is.True);

            // 2) 切图到 water_hall：RunLifecycle.ClearTransients() 必须 O(1) 停用并销毁它
            var loadMap = typeof(MapManager).GetMethod("LoadMap", AnyInstance);
            loadMap.Invoke(MapManager.Instance, new object[] { "water_hall", null, true });

            Assert.That(customHazard.activeInHierarchy, Is.False,
                "切图后挂在 RunLifecycle.TransientRoot 下的任意临时物体必须立刻停用并销毁，不依赖名字前缀。");

            // EditMode EnterPlayMode 协程里 Object.Destroy 在玩家主循环帧末回收，等最多 5 帧确认真正销毁
            for (int f = 0; f < 5 && customHazard != null; f++) yield return null;
            Assert.That(customHazard == null, Is.True, "切图后旧临时危害体应被彻底销毁。");

            // 3) 验证原 DontDestroyOnLoad 单例现均归属于 GameBootstrap 子树，不再残留僵尸对象
            var boot = GameBootstrap.Instance;
            Assert.That(boot, Is.Not.Null);

            EndOverlay.ShowDeath("测试", 1f, 0);
            var endTr = boot.transform.Find("[EndOverlay]");
            Assert.That(endTr, Is.Not.Null, "EndOverlay 应挂在 GameBootstrap 下，而非 DontDestroyOnLoad 僵尸节点。");
            EndOverlay.Hide();
        }

        [UnityTest]
        public IEnumerator RC7_RelicState_R07DynamicThreshold_ConsistentAcrossAttackAndCooldown()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var player = PlayerController.Instance;
            Assert.That(player, Is.Not.Null);

            RelicState.Reset();
            var r07 = Array.Find(RelicState.All, r => r.id == "r07");
            RelicState.Acquire(r07);

            // 满血（>50%）：双加成同时生效
            Assert.That(RelicState.IsHighHealthBonusActive(player), Is.True);
            Assert.That(RelicState.EffectiveCooldownScale(player), Is.EqualTo(0.7f).Within(0.001f));
            Assert.That(RelicState.EffectiveWeaponDamagePct(player), Is.EqualTo(0.2f).Within(0.001f));

            // 压血到 <=50%：双加成同时关闭
            float dropTo = player.MaxHealth * 0.4f;
            typeof(PlayerController).GetField("health", AnyInstance)?.SetValue(player, dropTo);

            Assert.That(RelicState.IsHighHealthBonusActive(player), Is.False);
            Assert.That(RelicState.EffectiveCooldownScale(player), Is.EqualTo(1f).Within(0.001f));
            Assert.That(RelicState.EffectiveWeaponDamagePct(player), Is.EqualTo(0f).Within(0.001f));

            RelicState.Reset();
        }
    }
}
