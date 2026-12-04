using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 主角行走动画：三方向立绘（正面 7 帧 / 背面 6 帧 / 侧面 7 帧）。
    /// 帧按你给的顺序排列：left_1..7、back_1..6、front_1..7。
    ///   down  = 正面（往下走）
    ///   up    = 背面（往上走）
    ///   side  = 侧面（原图朝左，向右走时水平翻转）
    /// </summary>
    [DefaultExecutionOrder(1300)]
    public sealed class PlayerAvatar : MonoBehaviour
    {
        private const float FrameTime = 0.075f;
        private const float HeightMeters = 1.45f;

        private SpriteRenderer sr;
        private Transform root;

        /// <summary>暴露当前可见身体渲染器，供 PlayerController 受伤闪烁使用。</summary>
        public SpriteRenderer BodyRenderer => sr;

        private readonly Sprite[][] dirs = new Sprite[3][];

        /// <summary>每个方向的帧数：0=正面 1=背面 2=侧面。</summary>
        private readonly int[] frameCount = { 7, 6, 7 };

        private Vector3 lastPos;
        private float timer;
        private int frame;
        private int facing;
        private float facingTimer;

        public static void Attach(PlayerController player)
        {
            if (player == null) return;
            if (player.GetComponent<PlayerAvatar>() != null) return;

            player.gameObject.AddComponent<PlayerAvatar>();
        }

        private void Awake()
        {
            var visual = transform.Find("Visual");

            if (visual != null)
            {
                var old = visual.GetComponent<SpriteRenderer>();

                if (old != null) old.enabled = false;
            }

            string[] walkDirs = { "front", "back", "left" };

            for (int d = 0; d < 3; d++)
            {
                // 数实际存在的帧数（缺帧也不会越界）
                int found = 0;

                for (int f = 1; f <= 12; f++)
                {
                    if (SpriteLoader.Load($"Art/Player/walk/{walkDirs[d]}_{f}", 150f) != null) found++;
                    else break;
                }

                if (found > 0) frameCount[d] = found;

                dirs[d] = new Sprite[frameCount[d]];

                string dirName = d == 0 ? "down" : d == 1 ? "up" : "side";

                for (int f = 0; f < frameCount[d]; f++)
                {
                    var walk = SpriteLoader.Load($"Art/Player/walk/{walkDirs[d]}_{f + 1}", 150f);

                    if (walk != null)
                    {
                        dirs[d][f] = walk;
                        continue;
                    }

                    var hd = SpriteLoader.Load($"Art/Player/hd_{dirName}_{f}", 100f);

                    dirs[d][f] = hd != null ? hd : SpriteLoader.Load($"Art/Player/pixel_{dirName}_{f}", 32f);
                }
            }

            var go = new GameObject("Body");
            go.transform.SetParent(transform, false);

            root = go.transform;
            sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 1000;
            sr.sprite = dirs[0][0];

            float scale = 1f;

            if (sr.sprite != null && sr.sprite.bounds.size.y > 0.001f)
            {
                scale = HeightMeters / sr.sprite.bounds.size.y;
            }

            root.localScale = Vector3.one * scale;
            root.localPosition = new Vector3(0f, HeightMeters * 0.5f, 0f);

            lastPos = transform.position;
        }

        private void LateUpdate()
        {
            if (sr == null) return;

            Vector3 pos = transform.position;
            Vector3 delta = pos - lastPos;
            lastPos = pos;

            bool moving = delta.sqrMagnitude > 0.0000004f;

            if (moving)
            {
                float ax = Mathf.Abs(delta.x);
                float ay = Mathf.Abs(delta.y);

                // 迟滞：只有明显偏向某一轴才换朝向，斜着走不会抽搐
                int want = facing;

                if (ay > ax * 1.35f) want = delta.y > 0f ? 1 : 0;
                else if (ax > ay * 1.35f) want = 2;

                if (want != facing)
                {
                    facingTimer += Time.deltaTime;

                    if (facingTimer > 0.10f)
                    {
                        facing = want;
                        facingTimer = 0f;
                        frame = 0;
                    }
                }
                else
                {
                    facingTimer = 0f;
                }

                timer += Time.deltaTime;

                if (timer >= FrameTime)
                {
                    timer = 0f;
                    frame = (frame + 1) % Mathf.Max(1, frameCount[facing]);
                }

                // 原图侧面朝左：仅面向侧面且存在水平位移时更新翻转；上下朝向复位不翻转
                if (facing == 2)
                {
                    if (Mathf.Abs(delta.x) > 0.0001f) sr.flipX = delta.x > 0f;
                }
                else
                {
                    sr.flipX = false;
                }
            }
            else
            {
                timer = 0f;
                frame = 0;
            }

            int fc = Mathf.Max(1, frameCount[facing]);

            var sprite = dirs[facing][frame % fc];

            if (sprite != null) sr.sprite = sprite;

            // 帧里已经画了起伏，这里不再额外抬升
            root.localPosition = new Vector3(0f, HeightMeters * 0.5f, 0f);
        }
    }
}
