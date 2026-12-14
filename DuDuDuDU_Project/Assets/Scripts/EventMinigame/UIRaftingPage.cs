using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.Mission;
using OJ.Point;
using OJ.UI;

namespace OJ.EventMinigame
{
    /// <summary>
    /// 래프팅 화면. 레퍼런스(가이드 PDF 의 실제 플레이 프레임) 구성을 따른다:
    /// 위 = 누적 거리·다음 목표 진행 띠, 가운데 = <b>강 위의 보트</b>(오른쪽 끝에 다음 상자·다음 보상 거리 표식),
    /// 아래 = <b>반원 룰렛</b>(가운데 둥근 돌리기 버튼, 위 꼭짓점의 바늘, 오른쪽 배율·왼쪽 보상 버튼).
    /// 룰렛은 결과가 이미 정해진 뒤 바퀴가 돌아 그 칸에서 멈추는 연출이고, 무료 칸이 나오면 같은 배율로 한 번 더 돈다.
    /// 칸에 멈추면 보트 위에 "전력 질주! N m"가 뜨고, 보트가 물보라를 일으키며 앞으로 나아간다(레퍼런스 영상):
    /// 둑의 나무·바위와 물결이 왼쪽으로 흐르고, 그동안 누적 거리는 오르고 표식의 남은 거리는 1m씩 줄어든다.
    /// 큰 마일스톤은 3택1 상자라 선택 창으로 연다(회차가 끝나면 첫 묶음이 자동 지급된다).
    /// 그림이 없어 원·둥근 상자를 색으로 칠한 임시 모습이다.
    /// </summary>
    public sealed class UIRaftingPage : UIEventMinigameDialog
    {
        private const float SpinSeconds = 1.4f;
        private const float HoldSeconds = 0.45f;
        private const float GainFadeSeconds = 0.35f;
        private const float SplashSeconds = 0.55f;
        private const float SceneSpan = 1240f;
        private const float FarParallax = 0.55f;
        private const float NearParallax = 1.3f;
        private const int SpinTurns = 2;
        private const float TrackWidth = 880f;
        private const float SegmentAngle = 360f / RaftingRules.CellCount;

        private const float RiverY = 300f;
        private const float RiverHeight = 480f;
        private const float WheelY = -760f;
        private const float WheelRadius = 400f;
        private const float WaveSpan = 1240f;
        private const float BoatX = -90f;
        private const float BoatY = 250f;

        private static readonly Color SegmentA = UIMissionUIFactory.Hex(0x7b4fd6);
        private static readonly Color SegmentB = UIMissionUIFactory.Hex(0x3f8fe0);
        private static readonly Color SegmentFree = UIMissionUIFactory.Hex(0xf2b821);
        private static readonly Color SegmentBig = UIMissionUIFactory.Hex(0xe0485a);

        [SerializeField] private TMP_Text distanceText;
        [SerializeField] private TMP_Text nextText;
        [SerializeField] private TMP_Text progressText;
        [SerializeField] private Image progressFill;
        [SerializeField] private RectTransform trackBoat;
        [SerializeField] private RectTransform boat;
        [SerializeField] private RectTransform[] waves;
        [SerializeField] private RectTransform[] sceneryFar;
        [SerializeField] private RectTransform[] sceneryNear;
        [SerializeField] private Image[] splashes;
        [SerializeField] private GameObject chestMarker;
        [SerializeField] private TMP_Text chestMarkerText;
        [SerializeField] private GameObject rewardMarker;
        [SerializeField] private TMP_Text rewardMarkerText;
        [SerializeField] private TMP_Text rewardText;
        [SerializeField] private TMP_Text gainText;
        [SerializeField] private RectTransform wheel;
        [SerializeField] private Image[] segmentImages;
        [SerializeField] private TMP_Text[] cellLabels;
        [SerializeField] private Button multiplierButton;
        [SerializeField] private TMP_Text multiplierLabel;
        [SerializeField] private Button spinButton;
        [SerializeField] private TMP_Text spinLabel;
        [SerializeField] private GameObject choicePanel;
        [SerializeField] private TMP_Text choiceTitle;
        [SerializeField] private Button[] choiceButtons;
        [SerializeField] private TMP_Text[] choiceTexts;
        [SerializeField] private Button choiceCancel;

        private int multiplierIndex;
        private int choiceRow = -1;

        private enum Phase
        {
            Spin,
            Hold,
            Dash,
        }

        // 룰렛 연출: 돌기 → 멈춤(전력 질주 글자) → 질주(배경이 흐르고 거리가 오른다) → 다음 칸 또는 끝
        private bool animating;
        private Phase phase;
        private RaftingSpinResult animResult;
        private int animStep;
        private float animTime;
        private float startAngle;
        private float targetAngle;
        private float wheelAngle;
        private int highlight = -1;

        // 돌리는 동안 아직 화면에 안 올린 거리. 매니저는 돌리는 순간 거리를 다 더하지만, 화면은 칸에 멈출 때마다 올린다.
        private long unshownMeters;

        // 질주: 이번 칸 거리, 질주가 끝난 뒤 남을 미표시 거리, 길이와 배경이 흐를 총 거리
        private long stepMeters;
        private long unshownAfterStep;
        private float dashSeconds;
        private float dashScroll;
        private float dashScrolled;
        private float dashLean;
        private float splashTimer;
        private int splashNext;
        private Vector2[] splashVelocity;
        private float[] splashLife;

        // 강물·보트·글자
        private float bobTime;
        private float gainAge;
        private float gainFade = -1f;

        protected override EventKind Kind
        {
            get { return EventKind.Rafting; }
        }

        protected override RectTransform GuideActionTarget => spinButton != null ? spinButton.transform as RectTransform : null;

        protected override string GuideActionTalk => "보트를 써서 룰렛을 돌려 봐요!\n나온 만큼 강을 내려가요.";

        protected override int GuideActionCost => RaftingRules.Multipliers[multiplierIndex];

        protected override bool GuideBusy => animating || (choicePanel != null && choicePanel.activeSelf);

        protected override void OnLoadPlay()
        {
            multiplierButton.onClick.AddListener(CycleMultiplier);

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                int option = i;
                choiceButtons[i].onClick.AddListener(() => OnChoose(option));
            }

