using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 调试训练场：一个不刷波次、不结算的沙盒，用来看敌人和武器的表现。
    ///
    /// 设计原则：**不污染正常流程**
    ///   · 默认关闭，F2 开关；
    ///   · 开着时只做三件事：暂停刷怪、清场、给玩家无敌；
    ///   · 关掉后把刷怪恢复、把玩家无敌取消，和进训练场之前一样。
    ///
    /// 为什么用 OnGUI 而不是 uGUI：
    ///  调试面板只在开发期出现，用 OnGUI 一行就能改文字，
    ///  不用建 Canvas、不用管缩放，也不会影响正式 UI 的层级排序。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainingGround : MonoBehaviour
    {
        private static TrainingGround instance;

        /// <summary>训练场开着时为真：升级不再自动弹三选一，改成按 J 手动打开。</summary>
        public static bool SuppressAutoLevelUp { get; private set; }

        private EnemyConfig[] enemies;
        private WeaponConfig[] weapons;

        private int enemyIndex;
        private bool active;
        private GUIStyle style;
        private string lastAction = "";

        public static TrainingGround Create(Transform parent, EnemyConfig[] allEnemies, WeaponConfig[] allWeapons)
        {
            var go = new GameObject("[TrainingGround]");
            go.transform.SetParent(parent, false);

            var ground = go.AddComponent<TrainingGround>();
            ground.enemies = allEnemies;
            ground.weapons = allWeapons;
            instance = ground;

            return ground;
        }

        /// <summary>
        /// 作弊开关：只在编辑器 / Development Build 里打开。
        /// 正式发布的包按 F2 不会进训练场，也不会刷 100 只怪。
        /// </summary>
        public static bool CheatsEnabled
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return true;
#else
                return false;
#endif
            }
        }

        private void Update()
        {
            if (!CheatsEnabled) return;

            if (Input.GetKeyDown(KeyCode.F2)) Toggle();

            if (!active) return;

            var ctl = WeaponController.Instance;
            var player = PlayerController.Instance;

            // 1~7：按顺序把武器拉到 5 级（用来对比手感）
            for (int i = 0; i < 8 && weapons != null && i < weapons.Length; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    EquipAndMax(weapons[i]);
                }
            }

            // [ ]：切换要刷的敌人
            if (Input.GetKeyDown(KeyCode.LeftBracket)) CycleEnemy(-1);
            if (Input.GetKeyDown(KeyCode.RightBracket)) CycleEnemy(1);

            // 回车：在玩家前方 2.5 米刷一只当前敌人
            if (Input.GetKeyDown(KeyCode.Return))
            {
                SpawnCurrent();
            }

            if (Input.GetKeyDown(KeyCode.K)) ClearEnemies();
            if (Input.GetKeyDown(KeyCode.H) && player != null) player.Heal(9999f);
            if (Input.GetKeyDown(KeyCode.G) && player != null) player.Invincible = !player.Invincible;
            if (Input.GetKeyDown(KeyCode.L) && ctl != null) MaxAllWeapons();

            // J：手动弹出一次三选一（训练场里升级不会自动弹）
            if (Input.GetKeyDown(KeyCode.J)) TalentPanel.OpenManually();

            // O：一口气放 100 只随机怪
            if (Input.GetKeyDown(KeyCode.O)) SpawnBurst(100);

            // Y：一键拉到 15 级（相机视野到最大，用来截远景素材）
            if (Input.GetKeyDown(KeyCode.Y)) LevelTo15();

            // F4：一键"满配素材局" —— 四把武器 + 四元素核心 + 直接进操场 + 立刻刷 BOSS
            if (Input.GetKeyDown(KeyCode.F4)) StudioSetup();

            // F3：一键隐藏/恢复所有 UI（录 PV 素材用）
            if (Input.GetKeyDown(KeyCode.F3)) ToggleAllUi();

            // 训练台文字也跟着 F3 一起隐藏
            if (Input.GetKeyDown(KeyCode.F3)) showPanel = !showPanel;
        }

        /// <summary>一键升到 15 级：相机视野自动拉到最大（CameraZoomByLevel 的 MaxLevel）。</summary>
        /// <summary>训练场模式：所有传送门解锁（不管难度进度）。</summary>
        private static void UnlockAllPortals(bool unlock)
        {
            RunProgress.DebugUnlockAll = unlock;

            MapManager.Instance?.RefreshPortalLocks();

            Debug.Log(unlock ? "[训练场] 所有传送门已解锁" : "[训练场] 传送门恢复按难度锁定");
        }

        /// <summary>
        /// 录素材用的一键配置：
        ///   1) 装 4 把不同武器并拉满级
        ///   2) 装齐四种元素核心（火 / 冰 / 毒 / 电，绕过 3 核心上限）
        ///   3) 传送到操场
        ///   4) 解锁所有门 + 立刻刷操场 BOSS
        /// </summary>
        private void StudioSetup()
        {
            var boot = GameBootstrap.Instance;
            var ctl = WeaponController.Instance;
            var player = PlayerController.Instance;

            if (boot == null || ctl == null || player == null) return;

            // ── 武器：尽量覆盖四种武器类型 ──

            var types = boot.WeaponTypes;

            if (types != null)
            {
                for (int i = 0; i < types.Length && ctl.Count < 4; i++)
                {
                    var w = types[i];

                    if (w == null) continue;

                    EquipAndMax(w);
                }
            }

            // ── 元素核心：四种全给 ──
            var talents = player.Talents;

            if (talents != null)
            {
                talents.DebugGrantAllCores(
                    boot.TalentTree, boot.FireTalentTree, boot.PoisonTalentTree, boot.ElectricTalentTree);
            }

            // ── 去操场（落点用操场中心安全区，不借用旧图出生点）──
            var mgr = MapManager.Instance;

            if (mgr != null && mgr.CurrentMapId != "sports_field")
            {
                RunProgress.DebugUnlockAll = true;
                mgr.WarpTo("sports_field", Vector2.zero, "操场");
            }

            // ── 立刻刷 BOSS ──
            var director = RunDirector.Instance;

            if (director != null) director.DebugSpawnBossNow();

            MapManager.Instance?.ShowToast("素材模式：四武器 + 四元素 + 操场 BOSS", 3f, 40f);

            Debug.Log("[调试] F4 素材模式已就绪");
        }

        /// <summary>一键到 15 级：直接设等级（不弹三选一，避免多组奖励卡死），视野立即到最大。</summary>
        private static void LevelTo15()
        {
            var player = PlayerController.Instance;

            if (player == null) return;

            player.DebugSetLevel(15);

            MapManager.Instance?.ShowToast($"调试：Lv.{player.Level}（视野最大）", 2f);

            Debug.Log($"[调试] 等级设为 {player.Level}，相机视野已到最大。");
        }

        private static bool uiHidden;
        private bool showPanel = true;
        private static readonly System.Collections.Generic.List<Canvas> hiddenCanvases =
            new System.Collections.Generic.List<Canvas>();

        /// <summary>隐藏所有 Canvas（HUD/小地图/血条/提示），再按一次恢复。</summary>
        private static void ToggleAllUi()
        {
            uiHidden = !uiHidden;

            if (uiHidden)
            {
                hiddenCanvases.Clear();

                var all = Object.FindObjectsByType<Canvas>();

                for (int i = 0; i < all.Length; i++)
                {
                    var c = all[i];

                    if (c == null || !c.enabled) continue;
                    if (c.name.Contains("Training")) continue;    // 训练场面板留着
                    if (c.name.Contains("ViewCanvas")) continue;   // 像素渲染层：关了就黑屏
                    if (c.name.Contains("PixelPerfect")) continue;

                    hiddenCanvases.Add(c);
                    c.enabled = false;
                }

                Debug.Log($"[录制] 已隐藏 {hiddenCanvases.Count} 个 UI 层（F3 恢复）");
            }
            else
            {
                for (int i = 0; i < hiddenCanvases.Count; i++)
                {
                    if (hiddenCanvases[i] != null) hiddenCanvases[i].enabled = true;
                }

                hiddenCanvases.Clear();
                Debug.Log("[录制] UI 已恢复");
            }
        }

        public static bool IsActive => instance != null && instance.active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatic()
        {
            SuppressAutoLevelUp = false;
            uiHidden = false;
            hiddenCanvases.Clear();
            RunProgress.DebugUnlockAll = false;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
                SuppressAutoLevelUp = false;
                uiHidden = false;
                hiddenCanvases.Clear();
            }
        }

        private void Toggle()
        {
            active = !active;

            UnlockAllPortals(active);
            SuppressAutoLevelUp = active;

            var spawner = EnemySpawner.Instance;
            var player = PlayerController.Instance;

            if (active)
            {
                if (spawner != null) spawner.Pause();
                ClearEnemies();

                if (player != null) player.Invincible = true;

                lastAction = "训练场已开启";
            }
            else
            {
                if (spawner != null) spawner.Resume();
                ClearEnemies();

                if (player != null) player.Invincible = false;

                lastAction = "训练场已关闭";
            }

            Debug.Log("[训练场] " + lastAction);
        }

        private void CycleEnemy(int delta)
        {
            if (enemies == null || enemies.Length == 0) return;

            enemyIndex = (enemyIndex + delta + enemies.Length) % enemies.Length;

            lastAction = "当前敌人：" + NameOf(enemies[enemyIndex]);
        }

        private string NameOf(EnemyConfig cfg)
        {
            if (cfg == null) return "（空）";

            return cfg.displayName + " (" + cfg.enemyId + ")";
        }

        private void SpawnCurrent()
        {
            if (enemies == null || enemies.Length == 0) return;

            var player = PlayerController.Instance;

            if (player == null) return;

            var cfg = enemies[enemyIndex];

            if (cfg == null) return;

            Vector2 dir = Vector2.right;
            Vector2 at = player.Position + dir * 2.5f;

            var spawner = EnemySpawner.Instance;

            if (spawner != null)
            {
                spawner.SpawnById(cfg.enemyId, at);
                lastAction = "已生成：" + cfg.displayName;
            }
        }

        /// <summary>在玩家周围随机撒 N 只随机怪，用来测群攻武器和性能。</summary>
        private void SpawnBurst(int count)
        {
            var spawner = EnemySpawner.Instance;
            var player = PlayerController.Instance;

            if (spawner == null || player == null || enemies == null || enemies.Length == 0) return;

            int spawned = 0;

            for (int i = 0; i < count; i++)
            {
                var cfg = enemies[Random.Range(0, enemies.Length)];

                if (cfg == null) continue;

                float angle = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(3.5f, 9f);

                Vector2 at = player.Position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;

                if (spawner.SpawnById(cfg.enemyId, at)) spawned++;
            }

            lastAction = "已撒出 " + spawned + " 只随机怪";
        }

        private void ClearEnemies()
        {
            var spawner = EnemySpawner.Instance;

            if (spawner != null) spawner.ClearAll();

            lastAction = "已清场";
        }

        private void EquipAndMax(WeaponConfig weapon)
        {
            var ctl = WeaponController.Instance;

            if (ctl == null || weapon == null) return;

            if (!ctl.Has(weapon)) ctl.Equip(weapon);

            for (int i = 0; i < WeaponController.MaxLevel; i++)
            {
                ctl.LevelUp(weapon);
            }

            lastAction = "装备并满级：" + weapon.displayName;
        }

        private void MaxAllWeapons()
        {
            var ctl = WeaponController.Instance;

            if (ctl == null || weapons == null) return;

            for (int i = 0; i < weapons.Length; i++)
            {
                EquipAndMax(weapons[i]);
            }

            lastAction = "全部武器满级";
        }

        private void OnGUI()
        {
            if (!showPanel) return;

            if (!active) return;

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label);
                style.font = UiFonts.Default;
                style.fontSize = 16;
                style.richText = true;
                style.padding = new RectOffset(10, 10, 8, 8);
            }
            else if (style.font == null)
            {
                style.font = UiFonts.Default;
            }

            string weaponLine = "";

            var ctl = WeaponController.Instance;

            if (ctl != null)
            {
                for (int i = 0; i < ctl.Weapons.Count; i++)
                {
                    var w = ctl.Weapons[i];

                    if (w != null && w.Source != null)
                    {
                        weaponLine += w.Source.displayName + " Lv" + w.Level + "  ";
                    }
                }
            }

            string text =
                "<b>训练场</b>（F2 关闭）\n" +
                "[ ] 切换敌人：" + (enemies != null && enemies.Length > 0 ? NameOf(enemies[enemyIndex]) : "无") + "\n" +
                "回车 生成 / K 清场 / H 回血 / G 无敌 / L 全武器满级\n" +
                "J 手动三选一 / O 一次 100 只随机怪\n" +
                "1~8 单独装备并满级：" + (weapons != null ? weapons.Length.ToString() : "0") + " 把\n" +
                "当前武器：" + weaponLine + "\n" +
                "存活敌人：" + EnemyAI.Active.Count + "\n" +
                lastAction;

            var rect = new Rect(16f, 120f, 620f, 170f);

            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);

            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 6f, rect.y + 4f, rect.width - 12f, rect.height - 8f), text, style);
        }
    }
}
