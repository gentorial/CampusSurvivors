using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 美术导入规则：保证 Resources/Art 下的贴图**永远是 Sprite**。
    ///
    /// 背景：项目里所有美术都是运行时用
    ///   Resources.Load&lt;Sprite&gt;("Art/Enemies/&lt;id&gt;")
    /// 读的。一旦某张贴图被 Unity 按默认设置导成 Texture（而不是 Sprite），
    /// Resources.Load&lt;Sprite&gt; 会返回 null —— 表现就是"敌人 / 武器 / 配件贴图丢失"，
    /// 而且不报任何错，极难发现。
    ///
    /// 这个 Postprocessor 把规则写死，任何人（或任何脚本）重新导入都不会再丢图。
    /// </summary>
    public sealed class ArtImportSettings : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/Art/")) return;

            var importer = (TextureImporter)assetImporter;

            bool isMap = assetPath.Contains("/Art/Maps/");

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 4096;

            // 地图是像素画：必须 Point 采样 + 无压缩，否则会出现糊边/色带
            if (isMap)
            {
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else
            {
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            }

            // 每个目录的像素密度不同：地图是 64，敌人/配件 128，武器 96
            importer.spritePixelsPerUnit = PpuFor(assetPath);
        }

        private static float PpuFor(string path)
        {
            if (path.Contains("/Art/Maps/")) return 64f;
            if (path.Contains("/Art/Weapons/")) return 96f;
            if (path.Contains("/Art/Player/")) return 100f;

            return 128f;
        }
    }
}
