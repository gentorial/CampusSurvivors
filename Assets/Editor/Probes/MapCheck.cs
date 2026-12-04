using System.Text;
using Campus;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 不进入 Play 的静态校验：JSON 能否按 MapData 解析、贴图能否按 32px=1m 读出。
/// 命令行：Tuanjie.exe -batchmode -quit -projectPath <proj> -executeMethod MapCheck.Run
/// </summary>
public static class MapCheck
{
    private static readonly string[] Ids =
    {
        "sakura_avenue", "sports_field", "guo_moruo_plaza", "canteen", "water_hall",
    };

    [MenuItem("Campus/Tools/地图数据自检")]
    public static void Run()
    {
        var sb = new StringBuilder();
        int fail = 0;

        foreach (var id in Ids)
        {
            var text = Resources.Load<TextAsset>("Maps/" + id);

            if (text == null)
            {
                sb.AppendLine($"[FAIL] {id}: 缺 JSON");
                fail++;
                continue;
            }

            var data = JsonUtility.FromJson<MapData>(text.text);

            if (data == null || data.id != id)
            {
                sb.AppendLine($"[FAIL] {id}: JSON 解析失败");
                fail++;
                continue;
            }

            var sprite = Resources.Load<Sprite>(data.background);

            if (sprite == null)
            {
                sb.AppendLine($"[FAIL] {id}: 缺 Sprite {data.background}");
                fail++;
                continue;
            }

            Vector2 size = sprite.bounds.size;

            bool sizeOk = Mathf.Abs(size.x - data.WidthMeters) < 0.01f && Mathf.Abs(size.y - data.HeightMeters) < 0.01f;
            bool filterOk = sprite.texture != null && sprite.texture.filterMode == FilterMode.Point;

            if (!sizeOk) fail++;
            if (!filterOk) fail++;

            sb.AppendLine($"[{(sizeOk && filterOk ? "OK" : "WARN")}] {id}: sprite={size.x:0.0}x{size.y:0.0}m " +
                          $"ppu={sprite.pixelsPerUnit:0} point={filterOk} " +
                          $"spawn=({data.SpawnPoint.x:0.0},{data.SpawnPoint.y:0.0}) " +
                          $"portals={data.portals?.Length ?? 0} colliders={data.colliders?.Length ?? 0}");

            if (data.portals != null)
            {
                foreach (var p in data.portals)
                {
                    sb.AppendLine($"      → {p.label}: {id} --[{p.target}]--> ({p.spawnAt.x:0.0},{p.spawnAt.y:0.0})");
                }
            }
        }

        Debug.Log("[MapCheck]\n" + sb);
        Debug.Log($"[MapCheck] done, issues={fail}");

        EditorApplication.Exit(fail > 0 ? 2 : 0);
    }
}

