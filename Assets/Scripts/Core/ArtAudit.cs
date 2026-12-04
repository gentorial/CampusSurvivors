using System.Text;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 美术自检：启动时统计"数据里贴图字段为空"的敌人 / 武器 / 配件，
    /// 并在运行时按 id 从 Resources 兜底重载一次，避免美术静默丢失。
    ///
    /// 背景：贴图是通过 Resources.Load("Art/Enemies/&lt;id&gt;") 之类的路径在运行时读的，
    /// 一旦路径、文件名或导入设置变化，字段就会变成 null，
    /// 而画面只会"少个图"，不会报错 —— 极难发现。这里把整件事显式化。
    /// </summary>
    public static class ArtAudit
    {
        public static void Run(EnemyConfig[] enemies, WeaponConfig[] weapons, WeaponPartConfig[] parts)
        {
            var sb = new StringBuilder("[美术自检] ");

            int enemyMissing = 0, weaponMissing = 0, partMissing = 0;

            if (enemies != null)
            {
                for (int i = 0; i < enemies.Length; i++)
                {
                    var e = enemies[i];

                    if (e == null) continue;

                    if (e.sprite == null)
                    {
                        e.sprite = Resources.Load<Sprite>("Art/Enemies/" + e.enemyId);

                        if (e.sprite == null)
                        {
                            if (enemyMissing < 4) sb.Append($"敌人缺图:{e.enemyId} ");
                            enemyMissing++;
                        }
                    }
                }
            }

            if (weapons != null)
            {
                for (int i = 0; i < weapons.Length; i++)
                {
                    var w = weapons[i];

                    if (w == null) continue;

                    if (w.icon == null)
                    {
                        w.icon = Resources.Load<Sprite>("Art/Weapons/" + w.weaponId);

                        if (w.icon == null)
                        {
                            if (weaponMissing < 4) sb.Append($"武器缺图:{w.weaponId} ");
                            weaponMissing++;
                        }
                    }
                }
            }

            if (parts != null)
            {
                for (int i = 0; i < parts.Length; i++)
                {
                    var p = parts[i];

                    if (p == null) continue;

                    if (p.icon == null)
                    {
                        p.icon = Resources.Load<Sprite>("Art/Parts/" + p.partId);

                        if (p.icon == null)
                        {
                            if (partMissing < 4) sb.Append($"配件缺图:{p.partId} ");
                            partMissing++;
                        }
                    }
                }
            }

            sb.Append($"| 合计 敌人 {enemyMissing} / 武器 {weaponMissing} / 配件 {partMissing} 个缺图");

            if (enemyMissing + weaponMissing + partMissing > 0)
            {
                Debug.LogWarning(sb.ToString());
            }
            else
            {
                Debug.Log("[美术自检] 贴图全部就位");
            }
        }
    }
}
