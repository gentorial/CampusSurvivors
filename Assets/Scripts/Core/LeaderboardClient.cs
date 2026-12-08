using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Campus
{
    /// <summary>
    /// Any% 速通排行榜极简 HTTP 客户端（对接 Cloudflare Workers + D1）。
    /// 仅在玩家主动查看榜单或点击上传时发起请求，失败静默回调，不阻塞主流程。
    /// </summary>
    public static class LeaderboardClient
    {
        public const string BaseUrl = "https://leaderboard.campus-survivors.workers.dev";
        public const int DefaultLimit = 50;
        public const int RequestTimeoutSeconds = 8;

        private const string LastNamePrefKey = "campus.leaderboard.last_name";

        private static Action<string> pendingWebPromptConfirm;
        private static Action pendingWebPromptCancel;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern int CampusOpenNamePrompt(string defaultName);
#endif

        [Serializable]
        public sealed class RunEntry
        {
            public long id;
            public string name;
            public long ms;
        }

        [Serializable]
        private sealed class RunListResponse
        {
            public RunEntry[] runs = Array.Empty<RunEntry>();
        }

        [Serializable]
        private sealed class SubmitRequest
        {
            public string name;
            public long ms;
        }

        [Serializable]
        public sealed class SubmitResponse
        {
            public long id;
            public string name;
            public long ms;
            public int rank;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            pendingWebPromptConfirm = null;
            pendingWebPromptCancel = null;
        }

        /// <summary>将毫秒格式化为 MM:SS.xx（截断百分秒，避免进位出现 60 秒）。</summary>
        public static string FormatTime(long ms)
        {
            long clamped = ms < 0L ? 0L : ms;
            long totalCentis = clamped / 10L;
            long centis = totalCentis % 100L;
            long totalSeconds = totalCentis / 100L;
            long seconds = totalSeconds % 60L;
            long minutes = totalSeconds / 60L;
            return $"{minutes:00}:{seconds:00}.{centis:00}";
        }

        public static string LoadSavedName()
        {
            try
            {
                return PlayerPrefs.GetString(LastNamePrefKey, string.Empty) ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        public static void SaveName(string name)
        {
            if (string.IsNullOrEmpty(name)) return;

            try
            {
                PlayerPrefs.SetString(LastNamePrefKey, name);
                PlayerPrefs.Save();
            }
            catch
            {
                // 隐私模式 WebGL 等环境可能禁用 localStorage，忽略即可
            }
        }

        /// <summary>拉取 Any% 速通前 N 名。</summary>
        public static IEnumerator FetchTop(int limit, Action<RunEntry[], string> onDone)
        {
            int count = Mathf.Clamp(limit, 1, 200);
            string url = $"{BaseUrl}/runs?limit={count}";

            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = RequestTimeoutSeconds;
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    onDone?.Invoke(null, req.error);
                    yield break;
                }

                string text = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;
                try
                {
                    var parsed = JsonUtility.FromJson<RunListResponse>(text);
                    onDone?.Invoke(parsed?.runs ?? Array.Empty<RunEntry>(), null);
                }
                catch (Exception ex)
                {
                    onDone?.Invoke(null, ex.Message);
                }
            }
        }

        /// <summary>提交一条 Any% 通关成绩（name, ms）。</summary>
        public static IEnumerator Submit(string name, long ms, Action<SubmitResponse, string> onDone)
        {
            string trimmed = name != null ? name.Trim() : string.Empty;
            if (string.IsNullOrEmpty(trimmed) || ms <= 0L)
            {
                onDone?.Invoke(null, "invalid input");
                yield break;
            }

            string payload = JsonUtility.ToJson(new SubmitRequest { name = trimmed, ms = ms });
            byte[] body = Encoding.UTF8.GetBytes(payload);

            using (var req = new UnityWebRequest($"{BaseUrl}/runs", UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(body);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
                req.timeout = RequestTimeoutSeconds;

                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    onDone?.Invoke(null, req.error);
                    yield break;
                }

                SaveName(trimmed);

                string text = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;
                try
                {
                    var parsed = JsonUtility.FromJson<SubmitResponse>(text);
                    onDone?.Invoke(parsed, null);
                }
                catch (Exception ex)
                {
                    onDone?.Invoke(null, ex.Message);
                }
            }
        }

        /// <summary>
        /// WebGL 下优先呼出页面原生 DOM 输入框（完整支持桌面中文输入法、手机虚拟键盘与全屏模式）。
        /// 返回 true 表示已由浏览器层接管；false 表示需回退到 uGUI InputField 弹窗。
        /// </summary>
        public static bool TryOpenWebNamePrompt(string defaultName, Action<string> onConfirmed, Action onCancelled)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            MobilePlatform.EnsureBridge();
            pendingWebPromptConfirm = onConfirmed;
            pendingWebPromptCancel = onCancelled;

            try
            {
                int handled = CampusOpenNamePrompt(defaultName ?? string.Empty);
                if (handled == 1)
                {
                    WebGLInput.captureAllKeyboardInput = false;
                    return true;
                }
            }
            catch
            {
                // 回退 uGUI 弹窗
            }

            pendingWebPromptConfirm = null;
            pendingWebPromptCancel = null;
#endif
            return false;
        }

        public static void CancelPendingWebPrompt()
        {
            pendingWebPromptConfirm = null;
            pendingWebPromptCancel = null;
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = true;
#endif
        }

        internal static void HandleWebNamePromptResult(string payload)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = true;
#endif
            var confirm = pendingWebPromptConfirm;
            var cancel = pendingWebPromptCancel;
            pendingWebPromptConfirm = null;
            pendingWebPromptCancel = null;

            if (payload != null && payload.StartsWith("ok:", StringComparison.Ordinal))
            {
                confirm?.Invoke(payload.Substring(3));
            }
            else
            {
                cancel?.Invoke();
            }
        }
    }
}
