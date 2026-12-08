using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools.SpeedrunBot
{
    /// <summary>
    /// PlayMode 主驱动器（纯 C#，通过 PlayerLoop 挂在 Update 阶段最前面、PlayerController.Update 之前执行）。
    /// 负责多局调度、分段遥测日志与 Markdown 报告生成。
    /// </summary>
    internal sealed class SpeedrunBotRunner
    {
        private sealed class RunSummary
        {
            public int RunIndex;
            public bool Cleared;
            public string Outcome;
            public long ClearMs;
            public double WallSeconds;
            public int Level;
            public int Kills;
            public float HpRatio;
            public string FinalMap;
            public string Weapons;
            public string Cores;
            public string Relics;
            public List<string> Splits = new List<string>();
        }

        private BotConfig cfg;
        private BotNavigation nav;
        private BotSteering steering;
        private BotBuildPolicy buildPolicy;

        private readonly List<RunSummary> results = new List<RunSummary>();
        private readonly HashSet<string> loggedBossSpawn = new HashSet<string>();
        private readonly HashSet<string> loggedBossKill = new HashSet<string>();
        private readonly List<string> currentSplits = new List<string>();

        private int currentRunIndex;
        private bool runStarted;
        private bool runFinished;
        private bool exiting;
        private bool vfxMinimized;
        private double runWallStart;
        private double lastHeartbeatSim;
        private int restartDelayFrames;
        private string lastMapId;
        private float mapEnterSimTime;
        private bool sawKtxP2;
        private bool sawKtxP3;

        public void Init(BotConfig config)
        {
            cfg = config;
            nav = new BotNavigation();
            steering = new BotSteering(cfg, nav);
            buildPolicy = new BotBuildPolicy(cfg.CorePref);

            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            AudioListener.volume = 0f;
            if (cfg.CaptureFps > 0) Time.captureFramerate = cfg.CaptureFps;

            currentRunIndex = 1;
            ResetPerRun();
        }

        public void Dispose()
        {
            BotReflect.SetMoveVector(Vector2.zero);
            Time.captureFramerate = 0;
        }

        private void ResetPerRun()
        {
            runStarted = false;
            runFinished = false;
            runWallStart = EditorApplication.timeSinceStartup;
            lastHeartbeatSim = 0d;
            lastMapId = null;
            mapEnterSimTime = 0f;
            loggedBossSpawn.Clear();
            loggedBossKill.Clear();
            currentSplits.Clear();
            sawKtxP2 = false;
            sawKtxP3 = false;
            nav.Reset();
            steering.Reset();
            buildPolicy.Reset();
        }

        public void Tick()
        {
            if (exiting) return;

            if (restartDelayFrames > 0)
            {
                restartDelayFrames--;
                BotReflect.SetMoveVector(Vector2.zero);
                return;
            }

            // GameBootstrap.Restart() 可能重设帧率/垂直同步，保持无头全速帧步进（不改任何逻辑/dt）
            if (cfg.CaptureFps > 0)
            {
                if (Time.captureFramerate != cfg.CaptureFps) Time.captureFramerate = cfg.CaptureFps;
                if (Application.targetFrameRate != -1) Application.targetFrameRate = -1;
                if (QualitySettings.vSyncCount != 0) QualitySettings.vSyncCount = 0;
            }

            // 1. 主菜单：先切换到游戏内置合法设置「极简」特效，再点开始游戏
            if (GameMenu.IsTitleOpen)
            {
                BotReflect.SetMoveVector(Vector2.zero);
                var menu = GameMenu.Instance;
                if (menu != null && !vfxMinimized && BotReflect.MenuCycleVfx != null)
                {
                    for (int k = 0; k < 4 && FxKit.EffectiveQualityLabel() != "极简"; k++)
                    {
                        BotReflect.MenuCycleVfx.Invoke(menu, null);
                    }
                    vfxMinimized = true;
                }
                if (menu != null && BotReflect.MenuStarting != null && !(bool)BotReflect.MenuStarting.GetValue(menu))
                {
                    BotReflect.MenuStartGame?.Invoke(menu, null);
                }
                return;
            }

            // 2. 结算界面
            if (EndOverlay.IsShowing && !runFinished)
            {
                BotReflect.SetMoveVector(Vector2.zero);
                var endInst = BotReflect.EndInstance?.GetValue(null) as EndOverlay;
                bool cleared = endInst != null && BotReflect.EndIsClear != null && (bool)BotReflect.EndIsClear.GetValue(endInst);
                string detail = (endInst != null && BotReflect.EndLine2?.GetValue(endInst) is UnityEngine.UI.Text t) ? t.text : "";
                CompleteRun(cleared, cleared ? "CLEAR" : $"DEATH ({detail})");
                return;
            }

            var director = RunDirector.Instance;
            var player = PlayerController.Instance;
            var mapMgr = MapManager.Instance;
            if (director == null || player == null || mapMgr == null)
            {
                BotReflect.SetMoveVector(Vector2.zero);
                return;
            }

            if (!runStarted)
            {
                runStarted = true;
                runWallStart = EditorApplication.timeSinceStartup;
                Debug.Log($"[SpeedrunBot] === 第 {currentRunIndex}/{cfg.TotalRuns} 局开始（route={cfg.Route}, core={cfg.CorePref}）===");
            }

            if (director.Cleared && !runFinished)
            {
                BotReflect.SetMoveVector(Vector2.zero);
                CompleteRun(true, "CLEAR");
                return;
            }

            if (!player.IsAlive && !runFinished)
            {
                BotReflect.SetMoveVector(Vector2.zero);
                CompleteRun(false, "DEATH");
                return;
            }

            // 3. 局内合法弹窗选卡
            if (buildPolicy.TickModals(player) || UiModalStack.IsAnyOpen || GamePause.IsPaused)
            {
                BotReflect.SetMoveVector(Vector2.zero);
                return;
            }

            // 4. 超时保护
            float simSec = director.TotalElapsed;
            double wallSec = EditorApplication.timeSinceStartup - runWallStart;
            if (simSec >= cfg.MaxSimSec)
            {
                BotReflect.SetMoveVector(Vector2.zero);
                CompleteRun(false, $"SIM_TIMEOUT ({simSec:0.0}s)");
                return;
            }
            if (wallSec >= cfg.MaxWallSec)
            {
                BotReflect.SetMoveVector(Vector2.zero);
                CompleteRun(false, $"WALL_TIMEOUT ({wallSec:0.0}s, sim={simSec:0.0}s)");
                return;
            }

            // 5. 分段记录与移动决策
            TrackSplits(mapMgr, player, simSec, wallSec);
            Vector2 move = steering.ComputeMove(mapMgr, player, simSec - mapEnterSimTime);
            BotReflect.SetMoveVector(move);
        }

        private void TrackSplits(MapManager mapMgr, PlayerController player, float simSec, double wallSec)
        {
            string curMap = mapMgr.CurrentMapId ?? "";
            if (curMap != lastMapId)
            {
                lastMapId = curMap;
                mapEnterSimTime = simSec;
                steering.OnMapChanged(player.Position);
                RecordSplit($"[{FormatSec(simSec)}] 进入 {curMap} (Lv.{player.Level}, HP {player.Health:0}/{player.MaxHealth:0})");
            }

            var aliveBoss = BotReflect.FindAliveBoss();
            if (aliveBoss != null)
            {
                if (loggedBossSpawn.Add(curMap))
                {
                    RecordSplit($"[{FormatSec(simSec)}] 召出 {aliveBoss.DisplayName} (HP {aliveBoss.MaxHealth:0}, Lv.{player.Level})");
                }

                var ktx = aliveBoss.GetComponent<KtxBoss>();
                if (ktx != null && BotReflect.KtxBossStage != null)
                {
                    int st = (int)BotReflect.KtxBossStage.GetValue(ktx);
                    if (st == 2 && !sawKtxP2)
                    {
                        sawKtxP2 = true;
                        RecordSplit($"[{FormatSec(simSec)}] KTX 进入 P2（贴核易伤, Lv.{player.Level}, HP {player.Health:0}/{player.MaxHealth:0}）");
                    }
                    else if (st == 3 && !sawKtxP3)
                    {
                        sawKtxP3 = true;
                        RecordSplit($"[{FormatSec(simSec)}] KTX 进入 P3（Lv.{player.Level}, HP {player.Health:0}/{player.MaxHealth:0}）");
                    }
                }
            }

            foreach (var defMap in RunProgress.Defeated)
            {
                if (loggedBossKill.Add(defMap))
                {
                    RecordSplit($"[{FormatSec(simSec)}] 击杀 {defMap} BOSS (Lv.{player.Level}, HP {player.Health:0}/{player.MaxHealth:0})");
                }
            }

            if (simSec - lastHeartbeatSim >= 30d)
            {
                lastHeartbeatSim = simSec;
                string bossInfo = aliveBoss != null
                    ? $"BOSS {aliveBoss.DisplayName} {aliveBoss.HealthRatio * 100f:0.0}%"
                    : "无BOSS";
                Debug.Log($"[SpeedrunBot] R{currentRunIndex} t={FormatSec(simSec)} (real {wallSec:0.0}s) map={curMap} Lv.{player.Level} HP={player.Health:0}/{player.MaxHealth:0} mobs={EnemyAI.Active.Count} {bossInfo}");
            }
        }

        private void RecordSplit(string line)
        {
            currentSplits.Add(line);
            Debug.Log($"[SpeedrunBot] R{currentRunIndex} {line}");
        }

        private void CompleteRun(bool cleared, string outcome)
        {
            runFinished = true;
            var director = RunDirector.Instance;
            var player = PlayerController.Instance;
            var mapMgr = MapManager.Instance;
            float simSec = director != null ? director.TotalElapsed : 0f;
            long ms = Math.Max(1L, (long)Math.Round(simSec * 1000d));
            var spawner = director != null ? BotReflect.DirectorSpawner?.GetValue(director) as EnemySpawner : null;

            var aliveBoss = BotReflect.FindAliveBoss();
            if (!cleared && aliveBoss != null)
            {
                outcome += $" | {aliveBoss.DisplayName} 剩余 {aliveBoss.HealthRatio * 100f:0.0}% ({aliveBoss.Health:0}/{aliveBoss.MaxHealth:0})";
            }

            var summary = new RunSummary
            {
                RunIndex = currentRunIndex,
                Cleared = cleared,
                Outcome = outcome,
                ClearMs = ms,
                WallSeconds = EditorApplication.timeSinceStartup - runWallStart,
                Level = player != null ? player.Level : 0,
                Kills = spawner != null ? spawner.Kills : 0,
                HpRatio = (player != null && player.MaxHealth > 0f) ? player.Health / player.MaxHealth : 0f,
                FinalMap = mapMgr != null ? mapMgr.CurrentMapId : "?",
                Weapons = DescribeWeapons(),
                Cores = DescribeCores(),
                Relics = DescribeRelics(),
                Splits = new List<string>(currentSplits),
            };
            results.Add(summary);

            Debug.Log($"[SpeedrunBot] === 第 {currentRunIndex}/{cfg.TotalRuns} 局结束: {(cleared ? "通关" : "失败")} {LeaderboardClient.FormatTime(ms)} ({ms} ms) | real {summary.WallSeconds:0.0}s | {outcome} | Lv.{summary.Level} Kills={summary.Kills} | 武器=[{summary.Weapons}] | 核心=[{summary.Cores}] | 圣遗物=[{summary.Relics}] ===");

            if (currentRunIndex < cfg.TotalRuns)
            {
                currentRunIndex++;
                ResetPerRun();
                restartDelayFrames = 4;
                EndOverlay.Hide();
                GameBootstrap.Instance?.Restart();
                return;
            }

            WriteReport();
            exiting = true;
            Time.captureFramerate = 0;
            SpeedrunBotLauncher.ClearSession();
            SpeedrunBotLauncher.ShutdownRunner();

            if (cfg.Batch)
            {
                EditorApplication.delayCall += () =>
                {
                    EditorApplication.isPlaying = false;
                    EditorApplication.delayCall += () => EditorApplication.Exit(0);
                };
            }
            else
            {
                EditorApplication.isPlaying = false;
            }
        }

        private void WriteReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# CampusSurvivors Legal AI Speedrun Report");
            sb.AppendLine($"- Route: `{cfg.Route}` | CorePref: `{cfg.CorePref}` | CaptureFPS: `{cfg.CaptureFps}` | FarmCanteen: `{cfg.FarmCanteenSec:0}s` | FarmKtx: `{cfg.FarmKtxSec:0}s`");

            int clearedCount = 0;
            RunSummary best = null;
            foreach (var r in results)
            {
                if (!r.Cleared) continue;
                clearedCount++;
                if (best == null || r.ClearMs < best.ClearMs) best = r;
            }

            sb.AppendLine($"- Clears: **{clearedCount}/{results.Count}**");
            if (best != null)
            {
                sb.AppendLine($"- Best Any%: **{LeaderboardClient.FormatTime(best.ClearMs)}** (`{best.ClearMs} ms`, Run #{best.RunIndex})");
            }
            sb.AppendLine();

            foreach (var r in results)
            {
                sb.AppendLine($"## Run #{r.RunIndex} — {(r.Cleared ? "CLEAR" : "FAIL")} `{LeaderboardClient.FormatTime(r.ClearMs)}` (`{r.ClearMs} ms`, wall `{r.WallSeconds:0.0}s`)");
                sb.AppendLine($"- Outcome: {r.Outcome}");
                sb.AppendLine($"- Map: `{r.FinalMap}` | Level: `{r.Level}` | Kills: `{r.Kills}` | HP: `{r.HpRatio * 100f:0.0}%`");
                sb.AppendLine($"- Weapons: {r.Weapons}");
                sb.AppendLine($"- Cores: {r.Cores}");
                sb.AppendLine($"- Relics: {r.Relics}");
                sb.AppendLine("- Splits:");
                foreach (var sp in r.Splits) sb.AppendLine($"  - {sp}");
                sb.AppendLine();
            }

            string text = sb.ToString();
            Debug.Log("[SpeedrunBot] SUMMARY:\n" + text);

            if (!string.IsNullOrEmpty(cfg.OutPath))
            {
                try
                {
                    string dir = Path.GetDirectoryName(cfg.OutPath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllText(cfg.OutPath, text, Encoding.UTF8);
                }
                catch (Exception ex)
                {
                    Debug.LogError("[SpeedrunBot] 写入报告失败: " + ex.Message);
                }
            }
        }

        private static string FormatSec(float s) =>
            LeaderboardClient.FormatTime(Math.Max(0L, (long)Math.Round(s * 1000d)));

        private static string DescribeWeapons()
        {
            var ctl = WeaponController.Instance;
            if (ctl == null || ctl.Weapons.Count == 0) return "(none)";
            var list = new List<string>(ctl.Weapons.Count);
            for (int i = 0; i < ctl.Weapons.Count; i++)
            {
                var w = ctl.Weapons[i];
                if (w?.Source != null) list.Add($"{w.Source.displayName} Lv.{w.Level}({w.PartCount}件)");
            }
            return string.Join(", ", list);
        }

        private static string DescribeCores()
        {
            var ts = TalentState.Current;
            if (ts == null || ts.Trees.Count == 0) return "(none)";
            var list = new List<string>(ts.Trees.Count);
            for (int i = 0; i < ts.Trees.Count; i++)
            {
                var t = ts.Trees[i];
                if (t != null) list.Add(string.IsNullOrEmpty(t.coreName) ? t.name : t.coreName);
            }
            return string.Join(", ", list);
        }

        private static string DescribeRelics()
        {
            var owned = new List<string>();
            for (int i = 0; i < RelicState.All.Length; i++)
            {
                var r = RelicState.All[i];
                if (r != null && RelicState.Has(r.id)) owned.Add(r.name);
            }
            return owned.Count > 0 ? string.Join(", ", owned) : "(none)";
        }
    }
}
