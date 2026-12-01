using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.Bounty;
using OJ.Core;
using OJ.DI;
using OJ.UI;

namespace OJ.Dice
{
    /// <summary>
    /// 다이스 승급 창(2026-12-01 사용자 요청 — 범용 확인 창을 빌려 쓰던 것을 다이스 정보 창과 같은 모양으로 바꿨다).
    ///
    /// 다이스 정보 창(<c>UIDiceGrowthDetailPanel</c>)과 같은 킷을 쓴다: 판 <c>Ui_Popup_Bg</c>, 안쪽 <c>Ui_Popup_SmallBox</c>(#636481),
    /// 칸마다 <c>Ui_Popup_SmallBox</c>(#45465F) + 왼쪽 위 회색 칸 제목, 닫기는 오른쪽 위 회색 X, 주 버튼은 초록 <c>Big_Btn_Green</c>.
    /// 칸은 둘로 나눈다 — <b>승급 효과</b>(이번 단계가 주는 것)와 <b>승급 미션</b>(채울 것과 진행도).
    ///
    /// 주 버튼: 등록할 수 있으면 "등록"(24시간 교체 잠금 확인 창 <see cref="PromotionRegisterFlow"/> 을 거친다), 아니면 "확인"(닫기).
    /// 틀은 <see cref="Create"/> 로 굽고(<c>PromotionPopupPrefabBaker</c>) 내용은 <see cref="Open"/> 에서 채운다.
    /// </summary>
    public sealed class UIPromotionPopup : DialogBase
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text tierText;
        [SerializeField] private TMP_Text effectText;
        [SerializeField] private List<TMP_Text> missionNames = new List<TMP_Text>();
        [SerializeField] private List<TMP_Text> missionValues = new List<TMP_Text>();
        [SerializeField] private TMP_Text noteText;
        [SerializeField] private Button mainButton;
        [SerializeField] private TMP_Text mainLabel;

        public const int MaxMissionRows = 4;

        private DiceType dice;
        private System.Action onChanged;
        private bool canRegister;

        protected override void OnLoad()
        {
            UseBackBtn = true;
            if (mainButton != null)
                mainButton.onClick.AddListener(OnClickMain);
        }

