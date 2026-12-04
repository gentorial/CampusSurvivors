using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Campus.EditorTools
{
    /// <summary>
    /// 清理 Main 场景里"过期的序列化数据"，然后重新打包。
    ///
    /// 背景（这是打包后"进游戏看到旧版本"的根因）：
    ///   场景里的 [GameBootstrap] 对象把一整套 .asset 配置（敌人/武器/技能/配件/商店）
    ///   用 GUID 序列化进去了。编辑器里跑的时候，你看的是代码生成的 DefaultContent；
    ///   但打包后场景里的引用**优先级更高**，于是 exe 用的是几个月前那批老配置：
    ///   数值是旧的、贴图字段是空的（那些 .asset 里 sprite 全是 fileID: 0）。
    ///
    /// 修法：把场景里的引用全部清空，让 GameBootstrap 回退到 DefaultContent
    ///   （代码路径：CountNonNull(...) == 0 → 用内存默认表）。
    /// </summary>
    public static class SceneCleaner
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Tools/Campus/清理场景数据并打包")]
        public static void CleanAndBuild()
        {
            CleanScene();

            BuildGame.BuildWindows();
        }

        [MenuItem("Tools/Campus/只清理场景数据")]
        public static void CleanScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var roots = scene.GetRootGameObjects();

            var keep = new List<GameObject>();
            var drop = new List<GameObject>();

            for (int i = 0; i < roots.Length; i++)
            {
                var go = roots[i];

                if (go == null) continue;

                if (go.name == "[GameBootstrap]") keep.Add(go);
                else drop.Add(go);
            }

            // 删掉别的根对象（旧相机、旧 UI 之类），运行时都会重新建
            for (int i = 0; i < drop.Count; i++)
            {
                if (drop[i] != null) Object.DestroyImmediate(drop[i]);
            }

            for (int i = 0; i < keep.Count; i++)
            {
                var bootstrap = keep[i].GetComponent<GameBootstrap>();

                if (bootstrap == null) continue;

                var so = new SerializedObject(bootstrap);

                string[] fields =
                {
                    "config",
                    "enemyTypes", "weaponTypes", "skillTypes",
                    "talentTree", "fireTalentTree", "poisonTalentTree", "electricTalentTree",
                    "weaponParts",
                };

                for (int f = 0; f < fields.Length; f++)
                {
                    var prop = so.FindProperty(fields[f]);

                    if (prop == null) continue;

                    if (prop.isArray) prop.arraySize = 0;
                    else prop.objectReferenceValue = null;
                }

                // 已经删掉的商店字段也顺手清掉（历史残留）
                var shop = so.FindProperty("shopItems");

                if (shop != null && shop.isArray) shop.arraySize = 0;

                so.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            AssetDatabase.SaveAssets();

            Debug.Log($"[场景] 已清理 {ScenePath}：保留 {keep.Count} 个根对象，删除 {drop.Count} 个，序列化配置引用已清空");
        }
    }
}
