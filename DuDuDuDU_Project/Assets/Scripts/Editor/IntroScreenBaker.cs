using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using OJ.SceneFlow;
using OJ.Utils;

namespace OJ.EditorTools
{
    /// <summary>
    /// TitleScene(첫 로딩 화면)에 인트로 시안(`Art/0PSD/Intro.psd`)을 굽는다. 기록은 `Docs/IntroArtPort.md`.
    ///
    /// 씬 YAML 을 만지지 않고 API 로만 고쳐 저장한다(AGENTS 절대 규칙 3).
    /// <b>두 번 눌러도 안전하다</b> — 캔버스 아래 <c>Intro</c> 를 지우고 다시 만든다. 손 수정은 사라진다.
    /// </summary>
    public static class IntroScreenBaker
    {
        private const string TitleScenePath = "Assets/Scenes/TitleScene.unity";
        private const string RootName = "Intro";

        /// <summary>예전 자리표시(회색 판 + "TitleScene" 글자). 있으면 지운다.</summary>
        private static readonly string[] Placeholders = { "Image", "Text (TMP)" };

        /// <summary>
        /// 눈 자리 — PSD 배경 레이어(눈이 박힌 그림)에서 빨간 점 무리를 찾아 잰 중심(시안 좌표).
        /// 배경은 눈 없는 <c>Intro/Bg</c> 를 깔고 그 위에 눈 그림을 얹어 켰다 끈다.
        /// 큰 눈은 PSD 에서 폭 48 이상, 작은 눈은 그 아래. (704, 846) 은 레이아웃 그룹의 견본 자리다.
        /// </summary>
        private static readonly Vector2[] BigEyes =
        {
            new Vector2(95, 155), new Vector2(977, 221), new Vector2(83, 687), new Vector2(943, 791),
            new Vector2(939, 1025), new Vector2(75, 1067), new Vector2(201, 1239), new Vector2(977, 1293),
            new Vector2(755, 1337), new Vector2(149, 1467), new Vector2(903, 1489), new Vector2(49, 1775),
            new Vector2(969, 1777),
        };

        private static readonly Vector2[] SmallEyes =
        {
            new Vector2(704, 846), new Vector2(397, 1079), new Vector2(713, 1109), new Vector2(563, 1271),
        };

        private const float EyeScale = 4f;
        private const float CharacterFrameSeconds = 0.2f; // 장비 화면 캐릭터와 같은 간격
        private const float FireFrameSeconds = 0.1f;      // 로비 모닥불과 같은 간격

