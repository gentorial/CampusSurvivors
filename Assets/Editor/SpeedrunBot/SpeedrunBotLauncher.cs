using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;
using UnityEngine.SceneManagement;

namespace Campus.EditorTools.SpeedrunBot
{
    internal struct BotConfig
    {
        public bool Batch;
        public int TotalRuns;
        public int CaptureFps;
        public float MaxSimSec;
        public float MaxWallSec;
        public string Route;
        public float FarmCanteenSec;
        public float FarmKtxSec;
        public string CorePref;
        public string OutPath;
    }

    /// <summary>
    /// 100% 合法规则的 Any% AI 速通 Bot 启动器（仅在 Assets/Editor，不打进正式包）。
    ///
    /// 合法性约束：
    ///   · 零数值/规则改动：不改血量、伤害、冷却、移速、刷怪、掉落或 RNG；
    ///   · 零调试作弊：不开训练场、不设 DebugUnlockAll、不调用调试刷 BOSS、不瞬移；
    ///   · 移动仅通过 VirtualJoystick.MoveVector（ClampMagnitude &lt;= 1）；
    ///   · 所有弹窗等过原生 inputGuard 后合法点击；
    ///   · 绝不调用 LeaderboardClient.Submit，不污染线上排行榜。
    /// </summary>
    [InitializeOnLoad]
    public static class SpeedrunBotLauncher
    {
        private const string PrefActive = "Campus.SpeedrunBot.Active";
        private const string PrefBatch = "Campus.SpeedrunBot.Batch";
        private const string PrefRuns = "Campus.SpeedrunBot.Runs";
        private const string PrefFps = "Campus.SpeedrunBot.Fps";
        private const string PrefMaxSimSec = "Campus.SpeedrunBot.MaxSimSec";
        private const string PrefMaxWallSec = "Campus.SpeedrunBot.MaxWallSec";
        private const string PrefRoute = "Campus.SpeedrunBot.Route";
        private const string PrefOutPath = "Campus.SpeedrunBot.OutPath";
        private const string PrefFarmCanteen = "Campus.SpeedrunBot.FarmCanteen";
        private const string PrefFarmKtx = "Campus.SpeedrunBot.FarmKtx";
        private const string PrefCorePref = "Campus.SpeedrunBot.CorePref";

        private struct SpeedrunBotLoopHook { }

        private static SpeedrunBotRunner activeRunner;

        static SpeedrunBotLauncher()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Tools/Campus/AI 合法速通（单局实时可视）")]
        public static void RunInteractiveMenu()
        {
            SaveConfig(new BotConfig
            {
                Batch = false,
                TotalRuns = 1,
                CaptureFps = 0,
                MaxSimSec = 900f,
                MaxWallSec = 900f,
                Route = "canteen",
                CorePref = "fire",
                OutPath = string.Empty,
            });
            StartPlayMode();
        }

        [MenuItem("Tools/Campus/停止 AI 速通 Bot")]
        public static void StopInteractiveMenu()
        {
            ClearSession();
            Time.captureFramerate = 0;
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
        }

        /// <summary>
        /// Batchmode CLI 入口：
        ///   Unity.exe -batchmode -silent-crashes -projectPath .
        ///     -executeMethod Campus.EditorTools.SpeedrunBot.SpeedrunBotLauncher.RunBatch
        ///     [-botRuns 5] [-botFps 60] [-botRoute canteen|sports] [-botCore fire|electric|poison|frost]
        ///     [-botFarmCanteen 0] [-botFarmKtx 0] [-botMaxSimSec 600] [-botMaxWallSec 120] [-botOut path]
        /// </summary>
        public static void RunBatch()
        {
            var args = Environment.GetCommandLineArgs();
            var cfg = new BotConfig
            {
                Batch = true,
                TotalRuns = Mathf.Clamp(ParseIntArg(args, "-botRuns", 5), 1, 50),
                CaptureFps = Mathf.Clamp(ParseIntArg(args, "-botFps", 60), 0, 120),
                MaxSimSec = Mathf.Max(60f, ParseFloatArg(args, "-botMaxSimSec", 600f)),
                MaxWallSec = Mathf.Max(30f, ParseFloatArg(args, "-botMaxWallSec", 120f)),
                Route = ParseStrArg(args, "-botRoute", "canteen").ToLowerInvariant(),
                FarmCanteenSec = Mathf.Max(0f, ParseFloatArg(args, "-botFarmCanteen", 0f)),
                FarmKtxSec = Mathf.Max(0f, ParseFloatArg(args, "-botFarmKtx", 0f)),
                CorePref = ParseStrArg(args, "-botCore", "fire").ToLowerInvariant(),
                OutPath = ParseStrArg(args, "-botOut", string.Empty),
            };

            Debug.Log($"[SpeedrunBot] 启动 Batchmode: runs={cfg.TotalRuns}, fps={cfg.CaptureFps}, route={cfg.Route}, core={cfg.CorePref}, farmCanteen={cfg.FarmCanteenSec:0}s, farmKtx={cfg.FarmKtxSec:0}s");
            SaveConfig(cfg);
            StartPlayMode();
        }

        internal static void ClearSession()
        {
            SessionState.SetBool(PrefActive, false);
            SessionState.SetBool(PrefBatch, false);
        }