        /// <summary>그 다이스의 다음 승급(또는 진행 중인 승급) 창을 연다. 등록되면 <paramref name="changed"/> 를 부른다.</summary>
        public void Open(DiceType diceType, System.Action changed = null)
        {
            PromotionManager manager = PromotionManager.Instance;
            if (manager == null || !PromotionManager.IsPromotable(diceType))
                return;

            dice = diceType;
            onChanged = changed;

            bool queuedHere = manager.TryGetQueue(out PromotionQueueView queue) && queue.DiceType == diceType;
            int targetTier = queuedHere ? queue.TargetTier : manager.GetTier(diceType) + 1;
            int maxTier = PromotionRules.MaxTier(PromotionManager.IsBasic(diceType));
            int slot = PromotionManager.SlotOf(diceType);
            System.DateTime now = System.DateTime.UtcNow;

            if (icon != null)
                icon.sprite = DiceMetaDataProvider.GetIcon(diceType);
            if (nameText != null)
                nameText.SetText(PromotionText.DiceName(diceType));

            if (targetTier > maxTier)
            {
                tierText.SetText("승급 완료");
                effectText.SetText("<color=#CFFFD0>승급을 모두 마쳤어요</color>");
                FillMissions(manager, slot, 0, false);
                noteText.SetText(string.Empty);
                SetMain("확인", false);
                Enter();
                return;
            }

            tierText.SetText("승급 " + targetTier + "단계" + (queuedHere ? "  <size=32><color=#7FE3FF>진행 중</color></size>" : string.Empty));
            effectText.SetText("<color=#7FE3FF>" + PromotionText.Describe(diceType, targetTier) + "</color>\n"
                + "<size=30><color=#C9D6EE>" + PromotionText.CommonLine + "</color></size>");

            FillMissions(manager, slot, targetTier, queuedHere);

            bool owned = DiceOwnershipManager.Instance == null || DiceOwnershipManager.Instance.IsOwned(diceType);
            if (!owned)
            {
                noteText.SetText("<color=#FFB0B0>아직 없는 다이스는 승급할 수 없어요</color>");
                SetMain("확인", false);
            }
            else if (queuedHere)
            {
                int need = PromotionRules.Requirement(slot, PromotionMission.EventCurrency, targetTier);
                noteText.SetText(need > 0 && manager.GetProgress(PromotionMission.EventCurrency) < need
                    ? "미션을 다 채우면 바로 승급돼요\n이벤트 재화는 열린 이벤트 미니게임에서 쓰면 채워져요"
                    : "미션을 다 채우면 바로 승급돼요");
                SetMain("확인", false);
            }
            else
            {
                PromotionRegisterResult result = manager.CanRegister(diceType, now);
                switch (result)
                {
                    case PromotionRegisterResult.LevelTooLow:
                        noteText.SetText("<color=#FFB0B0>Lv." + PromotionRules.RequiredDiceLevel(targetTier) + " 이 되면 등록할 수 있어요</color>");
                        SetMain("확인", false);
                        break;
                    case PromotionRegisterResult.ReplaceLocked:
                        noteText.SetText("<color=#FFB0B0>다른 다이스를 승급 중이에요\n"
                            + PromotionText.FormatLock(manager.ReplaceLockRemaining(now)) + " 뒤에 바꿀 수 있어요</color>");
                        SetMain("확인", false);
                        break;
                    default:
                        noteText.SetText(manager.TryGetQueue(out PromotionQueueView other)
                            ? "<color=#FFE27A>바꾸면 " + PromotionText.DiceName(other.DiceType) + "의 진행도가 사라져요</color>"
                            : "등록한 뒤에 한 것만 미션에 들어가요");
                        SetMain("등록", true);
                        break;
                }
            }

            transform.SetAsLastSibling();
            Enter();
        }

        private void FillMissions(PromotionManager manager, int slot, int targetTier, bool queued)
        {
            int used = 0;
            if (targetTier > 0)
            {
                for (int i = 0; i < PromotionRules.MissionCount && used < missionNames.Count; i++)
                {
                    var mission = (PromotionMission)i;
                    int need = PromotionRules.Requirement(slot, mission, targetTier);
                    if (need <= 0)
                        continue;

                    SetMission(used++, PromotionText.MissionName(mission), queued ? manager.GetProgress(mission) : -1, need);
                }

                PromotionOwned owned = PromotionRules.AssignedOwned(slot, targetTier);
                if (owned != PromotionOwned.None && used < missionNames.Count)
                    SetMission(used++, PromotionText.OwnedName(owned), manager.GetOwnedValue(owned), PromotionRules.OwnedRequirement(owned));
            }

            for (int i = 0; i < missionNames.Count; i++)
                missionNames[i].transform.parent.gameObject.SetActive(i < used);

            Layout(Mathf.Max(1, used));
        }

