using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 一键打包 Windows / WebGL / Android 版：
    ///   Windows 输出到 桌面/CampusSurvivors/CampusSurvivors.exe
    ///   WebGL   输出到 工程目录/build/WebGL（适配 GitHub Pages + 手机端模板）
    ///   Android 输出到 工程目录/build/Android/CampusSurvivors.apk（IL2CPP + ARM64 横屏）
    ///
    /// 命令行：
    ///   Unity.exe -batchmode -quit -projectPath &lt;工程&gt;
    ///     -executeMethod Campus.EditorTools.BuildGame.BuildWindows
    ///     -logFile build.log
    /// </summary>
    public static class BuildGame
    {
        [MenuItem("Tools/Campus/打包 Windows 版")]
        public static void BuildWindows()
        {
            string desktop = System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory);
            string outDir = Path.Combine(desktop, "CampusSurvivors");

            Directory.CreateDirectory(outDir);

            // 确保场景在构建列表里
            var scenes = new[]
            {
                "Assets/Scenes/Main.unity",
            };

            if (EditorBuildSettings.scenes == null || EditorBuildSettings.scenes.Length == 0)
            {
                var list = new EditorBuildSettingsScene[scenes.Length];

                for (int i = 0; i < scenes.Length; i++)
                {
                    list[i] = new EditorBuildSettingsScene(scenes[i], true);
                }

                EditorBuildSettings.scenes = list;
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(outDir, "CampusSurvivors.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            Debug.Log($"[打包] 开始 → {options.locationPathName}");

            BuildReport report = BuildPipeline.BuildPlayer(options);

            var summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[打包] 成功：{options.locationPathName}，体积 {summary.totalSize / (1024 * 1024)} MB，耗时 {summary.totalTime.TotalSeconds:0} 秒");
            }
            else
            {
                Debug.LogError($"[打包] 失败：{summary.result}，错误 {summary.totalErrors} 个");
            }
        }

        [MenuItem("Tools/Campus/打包 WebGL 版")]
        public static void BuildWebGL()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string outDir = Path.Combine(projectRoot ?? ".", "build", "WebGL");

            Directory.CreateDirectory(outDir);

            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.template = "PROJECT:Mobile";

            var scenes = new[]
            {
                "Assets/Scenes/Main.unity",
            };

            if (EditorBuildSettings.scenes == null || EditorBuildSettings.scenes.Length == 0)
            {
                var list = new EditorBuildSettingsScene[scenes.Length];

                for (int i = 0; i < scenes.Length; i++)
                {
                    list[i] = new EditorBuildSettingsScene(scenes[i], true);
                }

                EditorBuildSettings.scenes = list;
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            };

            Debug.Log($"[打包 WebGL] 开始 → {options.locationPathName}");

            BuildReport report = BuildPipeline.BuildPlayer(options);

            var summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[打包 WebGL] 成功：{options.locationPathName}，体积 {summary.totalSize / (1024 * 1024)} MB，耗时 {summary.totalTime.TotalSeconds:0} 秒");
            }
            else
            {
                Debug.LogError($"[打包 WebGL] 失败：{summary.result}，错误 {summary.totalErrors} 个");
            }
        }

        [MenuItem("Tools/Campus/打包 Android APK")]
        public static void BuildAndroid()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string outDir = Path.Combine(projectRoot ?? ".", "build", "Android");

            Directory.CreateDirectory(outDir);

            // 锁定横屏 + 刘海屏外延渲染 + IL2CPP/ARM64（兼容现代 Android 64 位机型）
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = false;

            var scenes = new[]
            {
                "Assets/Scenes/Main.unity",
            };

            if (EditorBuildSettings.scenes == null || EditorBuildSettings.scenes.Length == 0)
            {
                var list = new EditorBuildSettingsScene[scenes.Length];

                for (int i = 0; i < scenes.Length; i++)
                {
                    list[i] = new EditorBuildSettingsScene(scenes[i], true);
                }

                EditorBuildSettings.scenes = list;
            }

            string apkPath = Path.Combine(outDir, "CampusSurvivors.apk");
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            };

            Debug.Log($"[打包 Android] 开始 → {options.locationPathName}");

            BuildReport report = BuildPipeline.BuildPlayer(options);

            var summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[打包 Android] 成功：{options.locationPathName}，体积 {summary.totalSize / (1024 * 1024)} MB，耗时 {summary.totalTime.TotalSeconds:0} 秒");
            }
            else
            {
                Debug.LogError($"[打包 Android] 失败：{summary.result}，错误 {summary.totalErrors} 个");
            }
        }
    }
}
