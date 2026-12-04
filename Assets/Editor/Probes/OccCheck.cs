using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>临时校验：确认 sakura_avenue.json 的 occluders 能被 JsonUtility 正确解析。</summary>
    public static class OccCheck
    {
        public static void Run()
        {
            var asset = Resources.Load<TextAsset>("Maps/sakura_avenue");

            if (asset == null)
            {
                Debug.Log("[OccCheck] json 缺失");
                return;
            }

            var data = JsonUtility.FromJson<MapData>(asset.text);

            int n = data != null && data.occluders != null ? data.occluders.Length : 0;

            Debug.Log($"[OccCheck] occluders={n}");

            for (int i = 0; i < n && i < 3; i++)
            {
                var o = data.occluders[i];
                var sp = Resources.Load<Sprite>(o.sprite);

                Debug.Log($"[OccCheck] #{i} sprite={o.sprite} loaded={(sp != null)} x={o.x} y={o.y} w={o.w} h={o.h}");
            }
        }
    }
}
