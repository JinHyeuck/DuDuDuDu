using TMPro;
using UnityEditor;
using UnityEngine;
using OJ.Dice;

namespace OJ.EditorTools
{
    /// <summary>
    /// 진화 갈래 선택 창(<see cref="UIEvolveChoiceDialog"/>)을 프리팹으로 굽는다.
    ///
    /// <b>같은 경로에 덮어쓴다.</b> GUID 가 유지되어 <c>DialogCatalog</c> 참조가 안 끊긴다.
    /// 굽고 나면 <c>OJ/개발/다이얼로그 카탈로그/훑어서 갱신</c> 을 한 번 돌려 등재할 것 —
    /// 등재를 빠뜨리면 진화 버튼을 눌러도 창이 안 뜬다(<c>UIService</c> 가 에러를 남긴다).
    /// 코드로 조립하므로 몇 번을 돌려도 같은 프리팹이 나온다.
    /// </summary>
    public static class EvolveChoiceUIPrefabBaker
    {
        private const string PrefabPath = "Assets/Prefab/Refactory/BattleScene/UIEvolveChoiceDialog.prefab";
        private const string HannaFontPath = "Assets/BMHANNAProOTF/BMHANNAProOTF SDF.asset";

        [MenuItem("OJ/개발/진화 선택 창/UI 프리팹 굽기")]
        private static void Bake()
        {
            // 폰트는 BM HANNA 하나다. 없으면 멈춘다 — 폰트 없이 구우면 한글이 전부 네모로 저장된다.
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HannaFontPath);
            if (font == null)
            {
                Debug.LogError("[굽기] 폰트가 없다: " + HannaFontPath + " — 프리팹을 만들지 않는다.");
                return;
            }

            string folder = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(font));
            var plain = AssetDatabase.LoadAssetAtPath<Material>(
                (folder + "/" + font.name + " Material_NoneOutLine.mat").Replace('\\', '/'));

            var temp = new GameObject("__EvolveChoiceBakeRoot");
            try
            {
                GameObject root = UIEvolveChoiceDialog.Create(temp.transform, font, plain).gameObject;
                root.transform.SetParent(null, false);

                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PrefabPath));

                bool existed = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool ok);
                Object.DestroyImmediate(root);

                if (!ok)
                {
                    Debug.LogError("[굽기] 프리팹 저장에 실패했다: " + PrefabPath);
                    return;
                }

                Debug.Log("[굽기] " + (existed ? "덮어썼다" : "새로 만들었다") + ": " + PrefabPath + System.Environment.NewLine +
                          "  다음: OJ/개발/다이얼로그 카탈로그/훑어서 갱신 을 돌려 등재할 것.");
            }
            finally
            {
                if (temp != null)
                    Object.DestroyImmediate(temp);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
        }
    }
}
