using System;
using System.IO;
using Campus;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 批处理截图：进 Play（游戏是 RuntimeInitializeOnLoadMethod 自启动的），
/// 用相机渲染到 1920x1080 的 RenderTexture，分别截「樱花大道」和传送后的「郭沫若广场」。
/// 命令行：
///   Tuanjie.exe -batchmode -projectPath D:\unity\CampusSurvivors -executeMethod MapShot.Run -logFile shot.log
/// 注意：不要加 -nographics，否则相机不能渲染。
/// </summary>
public static class MapShot
{
    private const int W = 1920;
    private const int H = 1080;

    private static string outDir = @"C:\Users\congy\Documents\deepseek-harness\default-workspace\ustc_maps\out";

    private static float t0;
    private static int step;
    private static bool entered;

    [MenuItem("Campus/Tools/地图截图")]
    public static void Run()
    {
        Directory.CreateDirectory(outDir);
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
        Debug.Log("[MapShot] enter play mode");
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying)
        {
            if (entered) { EditorApplication.update -= Tick; EditorApplication.Exit(0); }
            return;
        }

        if (!entered)
        {
            entered = true;
            t0 = Time.realtimeSinceStartup;
            step = 0;
            return;
        }

        if (PlayerController.Instance == null) return;

        float elapsed = Time.realtimeSinceStartup - t0;

        if (step == 0 && elapsed > 2.5f)
        {
            step = 1;

            // 樱花大道：站到出生点，相机立即吸附，再截图
            var p = PlayerController.Instance;
            p.transform.position = new Vector3(0f, -12.5f, 0f);

            var cam = Camera.main;
            if (cam != null) cam.transform.position = new Vector3(0f, -12.5f, -10f);

            Shot("ingame_sakura_avenue.png");
            Debug.Log($"[MapShot] map={MapManager.Instance.CurrentMapId} name={MapManager.Instance.CurrentDisplayName} " +
                      $"player={p.Position} cam={Camera.main.transform.position}");
        }
        else if (step == 1 && elapsed > 3.6f)
        {
            step = 2;

            // 走进南门传送门，验证切图 + 出生点 + 相机边界
            var p = PlayerController.Instance;
            p.transform.position = new Vector3(0f, -15.4f, 0f);

            var cam = Camera.main;
            if (cam != null) cam.transform.position = new Vector3(0f, -15.4f, -10f);
        }
        else if (step == 2 && elapsed > 5.2f)
        {
            step = 3;

            var p = PlayerController.Instance;
            p.transform.position = new Vector3(0f, -12.0f, 0f);

            var cam = Camera.main;
            if (cam != null) cam.transform.position = new Vector3(0f, -12.0f, -10f);

            Shot("ingame_plaza.png");
            Debug.Log($"[MapShot] after warp map={MapManager.Instance.CurrentMapId} name={MapManager.Instance.CurrentDisplayName} " +
                      $"player={p.Position} cam={Camera.main.transform.position}");
        }
        else if (step == 3 && elapsed > 6.4f)
        {
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }

    private static void Shot(string fileName)
    {
        var cam = Camera.main;

        if (cam == null)
        {
            Debug.LogError("[MapShot] no main camera");
            return;
        }

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.Create();

        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();

        RenderTexture.active = null;
        cam.targetTexture = prev;
        rt.Release();

        var bytes = tex.EncodeToPNG();
        var path = Path.Combine(outDir, fileName);
        File.WriteAllBytes(path, bytes);

        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(rt);

        Debug.Log($"[MapShot] saved {path}");
    }
}