        [MenuItem("OJ/개발/인트로/타이틀 씬 인트로 굽기")]
        public static void Bake()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogError("[인트로] 저장 안 된 씬이 열려 있다. 먼저 저장하거나 되돌리고 다시 누른다: " + SceneManager.GetSceneAt(i).name);
                    return;
                }
            }

            string activePath = SceneManager.GetActiveScene().path;
            UiBakeKit.ClearCache();
            var log = new StringBuilder("[인트로] TitleScene 굽기\n");

            Scene scene = EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Single);
            try
            {
                Canvas canvas = FindCanvas(scene);
                if (canvas == null)
                {
                    Debug.LogError("[인트로] TitleScene 에 루트 Canvas 가 없다.");
                    return;
                }

                BakeInto(canvas.transform, log);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Verify(canvas.transform, log);
            }
            finally
            {
                if (!string.IsNullOrEmpty(activePath) && activePath != TitleScenePath)
                    EditorSceneManager.OpenScene(activePath, OpenSceneMode.Single);
            }

            Debug.Log(log.ToString());
        }

        private static Canvas FindCanvas(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                var canvas = root.GetComponent<Canvas>();
                if (canvas != null && canvas.isRootCanvas)
                    return canvas;
            }

            return null;
        }

        private static void BakeInto(Transform canvas, StringBuilder log)
        {
            // 자리표시만 있던 시절엔 캔버스째 꺼 두고 카메라 배경색만 보였다. 인트로를 보이려면 켠다.
            if (!canvas.gameObject.activeSelf)
            {
                canvas.gameObject.SetActive(true);
                log.AppendLine("  꺼져 있던 Canvas 를 켬");
            }

            foreach (string name in Placeholders)
            {
                Transform old = canvas.Find(name);
                if (old != null)
                {
                    Object.DestroyImmediate(old.gameObject);
                    log.AppendLine("  자리표시 지움: " + name);
                }
            }

            Transform previous = canvas.Find(RootName);
            if (previous != null)
                Object.DestroyImmediate(previous.gameObject);

            var root = (RectTransform)UiBakeKit.NewRect(RootName, canvas).transform;
            UiBakeKit.Stretch(root);
            root.SetAsFirstSibling();

            // 배경 그림 밖(아주 긴 화면의 위아래)은 검정. PSD 맨 아래 사각형과 같다.
            Image backdrop = UiBakeKit.NewImage("Backdrop", root, Color.black);
            backdrop.raycastTarget = false;
            UiBakeKit.Stretch(backdrop.rectTransform);

            var stage = (RectTransform)UiBakeKit.NewRect("Stage", root).transform;
            UiBakeKit.SetRect(stage, new Vector2(1080f, 1920f), Vector2.zero);

            // 배경: 주석대로 x4(1700x2660). PSD 레이어는 그 일부를 잘라 둔 것이라, 잘린 조각을 4배 그림에
            // 맞춰 본 자리(오차 0.17/255)에 통째로 놓는다. 화면보다 위아래로 375 · 365 넘쳐서
            // 1080x2650 까지(22:9 포함) 따로 키우지 않아도 배경이 화면을 덮는다.
            UiBakeKit.PlaceDesign(stage, "Bg", UiBakeKit.LoadArt("Intro/Bg"), -321, -375, 1700, 2660, Vector2.zero);

            BuildEyes(stage, log);

            Image character = UiBakeKit.PlaceDesign(
                stage, "Character", UiBakeKit.LoadArt("ItemSlot/Ch_Front_0"), 237, 1300, 306, 312, Vector2.zero);
            AddFlipbook(character, "ItemSlot/Ch_Front_", 8, CharacterFrameSeconds);

            Image fire = UiBakeKit.PlaceDesign(
                stage, "Fire", UiBakeKit.LoadArt("Main/Main_Fire_0"), 564, 1414, 126, 162, Vector2.zero);
            AddFlipbook(fire, "Main/Main_Fire_", 8, FireFrameSeconds);

            // PSD 순서대로 돌이 불 앞에 온다.
            UiBakeKit.PlaceDesign(stage, "Campfire", UiBakeKit.LoadArt("Intro/Intro_Campfire"), 548, 1546, 171, 63, Vector2.zero);

            UiBakeKit.PlaceDesign(root, "Title", UiBakeKit.LoadArt("Intro/Title"), 32, 358, 996, 344, Vector2.zero);
            UiBakeKit.PlaceDesign(root, "TitleKr", UiBakeKit.LoadArt("Intro/Title_Kr"), 536, 620, 492, 88, Vector2.zero);
        }

        private static void BuildEyes(Transform stage, StringBuilder log)
        {
            var eyesRoot = (RectTransform)UiBakeKit.NewRect("Eyes", stage).transform;
            UiBakeKit.SetRect(eyesRoot, new Vector2(1080f, 1920f), Vector2.zero);

            UiBakeKit.Art big = UiBakeKit.LoadArt("Intro/Eyes_Big");
            UiBakeKit.Art small = UiBakeKit.LoadArt("Intro/Eyes_Small");
            var eyes = new List<Graphic>();

            void Place(UiBakeKit.Art art, Vector2[] centers, string prefix)
            {
                for (int i = 0; i < centers.Length; i++)
                {
                    Vector2 c = UiBakeKit.Pos(centers[i].x, centers[i].y);
                    eyes.Add(UiBakeKit.PlaceVisible(
                        eyesRoot, prefix + i.ToString("00"), art, c.x, c.y, art.VisW * EyeScale, art.VisH * EyeScale));
                }
            }

            Place(big, BigEyes, "Big_");
            Place(small, SmallEyes, "Small_");
            eyesRoot.gameObject.AddComponent<IntroEyeBlink>().BakeSetup(eyes.ToArray());
            log.AppendLine("  눈 " + eyes.Count + "개 (큰 " + BigEyes.Length + " · 작은 " + SmallEyes.Length + ")");
        }

        private static void AddFlipbook(Image image, string prefix, int count, float seconds)
        {
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
                frames[i] = UiBakeKit.LoadSprite(prefix + i);

            image.gameObject.AddComponent<UIImageFlipbook>().BakeSetup(frames, seconds, 0);
        }

        /// <summary>사후 검사 — 빈 스프라이트·빠진 오브젝트를 말한다.</summary>
        private static void Verify(Transform canvas, StringBuilder log)
        {
            Transform root = canvas.Find(RootName);
            if (root == null)
            {
                log.AppendLine("  !! Intro 가 저장되지 않았다");
                return;
            }

            int missing = 0;
            if (!root.gameObject.activeInHierarchy)
            {
                missing++;
                log.AppendLine("  !! Intro 가 꺼진 계층 아래 있다");
            }

            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (image.sprite == null && image.name != "Backdrop")
                {
                    missing++;
                    log.AppendLine("  !! 스프라이트 없음: " + image.name);
                }
            }

            foreach (string path in new[] { "Stage/Bg", "Stage/Eyes", "Stage/Character", "Stage/Fire", "Stage/Campfire", "Title", "TitleKr" })
            {
                if (root.Find(path) == null)
                {
                    missing++;
                    log.AppendLine("  !! 없음: " + path);
                }
            }

            log.AppendLine(missing == 0 ? "  검사 통과" : "  검사 실패 " + missing + "건");
        }
    }
}