            spinButton.onClick.AddListener(OnSpin);
            choiceCancel.onClick.AddListener(CloseChoice);

            // 처음엔 칸 경계가 아니라 첫 칸 가운데가 바늘 아래에 오게 둔다.
            SetWheelAngle(SegmentAngle * 0.5f);
        }

        protected override void OnOpened()
        {
            animating = false;
            phase = Phase.Spin;
            highlight = -1;
            unshownMeters = 0;
            dashLean = 0f;
            gainFade = -1f;
            gainText.gameObject.SetActive(false);
            HideSplashes();
            choicePanel.SetActive(false);
            SetStatus(string.Empty);
            RefreshPlay();
        }

        protected override int SheetFocusRow()
        {
            if (Manager == null)
                return 0;

            // 고르지 않은 상자가 있으면 그 줄부터 보여 준다.
            List<int> pending = Manager.GetRaftingPending();
            return pending.Count > 0 ? pending[0] : Manager.RaftingClaimedCount;
        }

        /// <summary>x1 → x10 → x100 → x1. 보트가 모자란 배율은 건너뛰고 x1 로 돌아간다.</summary>
        private void CycleMultiplier()
        {
            int next = (multiplierIndex + 1) % RaftingRules.Multipliers.Length;
            if (HeldCurrency < RaftingRules.Multipliers[next])
                next = 0;

            multiplierIndex = next;
            RefreshPlay();
        }

        private void OnSpin()
        {
            if (animating || !IsOpenNow || Manager == null)
                return;

            RaftingSpinResult result = Manager.Spin(RaftingRules.Multipliers[multiplierIndex], UtcNow);
            if (!result.Valid)
            {
                SetStatus("보트가 모자라요");
                return;
            }

            animating = true;
            animResult = result;
            unshownMeters = result.Distance;
            animStep = 0;
            highlight = -1;
            SetStatus(string.Empty);
            BeginStep();
            RefreshPlay();
        }

        /// <summary>바퀴가 지금 각도에서 <see cref="SpinTurns"/> 바퀴 넘게 돌아 이번 칸의 가운데가 바늘(위) 아래에 오게 한다.</summary>
        private void BeginStep()
        {
            phase = Phase.Spin;
            animTime = 0f;
            highlight = -1;
            PaintSegments();

            float cellCenter = (animResult.Cells[animStep] + 0.5f) * SegmentAngle;
            startAngle = wheelAngle;
            float current = Mathf.Repeat(wheelAngle, 360f);
            float delta = Mathf.Repeat(cellCenter - current, 360f);
            targetAngle = wheelAngle + delta + 360f * SpinTurns;
        }

        protected override void OnFrame()
        {
            float dt = Time.unscaledDeltaTime;

            if (animating && animResult != null)
                StepAnimation(dt);

            AnimateRiver(dt);
        }

        private void StepAnimation(float dt)
        {
            animTime += dt;

            switch (phase)
            {
                case Phase.Spin:
                {
                    // 감속하며 멈춘다(3차 이즈아웃).
                    float t = Mathf.Clamp01(animTime / SpinSeconds);
                    float eased = 1f - Mathf.Pow(1f - t, 3f);
                    SetWheelAngle(Mathf.Lerp(startAngle, targetAngle, eased));

                    if (t >= 1f)
                    {
                        phase = Phase.Hold;
                        animTime = 0f;
                        Land(animResult.Cells[animStep]);
                    }

                    return;
                }

                case Phase.Hold:
                    if (animTime >= HoldSeconds)
                    {
                        phase = Phase.Dash;
                        animTime = 0f;
                        dashScrolled = 0f;
                        splashTimer = 0f;
                    }

                    return;

                default:
                    Dash();
                    return;
            }
        }

        /// <summary>
        /// 질주: 배경이 부드럽게 출발했다 멈추며 왼쪽으로 흐르고, 화면의 거리는 같은 곡선으로 1m씩 오른다.
        /// 보트는 앞을 들고 물보라를 뒤로 뿜는다.
        /// </summary>
        private void Dash()
        {
            float t = Mathf.Clamp01(animTime / dashSeconds);
            float eased = t * t * (3f - 2f * t);

            float scrolled = dashScroll * eased;
            ScrollScenery(scrolled - dashScrolled);
            dashScrolled = scrolled;

            // 앞을 든 각도: 빨리 들고 끝에서 내린다.
            dashLean = Mathf.Clamp01(t * 5f) * Mathf.Clamp01((1f - t) * 4f);

            if (t < 0.85f)
            {
                splashTimer -= Time.unscaledDeltaTime;
                if (splashTimer <= 0f)
                {
                    SpawnSplash();
                    splashTimer = 0.04f;
                }
            }

            long shown = unshownAfterStep + (long)Mathf.Round(stepMeters * (1f - eased));
            if (shown != unshownMeters)
            {
                unshownMeters = shown;
                RefreshPlay();
            }

            if (t < 1f)
                return;

            dashLean = 0f;
            unshownMeters = unshownAfterStep;
            gainFade = GainFadeSeconds;

            animStep++;
            if (animStep < animResult.Cells.Count)
            {
                BeginStep();
                return;
            }

            FinishAnimation();
        }

        /// <summary>칸에 멈춘 순간: 칸을 밝히고 보트 위에 "전력 질주! N m"를 띄운다. 거리는 질주하며 오른다.</summary>
        private void Land(int cell)
        {
            highlight = cell;
            PaintSegments();

            int baseMeters = RaftingRules.CellDistance[cell];
            stepMeters = (long)baseMeters * animResult.Multiplier;
            unshownAfterStep = System.Math.Max(0L, unshownMeters - stepMeters);

            // 칸이 길수록 오래, 멀리 흐른다(1m 약 0.85초 ~ 20m 1.6초). 배율은 칸 길이를 바꾸지 않는다.
            dashSeconds = 0.8f + 0.04f * baseMeters;
            dashScroll = 260f + 55f * baseMeters;

            string meters = EventMinigameText.Number(stepMeters) + "m";
            gainText.text = RaftingRules.IsFreeCell(cell) ? "무료 질주!\n" + meters : "전력 질주!\n" + meters;
            gainText.color = RaftingRules.IsFreeCell(cell) ? SegmentFree : Color.white;
            gainText.gameObject.SetActive(true);
            gainAge = 0f;
            gainFade = -1f;
        }

