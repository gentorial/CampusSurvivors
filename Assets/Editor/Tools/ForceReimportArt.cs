using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    public static class ForceReimportArt
    {
        public static void Run()
        {
            AssetDatabase.ImportAsset("Assets/Resources/Art", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);

            AssetDatabase.Refresh();

            Debug.Log("[重导入] Assets/Resources/Art 已强制重新导入");
        }
    }
}
