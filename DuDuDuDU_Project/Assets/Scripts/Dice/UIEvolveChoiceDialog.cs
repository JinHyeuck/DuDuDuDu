using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.Bounty;
using OJ.DI;
using OJ.SceneFlow;
using OJ.UI;

namespace OJ.Dice
{
    /// <summary>
    /// 진화 갈래 선택 창. 3성 기본 다이스의 진화 버튼을 누르면 보드를 딤드하고, 같은 계열의 <b>레어와 킹</b>을
    /// 카드 두 장으로 보여 준다. 카드를 누르면 그 다이스로 진화하고 창이 닫힌다(레퍼런스: 2026-11-30 사용자 영상).
    ///
    /// <b>두 카드는 같은 모양이다.</b> 레어와 킹은 같은 위상이라 등급 배지·색 차이를 두지 않는다
    /// (메모리 rare-king-same-tier). 보유하지 않은 쪽 카드는 어둡게 잠기고 눌리지 않는다.
    ///
    /// 카드는 왼쪽에서 한 장씩 미끄러져 들어온다. 시간은 실제 시간이다(<c>DialogBase</c> 연출과 같은 규약).
    /// 코드로 조립하고 <c>EvolveChoiceUIPrefabBaker</c> 가 프리팹으로 굽는다.
    /// </summary>
    public sealed class UIEvolveChoiceDialog : DialogBase
    {
        [SerializeField] private RectTransform[] cards = new RectTransform[2];
        [SerializeField] private Image[] icons = new Image[2];
        [SerializeField] private TMP_Text[] names = new TMP_Text[2];
        [SerializeField] private TMP_Text[] descriptions = new TMP_Text[2];
        [SerializeField] private GameObject[] locks = new GameObject[2];
        [SerializeField] private Button[] cardButtons = new Button[2];
        [SerializeField] private Button backButton;
        [SerializeField] private Canvas layer;

        /// <summary>
        /// 전투 연출(웨이브 배너 4000, 보상 날림 띠 <c>FadeView.SortingOrder - 2</c>)보다 위에 그린다 — 고르는 동안
        /// "+10" 같은 글자가 카드를 가리지 않게(2026-11-30 사용자 지적). 씬 전환 페이드보다는 아래다.
        /// </summary>
        private const int LayerOrder = FadeView.SortingOrder - 1;

        private const float CardWidth = 940f;
        private const float CardHeight = 300f;
        private const float CardGap = 40f;
        private const float SlideFrom = -1300f;
        private const float SlideTime = 0.22f;
        private const float Stagger = 0.09f;

        private readonly DiceType[] targets = new DiceType[2];
        private Action<DiceType> onChoose;
        private int sequence;

        protected override void OnLoad()
        {
            for (int i = 0; i < cardButtons.Length; i++)
            {
                int index = i;
                if (cardButtons[i] != null)
                    cardButtons[i].onClick.AddListener(() => Choose(index));
            }

            if (backButton != null)
                backButton.onClick.AddListener(Exit);
        }

        /// <summary>
        /// 연다. <paramref name="isOwned"/> 가 null 이면 둘 다 고를 수 있다.
        /// 고르면 창을 닫은 <b>뒤에</b> <paramref name="choose"/> 를 부른다 — 진화 연출 창이 이 창 위에 떠야 하기 때문이다.
        /// </summary>
        public void Open(DiceType rare, DiceType king, Func<DiceType, bool> isOwned, Action<DiceType> choose)
        {
            targets[0] = rare;
            targets[1] = king;
            onChoose = choose;

            for (int i = 0; i < 2; i++)
                Fill(i, targets[i], isOwned == null || isOwned(targets[i]));

            // 튜토리얼 중에는 원래 팝업 층에 둔다 — 안내 오버레이가 팝업 층 맨 위에서 카드를 짚어야 하기 때문이다.
            // 그때는 시간이 멈춰 있어 배너·보상 글자가 끼어들 일도 없다.
            if (layer != null)
            {
                bool tutorial = GameContainer.Battle != null && GameContainer.Battle.Tutorial != null && GameContainer.Battle.Tutorial.IsActive;
                layer.overrideSorting = !tutorial;
                layer.sortingOrder = LayerOrder;
            }

            Enter();
            SlideInAsync(++sequence).Forget();
        }

        protected override void OnExit()
        {
            sequence++;
        }

