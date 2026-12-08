using System;
using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// Any% 速通排行榜弹窗（极简直角居中窗，风格对齐设置/关于弹窗）。
    /// 每次打开时按需拉取 Top 50，不主动在后台发请求。
    /// </summary>
    public sealed class LeaderboardPanel : MonoBehaviour
    {
        private const float DialogW = 760f;
        private const float DialogH = 680f;
        private const float PadX = 42f;
        private const float ContentW = DialogW - PadX * 2f;
        private const float RowH = 44f;

        private Action onClose;
        private RectTransform listContent;
        private Text statusText;
        private Button refreshBtn;
        private Coroutine fetchRoutine;

        public bool IsOpen => gameObject.activeSelf;

        public static LeaderboardPanel Create(Transform parent, Action onClose)
        {
            var go = new GameObject("LeaderboardPanel");
            go.transform.SetParent(parent, false);

            var panel = go.AddComponent<LeaderboardPanel>();
            panel.onClose = onClose;
            panel.Build();
            go.SetActive(false);
            return panel;
        }

        public void Show()
        {
            gameObject.SetActive(true);
            Refresh();
        }

        public void Hide()
        {
            StopFetch();
            gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            StopFetch();
        }

        private void StopFetch()
        {
            if (fetchRoutine != null)
            {
                StopCoroutine(fetchRoutine);
                fetchRoutine = null;
            }
            if (refreshBtn != null) refreshBtn.interactable = true;
        }

        private void Build()
        {
            var bg = gameObject.AddComponent<Image>();
            bg.sprite = SpriteFactory.Square;
            bg.color = UiFlatKit.ScrimBg;
            bg.raycastTarget = true;
            UiFlatKit.Stretch(bg.rectTransform);

            var box = UiFlatKit.CreateBorderedBox(
                transform, "Dialog", UiFlatKit.DialogBg, UiFlatKit.BorderSubtle, 1f);
            box.Root.anchorMin = new Vector2(0.5f, 0.5f);
            box.Root.anchorMax = new Vector2(0.5f, 0.5f);
            box.Root.pivot = new Vector2(0.5f, 0.5f);
            box.Root.sizeDelta = new Vector2(DialogW, DialogH);
            box.Root.anchoredPosition = Vector2.zero;
            UiFitBox.Attach(box.Root, DialogW, DialogH, 24f, 24f);

            var title = UiFlatKit.CreateText(
                box.Root, "Title", "Any% 速通榜", 34, UiFlatKit.TextMain, TextAnchor.MiddleCenter);
            UiFlatKit.SetTopRect(title.rectTransform, PadX, -28f, ContentW, 44f);

            // 表头
            var headerRank = UiFlatKit.CreateText(box.Root, "HeadRank", "#", 20, UiFlatKit.TextDim, TextAnchor.MiddleCenter);
            UiFlatKit.SetTopRect(headerRank.rectTransform, PadX, -88f, 76f, 32f);

            var headerName = UiFlatKit.CreateText(box.Root, "HeadName", "玩家", 20, UiFlatKit.TextDim, TextAnchor.MiddleLeft);
            UiFlatKit.SetTopRect(headerName.rectTransform, PadX + 92f, -88f, 404f, 32f);

            var headerTime = UiFlatKit.CreateText(box.Root, "HeadTime", "用时", 20, UiFlatKit.TextDim, TextAnchor.MiddleRight);
            UiFlatKit.SetTopRect(headerTime.rectTransform, PadX + 506f, -88f, 170f, 32f);

            var topDiv = UiFlatKit.CreateDivider(box.Root, "TopDiv", UiFlatKit.BorderSubtle);
            UiFlatKit.SetTopRect(topDiv.rectTransform, PadX, -124f, ContentW, 1f);

            // 滚动列表
            var scroll = UiFlatKit.CreateVerticalScroll(box.Root, "ListScroll", out listContent);
            UiFlatKit.SetTopRect((RectTransform)scroll.transform, PadX, -126f, ContentW, 456f);

            statusText = UiFlatKit.CreateText(
                box.Root, "Status", "", 22, UiFlatKit.TextSub, TextAnchor.MiddleCenter, wrap: true);
            UiFlatKit.SetTopRect(statusText.rectTransform, PadX, -310f, ContentW, 64f);

            var bottomDiv = UiFlatKit.CreateDivider(box.Root, "BottomDiv", UiFlatKit.Divider);
            UiFlatKit.SetTopRect(bottomDiv.rectTransform, PadX, -586f, ContentW, 1f);

            // 底部按钮行
            refreshBtn = UiFlatKit.CreateFlatButton(
                box.Root, "刷新", 22, new Vector2(132f, 46f), Refresh,
                UiFlatKit.AccentBlue, new Color(0.56f, 0.82f, 1f, 0.12f));
            UiFlatKit.SetTopRect((RectTransform)refreshBtn.transform, DialogW * 0.5f - 146f, -606f, 132f, 46f);

            var backBtn = UiFlatKit.CreateFlatButton(
                box.Root, "返回", 22, new Vector2(132f, 46f), () => onClose?.Invoke());
            UiFlatKit.SetTopRect((RectTransform)backBtn.transform, DialogW * 0.5f + 14f, -606f, 132f, 46f);
        }

        private void Refresh()
        {
            if (!gameObject.activeInHierarchy) return;

            StopFetch();
            ClearRows();
            statusText.color = UiFlatKit.TextSub;
            statusText.text = "加载中…";
            statusText.gameObject.SetActive(true);
            refreshBtn.interactable = false;

            fetchRoutine = StartCoroutine(LeaderboardClient.FetchTop(LeaderboardClient.DefaultLimit, OnFetched));
        }

        private void OnFetched(LeaderboardClient.RunEntry[] runs, string error)
        {
            fetchRoutine = null;
            if (refreshBtn != null) refreshBtn.interactable = true;

            if (!string.IsNullOrEmpty(error) || runs == null)
            {
                ClearRows();
                statusText.color = UiFlatKit.BossRed;
                statusText.text = "连接失败，请稍后重试";
                statusText.gameObject.SetActive(true);
                return;
            }

            if (runs.Length == 0)
            {
                ClearRows();
                statusText.color = UiFlatKit.TextSub;
                statusText.text = "暂无记录";
                statusText.gameObject.SetActive(true);
                return;
            }

            statusText.gameObject.SetActive(false);
            RenderRows(runs);
        }

        private void ClearRows()
        {
            if (listContent == null) return;

            for (int i = listContent.childCount - 1; i >= 0; i--)
            {
                Destroy(listContent.GetChild(i).gameObject);
            }

            listContent.sizeDelta = new Vector2(0f, 0f);
            listContent.anchoredPosition = Vector2.zero;
        }

        private void RenderRows(LeaderboardClient.RunEntry[] runs)
        {
            ClearRows();

            for (int i = 0; i < runs.Length; i++)
            {
                var entry = runs[i];
                if (entry == null) continue;

                int rank = i + 1;
                float y = -i * RowH;

                var rowRt = UiFlatKit.CreateRect(listContent, $"Row_{rank}");
                UiFlatKit.SetTopRect(rowRt, 0f, y, ContentW, RowH);

                if (i % 2 == 0)
                {
                    var stripe = rowRt.gameObject.AddComponent<Image>();
                    stripe.sprite = SpriteFactory.Square;
                    stripe.color = new Color(1f, 1f, 1f, 0.028f);
                    stripe.raycastTarget = false;
                }

                Color rankColor = RankColor(rank);
                var rankTxt = UiFlatKit.CreateText(rowRt, "Rank", rank.ToString(), 22, rankColor, TextAnchor.MiddleCenter);
                UiFlatKit.SetTopRect(rankTxt.rectTransform, 0f, 0f, 76f, RowH);

                // 裁切容器：避免超长用户名盖住右侧用时列
                var nameClip = UiFlatKit.CreateRect(rowRt, "NameClip");
                UiFlatKit.SetTopRect(nameClip, 92f, 0f, 404f, RowH);
                nameClip.gameObject.AddComponent<RectMask2D>();

                var nameTxt = UiFlatKit.CreateText(
                    nameClip, "Name", entry.name ?? string.Empty, 22,
                    rank <= 3 ? UiFlatKit.TextMain : UiFlatKit.TextBody, TextAnchor.MiddleLeft);
                nameTxt.supportRichText = false;
                UiFlatKit.Stretch(nameTxt.rectTransform);

                var timeTxt = UiFlatKit.CreateText(
                    rowRt, "Time", LeaderboardClient.FormatTime(entry.ms), 22,
                    rank == 1 ? UiFlatKit.AccentGold : UiFlatKit.AccentBlue, TextAnchor.MiddleRight);
                UiFlatKit.SetTopRect(timeTxt.rectTransform, 506f, 0f, 170f, RowH);

                var div = UiFlatKit.CreateDivider(rowRt, "Div", UiFlatKit.Divider);
                UiFlatKit.SetTopRect(div.rectTransform, 0f, -(RowH - 1f), ContentW, 1f);
            }

            listContent.sizeDelta = new Vector2(0f, runs.Length * RowH);
            listContent.anchoredPosition = Vector2.zero;
        }

        private static Color RankColor(int rank)
        {
            switch (rank)
            {
                case 1: return UiFlatKit.AccentGold;
                case 2: return new Color(0.84f, 0.89f, 0.96f, 1f);
                case 3: return new Color(0.90f, 0.65f, 0.45f, 1f);
                default: return UiFlatKit.TextDim;
            }
        }
    }
}