        /// <summary>둑의 나무·바위와 물결을 왼쪽으로 민다. 먼 둑은 느리게, 가까운 둑은 빠르게(원근).</summary>
        private void ScrollScenery(float delta)
        {
            Scroll(sceneryFar, delta * FarParallax);
            Scroll(sceneryNear, delta * NearParallax);
            Scroll(waves, delta);
        }

        private static void Scroll(RectTransform[] items, float delta)
        {
            if (items == null)
                return;

            // 화면 밖으로 나가면 오른쪽 끝으로 돌린다.
            for (int i = 0; i < items.Length; i++)
            {
                Vector2 position = items[i].anchoredPosition;
                position.x -= delta;
                while (position.x < -SceneSpan / 2f)
                    position.x += SceneSpan;
                items[i].anchoredPosition = position;
            }
        }

        private void SpawnSplash()
        {
            if (splashes == null || splashes.Length == 0)
                return;

            if (splashLife == null || splashLife.Length != splashes.Length)
            {
                splashLife = new float[splashes.Length];
                splashVelocity = new Vector2[splashes.Length];
            }

            int index = splashNext % splashes.Length;
            splashNext++;

            Image splash = splashes[index];
            float size = Random.Range(22f, 48f);
            splash.rectTransform.sizeDelta = new Vector2(size, size);
            splash.rectTransform.anchoredPosition = boat.anchoredPosition + new Vector2(-150f + Random.Range(-10f, 10f), -70f);
            splash.gameObject.SetActive(true);
            splashVelocity[index] = new Vector2(Random.Range(-560f, -260f), Random.Range(160f, 420f));
            splashLife[index] = SplashSeconds;
        }

        private void HideSplashes()
        {
            if (splashes == null)
                return;

            for (int i = 0; i < splashes.Length; i++)
                splashes[i].gameObject.SetActive(false);
        }

        private void AnimateRiver(float dt)
        {
            // 평소엔 물결만 천천히 흐른다(질주 중에는 ScrollScenery 가 더 민다).
            Scroll(waves, 60f * dt);

            bobTime += dt;
            float bob = Mathf.Sin(bobTime * (dashLean > 0f ? 6f : 2.4f)) * 6f;
            boat.anchoredPosition = new Vector2(BoatX + dashLean * 36f, BoatY + bob + dashLean * 10f);
            boat.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(bobTime * 1.7f) * 2f + dashLean * 8f);

            if (splashLife != null)
            {
                for (int i = 0; i < splashes.Length; i++)
                {
                    if (splashLife[i] <= 0f)
                        continue;

                    splashLife[i] -= dt;
                    if (splashLife[i] <= 0f)
                    {
                        splashes[i].gameObject.SetActive(false);
                        continue;
                    }

                    splashVelocity[i].y -= 1400f * dt;
                    RectTransform rect = splashes[i].rectTransform;
                    rect.anchoredPosition += splashVelocity[i] * dt;
                    float k = splashLife[i] / SplashSeconds;
                    rect.localScale = Vector3.one * (0.5f + 0.5f * k);
                    splashes[i].color = new Color(1f, 1f, 1f, 0.9f * k);
                }
            }

            if (!gainText.gameObject.activeSelf)
                return;

            // 보트를 따라다니며 처음엔 크게 튀어나온다. 질주가 끝나면 떠오르며 사라진다.
            gainAge += dt;
            float pop = gainAge < 0.18f ? Mathf.Lerp(1.5f, 1f, gainAge / 0.18f) : 1f;
            gainText.rectTransform.localScale = Vector3.one * pop;

            float alpha = 1f;
            float rise = 0f;
            if (gainFade >= 0f)
            {
                gainFade -= dt;
                alpha = Mathf.Clamp01(gainFade / GainFadeSeconds);
                rise = (1f - alpha) * 40f;
                if (gainFade <= 0f)
                {
                    gainText.gameObject.SetActive(false);
                    return;
                }
            }

