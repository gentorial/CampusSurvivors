using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 暂停嵌套自检：验证「升级面板 → 选武器窗口」叠加时不会永久卡住。
    ///
    /// 【复现的故障】
    ///  原来每个面板各自记 previousTimeScale：
    ///    升级面板 previous=1，设 0
    ///    选武器窗口 previous=0，设 0
    ///    升级面板关闭 → 还原 1（以为自己是最后一层）
    ///    选武器窗口关闭 → 还原 0 ← 没人再恢复，永久卡死
    ///  修法是引用计数（GamePause），这里按同样顺序 Push/Pop 验证结果。
    /// </summary>
    public static class PauseStackProbe
    {
        public static void Run()
        {
            var a = new GameObject("panelA");
            var b = new GameObject("panelB");

            GamePause.Clear();

            Debug.Log($"[暂停自检] 初始 timeScale={Time.timeScale:0.##}（应 1）");

            GamePause.Push(a);

            Debug.Log($"[暂停自检] 升级面板打开 → {Time.timeScale:0.##}（应 0）");

            GamePause.Push(b);

            Debug.Log($"[暂停自检] 选武器窗口打开 → {Time.timeScale:0.##}（应 0）");

            // 关键顺序：先关外层（升级面板），再关内层（选武器）
            GamePause.Pop(a);

            Debug.Log($"[暂停自检] 升级面板关闭（内层还开着）→ {Time.timeScale:0.##}（应仍为 0★）");

            GamePause.Pop(b);

            Debug.Log($"[暂停自检] 选武器窗口关闭 → {Time.timeScale:0.##}（应 1）");

            bool ok = Mathf.Approximately(Time.timeScale, 1f);

            Debug.Log(ok
                ? "[暂停自检] 结论：嵌套暂停正确恢复，不会卡死。"
                : "[暂停自检] ★结论：timeScale 没恢复，会卡死。");

            // 反向顺序再测一遍（内层先关）
            GamePause.Clear();
            GamePause.Push(a);
            GamePause.Push(b);
            GamePause.Pop(b);

            float mid = Time.timeScale;

            GamePause.Pop(a);

            Debug.Log($"[暂停自检] 反向顺序：内层先关 mid={mid:0.##}（应 0）→ 全关 {Time.timeScale:0.##}（应 1）");

            // 重复 Push 不应泄露
            GamePause.Clear();
            GamePause.Push(a);
            GamePause.Push(a);
            GamePause.Pop(a);

            Debug.Log($"[暂停自检] 重复 Push 后单次 Pop → {Time.timeScale:0.##}（应 1，不泄露）");

            GamePause.Clear();

            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);

            Debug.Log("[暂停自检] 完成。");
        }
    }
}