        /// <summary>그 다이스 카드의 자리. 튜토리얼이 짚는다. 창에 없는 다이스면 null.</summary>
        public RectTransform CardRect(DiceType type)
        {
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] == type)
                    return cards[i];
            }

            return null;
        }

        private void Fill(int index, DiceType type, bool owned)
        {
            DiceMetaDataDatabase.DiceMeta meta = DiceMetaDataProvider.GetMeta(type);

            if (icons[index] != null)
            {
                icons[index].sprite = DiceMetaDataProvider.GetIcon(type, 1);
                icons[index].enabled = icons[index].sprite != null;
                icons[index].color = owned ? Color.white : new Color(0.4f, 0.4f, 0.4f, 1f);
            }

            if (names[index] != null)
                names[index].SetText(meta != null && !string.IsNullOrEmpty(meta.displayName) ? meta.displayName : type.ToString());

            if (descriptions[index] != null)
                descriptions[index].SetText(owned ? (meta != null ? meta.description : string.Empty) : "아직 보유하지 않은 다이스예요\n(로비의 다이스 성장에서 해금)");

            if (locks[index] != null)
                locks[index].SetActive(!owned);

            if (cardButtons[index] != null)
                cardButtons[index].interactable = owned;
        }

        private void Choose(int index)
        {
            if (index < 0 || index >= targets.Length || cardButtons[index] == null || !cardButtons[index].interactable)
                return;

            DiceType target = targets[index];
            Action<DiceType> callback = onChoose;
            onChoose = null;
            Exit();
            callback?.Invoke(target);
        }

        private async UniTaskVoid SlideInAsync(int mySequence)
        {
            float[] rest = new float[cards.Length];
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] == null)
                    continue;

                rest[i] = cards[i].anchoredPosition.y;
                cards[i].anchoredPosition = new Vector2(SlideFrom, rest[i]);
            }

            float start = Time.unscaledTime;
            float total = SlideTime + Stagger * (cards.Length - 1);
            while (mySequence == sequence)
            {
                float elapsed = Time.unscaledTime - start;
                for (int i = 0; i < cards.Length; i++)
                {
                    if (cards[i] == null)
                        continue;

                    float t = Mathf.Clamp01((elapsed - Stagger * i) / SlideTime);
                    float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                    cards[i].anchoredPosition = new Vector2(Mathf.LerpUnclamped(SlideFrom, 0f, eased), rest[i]);
                }

                if (elapsed >= total)
                    break;

                await UniTask.Yield();
            }

            // 도중에 닫혀도 다음에 열 때 제자리에서 시작하도록 끝 위치로 맞춘다.
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] != null)
                    cards[i].anchoredPosition = new Vector2(0f, rest[i]);
            }
        }

        // ── 에디터 굽기 ────────────────────────────────────────────────────────────

        /// <summary>에디터 굽기 전용. 폰트는 BM HANNA 다.</summary>
        public static UIEvolveChoiceDialog Create(Transform parent, TMP_FontAsset font, Material plainMaterial)
        {
            GameObject root = UIBountyUIFactory.CreateRect("UIEvolveChoiceDialog", parent);
            UIBountyUIFactory.Stretch(root.GetComponent<RectTransform>());

            GameObject view = UIBountyUIFactory.CreateRect("DialogView", root.transform);
            UIBountyUIFactory.Stretch(view.GetComponent<RectTransform>());

            var dialog = root.AddComponent<UIEvolveChoiceDialog>();
            dialog.dialogView = view;

            // 자기 정렬 순서를 쥔다(LayerOrder). 따로 정렬하는 캔버스는 레이캐스터도 따로 있어야 눌린다.
            dialog.layer = root.AddComponent<Canvas>();
            dialog.layer.overrideSorting = true;
            dialog.layer.sortingOrder = LayerOrder;
            root.AddComponent<GraphicRaycaster>();
            dialog.UseBackBtn = true;
            dialog.BakeOpenStyle(DialogOpenStyle.None);

            // 보드를 덮는 딤드. 바깥을 눌러도 닫히지 않는다 — 닫기는 아래 버튼과 백키다.
            Image dim = UIBountyUIFactory.CreateImage("Dim", view.transform, new Color(0f, 0f, 0f, 0.78f));
            UIBountyUIFactory.Stretch(dim.rectTransform);
            dim.raycastTarget = true;

            TMP_Text title = UIBountyUIFactory.CreateText("Title", view.transform, "진화할 다이스를 선택하세요.", 56f,
                TextAlignmentOptions.Center, Color.white, font);
            UIBountyUIFactory.SetRect(title.rectTransform, new Vector2(1000f, 90f), new Vector2(0f, 520f));

            float top = (CardHeight + CardGap) * 0.5f;
            for (int i = 0; i < 2; i++)
                BuildCard(dialog, i, view.transform, new Vector2(0f, i == 0 ? top : -top), font, plainMaterial);

            // 하단 "전장으로 돌아가기".
            Image back = UIBountyUIFactory.CreateImage("BackButton", view.transform, new Color(0.16f, 0.2f, 0.33f, 0.95f));
            UIBountyUIFactory.SetRect(back.rectTransform, new Vector2(460f, 110f), new Vector2(0f, -560f));
            Outline backOutline = back.gameObject.AddComponent<Outline>();
            backOutline.effectColor = new Color(0.55f, 0.62f, 0.85f, 1f);
            backOutline.effectDistance = new Vector2(3f, -3f);
            dialog.backButton = back.gameObject.AddComponent<Button>();
            dialog.backButton.targetGraphic = back;
            TMP_Text backLabel = UIBountyUIFactory.CreateText("Label", back.transform, "전장으로 돌아가기", 40f,
                TextAlignmentOptions.Center, Color.white, font);
            UIBountyUIFactory.Stretch(backLabel.rectTransform);

            return dialog;
        }

        private static void BuildCard(UIEvolveChoiceDialog dialog, int index, Transform parent, Vector2 position,
            TMP_FontAsset font, Material plainMaterial)
        {
            Image card = UIBountyUIFactory.CreateImage("Card" + index, parent, new Color(0.13f, 0.11f, 0.2f, 0.97f));
            UIBountyUIFactory.SetRect(card.rectTransform, new Vector2(CardWidth, CardHeight), position);
            Outline frame = card.gameObject.AddComponent<Outline>();
            frame.effectColor = new Color(0.95f, 0.76f, 0.3f, 1f);
            frame.effectDistance = new Vector2(5f, -5f);

            Button button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = card;
            ColorBlock colors = button.colors;
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 1f);
            button.colors = colors;

            // 왼쪽 초상화 칸.
            Image portrait = UIBountyUIFactory.CreateImage("Portrait", card.transform, new Color(0.55f, 0.12f, 0.12f, 1f));
            UIBountyUIFactory.SetRect(portrait.rectTransform, new Vector2(240f, 240f), new Vector2(-CardWidth * 0.5f + 150f, 0f));
            portrait.raycastTarget = false;
            Outline portraitFrame = portrait.gameObject.AddComponent<Outline>();
            portraitFrame.effectColor = new Color(0.95f, 0.76f, 0.3f, 1f);
            portraitFrame.effectDistance = new Vector2(4f, -4f);

            Image icon = UIBountyUIFactory.CreateImage("Icon", portrait.transform, Color.white);
            UIBountyUIFactory.SetRect(icon.rectTransform, new Vector2(200f, 200f), Vector2.zero);
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            // 오른쪽: 이름 띠 + 설명.
            const float textLeft = -CardWidth * 0.5f + 300f;
            const float textWidth = CardWidth - 330f;

            TMP_Text name = UIBountyUIFactory.CreateText("Name", card.transform, "다이스", 50f,
                TextAlignmentOptions.Center, new Color(1f, 0.93f, 0.7f, 1f), font);
            UIBountyUIFactory.SetRect(name.rectTransform, new Vector2(textWidth, 70f), new Vector2(textLeft + textWidth * 0.5f, 95f));

            TMP_Text desc = UIBountyUIFactory.CreateText("Description", card.transform, string.Empty, 30f,
                TextAlignmentOptions.TopLeft, Color.white, font);
            UIBountyUIFactory.SetRect(desc.rectTransform, new Vector2(textWidth, 170f), new Vector2(textLeft + textWidth * 0.5f, -40f));
            desc.textWrappingMode = TextWrappingModes.Normal;
            desc.overflowMode = TextOverflowModes.Ellipsis;

            // 잠금 덮개(미보유).
            Image lockCover = UIBountyUIFactory.CreateImage("Lock", card.transform, new Color(0f, 0f, 0f, 0.45f));
            UIBountyUIFactory.Stretch(lockCover.rectTransform);
            lockCover.raycastTarget = false;
            TMP_Text lockLabel = UIBountyUIFactory.CreateText("Label", lockCover.transform, "미보유", 44f,
                TextAlignmentOptions.Center, new Color(1f, 0.7f, 0.7f, 1f), font);
            UIBountyUIFactory.SetRect(lockLabel.rectTransform, new Vector2(240f, 70f), new Vector2(-CardWidth * 0.5f + 150f, -90f));
            lockCover.gameObject.SetActive(false);

            dialog.cards[index] = card.rectTransform;
            dialog.icons[index] = icon;
            dialog.names[index] = name;
            dialog.descriptions[index] = desc;
            dialog.locks[index] = lockCover.gameObject;
            dialog.cardButtons[index] = button;
        }
    }
}
