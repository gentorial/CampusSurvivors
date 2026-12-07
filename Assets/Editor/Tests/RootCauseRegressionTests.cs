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

        [Test]
        public void RC14_WeaponRuntime_OrbitParts_ScaleCooldownIntervalAndRange_AndGuardReplace()
        {
            var src = ScriptableObject.CreateInstance<WeaponConfig>();
            src.weaponId = "E_TEST";
            src.displayName = "测试环绕";
            src.type = WeaponType.Orbit;
            src.damageMultiplier = 1.6f;
            src.cooldown = 0f;
            src.damageInterval = 0.5f;
            src.range = 2f;
            src.orbitRadius = 3f;
            src.orbitHitRadius = 0.95f;
            src.orbitSpinSpeed = 240f;

            var pCdDown = ScriptableObject.CreateInstance<WeaponPartConfig>();
            pCdDown.partId = "t_cd_down";
            pCdDown.anyWeapon = true;
            pCdDown.modifiers = new[] { new PartModifier { stat = PartStat.CooldownPct, amount = -0.25f } };

            var pCdUp = ScriptableObject.CreateInstance<WeaponPartConfig>();
            pCdUp.partId = "t_cd_up";
            pCdUp.anyWeapon = true;
            pCdUp.modifiers = new[] { new PartModifier { stat = PartStat.CooldownPct, amount = 0.10f } };

            var pRange = ScriptableObject.CreateInstance<WeaponPartConfig>();
            pRange.partId = "t_range";
            pRange.anyWeapon = true;
            pRange.modifiers = new[] { new PartModifier { stat = PartStat.RangePct, amount = 0.40f } };

            var pInterval = ScriptableObject.CreateInstance<WeaponPartConfig>();
            pInterval.partId = "t_interval";
            pInterval.anyWeapon = true;
            pInterval.modifiers = new[] { new PartModifier { stat = PartStat.DamageIntervalPct, amount = -0.20f } };

            var pFixed = ScriptableObject.CreateInstance<WeaponPartConfig>();
            pFixed.partId = "t_fixed";
            pFixed.anyWeapon = true;
            pFixed.fixedCooldown = 0.25f;

            var pMeleeOnly = ScriptableObject.CreateInstance<WeaponPartConfig>();
            pMeleeOnly.partId = "t_melee_only";
            pMeleeOnly.anyWeapon = false;
            pMeleeOnly.weaponType = WeaponType.Melee;

            var rt = new WeaponRuntime(src);
            try
            {
                Assert.That(rt.CooldownModifierScale, Is.EqualTo(1f).Within(0.0001f));
                Assert.That(rt.DamageIntervalModifierScale, Is.EqualTo(1f).Within(0.0001f));
                Assert.That(rt.Effective.orbitRadius, Is.EqualTo(3f).Within(0.0001f));
                Assert.That(rt.Effective.orbitHitRadius, Is.EqualTo(0.95f).Within(0.0001f));

                Assert.That(rt.TryAddPart(pCdDown), Is.Null);
                Assert.That(rt.CooldownModifierScale, Is.EqualTo(0.75f).Within(0.0001f));

                Assert.That(rt.TryAddPart(pCdUp), Is.Null);
                Assert.That(rt.CooldownModifierScale, Is.EqualTo(0.85f).Within(0.0001f));

                Assert.That(rt.TryAddPart(pRange), Is.Null);
                Assert.That(rt.Effective.orbitRadius, Is.EqualTo(4.2f).Within(0.0001f));
                Assert.That(rt.Effective.orbitHitRadius, Is.EqualTo(0.95f * 1.2f).Within(0.0001f));

                Assert.That(rt.TryAddPart(pInterval), Is.Null);
                Assert.That(rt.DamageIntervalModifierScale, Is.EqualTo(0.80f).Within(0.0001f));

                // 替换守卫：拒绝不匹配类型与同武器重复配件
                rt.ReplacePart(0, pMeleeOnly);
                Assert.That(rt.Parts[0], Is.SameAs(pCdDown));

                rt.ReplacePart(0, pCdUp);
                Assert.That(rt.Parts[0], Is.SameAs(pCdDown));

                // 合法替换为 fixedCooldown=0.25（相对 damageInterval=0.5 → 0.5x）
                rt.ReplacePart(0, pFixed);
                Assert.That(rt.Parts[0], Is.SameAs(pFixed));
                Assert.That(rt.CooldownModifierScale, Is.EqualTo(0.50f).Within(0.0001f));
            }
            finally
            {
                rt.Dispose();
                UnityEngine.Object.DestroyImmediate(src);
                UnityEngine.Object.DestroyImmediate(pCdDown);
                UnityEngine.Object.DestroyImmediate(pCdUp);
                UnityEngine.Object.DestroyImmediate(pRange);
                UnityEngine.Object.DestroyImmediate(pInterval);
                UnityEngine.Object.DestroyImmediate(pFixed);
                UnityEngine.Object.DestroyImmediate(pMeleeOnly);
            }
        }

        [Test]
        public void RC15_EndlessMode_ScalingCurves_AreMonotonic_Bounded_AndResettable()
        {
            RunDirector.ResetStatic();

            try
            {
                // 非无尽模式所有倍率必须保持基线
                Assert.That(RunDirector.IsEndlessMode, Is.False);
                Assert.That(RunDirector.CurrentEndlessWave, Is.EqualTo(0));
                Assert.That(RunDirector.CurrentEndlessElapsed, Is.EqualTo(0f));
                Assert.That(RunDirector.EndlessHealthScale, Is.EqualTo(1f));
                Assert.That(RunDirector.EndlessDamageScale, Is.EqualTo(1f));
                Assert.That(RunDirector.EndlessSpawnRateScale, Is.EqualTo(1f));
                Assert.That(RunDirector.EndlessSpawnBatchSize, Is.EqualTo(1));
                Assert.That(RunDirector.EndlessMaxAliveBonus, Is.EqualTo(0));
                Assert.That(RunDirector.EndlessBossHealthScale("Enemy_F_BOSS_001", 140000f), Is.EqualTo(1f));

                Assert.That(RunDirector.ComputeEndlessHealthScale(0), Is.EqualTo(1f));
                Assert.That(RunDirector.ComputeEndlessDamageScale(0), Is.EqualTo(1f));
                Assert.That(RunDirector.ComputeEndlessSpawnRateScale(0), Is.EqualTo(1f));
                Assert.That(RunDirector.ComputeEndlessSpawnBatchSize(0), Is.EqualTo(1));
                Assert.That(RunDirector.ComputeEndlessMaxAliveBonus(0), Is.EqualTo(0));
                Assert.That(RunDirector.ComputeEndlessEliteWaveCount(0), Is.EqualTo(0));

                // 攻击力在无尽开局（第 1 波）绝不跳变，之后温和递增
                Assert.That(RunDirector.ComputeEndlessDamageScale(1), Is.EqualTo(1f).Within(0.0001f));
                Assert.That(RunDirector.ComputeEndlessDamageScale(2), Is.GreaterThan(1f));

                // 刷怪数量在无尽开局（第 1 波）提高，并在第 8 波统一触顶
                Assert.That(RunDirector.ComputeEndlessSpawnRateScale(1), Is.GreaterThanOrEqualTo(1.5f));
                Assert.That(RunDirector.ComputeEndlessSpawnBatchSize(1), Is.GreaterThanOrEqualTo(2));
                Assert.That(RunDirector.ComputeEndlessMaxAliveBonus(1), Is.GreaterThanOrEqualTo(35));

                // 全 6 图 BOSS 在无尽 0 秒即跳变至百万级，且随时间连续上涨
                for (int i = 0; i < MapCatalog.All.Length; i++)
                {
                    string bossId = MapCatalog.All[i].BossId;
                    double hp0 = RunDirector.ComputeEndlessBossTargetHealth(bossId, 5000d, 0f);
                    double hp30 = RunDirector.ComputeEndlessBossTargetHealth(bossId, 5000d, 30f);
                    double hp120 = RunDirector.ComputeEndlessBossTargetHealth(bossId, 5000d, 120f);
                    double hp300 = RunDirector.ComputeEndlessBossTargetHealth(bossId, 5000d, 300f);

                    Assert.That(hp0, Is.GreaterThanOrEqualTo(1_000_000d), $"{bossId} 无尽起始血量应达到百万级");
                    Assert.That(hp30, Is.GreaterThan(hp0));
                    Assert.That(hp120, Is.GreaterThan(hp30));
                    Assert.That(hp300, Is.GreaterThan(hp120));

                    double scale = RunDirector.ComputeEndlessBossHealthScale(bossId, 140000d, 120f);
                    Assert.That(140000d * scale, Is.EqualTo(RunDirector.ComputeEndlessBossTargetHealth(bossId, 140000d, 120f)).Within(0.01d));
                }

                Assert.That(RunDirector.ComputeEndlessBossTargetHealth("Enemy_F_BOSS_001", 140000d, 0f), Is.EqualTo(2_000_000d));
                Assert.That(RunDirector.FormatCompactHp(2_000_000d), Is.EqualTo("200.0万"));
                Assert.That(RunDirector.FormatCompactHp(125_000_000d), Is.EqualTo("1.25亿"));
                Assert.That(RunDirector.FormatCompactHp(3_500_000_000_000d), Is.EqualTo("3.50万亿"));
                Assert.That(RunDirector.FormatCompactHp(4500d), Is.EqualTo("4500"));

                // double 精度验证：万亿 / 千兆级血量扣 1 点伤害不会被舍入吞掉
                var precisionGo = new GameObject("DoubleHpEnemy");
                var precisionCfg = ScriptableObject.CreateInstance<EnemyConfig>();
                EnemyAI enemy = null;
                try
                {
                    precisionCfg.enemyId = "Enemy_Test_Double";
                    precisionCfg.maxHealth = 1000f;
                    enemy = precisionGo.AddComponent<EnemyAI>();
                    enemy.Spawn(precisionCfg, Vector2.zero, null);
                    enemy.ApplyHealthScale(1e12d); // 1e15 = 1000 万亿血量
                    Assert.That(enemy.MaxHealth, Is.EqualTo(1e15d));
                    double beforeHit = enemy.Health;
                    enemy.TakeElementalDamage(1f, null, ElementType.Poison);
                    Assert.That(beforeHit - enemy.Health, Is.EqualTo(1d).Within(0.001d), "double 血量在 1e15 下扣 1 点伤害不应被吞");
                }
                finally
                {
                    if (enemy != null) EnemyAI.Active.Remove(enemy);
                    UnityEngine.Object.DestroyImmediate(precisionGo);
                    UnityEngine.Object.DestroyImmediate(precisionCfg);
                }

                // 第 1~8 波出怪各项指标递增，第 8 波触顶后保持上限不变
                for (int w = 1; w <= RunDirector.EndlessSpawnCapWave; w++)
                {
                    Assert.That(RunDirector.ComputeEndlessHealthScale(w), Is.GreaterThan(RunDirector.ComputeEndlessHealthScale(w - 1)));
                    if (w >= 2)
                    {
                        Assert.That(RunDirector.ComputeEndlessDamageScale(w), Is.GreaterThan(RunDirector.ComputeEndlessDamageScale(w - 1)));
                    }
                    Assert.That(RunDirector.ComputeEndlessSpawnRateScale(w), Is.GreaterThan(RunDirector.ComputeEndlessSpawnRateScale(w - 1)));
                    Assert.That(RunDirector.ComputeEndlessSpawnBatchSize(w), Is.GreaterThanOrEqualTo(RunDirector.ComputeEndlessSpawnBatchSize(w - 1)));
                    Assert.That(RunDirector.ComputeEndlessMaxAliveBonus(w), Is.GreaterThan(RunDirector.ComputeEndlessMaxAliveBonus(w - 1)));
                    Assert.That(RunDirector.ComputeEndlessEliteWaveCount(w), Is.GreaterThan(RunDirector.ComputeEndlessEliteWaveCount(w - 1)));
                    Assert.That(RunDirector.ComputeEndlessEliteInterval(w), Is.LessThanOrEqualTo(RunDirector.ComputeEndlessEliteInterval(w - 1)));
                }

                // 超过出怪上限波次（W9+）：刷怪量锁定在上限，溢出额外放大血量与攻击力（含 BOSS）
                Assert.That(RunDirector.ComputeEndlessOverflowHealthScale(RunDirector.EndlessSpawnCapWave), Is.EqualTo(1f));
                Assert.That(RunDirector.ComputeEndlessOverflowDamageScale(RunDirector.EndlessSpawnCapWave), Is.EqualTo(1f));
                int overW = RunDirector.EndlessSpawnCapWave + 2;
                Assert.That(RunDirector.ComputeEndlessSpawnRateScale(overW), Is.EqualTo(RunDirector.EndlessMaxSpawnRateScale));
                Assert.That(RunDirector.ComputeEndlessSpawnBatchSize(overW), Is.EqualTo(RunDirector.EndlessMaxSpawnBatchSize));
                Assert.That(RunDirector.ComputeEndlessMaxAliveBonus(overW), Is.EqualTo(RunDirector.EndlessMaxAliveBonusCap));
                Assert.That(RunDirector.ComputeEndlessOverflowHealthScale(overW), Is.GreaterThan(1f));
                Assert.That(RunDirector.ComputeEndlessOverflowDamageScale(overW), Is.GreaterThan(1f));
                Assert.That(RunDirector.ComputeEndlessHealthScale(overW), Is.GreaterThan(Mathf.Pow(1.65f, overW)));
                Assert.That(RunDirector.ComputeEndlessDamageScale(overW), Is.GreaterThan(1f + 0.08f * (overW - 1)));
                Assert.That(
                    RunDirector.ComputeEndlessBossTargetHealth("Enemy_F_BOSS_001", 140000f, 300f, overW),
                    Is.GreaterThan(RunDirector.ComputeEndlessBossTargetHealth("Enemy_F_BOSS_001", 140000f, 300f, RunDirector.EndlessSpawnCapWave)));

                // 极端高波次/时长不溢出为 Infinity / NaN，且受安全上限约束
                double extremeHp = RunDirector.ComputeEndlessHealthScale(500);
                float extremeDmg = RunDirector.ComputeEndlessDamageScale(500);
                float extremeRate = RunDirector.ComputeEndlessSpawnRateScale(500);
                double extremeBossHp = RunDirector.ComputeEndlessBossTargetHealth("Enemy_F_BOSS_001", 140000d, 360000f, 500);
                Assert.That(double.IsFinite(extremeHp) && extremeHp <= RunDirector.EndlessMaxHealthScaleCap, Is.True);
                Assert.That(float.IsFinite(extremeDmg) && extremeDmg <= 50f, Is.True);
                Assert.That(float.IsFinite(extremeRate) && extremeRate <= RunDirector.EndlessMaxSpawnRateScale, Is.True);
                Assert.That(double.IsFinite(extremeBossHp) && extremeBossHp <= RunDirector.EndlessBossMaxHealthCap, Is.True);
                Assert.That(RunDirector.ComputeEndlessSpawnBatchSize(500), Is.EqualTo(RunDirector.EndlessMaxSpawnBatchSize));
                Assert.That(RunDirector.ComputeEndlessMaxAliveBonus(500), Is.EqualTo(RunDirector.EndlessMaxAliveBonusCap));
                Assert.That(RunDirector.ComputeEndlessEliteInterval(500), Is.EqualTo(4.0f).Within(0.0001f));
                Assert.That(RunDirector.ComputeEndlessEliteWaveCount(500), Is.EqualTo(36));

                // DamageInfo.IsEnvironment 默认 false，确保敌方伤害默认吃无尽倍率
                var defaultInfo = DamageInfo.Create(10f, null, Vector2.zero);
                Assert.That(defaultInfo.IsEnvironment, Is.False);

                // 未通关时调用 EnterEndlessMode 必须幂等忽略
                var host = new GameObject("TestDirectorHost");
                try
                {
                    var director = RunDirector.Create(null, host.transform);
                    director.EnterEndlessMode();
                    Assert.That(RunDirector.IsEndlessMode, Is.False);
                    Assert.That(director.Phase, Is.EqualTo(0));

                    // 模拟处于无尽第 3 波（120s）：机制提前召 BOSS 必须被拦截，且 ResetStatic 归零
                    typeof(RunDirector).GetProperty(nameof(RunDirector.IsEndlessMode), AnyStatic).SetValue(null, true);
                    typeof(RunDirector).GetProperty(nameof(RunDirector.CurrentEndlessWave), AnyStatic).SetValue(null, 3);
                    typeof(RunDirector).GetProperty(nameof(RunDirector.CurrentEndlessElapsed), AnyStatic).SetValue(null, 120f);
                    Assert.That(RunDirector.EndlessHealthScale, Is.EqualTo(RunDirector.ComputeEndlessHealthScale(3)).Within(0.0001f));
                    Assert.That(RunDirector.EndlessDamageScale, Is.EqualTo(RunDirector.ComputeEndlessDamageScale(3)).Within(0.0001f));
                    Assert.That(RunDirector.EndlessSpawnBatchSize, Is.EqualTo(RunDirector.ComputeEndlessSpawnBatchSize(3)));
                    Assert.That(RunDirector.EndlessBossHealthScale("Enemy_A_BOSS_001", 2160f) * 2160f,
                        Is.GreaterThan(1_000_000f));
                    Assert.That(RunDirector.SummonBossFromMechanic("sakura_avenue", Vector2.zero, null), Is.False);

                    RunDirector.ResetStatic();
                    Assert.That(RunDirector.IsEndlessMode, Is.False);
                    Assert.That(RunDirector.CurrentEndlessWave, Is.EqualTo(0));
                    Assert.That(RunDirector.CurrentEndlessElapsed, Is.EqualTo(0f));
                    Assert.That(RunDirector.EndlessHealthScale, Is.EqualTo(1f));
                    Assert.That(RunDirector.EndlessDamageScale, Is.EqualTo(1f));
                    Assert.That(RunDirector.EndlessSpawnBatchSize, Is.EqualTo(1));
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(host);
                }
            }
            finally
            {
                RunDirector.ResetStatic();
            }
        }

        [Test]
        public void RC16_EndlessLateGame_FourthCore_WeaponBreakthrough_InfiniteCards_XpAndTranscendence()
        {
            RunDirector.ResetStatic();
            RelicState.Reset();

            var frost = DefaultContent.CreateTalentTree();
            var fire = DefaultContent.CreateFireTalentTree();
            var poison = DefaultContent.CreatePoisonTalentTree();
            var electric = DefaultContent.CreateElectricTalentTree();
            var host = new GameObject("RC16Host");

            try
            {
                // 1) 常规模式上限：3 核心、武器 5 级、经验倍率 1×
                Assert.That(TalentState.EffectiveMaxCores, Is.EqualTo(3));
                Assert.That(WeaponController.EffectiveMaxLevel, Is.EqualTo(5));
                Assert.That(RunDirector.EndlessXpScale, Is.EqualTo(1f));
                Assert.That(RelicState.UnownedCount, Is.EqualTo(RelicState.All.Length));

                var talents = new TalentState(frost);
                Assert.That(talents.AddTree(fire), Is.True);
                Assert.That(talents.AddTree(poison), Is.True);
                Assert.That(talents.AddTree(electric), Is.False, "常规模式应拒绝第 4 核心。");

                // 2) 进入无尽后：解锁第 4 核心与武器突破 Lv.5+
                typeof(RunDirector).GetProperty(nameof(RunDirector.IsEndlessMode), AnyStatic).SetValue(null, true);
                typeof(RunDirector).GetProperty(nameof(RunDirector.CurrentEndlessWave), AnyStatic).SetValue(null, 4);

                Assert.That(TalentState.EffectiveMaxCores, Is.EqualTo(4));
                Assert.That(talents.AddTree(electric), Is.True, "无尽模式应允许解锁第 4 核心。");
                Assert.That(talents.Trees.Count, Is.EqualTo(4));

                Assert.That(WeaponController.EffectiveMaxLevel, Is.EqualTo(WeaponController.EndlessMaxLevel));
                Assert.That(WeaponController.DamageScaleOf(5), Is.EqualTo(1.48f).Within(0.0001f));
                Assert.That(WeaponController.DamageScaleOf(6), Is.EqualTo(1.48f * 1.18f).Within(0.001f));
                Assert.That(WeaponController.DamageScaleOf(12), Is.GreaterThan(WeaponController.DamageScaleOf(6)));
                Assert.That(float.IsFinite(WeaponController.DamageScaleOf(99)), Is.True);
                Assert.That(WeaponController.CooldownScaleOf(99), Is.EqualTo(0.45f).Within(0.0001f));

                // 3) 经验倍率随波次线性递增（+10%/波），第 10 波封顶 2×
                for (int w = 1; w <= 10; w++)
                {
                    Assert.That(RunDirector.ComputeEndlessXpScale(w), Is.GreaterThan(RunDirector.ComputeEndlessXpScale(w - 1)));
                }
                Assert.That(RunDirector.ComputeEndlessXpScale(10), Is.EqualTo(2.0f).Within(0.0001f));
                Assert.That(RunDirector.ComputeEndlessXpScale(500), Is.EqualTo(2.0f).Within(0.0001f));
                Assert.That(RunDirector.EndlessXpScale, Is.EqualTo(RunDirector.ComputeEndlessXpScale(4)).Within(0.0001f));

                // 4) 无限通用强化卡（含暴击满 100% 溢出转暴伤）与无尽超越叠加
                var pc = host.AddComponent<PlayerController>();
                var pool = new List<RewardOption>(8);
                var weights = new List<float>(8);
                RewardDraftService.BuildInfiniteStatOptions(pc, pool, weights);
                Assert.That(pool.Count, Is.EqualTo(6));
                Assert.That(weights.Count, Is.EqualTo(6));

                // 逐一验证火力超频、元素共振、致命聚焦、极速运转、生命扩容、护甲硬化生效
                pool[0].apply();
                pool[1].apply();
                pool[2].apply();
                pool[3].apply();
                pool[4].apply();
                pool[5].apply();
                Assert.That(pc.Trinkets.AttackPct, Is.EqualTo(0.12f).Within(0.0001f));
                Assert.That(pc.Trinkets.ElementalDamagePct, Is.EqualTo(0.15f).Within(0.0001f));
                Assert.That(pc.Trinkets.CritChanceFlat, Is.EqualTo(0.04f).Within(0.0001f));
                Assert.That(pc.Trinkets.CritDamageFlat, Is.EqualTo(0.20f).Within(0.0001f));
                Assert.That(pc.Trinkets.AttackSpeedPct, Is.EqualTo(0.12f).Within(0.0001f));
                Assert.That(pc.Trinkets.MaxHealthPct, Is.EqualTo(0.12f).Within(0.0001f));
                Assert.That(pc.Trinkets.FlatDefense, Is.EqualTo(6f).Within(0.0001f));

                // 暴击满 100% 后再次构建，致命聚焦应转为 +30% 暴伤
                pc.ApplyTrinket(TrinketStat.CritChance, 1f);
                pool.Clear();
                weights.Clear();
                RewardDraftService.BuildInfiniteStatOptions(pc, pool, weights);
                Assert.That(pool[2].effect, Does.Contain("+30%"));

                // 5) 圣遗物计数与无尽超越叠加 + 静态复位
                for (int i = 0; i < RelicState.All.Length; i++)
                {
                    RelicState.Acquire(RelicState.All[i]);
                }
                Assert.That(RelicState.UnownedCount, Is.EqualTo(0));

                float atkBefore = pc.Trinkets.AttackPct;
                float elemBefore = pc.Trinkets.ElementalDamagePct;
                float cdmgBefore = pc.Trinkets.CritDamageFlat;
                float hpBefore = pc.Trinkets.MaxHealthPct;
                Assert.That(RunDirector.ApplyEndlessTranscendence(pc), Is.True);
                Assert.That(RunDirector.CurrentEndlessTranscendence, Is.EqualTo(1));
                Assert.That(pc.Trinkets.AttackPct - atkBefore, Is.EqualTo(RunDirector.TranscendAttackPct).Within(0.0001f));
                Assert.That(pc.Trinkets.ElementalDamagePct - elemBefore, Is.EqualTo(RunDirector.TranscendElementalPct).Within(0.0001f));
                Assert.That(pc.Trinkets.CritDamageFlat - cdmgBefore, Is.EqualTo(RunDirector.TranscendCritDamage).Within(0.0001f));
                Assert.That(pc.Trinkets.MaxHealthPct - hpBefore, Is.EqualTo(RunDirector.TranscendMaxHealthPct).Within(0.0001f));

                // 6) 所有核心节点点满时，BuildCandidates 核心槽应自动填充无限强化卡而非空池
                int guard = 0;
                while (talents.PickableNodes().Count > 0 && guard++ < 500)
                {
                    var batch = talents.PickableNodes();
                    for (int i = 0; i < batch.Count; i++) talents.Invest(batch[i]);
                }
                Assert.That(talents.PickableNodes().Count, Is.EqualTo(0));
                var draft = new List<RewardOption>(3);
                RewardDraftService.BuildCandidates(talents, 80, draft, () => talents, null, null);
                Assert.That(draft.Count, Is.EqualTo(3));
                Assert.That(draft[0].title, Does.Contain("通用强化"));

                RunDirector.ResetStatic();
                Assert.That(RunDirector.CurrentEndlessTranscendence, Is.EqualTo(0));
                Assert.That(TalentState.EffectiveMaxCores, Is.EqualTo(3));
                Assert.That(WeaponController.EffectiveMaxLevel, Is.EqualTo(5));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                UnityEngine.Object.DestroyImmediate(frost);
                UnityEngine.Object.DestroyImmediate(fire);
                UnityEngine.Object.DestroyImmediate(poison);
                UnityEngine.Object.DestroyImmediate(electric);
                RelicState.Reset();
                RunDirector.ResetStatic();
            }
        }

        [Test]
        public void RC17_PhoenixNirvana_MultipliesIndependently_And_R07TriggersAbove40Pct()
        {
            RelicState.Reset();
            const BindingFlags anyInst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var host = new GameObject("RC17Host");

            try
            {
                var pc = host.AddComponent<PlayerController>();
                typeof(PlayerController).GetField("baseMaxHealth", anyInst).SetValue(pc, 100f);
                var compute = typeof(PlayerController).GetMethod("ComputeMaxHealth", anyInst);
                var phoenixObj = typeof(PlayerController).GetField("phoenix", anyInst).GetValue(pc);
                var phoenixBonusField = typeof(PhoenixState).GetField("healthPctBonus", anyInst);

                // 叠了 +100% 生命加成后：无涅槃为 200；满级涅槃 (+1.0) 独立乘算应为 400（锁 50% = 200 不倒扣）
                pc.ApplyTrinket(TrinketStat.MaxHealthPct, 1.0f);
                float withoutPhoenix = (float)compute.Invoke(pc, null);
                Assert.That(withoutPhoenix, Is.EqualTo(200f).Within(0.01f));

                phoenixBonusField.SetValue(phoenixObj, 1.0f);
                float withPhoenix = (float)compute.Invoke(pc, null);
                Assert.That(withPhoenix, Is.EqualTo(400f).Within(0.01f));
                Assert.That(withPhoenix * 0.5f, Is.EqualTo(withoutPhoenix).Within(0.01f));

                // 圣遗物 r07（肥宅快乐水）：>40% 生效，<=40% 关闭（兼容涅槃 40%~50% 区间）
                var r07 = Array.Find(RelicState.All, r => r.id == "r07");
                RelicState.Acquire(r07);

                typeof(PlayerController).GetField("maxHealth", anyInst).SetValue(pc, 400f);
                var healthField = typeof(PlayerController).GetField("health", anyInst);

                healthField.SetValue(pc, 200f); // 50%（涅槃满血）
                Assert.That(RelicState.IsHighHealthBonusActive(pc), Is.True);

                healthField.SetValue(pc, 164f); // 41%
                Assert.That(RelicState.IsHighHealthBonusActive(pc), Is.True);

                healthField.SetValue(pc, 160f); // 40% 边界（严格大于）
                Assert.That(RelicState.IsHighHealthBonusActive(pc), Is.False);

                healthField.SetValue(pc, 140f); // 35%
                Assert.That(RelicState.IsHighHealthBonusActive(pc), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                RelicState.Reset();
            }
        }

        [Test]
        public void RC18_VfxBudget_AutoEndlessReduced_Throttling_And_HardCaps()
        {
            RunDirector.ResetStatic();
            FxKit.ResetQualityPreference();
            Vfx.ResetThrottle();

            var spawned = new List<SpriteTweenFx>(32);

            try
            {
                // 1) 默认常规完整，进入无尽自动降载为精简；手动切换后尊重用户选择
                Assert.That(FxKit.EffectiveQuality, Is.EqualTo(VfxQuality.Full));
                Assert.That(FxKit.IsAutoReducedInEndless, Is.False);

                typeof(RunDirector).GetProperty(nameof(RunDirector.IsEndlessMode), AnyStatic).SetValue(null, true);
                Assert.That(FxKit.EffectiveQuality, Is.EqualTo(VfxQuality.Reduced));
                Assert.That(FxKit.IsAutoReducedInEndless, Is.True);

                Assert.That(FxKit.CycleQuality(), Is.EqualTo(VfxQuality.Minimal));
                Assert.That(FxKit.EffectiveQuality, Is.EqualTo(VfxQuality.Minimal));
                Assert.That(FxKit.CycleQuality(), Is.EqualTo(VfxQuality.Full));
                Assert.That(FxKit.EffectiveQuality, Is.EqualTo(VfxQuality.Full));
                Assert.That(FxKit.IsAutoReducedInEndless, Is.False);

                // 2) 圆环透明度随密度衰减，极简为 0；火花随负载衰减，极简或 >=0.80 归零
                float aLow = FxKit.ComputeGroundRingAlphaScale(VfxQuality.Full, 0, 28);
                float aHigh = FxKit.ComputeGroundRingAlphaScale(VfxQuality.Full, 28, 28);
                Assert.That(aHigh, Is.LessThan(aLow));
                Assert.That(FxKit.ComputeGroundRingAlphaScale(VfxQuality.Minimal, 0, 4), Is.EqualTo(0f));

                Assert.That(FxKit.ScaleSparkCount(10, VfxQuality.Full, 0f), Is.EqualTo(10));
                Assert.That(FxKit.ScaleSparkCount(10, VfxQuality.Reduced, 0f), Is.LessThanOrEqualTo(4));
                Assert.That(FxKit.ScaleSparkCount(10, VfxQuality.Full, 0.85f), Is.EqualTo(0));
                Assert.That(FxKit.ScaleSparkCount(10, VfxQuality.Minimal, 0f), Is.EqualTo(0));

                // 3) 时空节流：同通道冷却 + 同 1.5m 格合并 + 远距离放行 + 极简拦截
                FxKit.SetQuality(VfxQuality.Full);
                Assert.That(Vfx.TryClaimSlot(Vfx.ThrottleChannel.FireBurst, new Vector2(0.2f, 0.2f), 10.00f, 0.05f, 0.10f), Is.True);
                Assert.That(Vfx.TryClaimSlot(Vfx.ThrottleChannel.FireBurst, new Vector2(5.0f, 5.0f), 10.02f, 0.05f, 0.10f), Is.False, "全局最短间隔内应节流");
                Assert.That(Vfx.TryClaimSlot(Vfx.ThrottleChannel.FireBurst, new Vector2(0.4f, 0.4f), 10.08f, 0.05f, 0.10f), Is.False, "同 1.5m 空间格窗口内应合并");
                Assert.That(Vfx.TryClaimSlot(Vfx.ThrottleChannel.FireBurst, new Vector2(5.0f, 5.0f), 10.08f, 0.05f, 0.10f), Is.True, "超过最短间隔且不同格应放行");
                Assert.That(Vfx.TryClaimSlot(Vfx.ThrottleChannel.FireBurst, new Vector2(0.4f, 0.4f), 10.20f, 0.05f, 0.10f), Is.True, "超过空间合并窗口应再次放行");

                FxKit.SetQuality(VfxQuality.Minimal);
                Assert.That(Vfx.TryClaimSlot(Vfx.ThrottleChannel.FireBurst, new Vector2(9f, 9f), 20.0f, 0.05f, 0.10f), Is.False);

                // 4) 圆环硬上限保护非关键特效，但关键 BOSS 预警环仍放行；swap-remove 精确归零
                FxKit.SetQuality(VfxQuality.Reduced); // MaxActiveRings = 12
                var sprite = SpriteFactory.Ring;
                int before = SpriteTweenFx.ActiveCount;
                for (int i = 0; i < 20; i++)
                {
                    var fx = SpriteTweenFx.Spawn(Vector2.zero, sprite, Color.white, Color.clear, 1f, 2f, 1f,
                        sortingOrder: FxKit.GroundRingOrder, critical: false, isRing: true);
                    if (fx != null) spawned.Add(fx);
                }
                Assert.That(spawned.Count, Is.EqualTo(FxKit.MaxActiveRings));
                Assert.That(SpriteTweenFx.ActiveRingCount, Is.EqualTo(FxKit.MaxActiveRings));

                var bossRing = SpriteTweenFx.Spawn(Vector2.zero, sprite, Color.red, Color.clear, 2f, 4f, 1f,
                    sortingOrder: FxKit.CriticalRingOrder, critical: true, isRing: true);
                Assert.That(bossRing, Is.Not.Null, "关键 BOSS 预警环不应被非关键圆环上限拦截");
                spawned.Add(bossRing);

                // 交错回收验证 O(1) swap-remove 索引一致性
                for (int i = 0; i < spawned.Count; i += 2) spawned[i].Recycle();
                for (int i = 1; i < spawned.Count; i += 2) spawned[i].Recycle();
                spawned.Clear();
                Assert.That(SpriteTweenFx.ActiveCount, Is.EqualTo(before));
                Assert.That(SpriteTweenFx.ActiveRingCount, Is.EqualTo(0));
            }
            finally
            {
                for (int i = 0; i < spawned.Count; i++)
                {
                    if (spawned[i] != null) spawned[i].Recycle();
                }
                var trField = typeof(RunLifecycle).GetField("transientRoot", AnyStatic);
                var tr = trField != null ? trField.GetValue(null) as Transform : null;
                if (tr != null)
                {
                    trField.SetValue(null, null);
                    UnityEngine.Object.DestroyImmediate(tr.gameObject);
                }
                FxKit.ResetQualityPreference();
                Vfx.ResetThrottle();
                RunDirector.ResetStatic();
            }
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
            double hpBefore = enemy.Health;

            WeaponDamage.ApplyDirectHit(enemy, 100f, player.gameObject, enemy.Position, weapon, rt, Vector2.right);

            double hpAfter = enemy.Health;
            double dealt = hpBefore - hpAfter;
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

            // 满血（>40%）：双加成同时生效
            Assert.That(RelicState.IsHighHealthBonusActive(player), Is.True);
            Assert.That(RelicState.EffectiveCooldownScale(player), Is.EqualTo(0.7f).Within(0.001f));
            Assert.That(RelicState.EffectiveWeaponDamagePct(player), Is.EqualTo(0.2f).Within(0.001f));

            // 45%（高于 40%）：仍生效（兼容凤凰涅槃 40%~50% 区间）
            typeof(PlayerController).GetField("health", AnyInstance)?.SetValue(player, player.MaxHealth * 0.45f);
            Assert.That(RelicState.IsHighHealthBonusActive(player), Is.True);

            // 压血到 <=40%：双加成同时关闭
            float dropTo = player.MaxHealth * 0.35f;
            typeof(PlayerController).GetField("health", AnyInstance)?.SetValue(player, dropTo);

            Assert.That(RelicState.IsHighHealthBonusActive(player), Is.False);
            Assert.That(RelicState.EffectiveCooldownScale(player), Is.EqualTo(1f).Within(0.001f));
            Assert.That(RelicState.EffectiveWeaponDamagePct(player), Is.EqualTo(0f).Within(0.001f));

            RelicState.Reset();
        }

        [UnityTest]
        public IEnumerator RC8_OrbitWeapon_CooldownRelicAndRangeParts_ScaleDpsAndVisual()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            RelicState.Reset();
            var player = PlayerController.Instance;
            var wc = WeaponController.Instance;
            var allWeapons = DefaultContent.CreateWeapons();
            var allParts = DefaultContent.CreateWeaponParts();

            var orbitCfg = Array.Find(allWeapons, w => w.weaponId == "E_02");
            var cdFastPart = Array.Find(allParts, p => p.partId == "parts_B_0_021");   // CD -25%
            var cdSlowPart = Array.Find(allParts, p => p.partId == "parts_C_0_006");   // CD +10%, DMG +20%
            var rangePart = ScriptableObject.CreateInstance<WeaponPartConfig>();
            rangePart.partId = "test_orbit_range";
            rangePart.anyWeapon = true;
            rangePart.modifiers = new[] { new PartModifier { stat = PartStat.RangePct, amount = 0.50f } };

            var targetCfg = ScriptableObject.CreateInstance<EnemyConfig>();
            targetCfg.enemyId = "OrbitScaleDummy";
            targetCfg.maxHealth = 10000f;

            // 固定无暴击，避免随机暴击干扰精确倍率断言
            var boot = GameBootstrap.Instance;
            float savedCrit = boot.Config.playerCritChance;
            boot.Config.playerCritChance = 0f;

            EnemyAI eBase = null;
            EnemyAI eFast = null;
            try
            {
                wc.Equip(orbitCfg);
                var rt = wc.GetRuntime(orbitCfg);
                var orbit = OrbitWeapon.Ensure(rt, rt.Effective);
                yield return null;

                float baseScale = orbit.transform.localScale.x;
                var tickDmg = typeof(OrbitWeapon).GetMethod("TickDamage", AnyInstance);

                eBase = EnemyAI.CreateEmpty(null);
                eBase.Spawn(targetCfg, (Vector2)orbit.transform.position, EnemySpawner.Instance);
                tickDmg.Invoke(orbit, new object[] { 1f });
                double dmgBase = 10000d - eBase.Health;

                Assert.That(wc.AddPart(orbitCfg, cdFastPart), Is.Null);
                float fastRate = WeaponController.ComputeOrbitRateScale(player, rt);
                Assert.That(fastRate, Is.EqualTo(1f / 0.75f).Within(0.001f));

                eFast = EnemyAI.CreateEmpty(null);
                eFast.Spawn(targetCfg, (Vector2)orbit.transform.position, EnemySpawner.Instance);
                tickDmg.Invoke(orbit, new object[] { 1f });
                double dmgFast = 10000d - eFast.Health;
                Assert.That(dmgFast, Is.EqualTo(dmgBase / 0.75f).Within(0.15f),
                    $"环绕武器装备轻量化外壳(-25% CD)后单跳伤害应按 1/0.75 放大：base={dmgBase:0.###}, fast={dmgFast:0.###}");

                // 正向冷却惩罚（生锈的弹簧 +10% CD）必须拉低等效频率
                Assert.That(wc.AddPart(orbitCfg, cdSlowPart), Is.Null);
                Assert.That(WeaponController.ComputeOrbitRateScale(player, rt),
                    Is.EqualTo(1f / 0.85f).Within(0.001f));

                // 圣遗物 r03（早八闹钟，全武器冷却 -40%）应同步生效
                var r03 = Array.Find(RelicState.All, r => r.id == "r03");
                RelicState.Acquire(r03);
                Assert.That(WeaponController.ComputeOrbitRateScale(player, rt),
                    Is.EqualTo(1f / (0.85f * 0.6f)).Within(0.002f));

                // 范围配件应同步放大公转半径与视觉尺寸
                Assert.That(wc.AddPart(orbitCfg, rangePart), Is.Null);
                var updateMethod = typeof(OrbitWeapon).GetMethod("Update", AnyInstance);
                updateMethod.Invoke(orbit, null);
                float dist = Vector2.Distance((Vector2)orbit.transform.position, player.Position);
                Assert.That(dist, Is.EqualTo(orbitCfg.orbitRadius * 1.5f).Within(0.05f));
                Assert.That(orbit.transform.localScale.x, Is.GreaterThan(baseScale * 1.15f));
            }
            finally
            {
                boot.Config.playerCritChance = savedCrit;
                RelicState.Reset();
                if (eBase != null) eBase.Recycle();
                if (eFast != null) eFast.Recycle();
                UnityEngine.Object.Destroy(rangePart);
                UnityEngine.Object.Destroy(targetCfg);
                foreach (var w in allWeapons) UnityEngine.Object.Destroy(w);
                foreach (var p in allParts) UnityEngine.Object.Destroy(p);
            }
        }

        [UnityTest]
        public IEnumerator RC9_FullSlotPartReplacement_SupportsCrossWeaponDuplicates_AndTwoStepPanel()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var wc = WeaponController.Instance;
            var panel = PartAssignPanel.Instance;
            Assert.That(panel, Is.Not.Null);

            var allWeapons = DefaultContent.CreateWeapons();
            var allParts = DefaultContent.CreateWeaponParts();
            var universal = Array.FindAll(allParts, p => p != null && p.anyWeapon);
            Assert.That(universal.Length, Is.GreaterThanOrEqualTo(7));

            var primary = wc.Weapons[0].Source;
            var rtPrimary = wc.Weapons[0];
            var secondary = Array.Find(allWeapons, w => w.weaponId == "B_01");

            int changedEvents = 0;
            Action onChanged = () => changedEvents++;
            GameEvents.WeaponsChanged += onChanged;

            try
            {
                for (int i = 0; i < WeaponRuntime.MaxParts; i++)
                {
                    Assert.That(wc.AddPart(primary, universal[i]), Is.Null);
                }

                Assert.That(rtPrimary.HasFreePartSlot, Is.False);

                var part5 = universal[5];
                var part6 = universal[6];

                // 满槽后仍可进入候选，但自动安装不会静默覆盖
                Assert.That(wc.CanAcquire(part5), Is.True);
                Assert.That(wc.HasFreeReceiver(part5), Is.False);
                Assert.That(wc.FindReceiverFor(part5), Is.Null);
                Assert.That(wc.AddPart(part5), Is.Not.Null);

                var fullOption = RewardDraftService.MakePartOption(part5, null);
                Assert.That(fullOption.comment, Does.Contain("替换"));

                // 单把满槽武器：直接打开替换槽位页
                WeaponConfig pickedWeapon = null;
                int pickedSlot = -99;
                PartAssignPanel.Request(part5, wc.FindReceivers(part5), (w, idx) =>
                {
                    pickedWeapon = w;
                    pickedSlot = idx;
                });

                Assert.That(panel.IsOpen, Is.True);
                Assert.That(UiModalStack.IsAnySubModalOpen, Is.True);

                var backMethod = typeof(PartAssignPanel).GetMethod("HandleBackOrCancel", AnyInstance);
                var selectWeaponMethod = typeof(PartAssignPanel).GetMethod("SelectSlot", AnyInstance);
                var selectReplaceMethod = typeof(PartAssignPanel).GetMethod("SelectReplaceSlot", AnyInstance);
                var openedAtFrameField = typeof(PartAssignPanel).GetField("openedAtFrame", AnyInstance);
                Assert.That(openedAtFrameField, Is.Not.Null);

                // 直接替换页取消 → 返回 (null, -1)
                backMethod.Invoke(panel, null);
                Assert.That(panel.IsOpen, Is.False);
                Assert.That(pickedWeapon, Is.Null);
                Assert.That(pickedSlot, Is.EqualTo(-1));

                // 再次打开：同帧按键必须被吞帧守卫拦住
                PartAssignPanel.Request(part5, wc.FindReceivers(part5), (w, idx) =>
                {
                    pickedWeapon = w;
                    pickedSlot = idx;
                });
                selectReplaceMethod.Invoke(panel, new object[] { 2 });
                Assert.That(panel.IsOpen, Is.True, "打开同帧不应误触发替换槽位。");

                // 跨帧后选择替换槽位 2
                openedAtFrameField.SetValue(panel, Time.frameCount - 1);
                selectReplaceMethod.Invoke(panel, new object[] { 2 });

                Assert.That(panel.IsOpen, Is.False);
                Assert.That(pickedWeapon, Is.SameAs(primary));
                Assert.That(pickedSlot, Is.EqualTo(2));

                int beforeEvents = changedEvents;
                Assert.That(wc.ReplacePart(primary, 2, part5), Is.Null);
                Assert.That(rtPrimary.PartCount, Is.EqualTo(WeaponRuntime.MaxParts));
                Assert.That(rtPrimary.Parts[2], Is.SameAs(part5));
                Assert.That(changedEvents, Is.GreaterThan(beforeEvents));

                // 同武器同名不可重复替换
                var slot0Before = rtPrimary.Parts[0];
                Assert.That(wc.ReplacePart(primary, 0, part5), Is.Not.Null);
                Assert.That(rtPrimary.Parts[0], Is.SameAs(slot0Before));

                // 跨武器重复装备：第 2 把武器仍可接收 part5
                Assert.That(wc.Equip(secondary), Is.True);
                var dupReceivers = wc.FindReceivers(part5);
                Assert.That(dupReceivers.Count, Is.EqualTo(1));
                Assert.That(dupReceivers[0].Source, Is.SameAs(secondary));

                // 混合场景（1 满 + 1 空）：先选武器 → 点满槽进替换页 → 返回武器页 → 点空槽直接装
                var mixedReceivers = wc.FindReceivers(part6);
                Assert.That(mixedReceivers.Count, Is.EqualTo(2));
                var mixedOption = RewardDraftService.MakePartOption(part6, null);
                Assert.That(mixedOption.comment, Does.Contain("替换"));

                pickedWeapon = null;
                pickedSlot = -99;
                PartAssignPanel.Request(part6, mixedReceivers, (w, idx) =>
                {
                    pickedWeapon = w;
                    pickedSlot = idx;
                });

                openedAtFrameField.SetValue(panel, Time.frameCount - 1);
                selectWeaponMethod.Invoke(panel, new object[] { 0 });
                Assert.That(panel.IsOpen, Is.True);
                Assert.That(UiModalStack.IsAnySubModalOpen, Is.True);

                // 进入替换页的同帧也应重置 openedAtFrame 防止连按误替换
                Assert.That((int)openedAtFrameField.GetValue(panel), Is.EqualTo(Time.frameCount));
                selectReplaceMethod.Invoke(panel, new object[] { 0 });
                Assert.That(panel.IsOpen, Is.True);

                backMethod.Invoke(panel, null);
                Assert.That(panel.IsOpen, Is.True);

                openedAtFrameField.SetValue(panel, Time.frameCount - 1);
                selectWeaponMethod.Invoke(panel, new object[] { 1 });
                Assert.That(panel.IsOpen, Is.False);
                Assert.That(pickedWeapon, Is.SameAs(secondary));
                Assert.That(pickedSlot, Is.EqualTo(-1));
            }
            finally
            {
                GameEvents.WeaponsChanged -= onChanged;
                foreach (var w in allWeapons) UnityEngine.Object.Destroy(w);
                foreach (var p in allParts) UnityEngine.Object.Destroy(p);
            }
        }

        [UnityTest]
        public IEnumerator RC10_WaterCupPitcher_DirectImpact_ScaldingSlowDot_PlayerHaste_AndPoolReset()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            RelicState.Reset();
            GroundZone.RecycleAllActive();
            WaterCupLob.ClearAll();

            var player = PlayerController.Instance;
            var wc = WeaponController.Instance;
            var boot = GameBootstrap.Instance;
            float savedCrit = boot.Config.playerCritChance;
            boot.Config.playerCritChance = 0f;

            var allWeapons = DefaultContent.CreateWeapons();
            var allParts = DefaultContent.CreateWeaponParts();
            var cupCfg = Array.Find(allWeapons, w => w.weaponId == "D_02");
            var doublePart = Array.Find(allParts, p => p.partId == "parts_C_D_007"); // Ground 数量+1

            var enemyCfg = ScriptableObject.CreateInstance<EnemyConfig>();
            enemyCfg.enemyId = "CupDummy";
            enemyCfg.maxHealth = 10000f;

            EnemyAI innerEnemy = null;
            EnemyAI outerEnemy = null;

            try
            {
                Assert.That(cupCfg, Is.Not.Null);
                Assert.That(cupCfg.displayName, Is.EqualTo("水杯投手"));
                Assert.That(cupCfg.type, Is.EqualTo(WeaponType.Ground));
                Assert.That(cupCfg.cardTier, Is.EqualTo(CardTier.Legendary));
                Assert.That(cupCfg.icon, Is.Not.Null, "D_02.png 应作为 Sprite 成功加载。");
                Assert.That(cupCfg.groundSprite, Is.Not.Null, "D_02_puddle.png 应作为 Sprite 成功加载。");

                Assert.That(wc.Equip(cupCfg), Is.True);
                var rt = wc.GetRuntime(cupCfg);
                float baseMove = player.CurrentMoveSpeed;
                float expectedImpact = WeaponDamage.ComputeBaseDamage(player, rt, rt.Effective);

                Vector2 land = player.Position;
                innerEnemy = EnemyAI.CreateEmpty(null);
                innerEnemy.Spawn(enemyCfg, land + new Vector2(0.5f, 0f), EnemySpawner.Instance);

                // 外圈敌人：超出砸地直伤半径 (2.8 * 0.6 = 1.68m)，但位于水渍半径 (2.8m) 内
                outerEnemy = EnemyAI.CreateEmpty(null);
                outerEnemy.Spawn(enemyCfg, land + new Vector2(2.3f, 0f), EnemySpawner.Instance);

                var lob = WaterCupLob.Spawn(
                    player.Position, land, cupCfg.projectileSprite, cupCfg.groundSprite,
                    expectedImpact, rt.Effective.SafeRange, rt.Effective.duration, rt.Effective.damageInterval,
                    player.gameObject, rt.Effective, rt);
                lob.Impact();

                // 砸地瞬间：内圈吃到直伤，外圈未吃直伤
                double innerAfterImpact = 10000d - innerEnemy.Health;
                double outerAfterImpact = 10000d - outerEnemy.Health;
                Assert.That(innerAfterImpact, Is.EqualTo(expectedImpact).Within(0.2f),
                    "砸地直伤半径内敌人应受到一段直接伤害。");
                Assert.That(outerAfterImpact, Is.EqualTo(0f).Within(0.01f),
                    "仅在水渍外圈的敌人不应吃到砸地直伤。");

                // 驱动水渍首帧判定（immediateTick=true 应立刻跳出第一下火焰 DoT + 60% 减速 + 玩家 +60% 加速）
                var activeField = typeof(GroundZone).GetField("Active", BindingFlags.Static | BindingFlags.NonPublic);
                var activeZones = (List<GroundZone>)activeField.GetValue(null);
                Assert.That(activeZones.Count, Is.EqualTo(1));

                var affectMethod = typeof(GroundZone).GetMethod("AffectTargets", AnyInstance);
                affectMethod.Invoke(activeZones[0], new object[] { 0.02f, Time.time });

                float expectedTick = expectedImpact * WaterCupLob.PuddleTickRatio;
                Assert.That((10000f - innerEnemy.Health) - innerAfterImpact, Is.EqualTo(expectedTick).Within(0.2f));
                Assert.That(10000f - outerEnemy.Health, Is.EqualTo(expectedTick).Within(0.2f));
                Assert.That(innerEnemy.Status.ActiveExtraSlow(Time.time), Is.EqualTo(WaterCupLob.EnemySlow).Within(0.001f));
                Assert.That(outerEnemy.Status.ActiveExtraSlow(Time.time), Is.EqualTo(WaterCupLob.EnemySlow).Within(0.001f));
                Assert.That(player.ActiveMoveSpeedBoost, Is.EqualTo(WaterCupLob.PlayerHaste).Within(0.001f));
                Assert.That(player.CurrentMoveSpeed, Is.EqualTo(baseMove * (1f + WaterCupLob.PlayerHaste)).Within(0.05f));

                // 叠放第二滩水渍：减速与玩家加速取最大值，不叠加溢出
                var zone2 = GroundZone.SpawnScaldingWater(
                    land, 2.8f, 4f, expectedTick, 0.5f, WaterCupLob.EnemySlow, WaterCupLob.PlayerHaste,
                    player.gameObject, rt, cupCfg.groundSprite);
                affectMethod.Invoke(zone2, new object[] { 0.02f, Time.time });
                Assert.That(player.ActiveMoveSpeedBoost, Is.EqualTo(WaterCupLob.PlayerHaste).Within(0.001f));
                Assert.That(outerEnemy.Status.ActiveExtraSlow(Time.time), Is.EqualTo(WaterCupLob.EnemySlow).Within(0.001f));

                // 对象池回收复用为普通毒潭后，水渍的加速/减速/火焰属性必须完全复位
                GroundZone.RecycleAllActive();
                var reusedPoison = GroundZone.SpawnPoison(land, 1.25f, 2f, 5f, 0.5f, player.gameObject, null);
                float leakedHaste = (float)typeof(GroundZone).GetField("playerHasteAmount", AnyInstance).GetValue(reusedPoison);
                float leakedSlow = (float)typeof(GroundZone).GetField("slowAmount", AnyInstance).GetValue(reusedPoison);
                var dotElem = (ElementType)typeof(GroundZone).GetField("dotElement", AnyInstance).GetValue(reusedPoison);
                Assert.That(leakedHaste, Is.EqualTo(0f));
                Assert.That(leakedSlow, Is.EqualTo(0f));
                Assert.That(dotElem, Is.EqualTo(ElementType.Poison));
                GroundZone.RecycleAllActive();

                // 装备地面专属配件「双头墨水瓶」(count 1 -> 2)：开火应扇形投出 2 个不同落点的水杯
                Assert.That(wc.AddPart(cupCfg, doublePart), Is.Null);
                Assert.That(rt.Effective.count, Is.EqualTo(2));
                typeof(WeaponController).GetProperty("CurrentTarget", AnyInstance)?.SetValue(wc, innerEnemy);
                var fireGround = typeof(WeaponController).GetMethod("FireGround", AnyInstance);
                fireGround.Invoke(wc, new object[] { rt.Effective, expectedImpact, Vector2.right, rt });
                Assert.That(WaterCupLob.ActiveCount, Is.EqualTo(2));

                var lobs = (List<WaterCupLob>)typeof(WaterCupLob).GetField("active", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                Assert.That(Vector2.Distance(lobs[0].transform.position, lobs[1].transform.position), Is.GreaterThan(1f),
                    "多发水杯落点应按散射角错开。");
            }
            finally
            {
                WaterCupLob.ClearAll();
                GroundZone.RecycleAllActive();
                boot.Config.playerCritChance = savedCrit;
                RelicState.Reset();
                if (innerEnemy != null) innerEnemy.Recycle();
                if (outerEnemy != null) outerEnemy.Recycle();
                UnityEngine.Object.Destroy(enemyCfg);
                foreach (var w in allWeapons) UnityEngine.Object.Destroy(w);
                foreach (var p in allParts) UnityEngine.Object.Destroy(p);
            }
        }

        [UnityTest]
        public IEnumerator RC11_UniversalHighRarityParts_Ln2_CheatSheet_LugMirror_DeskReject()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            RelicState.Reset();
            var player = PlayerController.Instance;
            var wc = WeaponController.Instance;
            var boot = GameBootstrap.Instance;
            float savedCrit = boot.Config.playerCritChance;
            float savedCritMul = boot.Config.playerCritMultiplier;
            boot.Config.playerCritChance = 0f;
            boot.Config.playerCritMultiplier = 2.0f;

            var allWeapons = DefaultContent.CreateWeapons();
            var allParts = DefaultContent.CreateWeaponParts();

            var pLn2 = Array.Find(allParts, p => p.partId == "parts_A_0_024");
            var pCheat = Array.Find(allParts, p => p.partId == "parts_A_0_025");
            var pLug = Array.Find(allParts, p => p.partId == "parts_A_0_026");
            var pDesk = Array.Find(allParts, p => p.partId == "parts_S_0_027");
            var pJumper = Array.Find(allParts, p => p.partId == "parts_C_0_022"); // 跳线帽: 纯触发率
            var pOpener = Array.Find(allParts, p => p.partId == "parts_B_C_023"); // 瓶起子: 纯破甲率

            var melee = wc.Weapons[0].Source;
            var rtMelee = wc.Weapons[0];
            var orbitCfg = Array.Find(allWeapons, w => w.weaponId == "E_02");
            var cupCfg = Array.Find(allWeapons, w => w.weaponId == "D_02");

            var enemyCfg = ScriptableObject.CreateInstance<EnemyConfig>();
            enemyCfg.enemyId = "PartTestDummy";
            enemyCfg.maxHealth = 10000f;

            EnemyAI dummy = null;
            try
            {
                Assert.That(allParts.Length, Is.EqualTo(27));
                foreach (var p in new[] { pLn2, pCheat, pLug, pDesk })
                {
                    Assert.That(p, Is.Not.Null);
                    Assert.That(p.anyWeapon, Is.True);
                    Assert.That(p.icon, Is.Not.Null, $"{p.partId}.png 应作为 Sprite 成功加载。");
                    Assert.That(p.Fits(melee), Is.True);
                    Assert.That(p.Fits(orbitCfg), Is.True);
                    Assert.That(p.Fits(cupCfg), Is.True);
                }

                Assert.That(pLn2.rarity, Is.EqualTo(ShopRarity.Epic));
                Assert.That(pCheat.rarity, Is.EqualTo(ShopRarity.Epic));
                Assert.That(pLug.rarity, Is.EqualTo(ShopRarity.Epic));
                Assert.That(pDesk.rarity, Is.EqualTo(ShopRarity.Legendary));

                dummy = EnemyAI.CreateEmpty(null);
                dummy.Spawn(enemyCfg, player.Position + new Vector2(2f, 0f), EnemySpawner.Instance);

                // 1) 液氮瓶：触发率 +0.35；无状态 -15%；带元素异常 +35%（直伤与 DoT 均生效）
                float baseTrigger = melee.triggerFactor;
                Assert.That(wc.AddPart(melee, pLn2), Is.Null);
                Assert.That(rtMelee.Effective.triggerFactor, Is.EqualTo(baseTrigger + 0.35f).Within(0.001f));

                double hpBefore = dummy.Health;
                WeaponDamage.ApplyDirectHit(dummy, 100f, player.gameObject, dummy.Position, rtMelee.Effective, rtMelee, Vector2.right);
                Assert.That(hpBefore - dummy.Health, Is.EqualTo(85f).Within(0.1f));

                dummy.Status.PoisonStacks = 1;
                hpBefore = dummy.Health;
                WeaponDamage.ApplyDirectHit(dummy, 100f, player.gameObject, dummy.Position, rtMelee.Effective, rtMelee, Vector2.right);
                Assert.That(hpBefore - dummy.Health, Is.EqualTo(135f).Within(0.1f));

                hpBefore = dummy.Health;
                WeaponDamage.ApplyDotHit(dummy, 100f, player.gameObject, dummy.Position, ElementType.Fire, rtMelee);
                Assert.That(hpBefore - dummy.Health, Is.EqualTo(135f).Within(0.1f));
                dummy.Status.PoisonStacks = 0;

                // 2) 大抄：在环绕武器上按已装配件数成长，并同步放大 orbitRadius
                Assert.That(wc.Equip(orbitCfg), Is.True);
                var rtOrbit = wc.GetRuntime(orbitCfg);
                Assert.That(wc.AddPart(orbitCfg, pCheat), Is.Null);
                Assert.That(rtOrbit.Effective.damageMultiplier, Is.EqualTo(orbitCfg.damageMultiplier * 1.12f).Within(0.001f));
                Assert.That(rtOrbit.Effective.orbitRadius, Is.EqualTo(orbitCfg.orbitRadius * 1.06f).Within(0.001f));

                Assert.That(wc.AddPart(orbitCfg, pJumper), Is.Null);
                Assert.That(wc.AddPart(orbitCfg, pOpener), Is.Null);
                Assert.That(rtOrbit.Effective.damageMultiplier, Is.EqualTo(orbitCfg.damageMultiplier * 1.36f).Within(0.001f));
                Assert.That(rtOrbit.Effective.orbitRadius, Is.EqualTo(orbitCfg.orbitRadius * 1.18f).Within(0.001f));

                // 3) LUG 镜像源：每次命中叠 1 层缓存，上限 8 层（+40% 伤 / -28% CD），2.5s 过期，被替换立即清零
                Assert.That(wc.AddPart(orbitCfg, pLug), Is.Null);
                float baseOrbitDmg = WeaponDamage.ComputeBaseDamage(player, rtOrbit, rtOrbit.Effective);
                float baseOrbitRate = WeaponController.ComputeOrbitRateScale(player, rtOrbit);

                for (int i = 0; i < 10; i++)
                {
                    WeaponDamage.ApplyDirectHit(dummy, 10f, player.gameObject, dummy.Position, rtOrbit.Effective, rtOrbit, Vector2.right);
                }

                Assert.That(rtOrbit.ActiveHitStreakStacks(Time.time), Is.EqualTo(8));
                Assert.That(rtOrbit.ActiveHitStreakDamagePct(Time.time), Is.EqualTo(0.40f).Within(0.001f));
                Assert.That(rtOrbit.ActiveHitStreakCooldownScale(Time.time), Is.EqualTo(0.72f).Within(0.001f));
                Assert.That(WeaponDamage.ComputeBaseDamage(player, rtOrbit, rtOrbit.Effective),
                    Is.EqualTo(baseOrbitDmg * 1.40f).Within(0.05f));
                Assert.That(WeaponController.ComputeOrbitRateScale(player, rtOrbit),
                    Is.EqualTo(baseOrbitRate / 0.72f).Within(0.01f));
                Assert.That(rtOrbit.ActiveHitStreakStacks(Time.time + 2.6f), Is.EqualTo(0));

                // 替换掉 LUG 镜像源后缓存立刻归零
                Assert.That(wc.ReplacePart(orbitCfg, 3, pLn2), Is.Null);
                Assert.That(rtOrbit.ActiveHitStreakStacks(Time.time), Is.EqualTo(0));

                // 4) Desk Reject：+85% 伤 / +35% CD / +20% 暴击 / <=35% 血斩杀 +40%（直伤与 DoT）
                Assert.That(wc.Equip(cupCfg), Is.True);
                var rtCup = wc.GetRuntime(cupCfg);
                Assert.That(wc.AddPart(cupCfg, pDesk), Is.Null);
                Assert.That(rtCup.Effective.damageMultiplier, Is.EqualTo(cupCfg.damageMultiplier * 1.85f).Within(0.001f));
                Assert.That(rtCup.Effective.cooldown, Is.EqualTo(cupCfg.cooldown * 1.35f).Within(0.001f));
                Assert.That(rtCup.CritChanceBonus, Is.EqualTo(0.20f).Within(0.001f));

                // 高血量（>35%）不触发斩杀（先将暴伤置 1.0 避免 Desk Reject 自带 +20% 暴击造成测试随机抖动）
                boot.Config.playerCritMultiplier = 1.0f;
                hpBefore = dummy.Health;
                WeaponDamage.ApplyDirectHit(dummy, 100f, player.gameObject, dummy.Position, rtCup.Effective, rtCup, Vector2.right);
                Assert.That(hpBefore - dummy.Health, Is.EqualTo(100f).Within(0.1f));

                // 压血至 30%（<=35%）触发 +40% 斩杀（直伤 + DoT）
                typeof(EnemyAI).GetField("health", AnyInstance)?.SetValue(dummy, 3000f);
                WeaponDamage.ApplyDirectHit(dummy, 100f, player.gameObject, dummy.Position, rtCup.Effective, rtCup, Vector2.right);
                Assert.That(3000f - dummy.Health, Is.EqualTo(140f).Within(0.1f));

                hpBefore = dummy.Health;
                WeaponDamage.ApplyDotHit(dummy, 100f, player.gameObject, dummy.Position, ElementType.Fire, rtCup);
                Assert.That(hpBefore - dummy.Health, Is.EqualTo(140f).Within(0.1f));

                // 单武器 +20% 暴击率叠加到 80% 基础暴击 → 100% 必暴（×2.0）
                boot.Config.playerCritMultiplier = 2.0f;
                boot.Config.playerCritChance = 0.80f;
                hpBefore = dummy.Health;
                WeaponDamage.ApplyDirectHit(dummy, 100f, player.gameObject, dummy.Position, rtCup.Effective, rtCup, Vector2.right);
                Assert.That(hpBefore - dummy.Health, Is.EqualTo(280f).Within(0.2f));
            }
            finally
            {
                boot.Config.playerCritChance = savedCrit;
                boot.Config.playerCritMultiplier = savedCritMul;
                RelicState.Reset();
                if (dummy != null) dummy.Recycle();
                UnityEngine.Object.Destroy(enemyCfg);
                foreach (var w in allWeapons) UnityEngine.Object.Destroy(w);
                foreach (var p in allParts) UnityEngine.Object.Destroy(p);
            }
        }
    }
}
