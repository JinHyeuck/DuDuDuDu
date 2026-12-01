using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.Mission;
using OJ.UI;

namespace OJ.EventMinigame
{
    /// <summary>
    /// 보물찾기 화면. <b>두 모드</b>를 오간다(2026-12-01 개편):
    /// 상자 고르는 화면 = 위에 최종 상자(열쇠 4칸·보상), 아래 일반 상자 4개(이름·3페이즈 진행도·완료 보상). 상자를 누르면 그 상자의 판으로 들어가고,
    /// 판 화면의 "상자 목록" 버튼으로 언제든 나와 다른 상자로 갈 수 있다(판 진행은 상자마다 남는다).
    ///
    /// 판 화면(레퍼런스 영상 구성). 위쪽 상단바(스테이지 + <b>보물 진행 게이지</b> / 열쇠), 그 아래 <b>빨간 스캐너 판</b>에 이번 스테이지
    /// 보물들의 실루엣(찾으면 색이 켜진다), 가운데 <b>파이프 틀 안의 파란 칸 판</b>, 아래에 곡괭이 수와 보상 버튼. 독 패널은 없다.
    /// 칸을 누르면 곡괭이가 내리찍고 먼지가 터지며, 판 칸은 갈색 바닥이 되고 보물 조각은 초록으로 드러난다.
    /// <b>남은 보물의 실루엣만 보여 주고 확률은 보여 주지 않는다</b>(설계 합의). 보상은 스테이지 클리어당이라 "보상" 판에
    /// 스테이지별 보상을 나열한다.
    /// </summary>
    public sealed class UITreasureHuntPage : UIEventMinigameDialog
    {
        private const int MaxTiles = 64;

        /// <summary>한 판의 보물은 최대 7개(8단계). 실루엣 자리와 보물 그림 자리를 같은 수로 둔다.</summary>
        private const int SilhouetteSlots = 7;

        // 칸 한 줄 간격(칸 88 + 틈 4)과 칸 판 가운데 높이. 보물 그림을 칸 위에 정확히 깔 때 쓴다.
        private const float CellStep = 92f;
        private const float GridCenterY = -110f;

        // 자리 표시 보물 그림 색(모양 번호 순: 1×1 / 2×1 / 2×2 / 3×1 / 3×2 / 3×3). 아트가 오면 그림으로 바뀐다.
        private static readonly Color[] TreasureColors =
        {
            new Color(1f, 0.84f, 0.29f, 1f),
            new Color(1f, 0.48f, 0.72f, 1f),
            new Color(0.43f, 0.88f, 0.48f, 1f),
            new Color(1f, 0.6f, 0.24f, 1f),
            new Color(0.69f, 0.49f, 1f, 1f),
            new Color(0.3f, 0.84f, 1f, 1f),
        };

        /// <summary>상자 이름과 색(번호 순: 핀볼 / 골드 / 뽑기권 / 카피). 보상 구성은 <see cref="TreasureHuntRules.BoxReward"/>.</summary>
        private static readonly string[] BoxNames = { "핀볼 상자", "골드 상자", "뽑기권 상자", "카피 상자" };

        private static readonly Color[] BoxColors =
        {
            UIMissionUIFactory.Hex(0x7b4fd6),
            UIMissionUIFactory.Hex(0xf2b821),
            UIMissionUIFactory.Hex(0x3f8fe0),
            UIMissionUIFactory.Hex(0xe0485a),
        };

        private static readonly Color PipOff = new Color(1f, 1f, 1f, 0.28f);
        private static readonly Color PipOn = new Color(0.45f, 1f, 0.58f, 1f);
        private static readonly Color KeyOff = new Color(0.22f, 0.18f, 0.18f, 1f);
        private static readonly Color KeyOn = new Color(1f, 0.84f, 0.29f, 1f);

        /// <summary>보상 판 줄 수: 상자 4개 + 최종 상자.</summary>
        private const int SheetRows = TreasureHuntRules.BoxCount + 1;

        // 상자 고르는 화면
        [SerializeField] private GameObject boxRoot;
        [SerializeField] private GameObject boardRoot;
        [SerializeField] private TMP_Text finalRewardText;
        [SerializeField] private TMP_Text roundText;
        [SerializeField] private Image[] keyImages;
        [SerializeField] private Button[] boxButtons;
        [SerializeField] private Image[] boxPanels;
        [SerializeField] private TMP_Text[] boxProgressTexts;
        [SerializeField] private TMP_Text[] boxRewardTexts;
        [SerializeField] private Image[] boxPips;
        [SerializeField] private GameObject[] boxDoneMarks;
        [SerializeField] private Button backButton;

        [SerializeField] private TMP_Text stageText;
        [SerializeField] private TMP_Text costText;
        [SerializeField] private TMP_Text keyText;
        [SerializeField] private TMP_Text dockText;
        [SerializeField] private TMP_Text rewardText;
        [SerializeField] private GridLayoutGroup grid;
        [SerializeField] private GridLayoutGroup coverGrid;
        [SerializeField] private Image[] covers;
        [SerializeField] private Button[] tiles;
        [SerializeField] private Image[] tileImages;
        [SerializeField] private Image[] treasureImages;
        [SerializeField] private TMP_Text[] treasureLabels;
        [SerializeField] private Image[] silhouetteImages;
        [SerializeField] private Image stageFill;
        [SerializeField] private RectTransform gridFrameRect;
        [SerializeField] private RectTransform pickaxe;
        [SerializeField] private RectTransform dust;
        [SerializeField] private Image dustImage;

