using System.Text;
using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>排查"贴图丢失"：直接检查 Resources 下的贴图能不能作为 Sprite 载入。</summary>
    public static class ArtProbe
    {
        [MenuItem("Tools/Campus/排查贴图")]
        public static void Run()
        {
            var sb = new StringBuilder();

            sb.AppendLine("=== ArtProbe ===");

            string[] enemyIds = { "Enemy_A_A_001", "Enemy_B_A_001", "Enemy_D_A_001", "Enemy_E_BOSS_001" };
            for (int i = 0; i < enemyIds.Length; i++)
            {
                var s = Resources.Load<Sprite>("Art/Enemies/" + enemyIds[i]);
                sb.AppendLine($"敌人 {enemyIds[i]} → {(s == null ? "NULL" : s.name + " " + s.rect.size)}");
            }

            string[] weaponIds = { "A_01", "B_01", "E_02" };
            for (int i = 0; i < weaponIds.Length; i++)
            {
                var s = Resources.Load<Sprite>("Art/Weapons/" + weaponIds[i]);
                sb.AppendLine($"武器 {weaponIds[i]} → {(s == null ? "NULL" : s.name + " " + s.rect.size)}");
            }

            string[] partIds = { "parts_C_0_001", "parts_B_0_013" };
            for (int i = 0; i < partIds.Length; i++)
            {
                var s = Resources.Load<Sprite>("Art/Parts/" + partIds[i]);
                sb.AppendLine($"配件 {partIds[i]} → {(s == null ? "NULL" : s.name + " " + s.rect.size)}");
            }

            // 直接按路径看资源能不能被 Resources 系统看见
            sb.AppendLine($"Resources 下 Art/Enemies 文件数（AssetDatabase）：{AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/Resources/Art/Enemies" }).Length}");
            sb.AppendLine($"Resources 下 Art/Weapons 文件数：{AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/Resources/Art/Weapons" }).Length}");
            sb.AppendLine($"Resources 下 Art/Parts 文件数：{AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/Resources/Art/Parts" }).Length}");

            Debug.Log(sb.ToString());
        }
    }
}
