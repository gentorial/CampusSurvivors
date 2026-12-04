using UnityEngine;

namespace Campus
{
    /// <summary>每张地图的循环 BGM（切图自动换曲）。</summary>
    [DefaultExecutionOrder(1600)]
    public sealed class MapBgm : MonoBehaviour
    {
        private static MapBgm instance;

        private AudioSource source;
        private string currentMap;

        public static MapBgm Create(Transform parent)
        {
            var go = new GameObject("[MapBgm]");
            go.transform.SetParent(parent, false);

            var bgm = go.AddComponent<MapBgm>();
            bgm.source = go.AddComponent<AudioSource>();
            bgm.source.loop = true;
            bgm.source.playOnAwake = false;
            bgm.source.volume = 0.5f;

            instance = bgm;
            return bgm;
        }

        public static void StopAll()
        {
            if (instance != null && instance.source != null) instance.source.Stop();
        }

        private static string ClipFor(string mapId)
        {
            switch (mapId)
            {
                case "sakura_avenue": return "Audio/map_sakura";
                case "water_hall": return "Audio/map_water_hall";
                case "guo_moruo_plaza": return "Audio/map_plaza";
                case "canteen": return "Audio/map_canteen";
                case "sports_field": return "Audio/map_field";
                default: return null;
            }
        }

        private void Update()
        {
            var mgr = MapManager.Instance;

            if (mgr == null || source == null) return;

            string mapId = mgr.CurrentMapId;

            if (string.IsNullOrEmpty(mapId) || mapId == currentMap) return;

            currentMap = mapId;

            string path = ClipFor(mapId);

            if (string.IsNullOrEmpty(path))
            {
                source.Stop();
                return;
            }

            var clip = Resources.Load<AudioClip>(path);

            // 地图 BGM 还没导入时，先用主页 BGM 顶着（不刷警告）
            if (clip == null) clip = Resources.Load<AudioClip>("Audio/menu_bgm");

            if (clip == null) return;

            source.clip = clip;
            source.Play();
        }
    }
}