        private const float StageBarWidth = 394f;
        private const float DigSeconds = 0.55f;

        // 스캐너 판 위의 실루엣 자리.
        private const float ScannerY = 430f;
        private const float ScannerInnerWidth = 640f;

        private static readonly Color CoverColor = new Color(0.165f, 0.196f, 0.439f, 1f);
        private static readonly Color SilhouetteDark =new Color(0.42f, 0.32f, 0.32f, 1f);
        private static readonly Color SilhouetteFound = new Color(0.45f, 1f, 0.58f, 1f);

        private float digTime = 99f;
        private Vector2 digPosition;

        /// <summary>칸 그림(회색 슬롯). 안 판 칸은 파랗게, 판 빈칸은 어둡게 칠해 쓴다.</summary>
        [SerializeField] private Sprite tileHiddenSprite;

        private TreasureBoard board;
        private bool[] revealed;

        protected override EventKind Kind
        {
            get { return EventKind.TreasureHunt; }
        }

        /// <summary>가이드가 가리킬 칸 — 아직 안 판 첫 칸.</summary>
        protected override RectTransform GuideActionTarget
        {
            get
            {
                if (tiles == null)
                    return null;

                foreach (Button tile in tiles)
                {
                    if (tile != null && tile.gameObject.activeInHierarchy && tile.interactable)
                        return tile.transform as RectTransform;
                }

                return null;
            }
        }

        protected override string GuideActionTalk => "곡괭이로 칸을 파 봐요!\n보물을 다 찾으면 다음 페이즈예요.";

        protected override int GuideActionCost => Manager != null ? Manager.TreasureDigCost : 1;

        protected override bool GuideBusy => digTime < DigSeconds;

        protected override void OnLoadPlay()
        {
            for (int i = 0; i < tiles.Length; i++)
            {
                int index = i;
                tiles[i].onClick.AddListener(() => OnTile(index));
            }

            for (int i = 0; i < boxButtons.Length; i++)
            {
                int box = i;
                boxButtons[i].onClick.AddListener(() => OnBox(box));
            }

            backButton.onClick.AddListener(OnBack);
        }

        protected override void OnOpened()
        {
            SetStatus(string.Empty);

            // 첫 입장 가이드는 칸을 파 보게 하므로, 아직 아무 상자도 안 열어 봤으면 첫 상자에 바로 들여보낸다.
            EventMinigameManager manager = Manager;
            if (manager != null && IsOpenNow && !manager.IsGuided(Kind) && manager.TreasureCurrentBox < 0)
            {
                bool any = false;
                for (int box = 0; box < TreasureHuntRules.BoxCount; box++)
                    any |= manager.IsTreasureBoxStarted(box);

                if (!any && manager.SelectTreasureBox(0, UtcNow))
                    RefreshAll();
            }
        }

        /// <summary>보상 판은 아직 안 끝난 첫 상자 줄부터. 다 끝났으면 최종 상자 줄.</summary>
        protected override int SheetFocusRow()
        {
            if (Manager == null)
                return 0;

            for (int box = 0; box < TreasureHuntRules.BoxCount; box++)
            {
                if (Manager.TreasureBoxPhases(box) < TreasureHuntRules.PhasesPerBox)
                    return box;
            }

            return TreasureHuntRules.BoxCount;
        }

        private void OnBox(int box)
        {
            if (!IsOpenNow || Manager == null)
                return;

            if (Manager.TreasureBoxPhases(box) >= TreasureHuntRules.PhasesPerBox)
            {
                SetStatus("이미 다 깬 상자예요");
                return;
            }

            if (Manager.SelectTreasureBox(box, UtcNow))
                SetStatus(string.Empty);
        }

        private void OnBack()
        {
            if (Manager == null)
                return;

            Manager.LeaveTreasureBox();
            SetStatus(string.Empty);
        }

        private void OnTile(int index)
        {
            if (!IsOpenNow || Manager == null || board == null)
                return;

            int x = index % board.Width;
            int y = index / board.Width;
            int cost = Manager.TreasureDigCost;

            if (HeldCurrency < cost)
            {
                SetStatus("곡괭이가 모자라요");
                return;
            }

            TreasureDigOutcome outcome = Manager.Dig(x, y, UtcNow);
            if (!outcome.Valid)
                return;

            StartDigAnimation(index);

            if (outcome.PhaseCleared)
            {
                string box = BoxNames[Mathf.Clamp(outcome.Box, 0, BoxNames.Length - 1)];
                string title;
                var text = new StringBuilder();

                if (outcome.FinalOpened)
                {
                    title = "최종 상자 열림!";
                    text.Append(box).Append(" 완료! 열쇠 4개로 최종 상자가 열렸어요");
                    text.Append("\n").Append(Manager.TreasureRound).Append("라운드 시작 — 곡괭이 2배, 최종 상자 2.2배");
                }
                else if (outcome.BoxCompleted)
                {
                    title = box + " 완료";
                    text.Append(box).Append(" 완료! 열쇠를 얻었어요 (")
                        .Append(Manager.TreasureKeys).Append(" / ").Append(TreasureHuntRules.BoxCount).Append(')');
                }
                else
                {
                    title = box + " 페이즈 " + outcome.Phase + " 클리어";
                    text.Append("페이즈 ").Append(outcome.Phase).Append(" 클리어!");
                }

                SetStatus(text.ToString());
                ShowRewards(outcome.Rewards, title);
            }
            else if (outcome.Dig.TreasureCompleted)
            {
                SetStatus("보물을 하나 다 찾았어요!");
            }
            else if (outcome.Dig.IsHit)
            {
                SetStatus("보물 조각을 찾았어요");
            }
            else
            {
                SetStatus("빈 칸이에요");
            }
        }

