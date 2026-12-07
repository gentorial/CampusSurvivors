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
        private bool wantsPlay;

        public static MapBgm Create(Transform parent)
        {
            var go = new GameObject("[MapBgm]");
            go.transform.SetParent(parent, false);

            var bgm = go.AddComponent<MapBgm>();
            bgm.source = go.AddComponent<AudioSource>();
            bgm.source.loop = true;
            bgm.source.playOnAwake = false;
            bgm.source.spatialBlend = 0f;
            bgm.source.volume = 0.5f;

            MobilePlatform.AudioUnlocked += bgm.HandleAudioUnlocked;

            instance = bgm;
            return bgm;
        }

        public static void StopAll()
        {
            if (instance == null) return;
            instance.wantsPlay = false;
            if (instance.source != null) instance.source.Stop();
        }

        private void OnEnable()
        {
            MapManager.MapChanged += HandleMapChanged;
        }

        private void OnDisable()
        {
            MapManager.MapChanged -= HandleMapChanged;
        }

        private void OnDestroy()
        {
            MapManager.MapChanged -= HandleMapChanged;
            MobilePlatform.AudioUnlocked -= HandleAudioUnlocked;
            if (instance == this) instance = null;
        }

        private void HandleMapChanged(string prevMapId, string newMapId)
        {
            if (!GameMenu.IsTitleOpen) ApplyMapBgm(newMapId);
        }

        private void HandleAudioUnlocked()
        {
            TryStartBgm(forceRestartIfStalled: true);
        }

        private void Update()
        {
            var mgr = MapManager.Instance;

            if (mgr == null || source == null) return;

            // 主菜单还在播视频与菜单 BGM 时暂不播放地图 BGM，避免双曲重叠
            if (GameMenu.IsTitleOpen)
            {
                wantsPlay = false;
                if (source.isPlaying) source.Stop();
                currentMap = null;
                return;
            }

            ApplyMapBgm(mgr.CurrentMapId);

            if (wantsPlay && !source.isPlaying)
            {
                TryStartBgm();
            }
        }

        private void ApplyMapBgm(string mapId)
        {
            if (source == null || string.IsNullOrEmpty(mapId) || mapId == currentMap) return;

            currentMap = mapId;

            string path = MapCatalog.BgmPathOf(mapId);

            if (string.IsNullOrEmpty(path))
            {
                wantsPlay = false;
                source.Stop();
                return;
            }

            var clip = Resources.Load<AudioClip>(path);

            // KTX 专属 BGM 尚未导入时优先借用操场高燃曲目，其次主页 BGM
            if (clip == null && mapId == "ktx_lab") clip = Resources.Load<AudioClip>("Audio/map_field");
            if (clip == null) clip = Resources.Load<AudioClip>("Audio/menu_bgm");

            if (clip == null)
            {
                wantsPlay = false;
                source.Stop();
                return;
            }

            Sfx.EnsureClipLoaded(clip);
            source.clip = clip;
            wantsPlay = true;
            TryStartBgm();
        }

        private void TryStartBgm(bool forceRestartIfStalled = false)
        {
            if (!wantsPlay || source == null || source.clip == null || GameMenu.IsTitleOpen) return;

#if UNITY_WEBGL && !UNITY_EDITOR
            if (!MobilePlatform.HasUserGestureUnlockedAudio) return;
#endif
            if (!Sfx.EnsureClipLoaded(source.clip)) return;

            if (!source.isPlaying)
            {
                source.Play();
            }
            else if (forceRestartIfStalled && source.time <= 0.01f)
            {
                source.Stop();
                source.Play();
            }
        }
    }
}