        private static void SaveConfig(BotConfig cfg)
        {
            SessionState.SetBool(PrefActive, true);
            SessionState.SetBool(PrefBatch, cfg.Batch);
            SessionState.SetInt(PrefRuns, cfg.TotalRuns);
            SessionState.SetInt(PrefFps, cfg.CaptureFps);
            SessionState.SetFloat(PrefMaxSimSec, cfg.MaxSimSec);
            SessionState.SetFloat(PrefMaxWallSec, cfg.MaxWallSec);
            SessionState.SetString(PrefRoute, cfg.Route ?? "canteen");
            SessionState.SetFloat(PrefFarmCanteen, cfg.FarmCanteenSec);
            SessionState.SetFloat(PrefFarmKtx, cfg.FarmKtxSec);
            SessionState.SetString(PrefCorePref, cfg.CorePref ?? "fire");
            SessionState.SetString(PrefOutPath, cfg.OutPath ?? string.Empty);
        }

        private static BotConfig LoadConfig()
        {
            return new BotConfig
            {
                Batch = SessionState.GetBool(PrefBatch, false),
                TotalRuns = SessionState.GetInt(PrefRuns, 1),
                CaptureFps = SessionState.GetInt(PrefFps, 60),
                MaxSimSec = SessionState.GetFloat(PrefMaxSimSec, 600f),
                MaxWallSec = SessionState.GetFloat(PrefMaxWallSec, 120f),
                Route = SessionState.GetString(PrefRoute, "canteen"),
                FarmCanteenSec = SessionState.GetFloat(PrefFarmCanteen, 0f),
                FarmKtxSec = SessionState.GetFloat(PrefFarmKtx, 0f),
                CorePref = SessionState.GetString(PrefCorePref, "fire"),
                OutPath = SessionState.GetString(PrefOutPath, string.Empty),
            };
        }

        private static void StartPlayMode()
        {
            const string scenePath = "Assets/Scenes/Main.unity";
            if (!EditorApplication.isPlaying)
            {
                if (SceneManager.GetActiveScene().path != scenePath && File.Exists(scenePath))
                {
                    EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                }
                EditorApplication.isPlaying = true;
            }
            else
            {
                EnsureRunner();
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PrefActive, false))
            {
                EnsureRunner();
            }
            else if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode)
            {
                ShutdownRunner();
                Time.captureFramerate = 0;
            }
        }

        private static void EnsureRunner()
        {
            if (activeRunner != null) return;

            activeRunner = new SpeedrunBotRunner();
            activeRunner.Init(LoadConfig());
            InstallPlayerLoopHook();
        }

        internal static void ShutdownRunner()
        {
            RemovePlayerLoopHook();
            if (activeRunner != null)
            {
                activeRunner.Dispose();
                activeRunner = null;
            }
        }

        private static void OnPlayerLoopTick()
        {
            if (activeRunner == null || !EditorApplication.isPlaying) return;
            try
            {
                activeRunner.Tick();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                bool batch = SessionState.GetBool(PrefBatch, false);
                ClearSession();
                ShutdownRunner();
                if (batch)
                {
                    EditorApplication.delayCall += () => EditorApplication.Exit(1);
                }
            }
        }

        /// <summary>在 Unity Update 阶段最前面（PlayerController.Update 之前）插入纯 C# 帧回调，无需 MonoBehaviour。</summary>
        private static void InstallPlayerLoopHook()
        {
            RemovePlayerLoopHook();
            var root = PlayerLoop.GetCurrentPlayerLoop();
            var systems = root.subSystemList;
            if (systems == null) return;

            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i].type != typeof(Update)) continue;
                var oldSub = systems[i].subSystemList ?? Array.Empty<PlayerLoopSystem>();
                var newSub = new PlayerLoopSystem[oldSub.Length + 1];
                newSub[0] = new PlayerLoopSystem
                {
                    type = typeof(SpeedrunBotLoopHook),
                    updateDelegate = OnPlayerLoopTick,
                };
                Array.Copy(oldSub, 0, newSub, 1, oldSub.Length);
                systems[i].subSystemList = newSub;
                break;
            }
            root.subSystemList = systems;
            PlayerLoop.SetPlayerLoop(root);
        }

        private static void RemovePlayerLoopHook()
        {
            var root = PlayerLoop.GetCurrentPlayerLoop();
            var systems = root.subSystemList;
            if (systems == null) return;

            bool changed = false;
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i].type != typeof(Update) || systems[i].subSystemList == null) continue;
                var oldSub = systems[i].subSystemList;
                int keep = 0;
                for (int j = 0; j < oldSub.Length; j++)
                {
                    if (oldSub[j].type != typeof(SpeedrunBotLoopHook)) keep++;
                }
                if (keep == oldSub.Length) continue;

                var newSub = new PlayerLoopSystem[keep];
                int w = 0;
                for (int j = 0; j < oldSub.Length; j++)
                {
                    if (oldSub[j].type != typeof(SpeedrunBotLoopHook)) newSub[w++] = oldSub[j];
                }
                systems[i].subSystemList = newSub;
                changed = true;
            }

            if (changed)
            {
                root.subSystemList = systems;
                PlayerLoop.SetPlayerLoop(root);
            }
        }

        private static string ParseStrArg(string[] args, string key, string fallback)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            }
            return fallback;
        }

        private static int ParseIntArg(string[] args, string key, int fallback)
        {
            return int.TryParse(ParseStrArg(args, key, null), out int v) ? v : fallback;
        }

        private static float ParseFloatArg(string[] args, string key, float fallback)
        {
            return float.TryParse(ParseStrArg(args, key, null),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : fallback;
        }
    }
}