        private void StartDigAnimation(int tileIndex)
        {
            var screen = (RectTransform)pickaxe.parent;
            Vector3 local = screen.InverseTransformPoint(tiles[tileIndex].transform.position);
            digPosition = new Vector2(local.x, local.y);
            digTime = 0f;
        }

        /// <summary>곡괭이가 칸 위에서 내리찍히고(0~0.2초) 먼지가 퍼지며 사라진다.</summary>
        protected override void OnFrame()
        {
            digTime += Time.unscaledDeltaTime;
            bool swing = digTime < DigSeconds;

            pickaxe.gameObject.SetActive(swing && digTime < 0.3f);
            dust.gameObject.SetActive(swing && digTime >= 0.16f);
            if (!swing)
                return;

            float hit = Mathf.Clamp01(digTime / 0.16f);
            float angle = Mathf.Lerp(55f, -25f, hit * hit);
            pickaxe.anchoredPosition = digPosition + new Vector2(14f, -6f);
            pickaxe.localEulerAngles = new Vector3(0f, 0f, angle);

            float t = Mathf.Clamp01((digTime - 0.16f) / (DigSeconds - 0.16f));
            dust.anchoredPosition = digPosition;
            dust.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.7f, t);
            Color c = dustImage.color;
            c.a = 0.85f * (1f - t);
            dustImage.color = c;
        }

        protected override void RefreshPlay()
        {
            if (Manager == null)
                return;

            Manager.GetTreasureBoard(UtcNow, out board, out revealed);

            int current = Manager.TreasureCurrentBox;
            bool inBox = current >= 0 && board != null;
            boxRoot.SetActive(!inBox);
            boardRoot.SetActive(inBox);

            int keys = Manager.TreasureKeys;
            keyText.text = "열쇠 " + keys + " / " + TreasureHuntRules.BoxCount + "  ·  " + Manager.TreasureRound + "라운드";

            if (!inBox)
            {
                RefreshBoxes();
                return;
            }

            int stage = Manager.TreasureStageOfBox(current);
            int phase = Manager.TreasureBoxPhases(current) + 1;
            stageText.text = BoxNames[current] + "  페이즈 " + phase + " / " + TreasureHuntRules.PhasesPerBox;
            dockText.text = "칸당 곡괭이 " + Manager.TreasureDigCost + "개";

            int foundCount = 0;
            for (int t = 0; t < board.TreasureCount; t++)
            {
                if (TreasureHuntRules.IsTreasureFound(board, revealed, t))
                    foundCount++;
            }

            costText.text = "보물 " + foundCount + " / " + board.TreasureCount;
            UIMissionUIFactory.SetGauge(stageFill, StageBarWidth, board.TreasureCount > 0 ? (float)foundCount / board.TreasureCount : 0f);

            rewardText.text = "페이즈 보상  " + EventMinigameText.Describe(TreasureHuntRules.PhaseReward(stage))
                              + "\n상자 완료  " + EventMinigameText.Describe(TreasureHuntRules.BoxReward(current));

            RefreshGrid();
            RefreshSilhouettes();
        }

        /// <summary>상자 고르는 화면: 최종 상자(열쇠 칸·보상·라운드)와 상자 4개(진행도·완료 보상).</summary>
        private void RefreshBoxes()
        {
            int round = Manager.TreasureRound;
            int keys = Manager.TreasureKeys;

            stageText.text = round + "라운드";
            costText.text = "열쇠 " + keys + " / " + TreasureHuntRules.BoxCount;
            UIMissionUIFactory.SetGauge(stageFill, StageBarWidth, (float)keys / TreasureHuntRules.BoxCount);

            for (int k = 0; k < keyImages.Length; k++)
                keyImages[k].color = k < keys ? KeyOn : KeyOff;

            finalRewardText.text = EventMinigameText.Describe(TreasureHuntRules.FinalReward(round));
            roundText.text = round >= 2
                ? round + "라운드 · 곡괭이 2배 · 최종 상자 2.2배"
                : "상자 4개를 다 깨면 열려요 · 다음 라운드는 곡괭이 2배, 최종 2.2배";

            for (int box = 0; box < boxButtons.Length; box++)
            {
                int phases = Manager.TreasureBoxPhases(box);
                bool done = phases >= TreasureHuntRules.PhasesPerBox;

                for (int pip = 0; pip < TreasureHuntRules.PhasesPerBox; pip++)
                    boxPips[box * TreasureHuntRules.PhasesPerBox + pip].color = pip < phases ? PipOn : PipOff;

                if (done)
                    boxProgressTexts[box].text = "완료 · 열쇠 획득";
                else if (Manager.IsTreasureBoxStarted(box))
                    boxProgressTexts[box].text = "페이즈 " + phases + " / " + TreasureHuntRules.PhasesPerBox
                                                 + " · 칸당 곡괭이 " + TreasureHuntRules.DigCost(Manager.TreasureStageOfBox(box), round);
                else
                    boxProgressTexts[box].text = "페이즈 0 / " + TreasureHuntRules.PhasesPerBox;

                boxRewardTexts[box].text = EventMinigameText.Describe(TreasureHuntRules.BoxReward(box));
                boxDoneMarks[box].SetActive(done);
                boxPanels[box].color = done ? Color.Lerp(BoxColors[box], Color.black, 0.55f) : BoxColors[box];
                boxButtons[box].interactable = IsOpenNow && !done;
            }
        }