        /// <summary>
        /// 미션 줄 수에 맞춰 창 높이를 맞추고 칸을 다시 앉힌다(미션이 1줄인데 4줄 자리가 비어 보이지 않게).
        /// 위치는 판 위변에서의 거리로 정해 두었다 — <see cref="Create"/> 의 배치와 같은 숫자다.
        /// </summary>
        private void Layout(int rows)
        {
            Transform bgT = icon != null ? icon.transform.parent : null;
            if (bgT == null)
                return;

            float missionH = 34f + rows * MissionRowH;
            float missionBottom = MissionTop + missionH;
            float height = missionBottom + 342f;
            var bg = (RectTransform)bgT;
            bg.sizeDelta = new Vector2(bg.sizeDelta.x, height);
            float half = height / 2f;

            void At(string name, float fromTop)
            {
                var t = bgT.Find(name) as RectTransform;
                if (t != null)
                    t.anchoredPosition = new Vector2(t.anchoredPosition.x, half - fromTop);
            }

            At("Title", 82f);
            At("Exit", 39f);
            At("Text_Bar", 193f);
            At("Icon", 193f);
            At("Tier", 167f);
            At("Name", 223f);
            At("EffectBG", EffectTop + EffectH * 0.5f);
            At("EffectTitle", EffectTop - 3f);
            At("EffectText", EffectTop + EffectH * 0.5f);
            At("MissionTitle", MissionTop - 3f);
            for (int i = 0; i < MaxMissionRows; i++)
                At("Row" + i, MissionTop + 17f + MissionRowH * (i + 0.5f));
            At("Note", missionBottom + 50f);
            At("UpGrade", height - 123f);

            var missionBox = bgT.Find("MissionBG") as RectTransform;
            if (missionBox != null)
            {
                missionBox.sizeDelta = new Vector2(missionBox.sizeDelta.x, missionH);
                missionBox.anchoredPosition = new Vector2(missionBox.anchoredPosition.x, half - (MissionTop + missionH * 0.5f));
            }

            var inner = bgT.Find("SmalBG") as RectTransform;
            if (inner != null)
            {
                inner.sizeDelta = new Vector2(inner.sizeDelta.x, height - 288f);
                inner.anchoredPosition = new Vector2(inner.anchoredPosition.x, half - (109f + (height - 288f) * 0.5f));
            }
        }

        // 판 위변에서의 거리(굽기·Layout 공용).
        private const float EffectTop = 324f;
        private const float EffectH = 180f;
        private const float MissionTop = EffectTop + EffectH + 52f;

        /// <summary>미션 한 줄. <paramref name="done"/> 가 음수면 등록 전이라 목표만 적는다.</summary>
        private void SetMission(int index, string name, int done, int need)
        {
            missionNames[index].SetText(name);
            if (done < 0)
                missionValues[index].SetText("<color=#FFFFFF>" + need.ToString("N0") + "</color>");
            else if (done >= need)
                missionValues[index].SetText("<color=#CFFFD0>완료</color>");
            else
                missionValues[index].SetText(done.ToString("N0") + " / " + need.ToString("N0"));
        }

        private void SetMain(string label, bool register)
        {
            canRegister = register;
            if (mainLabel != null)
                mainLabel.SetText(label);
        }

        private void OnClickMain()
        {
            if (!canRegister)
            {
                Exit();
                return;
            }

            DiceType target = dice;
            System.Action changed = onChanged;
            Exit();
            PromotionRegisterFlow.Open(target, () =>
            {
                changed?.Invoke();
                GameContainer.UI?.Get<UIPromotionPopup>()?.Open(target, changed);
            });
        }

        // ── 굽기 (에디터 전용: PromotionPopupPrefabBaker) ───────────────
        // 수치는 다이스 정보 창 프리팹에서 잰 값이다(판 950 폭, 칸 874 폭, 칸 제목 35 #A7A9C1, 주 버튼 365x142 #DAFF96).

        private const float PanelW = 950f;
        private const float PanelH = 1180f;
        private static readonly Color InnerColor = new Color32(0x63, 0x64, 0x81, 0xFF);
        private static readonly Color SectionColor = new Color32(0x45, 0x46, 0x5F, 0xFF);
        private static readonly Color BarColor = new Color32(0x7B, 0x7C, 0x96, 0xFF);
        private static readonly Color MutedColor = new Color32(0xA7, 0xA9, 0xC1, 0xFF);
        private static readonly Color ButtonTint = new Color32(0xDA, 0xFF, 0x96, 0xFF);
        private const float MissionRowH = 62f;

