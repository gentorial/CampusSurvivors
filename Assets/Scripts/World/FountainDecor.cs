using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 水上报告厅的喷泉演出。
    ///
    /// 锚点数据来自抠图脚本（同一个圆心既擦底图又取贴图），
    /// 所以贴图和底图的水圈天然对齐，不会出现"两层喷泉错位"。
    /// 贴图按 64 PPU 原尺寸摆放（scale=1），不做二次缩放。
    /// </summary>
    public sealed class FountainDecor : MonoBehaviour
    {
        private sealed class Piece
        {
            public SpriteRenderer body;
            public Transform root;
            public Vector3 basePos;
            public float phase;
        }

        private const string MapId = "water_hall";

        // 相对坐标（0~1，原点左下），由 fountains_v2.py 输出的圆心换算
        private static readonly Vector2[] Spots =
        {
            new Vector2(0.3653f, 0.5588f),
            new Vector2(0.6875f, 0.5221f),
        };

        private readonly System.Collections.Generic.List<Piece> pieces =
            new System.Collections.Generic.List<Piece>(2);

        private string builtFor;

        public static FountainDecor Create(Transform parent)
        {
            var go = new GameObject("[FountainDecor]");
            go.transform.SetParent(parent, false);

            return go.AddComponent<FountainDecor>();
        }

        private void OnEnable()
        {
            MapManager.MapChanged += HandleMapChanged;
            if (MapManager.Instance != null) HandleMapChanged(null, MapManager.Instance.CurrentMapId);
        }

        private void OnDisable()
        {
            MapManager.MapChanged -= HandleMapChanged;
        }

        private void HandleMapChanged(string prevMapId, string newMapId)
        {
            if (newMapId != MapId)
            {
                if (builtFor != null) Clear();
                return;
            }

            if (builtFor != MapId) Build();
        }

        private void Update()
        {
            if (builtFor == MapId && pieces.Count > 0) Animate();
        }

        private void Clear()
        {
            for (int i = 0; i < pieces.Count; i++)
            {
                var piece = pieces[i];

                if (piece != null && piece.root != null) Destroy(piece.root.gameObject);
                else if (piece != null && piece.body != null) Destroy(piece.body.gameObject);
            }

            pieces.Clear();
            builtFor = null;
        }

        private void Build()
        {
            Clear();

            var map = MapManager.Instance;
            var data = map != null ? map.CurrentMap : null;

            if (data == null) return;

            float w = data.WidthMeters;
            float h = data.HeightMeters;

            for (int i = 0; i < Spots.Length; i++)
            {
                var sprite = Resources.Load<Sprite>("Art/Maps/water_hall_fountain_" + i);

                if (sprite == null) continue;

                var root = new GameObject("Fountain" + i).transform;
                root.SetParent(transform, false);

                var pos = new Vector3(Spots[i].x * w - w * 0.5f, Spots[i].y * h - h * 0.5f, 0f);
                root.localPosition = pos;

                // 主体：抠出来的喷泉水花（原尺寸摆放）
                var bodyGo = new GameObject("Body");
                bodyGo.transform.SetParent(root, false);

                var body = bodyGo.AddComponent<SpriteRenderer>();
                body.sprite = sprite;
                body.sortingOrder = -900;

                pieces.Add(new Piece
                {
                    root = root,
                    body = body,
                    basePos = pos,
                    phase = i * 1.9f,
                });
            }

            builtFor = MapId;
        }

        private void Animate()
        {
            float t = Time.time;

            for (int i = 0; i < pieces.Count; i++)
            {
                var p = pieces[i];

                if (p.body == null) continue;

                // 水柱涌动：极小幅上下 + 纵向呼吸（不破坏对齐）
                float bob = Mathf.Sin(t * 2.1f + p.phase) * 0.02f;
                float breath = 1f + Mathf.Sin(t * 3.4f + p.phase) * 0.018f;

                p.root.localPosition = p.basePos + new Vector3(0f, bob, 0f);
                p.body.transform.localScale = new Vector3(1f, breath, 1f);

                var c = p.body.color;
                c.a = 0.96f;
                p.body.color = c;
            }
        }
    }
}