        protected override void RefreshList()
        {
            if (Manager == null)
                return;

            var list = EnsureRows(SheetRows);
            int round = Manager.TreasureRound;
            int keys = Manager.TreasureKeys;

            for (int box = 0; box < TreasureHuntRules.BoxCount; box++)
            {
                int phases = Manager.TreasureBoxPhases(box);
                bool done = phases >= TreasureHuntRules.PhasesPerBox;
                string label = BoxNames[box] + "\n" + (done ? "완료 · 열쇠 +1" : "페이즈 " + phases + " / " + TreasureHuntRules.PhasesPerBox);

                UIEventMilestoneRow.RowState state = done
                    ? UIEventMilestoneRow.RowState.Reached
                    : (Manager.IsTreasureBoxStarted(box) ? UIEventMilestoneRow.RowState.Next : UIEventMilestoneRow.RowState.Locked);

                list[box].Bind(label, EventMinigameText.Describe(TreasureHuntRules.BoxReward(box)), state);
            }

            list[TreasureHuntRules.BoxCount].Bind(
                "최종 상자 (" + round + "라운드)\n열쇠 " + keys + " / " + TreasureHuntRules.BoxCount,
                EventMinigameText.Describe(TreasureHuntRules.FinalReward(round)),
                keys >= TreasureHuntRules.BoxCount ? UIEventMilestoneRow.RowState.Next : UIEventMilestoneRow.RowState.Locked);
        }

        private void RefreshGrid()
        {
            bool open = IsOpenNow;
            int cells = board.Width * board.Height;
            grid.constraintCount = board.Width;
            coverGrid.constraintCount = board.Width;

            // 파이프 틀은 판 크기에 맞춘다(칸 92px 간격 + 가장자리).
            gridFrameRect.sizeDelta = new Vector2(board.Width * CellStep + 56f, board.Height * CellStep + 56f);

            for (int i = 0; i < tiles.Length; i++)
            {
                bool active = i < cells;
                tiles[i].gameObject.SetActive(active);
                covers[i].gameObject.SetActive(active);
                if (!active)
                    continue;

                bool shown = revealed[i];

                // 덮개는 끄지 않고 투명하게 둔다 — GridLayoutGroup 은 꺼진 자식을 건너뛰어 나머지 덮개가 밀린다.
                covers[i].color = shown ? Color.clear : CoverColor;

                // 안 판 칸은 파란 칸. 판 칸 중 빈칸은 어두운 바닥, 보물 칸은 칸을 투명하게 해서 아래의 보물 그림이 비친다.
                tileImages[i].sprite = tileHiddenSprite;
                if (!shown)
                    tileImages[i].color = UIEventMinigameFactory.TileHidden;
                else if (board.Owner[i] < 0)
                    tileImages[i].color = UIEventMinigameFactory.TileEmpty;
                else
                    tileImages[i].color = Color.clear;

                tiles[i].interactable = open && !shown;
            }

            RefreshTreasures();
        }

        /// <summary>
        /// 보물은 칸마다 쪼개지 않고 <b>한 장의 그림</b>(1×1~3×3)으로, 차지한 칸 전체 위에 깐다. 위의 파란 칸이 걷혀야 보인다.
        /// 그림은 가로로 그린 한 장이라, 세로로 놓인 보물은 그림을 90도 돌려 깐다(세로용 그림 없음).
        /// 아직 자리 표시(색 블록 + 크기 글자)다.
        /// </summary>
        private void RefreshTreasures()
        {
            for (int t = 0; t < treasureImages.Length; t++)
            {
                bool active = t < board.TreasureCount;
                treasureImages[t].gameObject.SetActive(active);
                if (!active)
                    continue;

                TreasureHuntRules.TreasureRect(board, t, out int x, out int y, out int w, out int h);

                RectTransform rect = treasureImages[t].rectTransform;
                rect.anchoredPosition = new Vector2(
                    (x + w / 2f - board.Width / 2f) * CellStep,
                    GridCenterY - (y + h / 2f - board.Height / 2f) * CellStep);
                bool rotated = TreasureHuntRules.IsPictureRotated(w, h, out int pictureW, out int pictureH);
                rect.sizeDelta = new Vector2(pictureW * CellStep - 4f, pictureH * CellStep - 4f);
                rect.localRotation = rotated ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity;

                bool found = TreasureHuntRules.IsTreasureFound(board, revealed, t);
                Color color = TreasureColors[Mathf.Clamp(board.TreasureShapes[t], 0, TreasureColors.Length - 1)];
                treasureImages[t].color = found ? color : new Color(color.r * 0.82f, color.g * 0.82f, color.b * 0.82f, 1f);

                // 크기 글자는 그림을 따라 눕지 않게 되돌려 세운다.
                treasureLabels[t].rectTransform.localRotation = rotated ? Quaternion.Euler(0f, 0f, -90f) : Quaternion.identity;
                treasureLabels[t].text = pictureW + "x" + pictureH;
                treasureLabels[t].fontSize = Mathf.Clamp(Mathf.Min(w, h) * 36f, 34f, 84f);
            }
        }

