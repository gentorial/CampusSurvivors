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

            MobilePlatform.AudioUnlocked += bgm.HandleAudioUnlocked;

            instance = bgm;
            return bgm;
        }

        public static void StopAll()
        {
            if (instance != null && instance.source != null) instance.source.Stop();
        }

        private void OnDestroy()
        {
            MobilePlatform.AudioUnlocked -= HandleAudioUnlocked;
            if (instance == this) instance = null;
        }

        private void HandleAudioUnlocked()
        {
            if (source == null || source.clip == null || GameMenu.IsTitleOpen) return;
            if (!source.isPlaying) source.Play();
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
                case "ktx_lab": return "Audio/map_ktx";
                default: return null;
            }
        }

        private void Update()
        {
            var mgr = MapManager.Instance;

            if (mgr == null || source == null) return;

            // 主菜单还在播视频与菜单 BGM 时暂不播放地图 BGM，避免双曲重叠
            if (GameMenu.IsTitleOpen)
            {
                if (source.isPlaying) source.Stop();
                currentMap = null;
                return;
            }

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

            // KTX 专属 BGM 尚未导入时优先借用操场高燃曲目，其次主页 BGM
            if (clip == null && mapId == "ktx_lab") clip = Resources.Load<AudioClip>("Audio/map_field");
            if (clip == null) clip = Resources.Load<AudioClip>("Audio/menu_bgm");

            if (clip == null)
            {
                source.Stop();
                return;
            }

            source.clip = clip;
            source.Play();
        }
    }
}
