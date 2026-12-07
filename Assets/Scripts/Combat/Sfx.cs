using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 轻量音效播放：预加载常用剪辑，用一个 AudioSource 池播放（不每帧分配）。
    /// 剪辑放在 Resources/Audio/Sfx/ 下。
    /// </summary>
    public sealed class Sfx
    {
        public const string HitLight = "sfx_hit_light";
        public const string HitHeavy = "sfx_hit_heavy";
        public const string Hurt = "sfx_hurt";
        public const string Teleport = "sfx_teleport";
        public const string BossSpawn = "sfx_boss_spawn";
        public const string Swing = "sfx_swing";
        public const string Pickup = "sfx_pickup";
        // BOSS 出场（各图专属）
        public const string BossReview = "sfx_boss_review";
        public const string BossPigeon = "sfx_boss_pigeon";
        public const string BossStatue = "sfx_boss_statue";
        public const string BossCanteen = "sfx_boss_canteen";
        public const string BossSoccer = "sfx_boss_soccer";

        // BOSS 技能
        public const string BossCharge = "sfx_boss_charge";
        public const string BossWave = "sfx_boss_wave";
        public const string BossSummon = "sfx_boss_summon";
        public const string BossThrow = "sfx_boss_throw";
        public const string BossSwing = "sfx_boss_swing";
        public const string BossTileBreak = "sfx_boss_tile_break";

        // 拾取
        public const string OrbPickup = "sfx_orb_pickup";
        public const string CoinPickup = "sfx_pickup_coin";

        public const string UiClick = "sfx_ui_click";
        public const string RewardShow = "sfx_reward_show";
        public const string Choose = "sfx_choose";
        public const string Victory = "sfx_victory";
        public const string Defeat = "sfx_defeat";
        public const string LevelUp = "sfx_levelup";

        public const string Heal = "sfx_heal";

        private const int VoiceCount = 8;
        private const float MinInterval = 0.045f;

        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(8);
        private static readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>(8);
        private static readonly AudioSource[] voices = new AudioSource[VoiceCount];

        private static int cursor;
        private static bool preloaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            clips.Clear();
            lastPlayed.Clear();
            cursor = 0;
            preloaded = false;

            for (int i = 0; i < voices.Length; i++) voices[i] = null;
        }

        /// <summary>确保 AudioClip 已触发加载；已解码就绪返回 true。</summary>
        internal static bool EnsureClipLoaded(AudioClip clip)
        {
            if (clip == null) return false;
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            return clip.loadState == AudioDataLoadState.Loaded;
        }

        private static void PreloadAll()
        {
            if (preloaded) return;
            preloaded = true;

            var all = Resources.LoadAll<AudioClip>("Audio/Sfx");
            if (all == null) return;

            for (int i = 0; i < all.Length; i++)
            {
                var clip = all[i];
                if (clip == null) continue;
                clips[clip.name] = clip;
                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            }
        }

        public static void Init(Transform parent)
        {
            PreloadAll();

            if (voices[0] != null) return;

            for (int i = 0; i < VoiceCount; i++)
            {
                var go = new GameObject("[SfxVoice]");
                go.transform.SetParent(parent, false);

                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                src.volume = 1f;

                voices[i] = src;
            }
        }

        private static AudioClip Get(string name)
        {
            if (!clips.TryGetValue(name, out var clip) || clip == null)
            {
                clip = Resources.Load<AudioClip>("Audio/Sfx/" + name);
                clips[name] = clip;
            }

            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
            {
                clip.LoadAudioData();
            }

            return clip;
        }

        public static void Play(string name, float volume = 0.6f, float pitchJitter = 0.06f)
        {
            if (string.IsNullOrEmpty(name)) return;

            // 同一音效节流：一次挥砍打中 10 个敌人不该炸成 10 层
            if (lastPlayed.TryGetValue(name, out var last) && Time.unscaledTime - last < MinInterval) return;

            var clip = Get(name);

            if (!EnsureClipLoaded(clip)) return;

            lastPlayed[name] = Time.unscaledTime;

            if (voices[0] == null)
            {
                var host = Camera.main;

                Init(host != null ? host.transform : null);
            }

            var src = voices[cursor];
            cursor = (cursor + 1) % VoiceCount;

            if (src == null) return;

            src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            src.volume = 1f;

            src.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        /// <summary>命中：按伤害轻重挑音效。</summary>
        public static void PlayHit(float damage)
        {
            Play(damage >= 40f ? HitHeavy : HitLight, 0.5f, 0.09f);
        }
    }
}