        private void RefreshSilhouettes()
        {
            int count = board.TreasureCount;

            // 보물이 적을수록 실루엣을 크게(최대 52px 칸), 많으면 작게 — 스캐너 안쪽 폭에 다 들어가게.
            float slotStep = Mathf.Min(170f, ScannerInnerWidth / Mathf.Max(1, count));
            float cellStep = Mathf.Clamp(slotStep / 3.6f, 18f, 52f);

            for (int slot = 0; slot < silhouetteImages.Length; slot++)
            {
                bool active = slot < count;
                silhouetteImages[slot].gameObject.SetActive(active);
                if (!active)
                    continue;

                // 보물은 한 장짜리 직사각형이라 실루엣도 칸 수만큼 큰 블록 하나다(가로가 긴 쪽으로 눕힌다).
                int[] cells = TreasureHuntRules.ShapeSilhouette(board.TreasureShapes[slot]);
                int maxX = 0;
                int maxY = 0;
                for (int c = 0; c < cells.Length; c += 2)
                {
                    if (cells[c] > maxX) maxX = cells[c];
                    if (cells[c + 1] > maxY) maxY = cells[c + 1];
                }

                int w = Mathf.Max(maxX, maxY) + 1;
                int h = Mathf.Min(maxX, maxY) + 1;

                // 보물 수만큼 스캐너 가운데로 모아 놓는다. 찾은 보물은 색이 켜진다.
                RectTransform rect = silhouetteImages[slot].rectTransform;
                rect.anchoredPosition = new Vector2((slot - (count - 1) / 2f) * slotStep, ScannerY);
                rect.sizeDelta = new Vector2(w * cellStep - 3f, h * cellStep - 3f);
                silhouetteImages[slot].color = TreasureHuntRules.IsTreasureFound(board, revealed, slot) ? SilhouetteFound : SilhouetteDark;
            }
        }

        // ── 굽기 ───────────────────────────────────────────────────────

