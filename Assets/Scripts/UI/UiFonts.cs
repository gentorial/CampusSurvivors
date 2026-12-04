using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 全局字体唯一提供器：内置思源黑体（Source Han Sans SC）静态子集，
    /// 解决 WebGL / Linux 等无系统中文环境下的方块乱码问题。
    /// </summary>
    public static class UiFonts
    {
        public const string ResourcePath = "Fonts/SourceHanSansSC";

        private static Font cached;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            cached = null;
        }

        /// <summary>全局默认中文字体（优先加载内置思源黑体，缺失时逐级回退）。</summary>
        public static Font Default
        {
            get
            {
                if (cached != null) return cached;

                cached = Resources.Load<Font>(ResourcePath);

                if (cached == null) cached = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

                if (cached == null) cached = Resources.GetBuiltinResource<Font>("Arial.ttf");

                if (cached == null)
                {
                    cached = Font.CreateDynamicFontFromOSFont(
                        new[] { "Source Han Sans SC", "Noto Sans SC", "Microsoft YaHei", "SimHei", "Arial" }, 40);
                }

                return cached;
            }
        }
    }
}
