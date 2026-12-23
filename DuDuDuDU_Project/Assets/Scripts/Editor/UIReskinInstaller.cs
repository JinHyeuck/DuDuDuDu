using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using OJ.EventMinigame;
using OJ.Point;

namespace OJ.EditorTools
{
    /// <summary>
    /// 단색 사각형으로 구워졌던 창에 게임 아트(회색 팝업·킷 버튼·탑 보라 판)를 입힌다. 새 그림은 없다.
    ///
    /// <b>여러 번 눌러도 된다.</b> 크기는 더하지 않고 적힌 값으로 놓고, 덧붙이는 자식은 이름으로 찾아 다시 쓴다.
    /// 창을 다시 굽는 메뉴(확인 창·진화 선택·다이스 선택·탑·이벤트)를 돌렸으면 <b>이 메뉴를 이어서 한 번</b> 누를 것 —
    /// 굽기는 뼈대(단색)만 만든다.
    /// </summary>
    public static class UIReskinInstaller
    {
        private const string PopupBg = "Upgrade/Ui_Popup_Bg";
        private const string SmallBox = "Upgrade/Ui_Popup_SmallBox";
        private const string TowerDark = "InfinityMode/Infinity_Popup_Bg_Dark";
        private const string TowerLight = "InfinityMode/Infinity_Popup_Bg_Light";
        private const string TowerSelect = "InfinityMode/Infinity_Popup_Bg_Selcet";
        private const string TowerButton = "InfinityMode/Btn_PurpleGray";
        private const string Gray = "Ingame/Btn_Gray";
        private const string Yellow = "Ingame/Big_Btn_Yellow";
        private const string Green = "Ingame/Big_Btn_Green";

        private static readonly Color Veil = new Color(0f, 0f, 0f, 0.69f);
        private static readonly Color InnerBox = Hex(0x636481);
        private static readonly Color DarkBox = Hex(0x45465f);
        private static readonly Color Gold = Hex(0xffd23f);

        [MenuItem("OJ/개발/UI 디자인 입히기")]
        public static void Run()
        {
            Edit("Assets/Prefab/Refactory/UIConfirmDialog.prefab", Confirm);
            Edit("Assets/Prefab/Refactory/BattleScene/UIEvolveChoiceDialog.prefab", Evolve);
            Edit("Assets/Prefab/UI/UIDiceCopySelectDialog.prefab", DiceSelect);
            Edit("Assets/Prefab/Refactory/Tower/UITowerResultDialog.prefab", TowerResult);
            Edit("Assets/Prefab/Lobby/UIEventMinigameLobbyButton.prefab", EventButton);
            Edit("Assets/Prefab/UI/UITreasureHuntPage.prefab", Treasure);
            Edit("Assets/Prefab/UI/UIRaftingPage.prefab", Rafting);
            AssetDatabase.SaveAssets();
        }

        // ── 창별 ───────────────────────────────────────────────────────

        private static void Confirm(Transform root)
        {
            Transform view = root.Find("DialogView");
            view.GetComponent<Image>().color = Veil;

            Transform panel = view.Find("Panel");
            Skin(panel, PopupBg, 5f, Color.white);
            Rect(panel.GetComponent<Image>(), 0f, 0f, 900f, 620f);
            TextAt(panel.Find("Title"), 0f, 232f, 760f, 70f, 46f);
            TextAt(panel.Find("Message"), 0f, 40f, 760f, 230f, 34f);

            Image box = Child(panel, "MessageBox", 1);
            Skin(box.transform, SmallBox, 5f, InnerBox);
            Rect(box, 0f, 36f, 890f, 330f);
            panel.Find("Message").GetComponent<TMP_Text>().color = Color.white;

            KitButton(panel.Find("CancelButton"), Gray, 380f, 142f);
            KitButton(panel.Find("ConfirmButton"), Yellow, 380f, 142f);
            MoveY(panel.Find("CancelButton"), -204f);
            MoveY(panel.Find("ConfirmButton"), -204f);
        }