        public static UIPromotionPopup Create(Transform parent, TMP_FontAsset font, Material plainMaterial)
        {
            GameObject root = UIBountyUIFactory.CreateRect("UIPromotionPopup", parent);
            UIBountyUIFactory.Stretch(root.GetComponent<RectTransform>());
            GameObject view = UIBountyUIFactory.CreateRect("View", root.transform);
            UIBountyUIFactory.Stretch(view.GetComponent<RectTransform>());

            var dialog = root.AddComponent<UIPromotionPopup>();
            dialog.dialogView = view;
            dialog.UseBackBtn = true;

            Image black = UIBountyUIFactory.CreateImage("BlackBG", view.transform, new Color(0f, 0f, 0f, 0.686f));
            UIBountyUIFactory.Stretch(black.rectTransform);
            black.raycastTarget = true;

            float top = PanelH / 2f;
            Image bg = UIBountyUIFactory.CreateSprite("BG", view.transform, UIBountyUIFactory.LoadSprite("Upgrade/Ui_Popup_Bg"), 5f,
                new Vector2(PanelW, PanelH), Vector2.zero, true);
            bg.raycastTarget = true;
            Transform p = bg.transform;

            TMP_Text title = UIBountyUIFactory.CreateText("Title", p, "다이스 승급", 45f, TextAlignmentOptions.Center, Color.white, font);
            UIBountyUIFactory.SetRect(title.rectTransform, new Vector2(480f, 100f), new Vector2(0f, top - 82f));

            // 닫기: 회색 버튼 + X 아이콘(다이스 정보 창과 같은 자리·크기).
            Image exit = UIBountyUIFactory.CreateSprite("Exit", p, UIBountyUIFactory.LoadSprite("Ingame/Btn_Gray"), 1f / 0.3f,
                new Vector2(112f, 112f), new Vector2(368f, top - 39f), true);
            exit.raycastTarget = true;
            Image cross = UIBountyUIFactory.CreateImage("Image", exit.transform, Color.white);
            cross.sprite = UIBountyUIFactory.LoadSprite("Upgrade/Icon_Cancle");
            cross.raycastTarget = false;
            UIBountyUIFactory.SetRect(cross.rectTransform, new Vector2(160f, 160f), Vector2.zero);
            var exitButton = exit.gameObject.AddComponent<Button>();
            exitButton.targetGraphic = exit;
            dialog.AddExitButton(exitButton);

            float innerTop = top - 109f;
            float innerBottom = -top + 179f;
            Image inner = UIBountyUIFactory.CreateSprite("SmalBG", p, UIBountyUIFactory.LoadSprite("Upgrade/Ui_Popup_SmallBox"), 5f,
                new Vector2(918f, innerTop - innerBottom), new Vector2(2f, (innerTop + innerBottom) * 0.5f), true);
            inner.color = InnerColor;

            // 머리 띠: 아이콘 + 이름 + 단계.
            float barY = innerTop - 84f;
            Image bar = UIBountyUIFactory.CreateSprite("Text_Bar", p, UIBountyUIFactory.LoadSprite("Main/Stage_PaperPoint_TextBar"), 5f,
                new Vector2(829f, 158f), new Vector2(2f, barY), true);
            bar.color = BarColor;

            dialog.icon = UIBountyUIFactory.CreateImage("Icon", p, Color.white);
            dialog.icon.preserveAspect = true;
            dialog.icon.raycastTarget = false;
            UIBountyUIFactory.SetRect(dialog.icon.rectTransform, new Vector2(170f, 170f), new Vector2(-291f, barY));

            dialog.tierText = UIBountyUIFactory.CreateText("Tier", p, "승급 1단계", 40f, TextAlignmentOptions.MidlineLeft, Color.white, font);
            UIBountyUIFactory.SetRect(dialog.tierText.rectTransform, new Vector2(520f, 60f), new Vector2(75f, barY + 26f));
            dialog.nameText = UIBountyUIFactory.CreateText("Name", p, "다이스", 35f, TextAlignmentOptions.MidlineLeft, MutedColor, font);
            UIBountyUIFactory.SetRect(dialog.nameText.rectTransform, new Vector2(520f, 50f), new Vector2(75f, barY - 30f));

            // 칸 1: 승급 효과.
            float effectTop = barY - 79f - 52f;
            const float effectH = 180f;
            Section(p, "Effect", "승급 효과", effectTop, effectH, font, plainMaterial);
            dialog.effectText = UIBountyUIFactory.CreateText("EffectText", p, string.Empty, 34f, TextAlignmentOptions.Center, Color.white, font);
            UIBountyUIFactory.SetRect(dialog.effectText.rectTransform, new Vector2(800f, effectH - 30f), new Vector2(0f, effectTop - effectH * 0.5f));
            dialog.effectText.textWrappingMode = TextWrappingModes.Normal;

            // 칸 2: 승급 미션.
            float missionTop = effectTop - effectH - 52f;
            float missionH = 34f + MaxMissionRows * MissionRowH;
            Section(p, "Mission", "승급 미션", missionTop, missionH, font, plainMaterial);
            for (int i = 0; i < MaxMissionRows; i++)
            {
                float y = missionTop - 17f - MissionRowH * (i + 0.5f);
                GameObject row = UIBountyUIFactory.CreateRect("Row" + i, p);
                UIBountyUIFactory.SetRect(row.GetComponent<RectTransform>(), new Vector2(800f, MissionRowH), new Vector2(0f, y));

                TMP_Text name = UIBountyUIFactory.CreateText("Name", row.transform, string.Empty, 34f, TextAlignmentOptions.MidlineLeft, Color.white, font);
                UIBountyUIFactory.SetRect(name.rectTransform, new Vector2(520f, MissionRowH), new Vector2(-140f, 0f));
                dialog.missionNames.Add(name);

                TMP_Text value = UIBountyUIFactory.CreateText("Value", row.transform, string.Empty, 34f, TextAlignmentOptions.MidlineRight, new Color(1f, 0.92f, 0.4f, 1f), font);
                UIBountyUIFactory.SetRect(value.rectTransform, new Vector2(300f, MissionRowH), new Vector2(250f, 0f));
                dialog.missionValues.Add(value);
            }

            dialog.noteText = UIBountyUIFactory.CreateText("Note", p, string.Empty, 28f, TextAlignmentOptions.Center, MutedColor, font);
            UIBountyUIFactory.SetRect(dialog.noteText.rectTransform, new Vector2(820f, 80f), new Vector2(0f, missionTop - missionH - 50f));
            if (plainMaterial != null)
                dialog.noteText.fontSharedMaterial = plainMaterial;

            // 주 버튼: 초록(다이스 정보 창의 LevelUp 과 같은 그림·색·크기).
            Image main = UIBountyUIFactory.CreateSprite("UpGrade", p, UIBountyUIFactory.LoadSprite("Ingame/Big_Btn_Green"), 1f / 0.3f,
                new Vector2(365f, 142f), new Vector2(0f, -top + 123f), true);
            main.color = ButtonTint;
            main.raycastTarget = true;
            dialog.mainButton = main.gameObject.AddComponent<Button>();
            dialog.mainButton.targetGraphic = main;
            dialog.mainLabel = UIBountyUIFactory.CreateText("UpGradeText", main.transform, "등록", 40f, TextAlignmentOptions.Center, Color.white, font);
            UIBountyUIFactory.Stretch(dialog.mainLabel.rectTransform);

            return dialog;
        }

        /// <summary>칸 하나: 어두운 상자 + 왼쪽 위 회색 제목(외곽선 없는 글자). <paramref name="boxTop"/> 은 상자 위변.</summary>
        private static void Section(Transform parent, string name, string title, float boxTop, float height, TMP_FontAsset font, Material plainMaterial)
        {
            Image box = UIBountyUIFactory.CreateSprite(name + "BG", parent, UIBountyUIFactory.LoadSprite("Upgrade/Ui_Popup_SmallBox"), 5f,
                new Vector2(874f, height), new Vector2(0f, boxTop - height * 0.5f), true);
            box.color = SectionColor;

            TMP_Text label = UIBountyUIFactory.CreateText(name + "Title", parent, title, 35f, TextAlignmentOptions.Left, MutedColor, font);
            UIBountyUIFactory.SetRect(label.rectTransform, new Vector2(300f, 72f), new Vector2(-437f + 32f + 150f, boxTop + 3f));
            if (plainMaterial != null)
                label.fontSharedMaterial = plainMaterial;
        }
    }
}
