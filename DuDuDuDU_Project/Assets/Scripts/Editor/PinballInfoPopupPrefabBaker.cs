using TMPro;
using UnityEditor;
using UnityEngine;
using OJ.Pinball;

namespace OJ.EditorTools
{
    /// <summary>
    /// <see cref="UIPinballInfoPopup"/>(핀볼 보상 안내 창) 프리팹을 굽는다. 같은 경로에 덮어써 GUID 가 유지된다.
    /// 처음 구운 뒤에는 <c>OJ/개발/다이얼로그 카탈로그/훑어서 갱신</c> 을 이어서 돌릴 것.
    /// </summary>
    public static class PinballInfoPopupPrefabBaker
    {
        private const string PrefabPath = "Assets/Prefab/UI/UIPinballInfoPopup.prefab";
        private const string FontPath = "Assets/BMHANNAProOTF/BMHANNAProOTF SDF.asset";

        [MenuItem("OJ/개발/핀볼/안내 창 굽기")]
        public static void Bake()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null)
            {
                Debug.LogError("[핀볼 안내 창] 폰트가 없다: " + FontPath + " — 굽기를 멈춘다(폰트는 BM HANNA 고정).");
                return;
            }

            var temp = new GameObject("__PinballInfoBakeRoot");
            try
            {
                UIPinballInfoPopup dialog = UIPinballInfoPopup.Create(temp.transform, font);
                GameObject root = dialog.gameObject;
                root.transform.SetParent(null, false);

                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PrefabPath));
                bool existed = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool ok);
                Object.DestroyImmediate(root);

                if (!ok)
                {
                    Debug.LogError("[핀볼 안내 창] 저장 실패: " + PrefabPath);
                    return;
                }

                AssetDatabase.SaveAssets();
                Debug.Log("[핀볼 안내 창] " + (existed ? "덮어썼다" : "새로 만들었다") + ": " + PrefabPath);
            }
            finally
            {
                if (temp != null)
                    Object.DestroyImmediate(temp);
            }
        }
    }
}