        private static void Evolve(Transform root)
        {
            Transform view = root.Find("DialogView");
            for (int i = 0; i < 2; i++)
            {
                Transform card = view.Find("Card" + i);
                RemoveOutline(card);
                Skin(card, TowerDark, 5f, Color.white);

                Image frame = Child(card, "Frame", 0);
                Skin(frame.transform, TowerSelect, 5f, Gold);
                Stretch(frame.rectTransform);

                Transform portrait = card.Find("Portrait");
                RemoveOutline(portrait);
                Skin(portrait, TowerLight, 4f, Color.white);
                Rect(portrait.GetComponent<Image>(), -310f, 0f, 240f, 240f);
                Rect(portrait.Find("Icon").GetComponent<Image>(), 0f, 0f, 180f, 180f);
                TextAt(card.Find("Name"), 125f, 82f, 580f, 70f, 50f);
                TextAt(card.Find("Description"), 125f, -46f, 580f, 170f, 30f);
                Skin(card.Find("Lock"), TowerDark, 5f, new Color(0f, 0f, 0f, 0.5f));
            }

            Transform back = view.Find("BackButton");
            RemoveOutline(back);
            KitButton(back, Gray, 480f, 142f);
        }

        private static void DiceSelect(Transform root)
        {
            Transform view = root.Find("DialogView");
            view.GetComponent<Image>().color = Veil;

            Transform panel = view.Find("Panel");
            Skin(panel, PopupBg, 5f, Color.white);
            Rect(panel.GetComponent<Image>(), 0f, -10f, 1000f, 1760f);
            panel.Find("Tickets").GetComponent<TMP_Text>().color = Color.white;

            Image box = Child(panel, "ListBox", 0);
            Skin(box.transform, SmallBox, 5f, InnerBox);
            Rect(box, 0f, 84f, 990f, 1270f);

            KitButton(panel.Find("Minus"), Gray, 134f, 124f);
            KitButton(panel.Find("Plus"), Gray, 134f, 124f);
            KitButton(panel.Find("Max"), Gray, 190f, 124f);
            KitButton(panel.Find("CancelButton"), Gray, 380f, 142f);
            KitButton(panel.Find("ConfirmButton"), Green, 380f, 142f);
            Skin(panel.Find("AmountBack"), SmallBox, 3f, DarkBox);
            Rect(panel.Find("AmountBack").GetComponent<Image>(), -90f, -570f, 220f, 124f);

            // 줄은 실행 중에 만든다. 그림만 물려 둔다.
            var so = new SerializedObject(root.GetComponent<OJ.Dice.UIDiceCopySelectDialog>());
            so.FindProperty("rowSprite").objectReferenceValue = Load(TowerLight);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void TowerResult(Transform root)
        {
            Transform panel = root.Find("DialogView/Panel");
            Skin(panel, TowerDark, 5f, Color.white);
            Rect(panel.GetComponent<Image>(), 0f, 0f, 1020f, 1540f);

            TextAt(panel.Find("Headline"), -150f, 690f, 560f, 60f, 44f);
            TextAt(panel.Find("NewRecord"), 220f, 690f, 380f, 60f, 28f);

            // 판마다 테두리가 생겼다. 글자를 테두리 안쪽으로 들이고, 아래 두 판은 남던 자리만큼 키운다.
            Box(panel.Find("RecordBox"), 520f, 250f);
            Box(panel.Find("RewardBox"), -120f, 310f);
            Box(panel.Find("NextBox"), -390f, 210f);
            Lines(panel.Find("RecordBox"), ("Caption", 82f), ("Primary", 12f), ("Comparison", -72f));
            Lines(panel.Find("RewardBox"), ("Caption", 108f), ("Rewards", 50f), ("RewardRoot", 50f),
                ("UnlockCaption", -34f), ("UnlockGauge", -72f), ("UnlockProgress", -108f));
            Lines(panel.Find("NextBox"), ("Caption", 58f), ("NextFloor", -20f));

            foreach (Transform child in panel)
            {
                if (child.name != "DamageBar")
                    continue;

                child.Find("Gauge").GetComponent<Image>().color = Color.black;

                // 가장 긴 이름(아머브레이크 다이스)도 줄임표 없이 들어가게 한다.
                var name = child.Find("Name").GetComponent<TMP_Text>();
                name.enableAutoSizing = true;
                name.fontSizeMin = 16f;
                name.fontSizeMax = 24f;
            }

            Transform gauge = panel.Find("RewardBox/UnlockGauge");
            gauge.GetComponent<Image>().color = Color.black;
            gauge.Find("Fill").GetComponent<Image>().color = Hex(0x78fe04);

            KitButton(panel.Find("Retry"), TowerButton, 440f, 142f);
            KitButton(panel.Find("Next"), Yellow, 440f, 142f);
        }

        /// <summary>로비 왼쪽 입구(퀘스트·시너지)와 같은 판에 이벤트 재화 그림을 얹는다. 그림은 실행 중에 이벤트마다 바뀐다.</summary>
        private static void EventButton(Transform root)
        {
            Skin(root, "Main/Btn_MainMode", 5f, Color.white);
            ((RectTransform)root).sizeDelta = new Vector2(164f, 150f);

            Image icon = Child(root, "Icon", 0);
            Rect(icon, 0f, 20f, 100f, 100f);
            icon.preserveAspect = true;
            icon.sprite = PointIcon(PointType.EventCurrency1);

            TextAt(root.Find("Name"), 0f, -38f, 160f, 42f, 30f);
            TextAt(root.Find("Timer"), 0f, -88f, 200f, 36f, 26f);
            root.Find("Timer").GetComponent<TMP_Text>().color = Color.white;

            Image dot = root.Find("RedDot").GetComponent<Image>();
            Image questDot = FindDot();
            if (questDot != null)
            {
                dot.sprite = questDot.sprite;
                dot.color = questDot.color;
            }

            Rect(dot, 62f, 49f, 64f, 64f);

            var so = new SerializedObject(root.GetComponent<UIEventMinigameLobbyButton>());
            so.FindProperty("icon").objectReferenceValue = icon;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Treasure(Transform root)
        {
            Transform view = root.Find("View");
            CurrencyBar(view, PointType.EventCurrency2);

            Transform final = view.Find("Boxes/FinalBox");
            Picture(final.Find("FinalChest"), Load("Main/Icon_Reward_Chest_2"), 230f);
            for (int i = 0; i < 4; i++)
                Tinted(final.Find("Key" + i), PointIcon(PointType.NormalGemTicket), 84f);

            PointType[] contents = { PointType.PinballTicket, PointType.Gold, PointType.NormalGemTicket, PointType.SelectTicket };
            for (int i = 0; i < contents.Length; i++)
            {
                Transform art = view.Find("Boxes/Box" + i + "/Art");
                Picture(art, Load("Main/Icon_Reward_Chest_1"), 210f);
                Image content = Child(art, "Content", 0);
                Picture(content.transform, PointIcon(contents[i]), 100f);
                Rect(content, 62f, -28f, 100f, 100f);
            }

            Transform pickaxe = view.Find("Board/Pickaxe");
            pickaxe.Find("Handle").gameObject.SetActive(false);
            pickaxe.Find("Head").gameObject.SetActive(false);
            Image tool = Child(pickaxe, "Icon", 0);
            Picture(tool.transform, PointIcon(PointType.EventCurrency2), 150f);
            Rect(tool, 0f, 10f, 150f, 150f);
        }

        private static void Rafting(Transform root)
        {
            Transform view = root.Find("View");
            CurrencyBar(view, PointType.EventCurrency3);

            // 통나무에 탄 주인공 그림 하나로 보트와 탄 사람을 대신한다.
            Transform boat = view.Find("Boat");
            foreach (string part in new[] { "Rider2", "Hull", "Stripe" })
                boat.Find(part).gameObject.SetActive(false);
            Picture(boat.Find("Rider"), Load("Main/Main_Ch_0"), 384f);
            Rect(boat.Find("Rider").GetComponent<Image>(), 0f, 30f, 384f, 384f);

            Picture(view.Find("TrackBoat"), PointIcon(PointType.EventCurrency3), 72f);
            Marker(view.Find("ChestMarker"), "Main/Icon_Reward_Chest_2");
            Marker(view.Find("RewardMarker"), "Main/Icon_Reward_Chest_0");

            // 배경이 겨울 숲(Map_2)이다. 풀빛 강둑과 하늘색 강이 따로 놀아 눈과 찬 물 색으로 맞춘다.
            Tint(view, "River", 0x2d6fb0);
            Tint(view, "BankTop", 0xdce8f7);
            Tint(view, "BankBottom", 0xdce8f7);
            foreach (Image image in view.GetComponentsInChildren<Image>(true))
            {
                if (image.name.StartsWith("Bush", StringComparison.Ordinal))
                    image.color = Hex(0xbfd4ea);
                else if (image.name.StartsWith("Leaf", StringComparison.Ordinal))
                    image.color = Hex(0x6fa3b8);
                else if (image.name.StartsWith("Reed", StringComparison.Ordinal))
                    image.color = Hex(0x9fc0d8);
            }
        }

        // ── 도구 ───────────────────────────────────────────────────────

        private static void CurrencyBar(Transform view, PointType type)
        {
            Transform old = view.Find("CurrencyBar");
            if (old != null)
                UnityEngine.Object.DestroyImmediate(old.gameObject);

            GameObject go = CreateRect("CurrencyBar", view);
            go.transform.SetSiblingIndex(view.Find("CloseButton").GetSiblingIndex() + 1);
            SetRect((RectTransform)go.transform, Vector2.zero, new Vector2(-391.5f, 872f));

            var so = new SerializedObject(go.AddComponent<UICurrencyBar>());
            so.FindProperty("itemPrefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<UIPointItem>("Assets/Prefab/Point/UIPointItem.prefab");
            SerializedProperty types = so.FindProperty("types");
            types.arraySize = 1;
            types.GetArrayElementAtIndex(0).intValue = (int)type;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 아래의 "곡괭이 0개" 글자와 같은 값이다. 한 화면에 두 번 적지 않는다.
            view.Find("Currency").gameObject.SetActive(false);
        }

        private static void Marker(Transform marker, string art)
        {
            Picture(marker.Find("Icon"), Load(art), 150f);
            marker.Find("Caption").gameObject.SetActive(false);
        }

        private static void KitButton(Transform button, string art, float width, float height)
        {
            Skin(button, art, 1f / 0.3f, Color.white);
            ((RectTransform)button).sizeDelta = new Vector2(width, height);

            // 킷 버튼은 아래 턱이 두꺼워 글자를 그만큼 올려야 가운데로 보인다.
            var label = (RectTransform)button.Find("Label");
            Stretch(label);
            label.offsetMin = new Vector2(8f, 12f);
        }

        private static void Skin(Transform target, string art, float pixelScale, Color color)
        {
            Image image = target.GetComponent<Image>();
            image.sprite = Load(art);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f / pixelScale;
            image.color = color;
        }

        private static void Picture(Transform target, Sprite sprite, float size)
        {
            Tinted(target, sprite, size);
            target.GetComponent<Image>().color = Color.white;
        }

        /// <summary>색은 실행 중에 코드가 칠하는 그림. 여기서 건드리지 않는다.</summary>
        private static void Tinted(Transform target, Sprite sprite, float size)
        {
            Image image = target.GetComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(size, size);
        }

        private static void Tint(Transform view, string name, int hex)
        {
            view.Find(name).GetComponent<Image>().color = Hex(hex);
        }

        private static Image Child(Transform parent, string name, int index)
        {
            Transform found = parent.Find(name);
            Image image = found != null ? found.GetComponent<Image>() : CreateRect(name, parent).AddComponent<Image>();
            image.raycastTarget = false;
            image.transform.SetSiblingIndex(index);
            return image;
        }

        private static void Rect(Image image, float x, float y, float width, float height)
        {
            SetRect(image.rectTransform, new Vector2(width, height), new Vector2(x, y));
        }

        /// <summary>탑 결과창의 판 하나.</summary>
        private static void Box(Transform target, float y, float height)
        {
            Skin(target, TowerLight, 4f, Color.white);
            Rect(target.GetComponent<Image>(), 0f, y, 940f, height);
        }

        private static void Lines(Transform box, params (string name, float y)[] lines)
        {
            foreach ((string name, float y) in lines)
            {
                var rect = (RectTransform)box.Find(name);
                rect.sizeDelta = new Vector2(840f, rect.sizeDelta.y);
                MoveY(rect, y);
            }
        }

        private static void MoveY(Transform target, float y)
        {
            var rect = (RectTransform)target;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);
        }

        private static void TextAt(Transform text, float x, float y, float width, float height, float size)
        {
            SetRect((RectTransform)text, new Vector2(width, height), new Vector2(x, y));
            text.GetComponent<TMP_Text>().fontSize = size;
        }

        private static void RemoveOutline(Transform target)
        {
            Outline outline = target.GetComponent<Outline>();
            if (outline != null)
                UnityEngine.Object.DestroyImmediate(outline);
        }

        private static Image FindDot()
        {
            var quest = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Lobby/UIQuestLobbyButton.prefab");
            Transform dot = quest != null ? quest.transform.Find("RedDot") : null;
            return dot != null ? dot.GetComponent<Image>() : null;
        }

        private static Sprite Load(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Art/" + path + ".png");
            if (sprite == null)
                throw new InvalidOperationException("[디자인] 그림이 없다: " + path);
            return sprite;
        }

        private static Color Hex(int rgb)
        {
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        private static GameObject CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void SetRect(RectTransform rect, Vector2 size, Vector2 position)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private static Sprite PointIcon(PointType type)
        {
            var database = AssetDatabase.LoadAssetAtPath<PointMetadataDatabase>("Assets/ScriptableObject/PointMetadataDatabase.asset");
            return database.Get(type).icon;
        }

        private static void Edit(string path, Action<Transform> apply)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                apply(root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok);
                Debug.Log("[디자인] " + (ok ? "입혔다: " : "저장 실패: ") + path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
