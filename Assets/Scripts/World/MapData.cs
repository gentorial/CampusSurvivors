using System;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 地图定义（JSON 反序列化用）。
    ///
    /// 坐标系：米，原点在地图中心，y 向上。
    /// 一张图 = widthTiles x heightTiles 个 1 米格，tilePixels 是每格像素数（32）。
    /// 这些字段名必须和 Assets/Resources/Maps/*.json 完全一致，
    /// 因为 Unity 的 JsonUtility 是按字段名直接映射的（不支持改名）。
    ///
    /// 【坐标必须写成对象】
    ///  JsonUtility 不会把 {"x":0,"y":-12.5} 自动转成 Vector2，
    ///  也不支持 [0, -12.5] 数组（那样会静默得到 (0,0)）。
    ///  所以 spawn / rect / spawnAt 全部由下面的 MapPoint / MapRect 接住。
    /// </summary>
    [Serializable]
    public sealed class MapData
    {
        public string id;
        public string displayName;

        public int widthTiles = 32;
        public int heightTiles = 32;
        public int tilePixels = 32;

        /// <summary>Resources 下的背景图路径，例如 Art/Maps/sakura_avenue</summary>
        public string background;

        /// <summary>玩家进图时的出生点（世界坐标，米）</summary>
        public MapPoint spawn;

        /// <summary>传送门：踩进 rect 区域就切到 target</summary>
        public MapPortalData[] portals;

        /// <summary>阻挡矩形：建筑 / 水面 / 绿篱 / 树干的碰撞体</summary>
        public MapRect[] colliders;

    /// <summary>水面区域：水鸟只能在这几块里活动</summary>
    public MapRect[] water;

        public string[] notes;

        /// <summary>地图难度：1 简单 / 2 中等 / 3 困难 / 4 终局</summary>
        public int tier;

        /// <summary>遮挡层（树冠等），按 order 叠在角色上方</summary>
        public MapOccluder[] occluders;

        /// <summary>郭沫若广场的雕像：撞两次 + 第三次招 BOSS。</summary>
        public MapStatue statue;

        /// <summary>操场跑道（内外椭圆）：沿跑道跑满圈数提前刷 BOSS。</summary>
        public TrackZone track;

        /// <summary>操场球门：BOSS 冲进这里就「进球」。</summary>
        public MapRect[] goalZones;

        /// <summary>樱花大道的樱花树：穿过计数，全过后提前刷出期中考试。</summary>
        public TableZone[] treeZones;

        /// <summary>食堂餐桌：踩上去计数，全部踩过提前刷 BOSS。</summary>
        public TableZone[] tableZones;

        /// <summary>墙段（可以是斜线）：两点 + 厚度，米。</summary>
        public MapWall[] walls;

        /// <summary>遮挡淡出区（左下角 + 宽高，米）：角色进入后变半透明。</summary>
        public MapRect[] fadeZones;

        /// <summary>KTX 实验大厅诊断校准台：四座全部踩点读条完成后提前召唤 BOSS。</summary>
        public DiagnosticStation[] diagnosticStations;

        /// <summary>布局数据固定换算：32 像素 = 1 米</summary>
        public const float PixelsPerMeter = 32f;

        /// <summary>地图宽（米）。数据缺失时至少 1 米，避免除零/负边界</summary>
        public float WidthMeters => Mathf.Max(1f, widthTiles * tilePixels / PixelsPerMeter);

        /// <summary>地图高（米）</summary>
        public float HeightMeters => Mathf.Max(1f, heightTiles * tilePixels / PixelsPerMeter);

        /// <summary>玩家出生点；json 里没写时给一个地图中心偏下的安全默认值</summary>
        public Vector2 SpawnPoint => spawn != null ? spawn.ToVector2() : new Vector2(0f, -12f);
    }

    /// <summary>二维点（米，世界坐标）</summary>
    [Serializable]
    public sealed class MapPoint
    {
        public float x;
        public float y;

        public Vector2 ToVector2() => new Vector2(x, y);
    }

    /// <summary>矩形（米）：x / y 左下角，w / h 宽高</summary>
    [Serializable]
    public sealed class MapRect
    {
        public float x;
        public float y;
        public float w;
        public float h;

        public Rect ToRect() => new Rect(x, y, w, h);

        public Vector2 Center => new Vector2(x + w * 0.5f, y + h * 0.5f);

        public bool Contains(Vector2 p) =>
            p.x >= x && p.x <= x + w && p.y >= y && p.y <= y + h;
    }

    /// <summary>传送门：rect 是触发区域，spawnAt 是目标地图的落点</summary>
    [Serializable]
    public sealed class MapPortalData
    {
        public string target;
        public MapRect rect;
        public MapPoint spawnAt;
        public string label;

        /// <summary>目标地图难度：1 简单 / 2 中等 / 3 困难（决定传送门颜色和粒子）</summary>
        public int tier;
    }

    /// <summary>
    /// 遮挡层：树冠 / 高树在背景图上切出来的一小块透明贴图。
    /// 玩家或敌人走到它后面时，由 MapOccluderLayer 把它淡下去。
    /// 坐标同样是米、原点地图中心、y 向上。
    /// </summary>
    /// <summary>雕像交互配置。</summary>
    [Serializable]
    public sealed class MapStatue
    {
        public float x;
        public float y;
        public float radius = 1.1f;

        /// <summary>雕像在地图上的高度（米），用来定缩放与气泡高度。</summary>
        public float height = 4f;

        public string[] lines = new string[0];
        public string bossId = "Enemy_C_B_001";
    }

    /// <summary>跑道：内外椭圆 + 需要的圈数。</summary>
    [Serializable]
    public sealed class TrackZone
    {
        public float cx;
        public float cy;
        public float innerX = 12f;
        public float innerY = 4f;
        public float outerX = 15f;
        public float outerY = 6f;
        public int laps = 3;

        /// <summary>点是否落在跑道环带内（椭圆归一化半径）。</summary>
        public bool Contains(Vector2 p)
        {
            float dx = p.x - cx;
            float dy = p.y - cy;

            float outer = (dx * dx) / (outerX * outerX) + (dy * dy) / (outerY * outerY);

            if (outer > 1f) return false;

            float inner = (dx * dx) / (innerX * innerX) + (dy * dy) / (innerY * innerY);

            return inner >= 1f;
        }

        /// <summary>沿椭圆的极角（度），用于统计跑圈进度。</summary>
        public float AngleOf(Vector2 p)
        {
            return Mathf.Atan2((p.y - cy) / outerY, (p.x - cx) / outerX) * Mathf.Rad2Deg;
        }
    }

    /// <summary>KTX 实验大厅诊断校准台（圆心 + 半径，米）。</summary>
    [Serializable]
    public sealed class DiagnosticStation
    {
        public float x;
        public float y;
        public float r = 1.8f;

        public Vector2 Center => new Vector2(x, y);

        public bool Contains(Vector2 p)
        {
            float rad = Mathf.Max(0.4f, r);
            float dx = p.x - x;
            float dy = p.y - y;
            return dx * dx + dy * dy <= rad * rad;
        }
    }

    /// <summary>一张餐桌（中心点 + 尺寸；round=true 表示圆桌）。</summary>
    [Serializable]
    public sealed class TableZone
    {
        public float x;
        public float y;
        public float w = 2f;
        public float h = 1f;
        public bool round;

        public bool Contains(Vector2 p)
        {
            float dx = p.x - x;
            float dy = p.y - y;

            if (round)
            {
                float rx = Mathf.Max(0.1f, w * 0.5f);
                float ry = Mathf.Max(0.1f, h * 0.5f);

                return (dx * dx) / (rx * rx) + (dy * dy) / (ry * ry) <= 1f;
            }

            return Mathf.Abs(dx) <= w * 0.5f && Mathf.Abs(dy) <= h * 0.5f;
        }
    }

    /// <summary>一段墙：从 (x1,y1) 到 (x2,y2)，以 thickness 为厚度。</summary>
    [Serializable]
    public sealed class MapWall
    {
        public float x1;
        public float y1;
        public float x2;
        public float y2;
        public float thickness = 0.3f;

        public Vector2 A => new Vector2(x1, y1);
        public Vector2 B => new Vector2(x2, y2);
    }

    [Serializable]
    public sealed class MapOccluder
    {
        public string sprite;
        public float x;
        public float y;
        public float w;
        public float h;

        public Rect ToRect() => new Rect(x - w * 0.5f, y - h * 0.5f, w, h);
    }
}