            gainText.rectTransform.anchoredPosition = boat.anchoredPosition + new Vector2(0f, 175f + rise);
            Color c = gainText.color;
            c.a = alpha;
            gainText.color = c;
        }

        private void SetWheelAngle(float angle)
        {
            wheelAngle = angle;
            wheel.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void FinishAnimation()
        {
            RaftingSpinResult result = animResult;
            animating = false;
            phase = Phase.Spin;
            animResult = null;
            unshownMeters = 0;

            var text = new StringBuilder();
            text.Append("총 +").Append(EventMinigameText.Number(result.Distance)).Append('m');
            if (result.Multiplier > 1)
                text.Append("  (x").Append(result.Multiplier).Append(')');
            if (result.Spins > 1)
                text.Append("\n무료 칸으로 ").Append(result.Spins - 1).Append("번 더 돌았어요!");
            if (result.NewPendingChoices.Count > 0)
                text.Append("\n상자를 골라 주세요");

            SetStatus(text.ToString());
            RefreshAll();

            // 3택1 상자가 열렸으면 보상 판이 그 줄부터 보이게 하고, 보상 팝업이 있으면 닫힌 뒤에 선택 창을 연다.
            // 안 그러면 선택 줄이 묻혀, 못 고른 채 회차가 끝나 첫 묶음이 자동 지급된다.
            if (result.NewPendingChoices.Count > 0)
            {
                int row = result.NewPendingChoices[0];
                FocusSheetOn(row);
                ShowRewards(result.Rewards, "래프팅 보상", () => OpenChoice(row));
                return;
            }

            ShowRewards(result.Rewards, "래프팅 보상");
        }

        protected override void RefreshPlay()
        {
            if (Manager == null)
                return;

            long distance = Manager.RaftingDistance - unshownMeters;
            EventMilestone[] table = EventRewardTables.Rafting;
            int claimed = Manager.RaftingClaimedCount;

            // 돌리는 중에는 화면에 올린 거리까지만 목표를 넘긴 것으로 본다(지급은 끝난 뒤 팝업으로 보여 준다).
            if (unshownMeters > 0)
            {
                claimed = 0;
                while (claimed < table.Length && table[claimed].Threshold <= distance)
                    claimed++;
            }

            distanceText.text = "누적 거리 " + EventMinigameText.Number(distance) + "m";

            // 진행 띠: 지난 목표에서 다음 목표까지. 작은 보트가 그 위를 달린다.
            float ratio = 1f;
            if (claimed < table.Length)
            {
                int previous = claimed > 0 ? table[claimed - 1].Threshold : 0;
                int next = table[claimed].Threshold;
                ratio = Mathf.Clamp01((float)(distance - previous) / Mathf.Max(1, next - previous));
                nextText.text = "다음 목표까지 " + EventMinigameText.Number(System.Math.Max(0L, next - distance)) + "m";
                progressText.text = EventMinigameText.Number(previous) + "m ~ " + EventMinigameText.Number(next) + "m";
            }
            else
            {
                nextText.text = "모든 보상을 받았어요";
                progressText.text = "넘친 거리는 핀볼로 바뀌어요";
            }

            UIMissionUIFactory.SetGauge(progressFill, TrackWidth, ratio);
            trackBoat.anchoredPosition = new Vector2(-TrackWidth / 2f + TrackWidth * ratio, trackBoat.anchoredPosition.y);

            RefreshMarkers(table, claimed, distance);

            bool open = IsOpenNow && !animating;
            int held = HeldCurrency;

            while (multiplierIndex > 0 && held < RaftingRules.Multipliers[multiplierIndex])
                multiplierIndex--;

            int multiplier = RaftingRules.Multipliers[multiplierIndex];
            multiplierLabel.text = "x" + multiplier;
            multiplierButton.interactable = open;
            spinButton.interactable = open && held >= multiplier;
            spinLabel.text = animating ? "..." : "돌리기";

            // 칸 글자는 배율을 곱한 거리다(레퍼런스도 배율을 올리면 칸 숫자가 커진다).
            for (int i = 0; i < cellLabels.Length; i++)
            {
                string meters = EventMinigameText.Number((long)RaftingRules.CellDistance[i] * multiplier) + "m";
                cellLabels[i].text = RaftingRules.IsFreeCell(i) ? "무료\n" + meters : meters;
            }

            PaintSegments();
        }

        /// <summary>
        /// 강 오른쪽 끝 표식(다음 3택1 상자 · 다음 일반 보상)과 진행 띠 아래 다음 보상 글자.
        /// 표식은 남은 거리라서 바퀴가 칸에 멈출 때마다 나온 거리만큼 줄어든다.
        /// </summary>
        private void RefreshMarkers(EventMilestone[] table, int claimed, long distance)
        {
            int nextChest = -1;
            int nextReward = -1;
            for (int i = claimed; i < table.Length; i++)
            {
                if (table[i].IsChoice)
                {
                    if (nextChest < 0)
                        nextChest = i;
                }
                else if (nextReward < 0)
                {
                    nextReward = i;
                }

                if (nextChest >= 0 && nextReward >= 0)
                    break;
            }

            chestMarker.SetActive(nextChest >= 0);
            if (nextChest >= 0)
                chestMarkerText.text = EventMinigameText.Number(System.Math.Max(0L, table[nextChest].Threshold - distance)) + "m";

            rewardMarker.SetActive(nextReward >= 0);
            if (nextReward >= 0)
                rewardMarkerText.text = EventMinigameText.Number(System.Math.Max(0L, table[nextReward].Threshold - distance)) + "m";

            List<int> pending = Manager.GetRaftingPending();
            if (pending.Count > 0 && unshownMeters == 0)
            {
                rewardText.text = "고르지 않은 상자가 있어요 — 보상에서 골라 주세요";
            }
            else if (claimed < table.Length)
            {
                EventMilestone next = table[claimed];
                string reward = next.IsChoice ? "상자 3택1" : EventMinigameText.Describe(next.Default);
                rewardText.text = "다음 보상 " + EventMinigameText.Number(next.Threshold) + "m   " + reward;
            }
            else
            {
                rewardText.text = "모든 보상을 받았어요";
            }
        }

        /// <summary>칸 색: 보라·파랑 번갈아, 무료 칸 노랑, 20m 빨강. 멈춘 칸은 밝게 빛난다.</summary>
        private void PaintSegments()
        {
            for (int i = 0; i < segmentImages.Length; i++)
            {
                Color color = i % 2 == 0 ? SegmentA : SegmentB;
                if (RaftingRules.IsFreeCell(i))
                    color = SegmentFree;
                else if (RaftingRules.CellDistance[i] >= 20)
                    color = SegmentBig;

                if (i == highlight)
                    color = Color.Lerp(color, Color.white, 0.55f);

                segmentImages[i].color = color;
            }
        }

        protected override void RefreshList()
        {
            if (Manager == null || animating)
                return;

            EventMilestone[] table = EventRewardTables.Rafting;
            var list = EnsureRows(table.Length);
            int claimed = Manager.RaftingClaimedCount;
            List<int> pending = Manager.GetRaftingPending();

            for (int i = 0; i < table.Length; i++)
            {
                int row = i;
                string label = EventMinigameText.Number(table[i].Threshold) + "m";

                UIEventMilestoneRow.RowState state = i < claimed
                    ? UIEventMilestoneRow.RowState.Reached
                    : (i == claimed ? UIEventMilestoneRow.RowState.Next : UIEventMilestoneRow.RowState.Locked);

                string reward = table[i].IsChoice
                    ? "상자 3택1  " + EventMinigameText.Describe(table[i].Options[0]).Split('·')[0].Trim() + " 외"
                    : EventMinigameText.Describe(table[i].Default);

                if (pending.Contains(i))
                {
                    state = UIEventMilestoneRow.RowState.Pending;
                    list[i].Bind(label, reward, state, () => OpenChoice(row));
                }
                else
                {
                    list[i].Bind(label, reward, state);
                }
            }
        }

        // ── 3택1 ───────────────────────────────────────────────────────

        private void OpenChoice(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= EventRewardTables.Rafting.Length)
                return;

            EventMilestone milestone = EventRewardTables.Rafting[rowIndex];
            choiceRow = rowIndex;
            choiceTitle.text = EventMinigameText.Number(milestone.Threshold) + "m 상자 — 하나를 고르세요";

            string[] names = { "A", "B", "C" };
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                bool has = i < milestone.Options.Length;
                choiceButtons[i].gameObject.SetActive(has);
                if (has)
                    choiceTexts[i].text = names[i] + "   " + EventMinigameText.Describe(milestone.Options[i]);
            }

            choicePanel.SetActive(true);
        }

        private void CloseChoice()
        {
            choicePanel.SetActive(false);
            choiceRow = -1;
        }

        private void OnChoose(int option)
        {
            if (choiceRow < 0 || Manager == null)
                return;

            List<PointRewardEntry> rewards = Manager.TryClaimChoice(choiceRow, option, UtcNow);
            CloseChoice();

            if (rewards == null)
            {
                SetStatus("이미 받은 상자예요");
                return;
            }

            ShowRewards(rewards, "상자 보상");
            RefreshAll();
        }

        // ── 굽기 ───────────────────────────────────────────────────────

        private const string CirclePath = "EventMinigame/Event_Circle";

        private static Image Circle(Transform parent, string name, float diameter, Vector2 position, Color color)
        {
            Image image = UIMissionUIFactory.Picture(parent, name, CirclePath, new Vector2(diameter, diameter), position);
            image.color = color;
            return image;
        }

        /// <summary>강 오른쪽 끝 표식 하나: 둥근 그림 + 아래 거리 글자.</summary>
        private static GameObject Marker(Transform parent, string name, string caption, Color color, float y,
            TMP_FontAsset font, out TMP_Text distance)
        {
            GameObject root = UIMissionUIFactory.CreateRect(name, parent);
            UIMissionUIFactory.SetRect(root.GetComponent<RectTransform>(), new Vector2(170f, 190f), new Vector2(440f, y));

            Circle(root.transform, "Ring", 132f, new Vector2(0f, 30f), UIMissionUIFactory.Hex(0x2a2a40));
            Circle(root.transform, "Icon", 116f, new Vector2(0f, 30f), color);

            TMP_Text label = UIMissionUIFactory.CreateText(
                "Caption", root.transform, caption, 30f, TextAlignmentOptions.Center, UIEventMinigameFactory.DarkText, font);
            UIMissionUIFactory.SetRect(label.rectTransform, new Vector2(120f, 50f), new Vector2(0f, 30f));

            Image chip = UIEventMinigameFactory.Chip(root.transform, "DistanceChip", new Vector2(170f, 48f), new Vector2(0f, -58f));
            distance = UIMissionUIFactory.CreateText(
                "Distance", chip.transform, string.Empty, 28f, TextAlignmentOptions.Center, Color.white, font);
            UIMissionUIFactory.Stretch(distance.rectTransform);
            return root;
        }

        /// <summary>강 위쪽 둑의 나무·덤불·바위·깃대 8개(간격 155 = 한 바퀴 <see cref="SceneSpan"/>). 진행 띠 밑으로 넘지 않게 잘라 낸다.</summary>
        private static RectTransform[] BakeFarScenery(Transform parent)
        {
            GameObject root = UIMissionUIFactory.CreateRect("SceneryFar", parent);
            UIMissionUIFactory.SetRect(root.GetComponent<RectTransform>(), new Vector2(1080f, 92f), new Vector2(0f, RiverY + RiverHeight / 2f));
            root.AddComponent<RectMask2D>();

            Color trunk = UIMissionUIFactory.Hex(0x7a4b2a);
            Color leafDark = UIMissionUIFactory.Hex(0x2f7a2c);
            Color leafLight = UIMissionUIFactory.Hex(0x7fd06a);
            Color rock = UIMissionUIFactory.Hex(0x9aa0ae);

            var items = new RectTransform[8];
            for (int i = 0; i < items.Length; i++)
            {
                GameObject item = UIMissionUIFactory.CreateRect("Far" + i, root.transform);
                UIMissionUIFactory.SetRect(item.GetComponent<RectTransform>(), new Vector2(120f, 92f), new Vector2(-SceneSpan / 2f + 70f + i * 155f, 0f));
                switch (i % 4)
                {
                    case 0: // 나무
                        Image stem = UIMissionUIFactory.CreateImage("Trunk", item.transform, trunk);
                        UIMissionUIFactory.SetRect(stem.rectTransform, new Vector2(14f, 30f), new Vector2(0f, 4f));
                        Circle(item.transform, "Leaf", 46f, new Vector2(0f, 22f), leafDark);
                        break;
                    case 1: // 덤불
                        Circle(item.transform, "Bush", 56f, new Vector2(-16f, 4f), leafLight);
                        Circle(item.transform, "Bush2", 44f, new Vector2(20f, 0f), leafLight);
                        break;
                    case 2: // 바위
                        Circle(item.transform, "Rock", 44f, new Vector2(-6f, 4f), rock);
                        Circle(item.transform, "Rock2", 28f, new Vector2(20f, 0f), UIMissionUIFactory.Hex(0x7c8191));
                        break;
                    default: // 깃대
                        Image pole = UIMissionUIFactory.CreateImage("Pole", item.transform, UIMissionUIFactory.Hex(0xeeeeee));
                        UIMissionUIFactory.SetRect(pole.rectTransform, new Vector2(6f, 64f), new Vector2(0f, 10f));
                        Image flag = UIMissionUIFactory.CreateImage("Flag", item.transform, UIMissionUIFactory.Hex(0xe0485a));
                        UIMissionUIFactory.SetRect(flag.rectTransform, new Vector2(30f, 20f), new Vector2(16f, 32f));
                        break;
                }

                foreach (Image image in item.GetComponentsInChildren<Image>())
                    image.raycastTarget = false;
                items[i] = item.GetComponent<RectTransform>();
            }

            return items;
        }

        /// <summary>강 아래쪽 둑의 바위·갈대 8개. 가까워서 질주 때 가장 빨리 흐른다.</summary>
        private static RectTransform[] BakeNearScenery(Transform parent)
        {
            GameObject root = UIMissionUIFactory.CreateRect("SceneryNear", parent);
            UIMissionUIFactory.SetRect(root.GetComponent<RectTransform>(), new Vector2(1080f, 110f), new Vector2(0f, RiverY - RiverHeight / 2f - 10f));
            root.AddComponent<RectMask2D>();

            Color rock = UIMissionUIFactory.Hex(0x8a8f9e);
            Color reed = UIMissionUIFactory.Hex(0x2f7a2c);

            var items = new RectTransform[8];
            for (int i = 0; i < items.Length; i++)
            {
                GameObject item = UIMissionUIFactory.CreateRect("Near" + i, root.transform);
                UIMissionUIFactory.SetRect(item.GetComponent<RectTransform>(), new Vector2(120f, 100f), new Vector2(-SceneSpan / 2f + 40f + i * 155f, 0f));
                if (i % 2 == 0)
                {
                    Circle(item.transform, "Rock", 58f, new Vector2(-10f, -4f), rock);
                    Circle(item.transform, "Rock2", 38f, new Vector2(26f, -10f), UIMissionUIFactory.Hex(0x6e7383));
                }
                else
                {
                    for (int r = 0; r < 3; r++)
                    {
                        Image stalk = UIMissionUIFactory.CreateImage("Reed" + r, item.transform, reed);
                        UIMissionUIFactory.SetRect(stalk.rectTransform, new Vector2(10f, 54f + r * 10f), new Vector2(-18f + r * 18f, 6f + r * 5f));
                    }
                }

                foreach (Image image in item.GetComponentsInChildren<Image>())
                    image.raycastTarget = false;
                items[i] = item.GetComponent<RectTransform>();
            }

            return items;
        }

        public static UIRaftingPage Create(Transform parent, TMP_FontAsset font)
        {
            GameObject root = UIMissionUIFactory.CreateRect("UIRaftingPage", parent);
            UIMissionUIFactory.Stretch(root.GetComponent<RectTransform>());

            var page = root.AddComponent<UIRaftingPage>();
            page.BakeOpenStyle(DialogOpenStyle.Popup);

            Transform p = UIEventMinigameFactory.BakeScreen(page, root.transform, font, "래프팅 이벤트", "StageBg/Map_2", false);

            page.distanceText = UIEventMinigameFactory.BadgeLine(p, "InfoLeft", "DistanceInfo", 0, 34f, Color.white, font);
            page.nextText = UIEventMinigameFactory.BadgeLine(p, "InfoLeft", "NextInfo", 1, 26f, UIEventMinigameFactory.MutedText, font);

            TMP_Text hint = UIEventMinigameFactory.BadgeLine(p, "InfoRight", "HintInfo", 1, 26f, UIEventMinigameFactory.MutedText, font);
            hint.text = "보트 1개당 평균 약 6.5m";

            // 진행 띠: 검은 둥근 틀 위에 초록 채움, 작은 보트 표식이 채움 끝에서 달린다. 구간 글자는 띠 안에.
            Image trackFrame = UIMissionUIFactory.Sliced(p, "ProgressFrame", UIEventMinigameFactory.GaugeBack, 3f,
                new Vector2(TrackWidth + 16f, 52f), new Vector2(0f, 612f), Color.white);
            trackFrame.raycastTarget = false;

            page.progressFill = UIMissionUIFactory.CreateGauge(
                "Progress", p, new Vector2(TrackWidth, 34f), new Vector2(0f, 612f),
                UIMissionUIFactory.LimeColor, UIMissionUIFactory.DarkBoxColor, 0f);

            page.progressText = UIMissionUIFactory.CreateText(
                "ProgressText", p, string.Empty, 24f, TextAlignmentOptions.Center, Color.white, font);
            page.progressText.raycastTarget = false;
            UIMissionUIFactory.SetRect(page.progressText.rectTransform, new Vector2(700f, 34f), new Vector2(0f, 612f));

            Image trackBoat = UIMissionUIFactory.Sliced(p, "TrackBoat", UIEventMinigameFactory.SmallBox, 1f,
                new Vector2(52f, 34f), new Vector2(-TrackWidth / 2f, 648f), UIMissionUIFactory.Hex(0xf5843d));
            trackBoat.raycastTarget = false;
            page.trackBoat = trackBoat.rectTransform;

            // 강: 위아래 풀숲 둑 + 물. 물결 줄이 왼쪽으로 흘러 보트가 나아가 보인다.
            Image bankTop = UIMissionUIFactory.CreateImage("BankTop", p, UIMissionUIFactory.Hex(0x4f9a3c));
            bankTop.raycastTarget = false;
            UIMissionUIFactory.SetRect(bankTop.rectTransform, new Vector2(1080f, 34f), new Vector2(0f, RiverY + RiverHeight / 2f + 10f));

            // 먼 둑 위의 나무·덤불·바위·깃대. 강보다 먼저 그려 물이 밑동을 가린다(진행 띠 아래 좁은 띠라 낮게).
            page.sceneryFar = BakeFarScenery(p);

            Image river = UIMissionUIFactory.CreateImage("River", p, UIMissionUIFactory.Hex(0x35b9d6));
            river.raycastTarget = false;
            UIMissionUIFactory.SetRect(river.rectTransform, new Vector2(1080f, RiverHeight), new Vector2(0f, RiverY));

            Image bankBottom = UIMissionUIFactory.CreateImage("BankBottom", p, UIMissionUIFactory.Hex(0x4f9a3c));
            bankBottom.raycastTarget = false;
            UIMissionUIFactory.SetRect(bankBottom.rectTransform, new Vector2(1080f, 34f), new Vector2(0f, RiverY - RiverHeight / 2f - 10f));

            page.sceneryNear = BakeNearScenery(p);

            GameObject waveRoot = UIMissionUIFactory.CreateRect("Waves", p);
            UIMissionUIFactory.SetRect(waveRoot.GetComponent<RectTransform>(), new Vector2(1080f, RiverHeight), new Vector2(0f, RiverY));
            waveRoot.AddComponent<RectMask2D>();

            float[] waveRows = { 180f, 120f, 40f, -30f, -110f, -175f, 150f, -60f, 80f, -150f };
            page.waves = new RectTransform[waveRows.Length];
            for (int i = 0; i < waveRows.Length; i++)
            {
                Image wave = UIMissionUIFactory.Sliced(waveRoot.transform, "Wave" + i, UIEventMinigameFactory.SmallBox, 0.6f,
                    new Vector2(90f + (i % 3) * 40f, 10f), new Vector2(-560f + i * 127f, waveRows[i]), new Color(1f, 1f, 1f, 0.38f));
                wave.raycastTarget = false;
                page.waves[i] = wave.rectTransform;
            }

            // 물에 뜬 부표: 물결과 같이 흘러 질주가 잘 보인다.
            float[] buoyRows = { 205f, -200f, 190f };
            float[] buoyXs = { -330f, 120f, 470f };
            var waveList = new List<RectTransform>(page.waves);
            for (int i = 0; i < buoyRows.Length; i++)
            {
                GameObject buoy = UIMissionUIFactory.CreateRect("Buoy" + i, waveRoot.transform);
                UIMissionUIFactory.SetRect(buoy.GetComponent<RectTransform>(), new Vector2(44f, 44f), new Vector2(buoyXs[i], buoyRows[i]));
                Circle(buoy.transform, "Body", 40f, Vector2.zero, UIMissionUIFactory.Hex(0xe0485a)).raycastTarget = false;
                Circle(buoy.transform, "Band", 22f, Vector2.zero, Color.white).raycastTarget = false;
                waveList.Add(buoy.GetComponent<RectTransform>());
            }

            page.waves = waveList.ToArray();

            // 물보라: 질주 중 보트 꽁무니에서 뒤로 튄다(보트 뒤에 그린다).
            page.splashes = new Image[14];
            for (int i = 0; i < page.splashes.Length; i++)
            {
                Image splash = Circle(p, "Splash" + i, 36f, new Vector2(BoatX - 150f, BoatY - 70f), Color.white);
                splash.raycastTarget = false;
                splash.gameObject.SetActive(false);
                page.splashes[i] = splash;
            }

            // 보트: 주황 선체 + 위에 탄 동료(임시 상자) + 깃발. 위아래로 흔들린다.
            GameObject boatRoot = UIMissionUIFactory.CreateRect("Boat", p);
            UIMissionUIFactory.SetRect(boatRoot.GetComponent<RectTransform>(), new Vector2(340f, 220f), new Vector2(BoatX, BoatY));
            page.boat = boatRoot.GetComponent<RectTransform>();

            Image rider = UIMissionUIFactory.Sliced(boatRoot.transform, "Rider", UIEventMinigameFactory.SmallBox, 2f,
                new Vector2(104f, 104f), new Vector2(-40f, 50f), UIMissionUIFactory.Hex(0xf07fb0));
            rider.raycastTarget = false;
            Image rider2 = UIMissionUIFactory.Sliced(boatRoot.transform, "Rider2", UIEventMinigameFactory.SmallBox, 2f,
                new Vector2(90f, 90f), new Vector2(70f, 42f), UIMissionUIFactory.Hex(0x9fd8ff));
            rider2.raycastTarget = false;
            Image hull = UIMissionUIFactory.Sliced(boatRoot.transform, "Hull", UIEventMinigameFactory.SmallBox, 3f,
                new Vector2(330f, 100f), new Vector2(0f, -30f), UIMissionUIFactory.Hex(0xf5843d));
            hull.raycastTarget = false;
            Image stripe = UIMissionUIFactory.Sliced(boatRoot.transform, "Stripe", UIEventMinigameFactory.SmallBox, 1f,
                new Vector2(290f, 22f), new Vector2(0f, -22f), UIMissionUIFactory.Hex(0xffd36b));
            stripe.raycastTarget = false;

            page.gainText = UIMissionUIFactory.CreateText(
                "GainText", p, string.Empty, 60f, TextAlignmentOptions.Center, Color.white, font);
            page.gainText.raycastTarget = false;
            page.gainText.lineSpacing = -20f;
            page.gainText.outlineWidth = 0.25f;
            page.gainText.outlineColor = new Color32(40, 30, 60, 255);
            UIMissionUIFactory.SetRect(page.gainText.rectTransform, new Vector2(600f, 170f), new Vector2(BoatX, BoatY + 175f));
            page.gainText.gameObject.SetActive(false);

            // 강 오른쪽 끝 표식(레퍼런스의 상자 6816m · 보상 816m 자리).
            page.chestMarker = Marker(p, "ChestMarker", "상자", UIMissionUIFactory.Hex(0xf2b821), RiverY + 120f, font, out page.chestMarkerText);
            page.rewardMarker = Marker(p, "RewardMarker", "보상", UIMissionUIFactory.Hex(0x9fe6ff), RiverY - 110f, font, out page.rewardMarkerText);

            // 강 아래: 결과 글자 · 다음 보상 칩.
            UIMissionUIFactory.SetRect(page.StatusTextInternal.rectTransform, new Vector2(860f, 120f), new Vector2(0f, -30f));

            Image rewardChip = UIEventMinigameFactory.Chip(p, "RewardChip", new Vector2(950f, 84f), new Vector2(0f, -165f));
            page.rewardText = UIMissionUIFactory.CreateText(
                "RewardInfo", rewardChip.transform, string.Empty, 28f, TextAlignmentOptions.Center, Color.white, font);
            page.rewardText.textWrappingMode = TextWrappingModes.Normal;
            UIMissionUIFactory.SetRect(page.rewardText.rectTransform, new Vector2(910f, 76f), Vector2.zero);

            // 반원 룰렛: 테두리 원 위에 8칸(원을 45° 부채꼴로 채움), 바퀴째 돈다. 아래 절반은 바닥 띠가 가린다.
            Circle(p, "WheelRim", WheelRadius * 2f + 36f, new Vector2(0f, WheelY), UIMissionUIFactory.Hex(0x2a2140));

            GameObject wheelRoot = UIMissionUIFactory.CreateRect("Wheel", p);
            UIMissionUIFactory.SetRect(wheelRoot.GetComponent<RectTransform>(), new Vector2(WheelRadius * 2f, WheelRadius * 2f), new Vector2(0f, WheelY));
            page.wheel = wheelRoot.GetComponent<RectTransform>();

            int cells = RaftingRules.CellCount;
            page.segmentImages = new Image[cells];
            page.cellLabels = new TMP_Text[cells];
            for (int i = 0; i < cells; i++)
            {
                // 위에서 시계 방향으로 칸 i 가 [i·45°, (i+1)·45°] 를 차지한다.
                Image segment = Circle(wheelRoot.transform, "Segment" + i, WheelRadius * 2f, Vector2.zero, SegmentA);
                segment.type = Image.Type.Filled;
                segment.fillMethod = Image.FillMethod.Radial360;
                segment.fillOrigin = (int)Image.Origin360.Top;
                segment.fillClockwise = true;
                segment.fillAmount = 1f / cells - 0.006f;
                segment.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -i * SegmentAngle);
                page.segmentImages[i] = segment;
            }

            for (int i = 0; i < cells; i++)
            {
                float angle = (i + 0.5f) * SegmentAngle;
                float radians = angle * Mathf.Deg2Rad;
                float r = WheelRadius * 0.7f;

                TMP_Text label = UIMissionUIFactory.CreateText(
                    "Label" + i, wheelRoot.transform, EventMinigameText.RaftingCell(i), 36f,
                    TextAlignmentOptions.Center, Color.white, font);
                label.raycastTarget = false;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.lineSpacing = -20f;
                UIMissionUIFactory.SetRect(label.rectTransform, new Vector2(200f, 100f),
                    new Vector2(Mathf.Sin(radians) * r, Mathf.Cos(radians) * r));
                label.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -angle);
                page.cellLabels[i] = label;
            }

            Circle(p, "Hub", 280f, new Vector2(0f, WheelY), UIMissionUIFactory.Hex(0x2a2140));

            // 바늘: 바퀴 꼭대기에서 아래를 가리키는 노란 마름모.
            Image needle = UIMissionUIFactory.Sliced(p, "Needle", UIEventMinigameFactory.SmallBox, 1f,
                new Vector2(56f, 56f), new Vector2(0f, WheelY + WheelRadius + 18f), UIMissionUIFactory.Hex(0xffd84a));
            needle.raycastTarget = false;
            needle.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            // 바닥 띠(바퀴 아래 절반을 가리고 보유 보트 수를 올린다).
            Image floor = UIMissionUIFactory.Sliced(p, "Floor", UIEventMinigameFactory.PanelDark, 3f,
                new Vector2(1120f, 170f), new Vector2(0f, -885f), Color.white);
            floor.raycastTarget = true;
            page.CurrencyText.transform.SetAsLastSibling();
            UIMissionUIFactory.SetRect(page.CurrencyText.rectTransform, new Vector2(620f, 52f), new Vector2(0f, -920f));

            // 가운데 둥근 돌리기 버튼.
            Image spinImage = Circle(p, "SpinButton", 230f, new Vector2(0f, WheelY), UIMissionUIFactory.Hex(0x3fae5a));
            spinImage.raycastTarget = true;
            var spin = spinImage.gameObject.AddComponent<Button>();
            spin.targetGraphic = spinImage;
            ColorBlock colors = spin.colors;
            colors.disabledColor = UIEventMinigameFactory.DisabledTint;
            spin.colors = colors;
            page.spinButton = spin;

            page.spinLabel = UIMissionUIFactory.CreateText(
                "Label", spinImage.transform, "돌리기", 50f, TextAlignmentOptions.Center, Color.white, font);
            page.spinLabel.raycastTarget = false;
            UIMissionUIFactory.Stretch(page.spinLabel.rectTransform);

            // 바퀴 양옆: 배율(오른쪽, 레퍼런스의 x50 자리) · 보상(왼쪽).
            page.multiplierButton = UIEventMinigameFactory.KitButton(p, "MultiplierButton", "x1", EventButtonKind.Primary,
                new Vector2(160f, 96f), new Vector2(410f, -440f), 40f, font);
            page.multiplierLabel = page.multiplierButton.GetComponentInChildren<TMP_Text>();

            page.SetRewardButton(UIEventMinigameFactory.KitButton(p, "RewardButton", "보상", EventButtonKind.Secondary,
                new Vector2(200f, 100f), new Vector2(-400f, -440f), 38f, font));

            // 보상 판 위에 3택1 덮개를 얹는다.
            UIEventMinigameFactory.BakeRewardSheet(page, p, font);

            Image veil = UIMissionUIFactory.CreateImage("ChoicePanel", p, new Color(0f, 0f, 0f, 0.62f));
            UIMissionUIFactory.Stretch(veil.rectTransform);
            page.choicePanel = veil.gameObject;

            Image panel = UIMissionUIFactory.Sliced(veil.transform, "Panel", "Upgrade/Ui_Popup_Bg", 4f,
                new Vector2(900f, 880f), new Vector2(0f, 60f), Color.white);
            panel.raycastTarget = true;

            page.choiceTitle = UIMissionUIFactory.CreateText(
                "ChoiceTitle", veil.transform, string.Empty, 36f, TextAlignmentOptions.Center, Color.white, font);
            UIMissionUIFactory.SetRect(page.choiceTitle.rectTransform, new Vector2(800f, 60f), new Vector2(0f, 420f));

            page.choiceButtons = new Button[3];
            page.choiceTexts = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                Button button = UIEventMinigameFactory.KitButton(
                    veil.transform, "Choice" + i, string.Empty, EventButtonKind.Primary,
                    new Vector2(800f, 150f), new Vector2(0f, 270f - i * 180f), 28f, font);
                TMP_Text label = button.GetComponentInChildren<TMP_Text>();
                label.textWrappingMode = TextWrappingModes.Normal;
                label.alignment = TextAlignmentOptions.Center;
                page.choiceButtons[i] = button;
                page.choiceTexts[i] = label;
            }

            page.choiceCancel = UIEventMinigameFactory.KitButton(
                veil.transform, "ChoiceCancel", "나중에", EventButtonKind.Secondary,
                new Vector2(260f, 88f), new Vector2(0f, -340f), 32f, font);

            return page;
        }
    }
}