        /// <summary>
        /// 상자 고르는 화면: 위 최종 상자(빨간 판 + 열쇠 4칸 + 보상 + 라운드 안내), 아래 2×2 로 일반 상자 4개
        /// (색 판 + 이름 + 상자 그림 자리 + 3페이즈 칸 + 진행 글자 + 완료 보상 + 완료 표시).
        /// </summary>
        private static void BakeBoxes(UITreasureHuntPage page, Transform p, TMP_FontAsset font)
        {
            GameObject root = UIMissionUIFactory.CreateRect("Boxes", p);
            UIMissionUIFactory.Stretch(root.GetComponent<RectTransform>());
            page.boxRoot = root;
            Transform r = root.transform;

            // 최종 상자
            Image finalPanel = UIMissionUIFactory.Sliced(r, "FinalBox", UIEventMinigameFactory.PanelLight, 4f,
                new Vector2(900f, 340f), new Vector2(0f, 420f), UIMissionUIFactory.Hex(0xc2452b));
            finalPanel.raycastTarget = false;

            TMP_Text finalTitle = UIMissionUIFactory.CreateText(
                "FinalTitle", finalPanel.transform, "최종 상자", 44f, TextAlignmentOptions.Center, Color.white, font);
            finalTitle.raycastTarget = false;
            UIMissionUIFactory.SetRect(finalTitle.rectTransform, new Vector2(840f, 60f), new Vector2(0f, 120f));

            Image chest = UIMissionUIFactory.Sliced(finalPanel.transform, "FinalChest", UIEventMinigameFactory.SmallBox, 3f,
                new Vector2(170f, 130f), new Vector2(-300f, 0f), UIMissionUIFactory.Hex(0xf2b821));
            chest.raycastTarget = false;

            page.keyImages = new Image[TreasureHuntRules.BoxCount];
            for (int k = 0; k < page.keyImages.Length; k++)
            {
                Image key = UIMissionUIFactory.Sliced(finalPanel.transform, "Key" + k, UIEventMinigameFactory.SmallBox, 1.5f,
                    new Vector2(64f, 64f), new Vector2(-60f + k * 100f, 40f), KeyOff);
                key.raycastTarget = false;
                page.keyImages[k] = key;
            }

            page.finalRewardText = UIMissionUIFactory.CreateText(
                "FinalReward", finalPanel.transform, string.Empty, 26f, TextAlignmentOptions.Center, Color.white, font);
            page.finalRewardText.raycastTarget = false;
            page.finalRewardText.textWrappingMode = TextWrappingModes.Normal;
            UIMissionUIFactory.SetRect(page.finalRewardText.rectTransform, new Vector2(520f, 70f), new Vector2(90f, -40f));

            page.roundText = UIMissionUIFactory.CreateText(
                "RoundInfo", finalPanel.transform, string.Empty, 24f, TextAlignmentOptions.Center, UIEventMinigameFactory.MutedText, font);
            page.roundText.raycastTarget = false;
            UIMissionUIFactory.SetRect(page.roundText.rectTransform, new Vector2(840f, 40f), new Vector2(0f, -125f));

            // 일반 상자 4개(2×2)
            int count = TreasureHuntRules.BoxCount;
            int phases = TreasureHuntRules.PhasesPerBox;
            page.boxButtons = new Button[count];
            page.boxPanels = new Image[count];
            page.boxProgressTexts = new TMP_Text[count];
            page.boxRewardTexts = new TMP_Text[count];
            page.boxPips = new Image[count * phases];
            page.boxDoneMarks = new GameObject[count];

            for (int box = 0; box < count; box++)
            {
                var position = new Vector2(box % 2 == 0 ? -235f : 235f, box < 2 ? 10f : -340f);
                Image panel = UIMissionUIFactory.Sliced(r, "Box" + box, UIEventMinigameFactory.PanelLight, 4f,
                    new Vector2(430f, 320f), position, BoxColors[box]);
                var button = panel.gameObject.AddComponent<Button>();
                button.targetGraphic = panel;
                page.boxButtons[box] = button;
                page.boxPanels[box] = panel;

                TMP_Text name = UIMissionUIFactory.CreateText(
                    "Name", panel.transform, BoxNames[box], 36f, TextAlignmentOptions.Center, Color.white, font);
                name.raycastTarget = false;
                UIMissionUIFactory.SetRect(name.rectTransform, new Vector2(400f, 50f), new Vector2(0f, 118f));

                Image art = UIMissionUIFactory.Sliced(panel.transform, "Art", UIEventMinigameFactory.SmallBox, 2f,
                    new Vector2(130f, 96f), new Vector2(0f, 40f), new Color(1f, 1f, 1f, 0.85f));
                art.raycastTarget = false;

                for (int pip = 0; pip < phases; pip++)
                {
                    Image dot = UIMissionUIFactory.Sliced(panel.transform, "Phase" + pip, UIEventMinigameFactory.SmallBox, 1f,
                        new Vector2(90f, 22f), new Vector2((pip - (phases - 1) / 2f) * 104f, -30f), PipOff);
                    dot.raycastTarget = false;
                    page.boxPips[box * phases + pip] = dot;
                }

                TMP_Text progress = UIMissionUIFactory.CreateText(
                    "Progress", panel.transform, string.Empty, 26f, TextAlignmentOptions.Center, Color.white, font);
                progress.raycastTarget = false;
                UIMissionUIFactory.SetRect(progress.rectTransform, new Vector2(410f, 36f), new Vector2(0f, -68f));
                page.boxProgressTexts[box] = progress;

                TMP_Text reward = UIMissionUIFactory.CreateText(
                    "Reward", panel.transform, string.Empty, 22f, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0.9f), font);
                reward.raycastTarget = false;
                reward.textWrappingMode = TextWrappingModes.Normal;
                UIMissionUIFactory.SetRect(reward.rectTransform, new Vector2(400f, 56f), new Vector2(0f, -118f));
                page.boxRewardTexts[box] = reward;

                // 완료 표시: 상자 그림 위에 초록 띠 + 글자.
                Image done = UIMissionUIFactory.Sliced(panel.transform, "Done", UIEventMinigameFactory.SmallBox, 1.5f,
                    new Vector2(220f, 60f), new Vector2(0f, 40f), PipOn);
                done.raycastTarget = false;
                TMP_Text doneText = UIMissionUIFactory.CreateText(
                    "DoneText", done.transform, "완료!", 34f, TextAlignmentOptions.Center, UIEventMinigameFactory.DarkText, font);
                doneText.raycastTarget = false;
                UIMissionUIFactory.Stretch(doneText.rectTransform);
                done.gameObject.SetActive(false);
                page.boxDoneMarks[box] = done.gameObject;
            }
        }

        public static UITreasureHuntPage Create(Transform parent, TMP_FontAsset font)
        {
            GameObject root = UIMissionUIFactory.CreateRect("UITreasureHuntPage", parent);
            UIMissionUIFactory.Stretch(root.GetComponent<RectTransform>());

            var page = root.AddComponent<UITreasureHuntPage>();
            page.BakeOpenStyle(DialogOpenStyle.Popup);

            Transform p = UIEventMinigameFactory.BakeScreen(page, root.transform, font, "보물찾기", "StageBg/Map_4", false);

            // 상단바: 왼쪽 = 스테이지 + 보물 진행 게이지, 오른쪽 = 남은 시간 + 열쇠.
            page.stageText = UIEventMinigameFactory.BadgeLine(p, "InfoLeft", "StageInfo", 0, 34f, Color.white, font);
            page.keyText = UIEventMinigameFactory.BadgeLine(p, "InfoRight", "KeyInfo", 1, 26f, UIEventMinigameFactory.MutedText, font);

            Transform leftBadge = p.Find("InfoLeft");
            page.stageFill = UIMissionUIFactory.CreateGauge("StageBar", leftBadge,
                new Vector2(StageBarWidth + 6f, 30f), new Vector2(0f, -30f), UIMissionUIFactory.Hex(0x3ee0f0), UIMissionUIFactory.TrackColor, 3f);
            page.costText = UIMissionUIFactory.CreateText(
                "StageBarText", leftBadge, string.Empty, 22f, TextAlignmentOptions.Center, Color.white, font);
            page.costText.raycastTarget = false;
            UIMissionUIFactory.SetRect(page.costText.rectTransform, new Vector2(StageBarWidth, 30f), new Vector2(0f, -30f));

            UIMissionUIFactory.SetRect(page.StatusTextInternal.rectTransform, new Vector2(860f, 100f), new Vector2(0f, -560f));
            UIMissionUIFactory.SetRect(page.CurrencyText.rectTransform, new Vector2(620f, 56f), new Vector2(0f, -800f));

            // 판 화면(상자 안): 스캐너·판·곡괭이·보상 줄·"상자 목록" 버튼을 한 묶음으로 두고 모드에 따라 켜고 끈다.
            GameObject boardRoot = UIMissionUIFactory.CreateRect("Board", p);
            UIMissionUIFactory.Stretch(boardRoot.GetComponent<RectTransform>());
            page.boardRoot = boardRoot;
            Transform b = boardRoot.transform;


            // 스캐너 판: 빨간 틀 + 어두운 안쪽. 이번 스테이지 보물의 실루엣이 켜지고 꺼진다.
            Image scanner = UIMissionUIFactory.Sliced(b, "Scanner", UIEventMinigameFactory.PanelLight, 4f,
                new Vector2(720f, 340f), new Vector2(0f, ScannerY), UIMissionUIFactory.Hex(0xc2452b));
            scanner.raycastTarget = false;
            Image scannerInner = UIMissionUIFactory.Sliced(b, "ScannerInner", UIEventMinigameFactory.SmallBox, 1.5f,
                new Vector2(660f, 250f), new Vector2(0f, ScannerY), UIMissionUIFactory.Hex(0x3a2a2a));
            scannerInner.raycastTarget = false;

            // 남은 보물 실루엣: 보물 하나당 직사각형 블록 하나(최대 7개).
            page.silhouetteImages = new Image[SilhouetteSlots];
            for (int slot = 0; slot < SilhouetteSlots; slot++)
            {
                Image block = UIMissionUIFactory.Sliced(b, "Silhouette" + slot, UIEventMinigameFactory.SmallBox, 0.5f,
                    new Vector2(60f, 60f), new Vector2((slot - 3) * 96f, ScannerY), SilhouetteDark);
                block.raycastTarget = false;
                page.silhouetteImages[slot] = block;
            }

            // 파이프 틀(어두운 청보라) 안에 판. 최대 8×8, 가로 칸 수는 판마다 GridLayoutGroup 의 열 수로 바꾼다.
            Image gridFrame = UIMissionUIFactory.Sliced(b, "GridFrame", UIEventMinigameFactory.PanelDark, 3f,
                new Vector2(810f, 810f), new Vector2(0f, -110f), UIMissionUIFactory.Hex(0x4a52a8));
            gridFrame.raycastTarget = false;
            page.gridFrameRect = gridFrame.rectTransform;

            // 보물 그림(칸 아래 층): 보물 하나가 차지한 칸 전체를 덮는 한 장. 위의 덮개·칸이 걷히면 비친다.
            page.treasureImages = new Image[SilhouetteSlots];
            page.treasureLabels = new TMP_Text[SilhouetteSlots];
            for (int t = 0; t < SilhouetteSlots; t++)
            {
                Image art = UIMissionUIFactory.Sliced(b, "Treasure" + t, UIEventMinigameFactory.SmallBox, 3f,
                    new Vector2(88f, 88f), new Vector2(0f, -110f), TreasureColors[0]);
                art.raycastTarget = false;

                TMP_Text label = UIMissionUIFactory.CreateText(
                    "Label", art.transform, string.Empty, 60f, TextAlignmentOptions.Center, UIEventMinigameFactory.DarkText, font);
                label.raycastTarget = false;
                UIMissionUIFactory.Stretch(label.rectTransform);

                page.treasureImages[t] = art;
                page.treasureLabels[t] = label;
            }

            // 덮개 층: 안 판 칸 밑에 깔리는 불투명 바닥(칸 사이 틈으로 보물 색이 새어 나오지 않게 한다).
            GameObject coverRoot = UIMissionUIFactory.CreateRect("Covers", b);
            UIMissionUIFactory.SetRect(coverRoot.GetComponent<RectTransform>(), new Vector2(740f, 740f), new Vector2(0f, GridCenterY));
            page.coverGrid = coverRoot.AddComponent<GridLayoutGroup>();
            page.coverGrid.cellSize = new Vector2(CellStep, CellStep);
            page.coverGrid.spacing = Vector2.zero;
            page.coverGrid.childAlignment = TextAnchor.MiddleCenter;
            page.coverGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            page.coverGrid.constraintCount = 8;

            page.covers = new Image[MaxTiles];
            for (int i = 0; i < MaxTiles; i++)
            {
                Image cover = UIMissionUIFactory.CreateImage("Cover" + i, coverRoot.transform, CoverColor);
                cover.raycastTarget = false;
                page.covers[i] = cover;
            }

            GameObject gridRoot = UIMissionUIFactory.CreateRect("Grid", b);
            UIMissionUIFactory.SetRect(gridRoot.GetComponent<RectTransform>(), new Vector2(740f, 740f), new Vector2(0f, GridCenterY));
            page.grid = gridRoot.AddComponent<GridLayoutGroup>();
            page.grid.cellSize = new Vector2(88f, 88f);
            page.grid.spacing = new Vector2(4f, 4f);
            page.grid.childAlignment = TextAnchor.MiddleCenter;
            page.grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            page.grid.constraintCount = 8;

            // 칸 그림: 회색 슬롯을 색으로 칠해 쓴다(안 판 칸 = 파랑, 판 빈칸 = 어두운 갈색, 보물 칸 = 투명).
            page.tileHiddenSprite = UIMissionUIFactory.LoadSprite(UIEventMinigameFactory.SlotGrey);

            page.tiles = new Button[MaxTiles];
            page.tileImages = new Image[MaxTiles];
            for (int i = 0; i < MaxTiles; i++)
            {
                Image image = UIMissionUIFactory.CreateImage("Tile" + i, gridRoot.transform, UIEventMinigameFactory.TileHidden);
                image.sprite = page.tileHiddenSprite;

                // 칸 그림(64²)은 보이는 틀이 45px 라 같은 칸 크기에서 작아 보인다 — 키워서 칸을 채운다.
                image.rectTransform.localScale = new Vector3(1.38f, 1.38f, 1f);

                var button = image.gameObject.AddComponent<Button>();
                button.targetGraphic = image;

                page.tiles[i] = button;
                page.tileImages[i] = image;
            }

            // 곡괭이 연출: 내리찍는 곡괭이(자루 + 머리) + 먼지. 칸 위에서만 잠깐 보인다.
            GameObject pickaxeRoot = UIMissionUIFactory.CreateRect("Pickaxe", b);
            RectTransform pickaxeRect = pickaxeRoot.GetComponent<RectTransform>();
            pickaxeRect.pivot = new Vector2(0.5f, 0f);
            pickaxeRect.sizeDelta = new Vector2(24f, 130f);
            page.pickaxe = pickaxeRect;

            Image handle = UIMissionUIFactory.CreateImage("Handle", pickaxeRoot.transform, UIMissionUIFactory.Hex(0x8a5a2c));
            handle.raycastTarget = false;
            UIMissionUIFactory.Stretch(handle.rectTransform);
            Image head = UIMissionUIFactory.Sliced(pickaxeRoot.transform, "Head", UIEventMinigameFactory.SmallBox, 1f,
                new Vector2(96f, 34f), new Vector2(0f, 118f), UIMissionUIFactory.Hex(0xb9c3d6));
            head.raycastTarget = false;
            pickaxeRoot.SetActive(false);

            Image dustImage = UIMissionUIFactory.Sliced(b, "Dust", UIEventMinigameFactory.SmallBox, 1f,
                new Vector2(110f, 110f), Vector2.zero, new Color(1f, 0.96f, 0.85f, 0.85f));
            dustImage.raycastTarget = false;
            page.dust = dustImage.rectTransform;
            page.dustImage = dustImage;
            dustImage.gameObject.SetActive(false);

            // 이번 스테이지 보상과 다음 상자(레퍼런스의 상단 "Rewards" 줄).
            Image rewardChip = UIEventMinigameFactory.Chip(b, "RewardChip", new Vector2(950f, 120f), new Vector2(0f, -690f));
            page.rewardText = UIMissionUIFactory.CreateText(
                "RewardInfo", rewardChip.transform, string.Empty, 26f, TextAlignmentOptions.Center, Color.white, font);
            page.rewardText.textWrappingMode = TextWrappingModes.Normal;
            UIMissionUIFactory.SetRect(page.rewardText.rectTransform, new Vector2(900f, 100f), Vector2.zero);

            // 아래: 칸당 곡괭이 안내(가운데) · 보상 버튼(오른쪽). 보유 수는 공통 재화 글자가 보여 준다.
            page.dockText = UIMissionUIFactory.CreateText(
                "DockText", b, string.Empty, 30f, TextAlignmentOptions.Center, UIEventMinigameFactory.MutedText, font);
            page.dockText.raycastTarget = false;
            UIMissionUIFactory.SetRect(page.dockText.rectTransform, new Vector2(620f, 44f), new Vector2(0f, -855f));


            page.backButton = UIEventMinigameFactory.KitButton(b, "BackButton", "상자 목록", EventButtonKind.Secondary,
                new Vector2(260f, 116f), new Vector2(-380f, -820f), 34f, font);

            BakeBoxes(page, p, font);

            page.SetRewardButton(UIEventMinigameFactory.KitButton(p, "RewardButton", "보상", EventButtonKind.Secondary,
                new Vector2(220f, 116f), new Vector2(400f, -820f), 38f, font));

            UIEventMinigameFactory.BakeRewardSheet(page, p, font);

            return page;
        }
    }
}
