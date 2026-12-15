using System;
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
    /// 낚시 화면. 레퍼런스 영상의 진행 그대로다 — <b>던지기 → 기다림(찌가 뜸) → 입질(버튼을 눌러 당기세요, 줄어드는 제한 시간) →
    /// 당기기(타이밍 게이지, 두 번 누름) → 결과(획득한 아이템 + 점수 × 배율 → 눌러서 닫기)</b>.
    ///
    /// 버튼은 하나(큰 원형 그림)이고 단계마다 뜻이 바뀐다. 게이지는 두 번 나온다:
    /// 첫 번째는 낚싯대를 거는 단계라 판정 글자(Cool/Great/Perfect)만 터지고 점수에는 안 들어가며,
    /// <b>두 번째 판정이 점수 배율</b>이다 — 평균 점수 장부(<see cref="FishingRules.AssumedTimingPermille"/>)가 "판정 한 번"을 가정하기 때문이다.
    /// 게이지 안 색 띠의 폭은 판정 규칙(<see cref="FishingRules.GoodHalfWidth"/>/<see cref="FishingRules.PerfectHalfWidth"/>)과 같고,
    /// 띠의 가운데만 매번 조금씩 옮긴다(띠가 게이지 안에 들어가는 범위라 맞출 확률은 그대로다).
    ///
    /// 낚싯대는 <b>결과가 정해지는 순간(두 번째 누름) 한 번에</b> 나간다 — 던진 뒤 창을 닫거나 입질을 놓치면 아무것도 쓰지 않는다.
    ///
    /// 화면 구성과 그림은 아트 시안(<c>Art/0PSD/낚시.psd</c>)을 따른다. 굽는 코드는 <c>UIFishingPage.Bake.cs</c>.
    /// </summary>
    public sealed partial class UIFishingPage : UIEventMinigameDialog
    {
        private enum Phase
        {
            Idle,
            Casting,
            Waiting,
            Bite,
            Reel1,
            Reel2,
            Resolve,
            Result,
        }

        /// <summary>게이지 안쪽(색이 차는 곳)의 폭.</summary>
        private const float GaugeWidth = 352f;

        /// <summary>던지는 데 걸리는 시간 / 입질을 기다리는 시간 범위 / 입질에 반응할 제한 시간.</summary>
        private const float CastSeconds = 0.8f;
        private const float WaitMin = 1.4f;
        private const float WaitMax = 3.2f;
        private const float BiteWindow = 1.6f;

        /// <summary>표식이 한 번 왕복하는 시간(초). 두 번째가 더 빠르다.</summary>
        private const float Period1 = 1.5f;
        private const float Period2 = 1.15f;

        private const float ResolveSeconds = 1.0f;

        /// <summary>결과 판이 뜬 직후의 누름은 무시한다 — 게이지를 연타하던 손가락에 바로 닫힌다.</summary>
        private const float ResultTapGuard = 0.6f;

        // 장면 좌표(1080x1920 중심 기준). 낚싯대 그림은 128 픽셀 캔버스를 8배로 놓는다.
        private const float RodScale = 8f;
        private static readonly Vector2 RodPivot = new Vector2(-445f, -563f);
        private static readonly Vector2 RodPivotPixel = new Vector2(33f, 4f);

        /// <summary>손잡이(회전축)에서 낚싯대 끝까지. 곧은 그림 / 휜 그림.</summary>
        private static readonly Vector2 TipRest = new Vector2(524f, 952f);
        private static readonly Vector2 TipBent = new Vector2(564f, 600f);

        private static readonly Vector2 BobberRest = new Vector2(181f, -40f);
        private static readonly Vector2 BobberReel = new Vector2(130f, -70f);

        /// <summary>낚싯줄이 찌에 닿는 자리(찌 그림 가운데에서 위로).</summary>
        private const float BobberTop = 34f;

        private const float FishResultScale = 7f;
        private const float FishCodexScale = 2f;

        private const float BiteBarWidth = GaugeWidth;

        [SerializeField] private TMP_Text rodText;
        [SerializeField] private TMP_Text luckText;
        [SerializeField] private TMP_Text nextRewardText;

        [SerializeField] private Image rod;
        [SerializeField] private RectTransform line;
        [SerializeField] private Image bobber;
        [SerializeField] private Image splashImage;
        [SerializeField] private Image waveImage;

        [SerializeField] private GameObject biteRoot;
        [SerializeField] private RectTransform biteFill;
        [SerializeField] private GameObject gaugeRoot;
        [SerializeField] private RectTransform goodZone;
        [SerializeField] private RectTransform perfectZone;
        [SerializeField] private RectTransform marker;
        [SerializeField] private Image burstImage;

        [SerializeField] private Button multiplierButton;
        [SerializeField] private TMP_Text multiplierLabel;
        [SerializeField] private Button castButton;
        [SerializeField] private Button codexButton;

        [SerializeField] private GameObject codexPanel;
        [SerializeField] private Image[] codexFish;
        [SerializeField] private TMP_Text[] codexNames;
        [SerializeField] private TMP_Text[] codexWeights;
        [SerializeField] private Button codexCloseButton;

        [SerializeField] private Button helpButton;
        [SerializeField] private GameObject helpPanel;
        [SerializeField] private TMP_Text helpText;
        [SerializeField] private Button helpCloseButton;

        [SerializeField] private GameObject resultRoot;
        [SerializeField] private Image resultGlow;
        [SerializeField] private Image resultFish;
        [SerializeField] private TMP_Text fishNameText;
        [SerializeField] private RectTransform resultCoin;
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text multiplierPopText;
        [SerializeField] private TMP_Text weightText;
        [SerializeField] private TMP_Text noteText;
        [SerializeField] private Button collectButton;

        [SerializeField] private RectTransform rewardContent;
        [SerializeField] private UIFishingRewardRow rewardRowTemplate;

        /// <summary>어종 그림 12장. 순서는 <see cref="FishingRules.SpeciesNames"/> 를 등급 순으로 편 것.</summary>
        [SerializeField] private Sprite[] fishSprites;

        /// <summary>곧은 낚싯대 / 휜 낚싯대.</summary>
        [SerializeField] private Sprite[] rodSprites;

        /// <summary>던지기(초록) / 당기기(주황).</summary>
        [SerializeField] private Sprite[] buttonSprites;

        /// <summary>찌: 물결 없음 / 물결 셋 / 가라앉음.</summary>
        [SerializeField] private Sprite[] baitSprites;

        [SerializeField] private Sprite[] splashSprites;
        [SerializeField] private Sprite[] waveSprites;

        /// <summary>판정 글자. <see cref="FishTiming"/> 순서(Cool / Great / Perfect).</summary>
        [SerializeField] private Sprite[] burstSprites;

        /// <summary>결과 판의 뒷빛 색: 일반 / 희귀 / 영웅 / 전설.</summary>
        private static readonly Color[] TierColors =
        {
            UIMissionUIFactory.Hex(0x5c68b0),
            UIMissionUIFactory.Hex(0x00c0ff),
            UIMissionUIFactory.Hex(0xc000ff),
            UIMissionUIFactory.Hex(0xff0000),
        };

        /// <summary>등급 글자 색. 일반·전설의 뒷빛 색은 어두운 덮개 위에서 글자로 읽기 어려워 밝게 쓴다.</summary>
        private static readonly Color[] TierTextColors =
        {
            UIMissionUIFactory.Hex(0xaeb8f0),
            UIMissionUIFactory.Hex(0x00c0ff),
            UIMissionUIFactory.Hex(0xd76bff),
            UIMissionUIFactory.Hex(0xff5a5a),
        };

        private readonly List<UIFishingRewardRow> rewardRows = new List<UIFishingRewardRow>();

        private Phase phase;
        private float phaseTime;
        private float waitSeconds;
        private int multiplierIndex;
        private bool reelSecond;

        // 게이지
        private float gaugeClock;
        private float zoneCenter = 0.5f;

        // 연출
        private float splashTime = 99f;
        private float burstTime = 99f;
        private float resultTime;
        private FishingCastResult result;

        protected override EventKind Kind
        {
            get { return EventKind.Fishing; }
        }

        protected override string TitleLabel
        {
            get { return "낚시 대회"; }
        }

        /// <summary>버튼 밑 칸에는 낚싯대 그림이 있어서 숫자만 쓴다.</summary>
        protected override string CurrencyLabel
        {
            get { return EventMinigameText.Number(HeldCurrency); }
        }

        protected override float RowStep
        {
            get { return UIFishingRewardRow.RowSize.y + UIFishingRewardRow.Spacing; }
        }

        protected override RectTransform GuideActionTarget => castButton != null ? castButton.transform as RectTransform : null;

        protected override string GuideActionTalk => "낚싯대를 던져 봐요!\n물고기가 물면 다시 눌러 끌어올려요.";

        protected override int GuideActionCost => FishingRules.Multipliers[multiplierIndex];

        protected override bool GuideBusy => phase != Phase.Idle;

        protected override void OnLoadPlay()
        {
            multiplierButton.onClick.AddListener(CycleMultiplier);
            castButton.onClick.AddListener(OnCastButton);
            codexButton.onClick.AddListener(OpenCodex);
            codexCloseButton.onClick.AddListener(CloseCodex);
            collectButton.onClick.AddListener(Collect);
            helpButton.onClick.AddListener(() => helpPanel.SetActive(true));
            helpCloseButton.onClick.AddListener(() => helpPanel.SetActive(false));
            // 숫자가 규칙 상수를 따라가게 구운 글자 대신 여기서 쓴다.
            helpText.text = HelpText();
            helpPanel.SetActive(false);
            rewardRowTemplate.gameObject.SetActive(false);
            codexPanel.SetActive(false);
        }

        protected override void OnOpened()
        {
            codexPanel.SetActive(false);
            helpPanel.SetActive(false);
            ResetToIdle();
            SetStatus(string.Empty);
        }

        protected override int SheetFocusRow()
        {
            return Manager != null ? Manager.FishingClaimedCount : 0;
        }

        // ── 진행 ───────────────────────────────────────────────────────

        private void OnCastButton()
        {
            switch (phase)
            {
                case Phase.Idle:
                    StartCast();
                    break;
                case Phase.Bite:
                    StartReel();
                    break;
                case Phase.Reel1:
                    TapFirst();
                    break;
                case Phase.Reel2:
                    TapSecond();
                    break;
            }
        }

        private void StartCast()
        {
            if (!IsOpenNow || Manager == null)
                return;

            if (HeldCurrency < FishingRules.Multipliers[multiplierIndex])
            {
                SetStatus("낚싯대가 모자라요");
                return;
            }

            SetStatus(string.Empty);
            waitSeconds = UnityEngine.Random.Range(WaitMin, WaitMax);
            EnterPhase(Phase.Casting);
        }

        private void StartReel()
        {
            biteRoot.SetActive(false);
            NewZone();
            gaugeClock = 0f;
            gaugeRoot.SetActive(true);
            EnterPhase(Phase.Reel1);
        }

        private void NewZone()
        {
            zoneCenter = UnityEngine.Random.Range(0.4f, 0.6f);
            SetZone(goodZone, GaugeWidth * FishingRules.GoodHalfWidth * 2f);
            SetZone(perfectZone, GaugeWidth * FishingRules.PerfectHalfWidth * 2f);
        }

        private void SetZone(RectTransform zone, float width)
        {
            zone.sizeDelta = new Vector2(width, zone.sizeDelta.y);
            zone.anchoredPosition = new Vector2((zoneCenter - 0.5f) * GaugeWidth, 0f);
        }

        private FishTiming JudgeNow()
        {
            // 띠 가운데를 0.5 로 옮겨서 판정 규칙(0.5 기준 거리)을 그대로 쓴다.
            return FishingRules.TimingFromPosition(0.5f + (MarkerPosition() - zoneCenter));
        }

        private void TapFirst()
        {
            Burst(JudgeNow());
            EnterPhase(Phase.Resolve);
            phaseTime = -0.1f; // 짧은 숨 고르기 뒤 두 번째 게이지로 간다(아래 Update 에서 처리).
            reelSecond = true;
        }

        private void TapSecond()
        {
            FishTiming timing = JudgeNow();
            Burst(timing);

            FishingCastResult cast = Manager != null
                ? Manager.Cast(FishingRules.Multipliers[multiplierIndex], timing, UtcNow)
                : null;

            if (cast == null || !cast.Valid)
            {
                SetStatus("낚싯대가 모자라요");
                ResetToIdle();
                return;
            }

            result = cast;
            reelSecond = false;
            EnterPhase(Phase.Resolve);
        }

        private void EnterPhase(Phase next)
        {
            Phase previous = phase;
            phase = next;
            phaseTime = 0f;

            // 찌가 물에 닿을 때와 입질할 때 물이 튄다.
            if ((next == Phase.Waiting && previous == Phase.Casting) || next == Phase.Bite)
                splashTime = 0f;

            if (next == Phase.Bite)
                biteRoot.SetActive(true);

            ApplyControls();
        }

        private void ResetToIdle()
        {
            phase = Phase.Idle;
            phaseTime = 0f;
            reelSecond = false;
            result = null;
            splashTime = 99f;
            burstTime = 99f;

            if (biteRoot != null) biteRoot.SetActive(false);
            if (gaugeRoot != null) gaugeRoot.SetActive(false);
            if (resultRoot != null) resultRoot.SetActive(false);
            if (burstImage != null) burstImage.gameObject.SetActive(false);

            ApplyControls();
        }

        /// <summary>단계에 맞게 큰 버튼의 그림·활성과 배율 버튼을 정한다.</summary>
        private void ApplyControls()
        {
            if (castButton == null)
                return;

            bool idle = phase == Phase.Idle;
            bool open = IsOpenNow;
            bool pulling = phase == Phase.Bite || phase == Phase.Reel1 || phase == Phase.Reel2 || phase == Phase.Resolve;

            castButton.image.sprite = buttonSprites[pulling ? 1 : 0];
            castButton.interactable = idle
                ? open && HeldCurrency >= FishingRules.Multipliers[multiplierIndex]
                : phase == Phase.Bite || phase == Phase.Reel1 || phase == Phase.Reel2;
            multiplierButton.interactable = idle && open;
        }

        // ── 매 프레임 ──────────────────────────────────────────────────

        protected override void OnFrame()
        {
            float dt = Time.unscaledDeltaTime;
            phaseTime += dt;

            switch (phase)
            {
                case Phase.Casting:
                    if (phaseTime >= CastSeconds)
                        EnterPhase(Phase.Waiting);
                    break;

                case Phase.Waiting:
                    if (phaseTime >= waitSeconds)
                        EnterPhase(Phase.Bite);
                    break;

                case Phase.Bite:
                    biteFill.sizeDelta = new Vector2(BiteBarWidth * Mathf.Clamp01(1f - phaseTime / BiteWindow), biteFill.sizeDelta.y);
                    if (phaseTime >= BiteWindow)
                    {
                        // 입질을 놓쳤다. 낚싯대는 아직 안 나갔으니 그냥 처음으로.
                        SetStatus("물고기가 도망갔어요. 다시 던져 보세요");
                        ResetToIdle();
                    }
                    break;

                case Phase.Reel1:
                case Phase.Reel2:
                    gaugeClock += dt / (phase == Phase.Reel1 ? Period1 : Period2);
                    break;

                case Phase.Resolve:
                    if (reelSecond)
                    {
                        // 첫 판정이 터진 뒤 잠깐 쉬고 두 번째 게이지.
                        if (phaseTime >= 0.5f)
                        {
                            NewZone();
                            gaugeClock = 0f;
                            EnterPhase(Phase.Reel2);
                        }
                    }
                    else if (phaseTime >= ResolveSeconds)
                    {
                        ShowResult();
                    }
                    break;
            }

            AnimateScene(dt);
            AnimateBurst(dt);
            AnimateResult(dt);
        }

        /// <summary>표식의 지금 위치(0~1). 일정한 속도로 왕복한다.</summary>
        private float MarkerPosition()
        {
            float phase01 = gaugeClock % 1f;
            return phase01 < 0.5f ? phase01 * 2f : 2f - phase01 * 2f;
        }

        private void AnimateScene(float dt)
        {
            float time = Time.unscaledTime;
            bool pulling = phase == Phase.Bite || phase == Phase.Reel1 || phase == Phase.Reel2 || phase == Phase.Resolve;

            // 낚싯대: 평소엔 곧은 그림, 물고 당기는 동안은 휜 그림. 던질 땐 뒤로 젖혔다 내민다.
            rod.sprite = rodSprites[pulling ? 1 : 0];

            float target = 0f;
            if (phase == Phase.Casting)
                target = Mathf.Sin(Mathf.Clamp01(phaseTime / CastSeconds) * Mathf.PI) * 12f;
            else if (phase == Phase.Bite)
                target = Mathf.Sin(time * 40f) * 1.2f;
            else if (pulling)
                target = Mathf.Sin(time * 9f) * 1.5f;

            RectTransform rodRect = rod.rectTransform;
            float angle = Mathf.LerpAngle(rodRect.localEulerAngles.z, target, 1f - Mathf.Exp(-14f * dt));
            rodRect.localEulerAngles = new Vector3(0f, 0f, angle);
            Vector2 tip = RodPivot + (Vector2)(Quaternion.Euler(0f, 0f, angle) * (pulling ? TipBent : TipRest));

            // 찌: 던지는 동안 호를 그리며 날아가고, 기다릴 땐 물결에 뜨고, 입질엔 가라앉아 떤다.
            Vector2 position = BobberRest;
            if (phase == Phase.Casting)
            {
                float t = Mathf.Clamp01(phaseTime / CastSeconds);
                position = Vector2.Lerp(tip, BobberRest, t);
                position.y += Mathf.Sin(t * Mathf.PI) * 300f;
                bobber.sprite = baitSprites[0];
            }
            else if (phase == Phase.Bite)
            {
                position.x += Mathf.Sin(time * 38f) * 6f;
                position.y -= 18f;
                bobber.sprite = baitSprites[baitSprites.Length - 1];
            }
            else if (pulling)
            {
                position = BobberReel + new Vector2(Mathf.Sin(time * 7f) * 24f, Mathf.Sin(time * 11f) * 8f);
                bobber.sprite = baitSprites[baitSprites.Length - 1];
            }
            else
            {
                position.y += Mathf.Sin(time * 2.2f) * 6f;
                bobber.sprite = baitSprites[1 + (int)(time * 4f) % 3];
            }

            bobber.rectTransform.anchoredPosition = position;

            // 줄: 낚싯대 끝에서 찌까지.
            Vector2 delta = position + new Vector2(0f, BobberTop) - tip;
            line.anchoredPosition = tip;
            line.sizeDelta = new Vector2(line.sizeDelta.x, delta.magnitude);
            line.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(-delta.x, delta.y) * Mathf.Rad2Deg);

            // 튀는 물: 한 번만.
            splashTime += dt;
            int frame = (int)(splashTime * 10f);
            bool splashing = frame < splashSprites.Length;
            splashImage.gameObject.SetActive(splashing);
            if (splashing)
            {
                splashImage.sprite = splashSprites[frame];
                splashImage.rectTransform.anchoredPosition = position;
            }

            // 물고기가 몸부림치는 물결: 물고 당기는 동안 계속.
            waveImage.gameObject.SetActive(pulling);
            if (pulling)
            {
                waveImage.sprite = waveSprites[(int)(time * 8f) % waveSprites.Length];
                waveImage.rectTransform.anchoredPosition = position;
            }

            if (gaugeRoot.activeSelf)
            {
                Vector2 m = marker.anchoredPosition;
                m.x = (MarkerPosition() - 0.5f) * GaugeWidth;
                marker.anchoredPosition = m;
            }
        }

        private void Burst(FishTiming timing)
        {
            burstImage.sprite = burstSprites[(int)timing];
            burstImage.gameObject.SetActive(true);
            burstTime = 0f;
        }

        private void AnimateBurst(float dt)
        {
            if (!burstImage.gameObject.activeSelf)
                return;

            burstTime += dt;
            float pop = burstTime < 0.18f ? Mathf.Lerp(1.7f, 1f, burstTime / 0.18f) : 1f;
            burstImage.rectTransform.localScale = Vector3.one * pop;

            Color c = burstImage.color;
            c.a = burstTime < 1.1f ? 1f : Mathf.Clamp01(1f - (burstTime - 1.1f) / 0.3f);
            burstImage.color = c;

            if (burstTime >= 1.4f)
                burstImage.gameObject.SetActive(false);
        }

        // ── 결과 ───────────────────────────────────────────────────────

        private void ShowResult()
        {
            if (result == null)
            {
                ResetToIdle();
                return;
            }

            phase = Phase.Result;
            phaseTime = 0f;
            resultTime = 0f;

            gaugeRoot.SetActive(false);
            burstImage.gameObject.SetActive(false);
            resultRoot.SetActive(true);

            int tier = Mathf.Clamp(result.Tier, 0, TierColors.Length - 1);
            resultGlow.color = TierColors[tier];
            SetFish(resultFish, tier * FishingRules.SpeciesPerTier + result.Species, FishResultScale);
            fishNameText.text = EventMinigameText.TierName(tier) + " · " + FishingRules.SpeciesNames[tier][result.Species];
            fishNameText.color = TierTextColors[tier];
            weightText.text = EventMinigameText.Weight(result.WeightGrams);
            multiplierPopText.text = result.Multiplier > 1 ? "x" + result.Multiplier : string.Empty;
            multiplierPopText.rectTransform.localScale = Vector3.zero;
            SetScore(result.FishScore);

            var note = new StringBuilder();
            if (result.NewRecord)
                note.Append("신기록! 이 크기는 상위 ").Append(EventMinigameText.PercentFromPermille(result.TopPermille)).Append('%');
            if (result.Baits > 0)
            {
                if (note.Length > 0) note.Append('\n');
                note.Append("특별 떡밥 발견! 행운 ").Append(result.LuckStacks).Append("단계");
            }
            if (result.RodLevelAfter > result.RodLevelBefore)
            {
                if (note.Length > 0) note.Append('\n');
                note.Append("낚싯대가 Lv.").Append(result.RodLevelAfter).Append(" 이 됐어요");
            }

            noteText.text = note.ToString();
            ApplyControls();
        }

        private void SetFish(Image image, int index, float scale)
        {
            Sprite sprite = fishSprites[index];
            image.sprite = sprite;
            image.rectTransform.sizeDelta = sprite.rect.size * scale;
        }

        /// <summary>점수를 쓰고 (코인 + 숫자)가 화면 가운데에 오게 다시 놓는다.</summary>
        private void SetScore(long score)
        {
            scoreText.text = EventMinigameText.Number(score);

            const float coin = 70f;
            const float gap = 14f;
            float textWidth = scoreText.preferredWidth;
            float left = -(coin + gap + textWidth) * 0.5f;

            resultCoin.anchoredPosition = new Vector2(left + coin * 0.5f, resultCoin.anchoredPosition.y);
            RectTransform text = scoreText.rectTransform;
            text.anchoredPosition = new Vector2(left + coin + gap + textWidth * 0.5f, text.anchoredPosition.y);

            RectTransform pop = multiplierPopText.rectTransform;
            pop.anchoredPosition = new Vector2(left + coin + gap + textWidth + 24f + multiplierPopText.preferredWidth * 0.5f, pop.anchoredPosition.y);
        }

        /// <summary>결과 판의 연출: 한 마리 점수 → (배율이 있으면) 잠시 뒤 "xN" 이 튀고 점수가 배율 점수로 올라간다.</summary>
        private void AnimateResult(float dt)
        {
            if (phase != Phase.Result || result == null)
                return;

            resultTime += dt;
            if (result.Multiplier <= 1)
                return;

            const float multiplierAt = 0.7f;
            const float countSeconds = 0.8f;
            if (resultTime < multiplierAt)
                return;

            float t = Mathf.Clamp01((resultTime - multiplierAt) / countSeconds);
            multiplierPopText.rectTransform.localScale = Vector3.one * (t < 0.25f ? Mathf.Lerp(2f, 1f, t / 0.25f) : 1f);
            SetScore((long)Mathf.Lerp(result.FishScore, result.CastScore, t));
        }

        private void Collect()
        {
            if (phase != Phase.Result || result == null || resultTime < ResultTapGuard)
                return;

            // 보상은 여기서 주지 않는다 — 넘은 줄은 보상 판에서 "받기"를 눌러 받는다.
            FishingCastResult done = result;
            SetStatus(done.NewlyClaimable > 0 ? "받을 보상이 생겼어요! 보상에서 받아 가요" : string.Empty);
            ResetToIdle();
            RefreshPlay();
        }

        /// <summary>보상 판의 "받기": 넘은 줄과 넘친 점수의 핀볼을 한 번에 받는다.</summary>
        private void OnClaim()
        {
            if (Manager == null)
                return;

            List<PointRewardEntry> rewards = Manager.ClaimFishingRewards(UtcNow);
            if (rewards.Count == 0)
                return;

            SetStatus(string.Empty);
            ShowRewards(rewards, "낚시 보상");
        }

        // ── 배율·화면 갱신 ─────────────────────────────────────────────

        /// <summary>x1 → x10 → x100 → x1. 낚싯대가 모자란 배율은 건너뛰고 x1 로 돌아간다.</summary>
        private void CycleMultiplier()
        {
            if (phase != Phase.Idle)
                return;

            int next = (multiplierIndex + 1) % FishingRules.Multipliers.Length;
            if (HeldCurrency < FishingRules.Multipliers[next])
                next = 0;

            multiplierIndex = next;
            RefreshPlay();
        }

        protected override void RefreshPlay()
        {
            if (Manager == null)
                return;

            DateTime now = UtcNow;
            int level = Manager.FishingRodLevel;
            long score = Manager.FishingScore;

            rodText.text = "낚싯대 Lv." + level + "   점수 " + EventMinigameText.Number(score)
                + (level < FishingRules.MaxRodLevel
                    ? "   (다음 레벨 " + EventMinigameText.Number(FishingRules.RodLevelScore[level] - score) + "점)"
                    : "   (최고 레벨)");

            int luck = Manager.GetFishingLuck(now);
            luckText.text = luck > 0
                ? "행운 " + luck + "단계 (" + EventMinigameText.Remaining(Manager.FishingLuckRemaining(now)) + ")"
                : string.Empty;

            EventMilestone[] table = EventRewardTables.Fishing;
            int reached = Manager.FishingReachedCount;
            nextRewardText.text = reached < table.Length
                ? "다음 보상 " + EventMinigameText.Number(table[reached].Threshold) + "점: " + EventMinigameText.Describe(table[reached].Default)
                : "모든 보상에 닿았어요 (넘친 점수는 핀볼로)";

            SetRewardDot(Manager.HasFishingClaimable);

            // 고른 배율을 낚싯대가 못 받쳐 주면(던지는 중엔 손대지 않는다) 살 수 있는 가장 큰 배율로 내린다.
            if (phase == Phase.Idle)
            {
                int held = HeldCurrency;
                while (multiplierIndex > 0 && held < FishingRules.Multipliers[multiplierIndex])
                    multiplierIndex--;
            }

            multiplierLabel.text = "x" + FishingRules.Multipliers[multiplierIndex];
            ApplyControls();

            if (codexPanel.activeSelf)
                RefreshCodex();
        }

        protected override void RefreshList()
        {
            if (Manager == null)
                return;

            EventMilestone[] table = EventRewardTables.Fishing;
            while (rewardRows.Count < table.Length + 1)
            {
                UIFishingRewardRow row = Instantiate(rewardRowTemplate, rewardContent);
                row.gameObject.SetActive(true);
                rewardRows.Add(row);
            }

            int claimed = Manager.FishingClaimedCount;
            int reached = Manager.FishingReachedCount;

            // 점수가 넘은 줄은 "받기"(누르면 받을 수 있는 줄 전부를 한 번에 받는다).
            for (int i = 0; i < table.Length; i++)
            {
                string header = EventMinigameText.Number(table[i].Threshold) + "점";
                int rodLevel = Array.IndexOf(FishingRules.RodLevelScore, table[i].Threshold);
                if (rodLevel > 0)
                    header += "  ·  낚싯대 Lv." + (rodLevel + 1);

                UIEventMilestoneRow.RowState state;
                if (i < claimed)
                    state = UIEventMilestoneRow.RowState.Reached;
                else if (i < reached)
                    state = UIEventMilestoneRow.RowState.Claimable;
                else
                    state = UIEventMilestoneRow.RowState.Locked;

                rewardRows[i].Bind(header, Manager.PreviewRewards(table[i].Default), state, OnClaim);
            }

            // 맨 끝 줄: 마지막 줄을 넘친 점수 → 핀볼.
            long overflow = Manager.FishingClaimableOverflowShots;
            long perShot = 3L * FishingRules.PointsPerCurrency;
            long tickets = Math.Max(1L, overflow) * Manager.PinballCostPerShot;
            var overflowReward = new[] { new PointRewardEntry(PointType.PinballTicket, (int)Math.Min(tickets, int.MaxValue)) };

            rewardRows[table.Length].Bind(
                "넘친 점수  ·  " + EventMinigameText.Number(perShot) + "점마다", overflowReward,
                overflow > 0 ? UIEventMilestoneRow.RowState.Claimable : UIEventMilestoneRow.RowState.Locked, OnClaim);
        }

        // ── 놀이 방법 ──────────────────────────────────────────────────

        /// <summary>"?" 안내창의 글. 한 줄이 판 폭을 넘지 않게 줄을 직접 나눴다(자동 줄바꿈은 낱말 중간을 끊는다).</summary>
        private static string HelpText()
        {
            int[] timing = FishingRules.TimingFactorPermille;
            int[] rod = FishingRules.RodLevelScore;

            return Heading("낚시하기")
                + "버튼을 눌러 찌를 던지고,\n"
                + "입질이 오면 바로 한 번 더 눌러요.\n"
                + "(놓쳐도 낚싯대는 안 줄어요)\n"
                + "게이지는 두 번 나오고,\n"
                + "점수는 두 번째 판정으로 정해져요.\n"
                + "주황 Perfect " + Times(timing[(int)FishTiming.Perfect]) + ", 초록 Great " + Times(timing[(int)FishTiming.Good]) + "\n"
                + "바깥 Cool " + Times(timing[(int)FishTiming.Miss]) + "\n\n"
                + Heading("점수")
                + "귀한 물고기일수록, 클수록 높아요.\n"
                + "x10, x100 은 낚싯대를 그만큼 쓰고\n"
                + "점수도 10배, 100배가 돼요.\n\n"
                + Heading("낚싯대 레벨과 행운")
                + EventMinigameText.Number(rod[1]) + " / " + EventMinigameText.Number(rod[2]) + " / " + EventMinigameText.Number(rod[3]) + "점에서\n"
                + "레벨이 올라 귀한 물고기가 잘 나와요.\n"
                + "특별 떡밥을 발견하면 " + FishingRules.LuckSeconds / 60 + "분 동안\n"
                + "행운이 올라요. (최대 " + FishingRules.MaxLuckStacks + "단계)\n\n"
                + Heading("보상")
                + "목표 점수를 넘으면 \"보상\"에서 받아요.\n"
                + "마지막 보상 뒤로는\n"
                + EventMinigameText.Number(3L * FishingRules.PointsPerCurrency) + "점마다 핀볼 1발이에요.\n\n"
                + Heading("이벤트가 끝나면")
                + "안 받은 보상은 자동으로 들어오고,\n"
                + "남은 낚싯대는 3개당 핀볼 1발이 돼요.\n"
                + "점수와 낚싯대 레벨은 처음부터,\n"
                + "도감은 그대로예요.";
        }

        private static string Heading(string text)
        {
            return "<color=#ffc600>" + text + "</color>\n";
        }

        private static string Times(int permille)
        {
            return (permille / 1000f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "배";
        }

        // ── 도감 ───────────────────────────────────────────────────────

        private void OpenCodex()
        {
            codexPanel.SetActive(true);
            RefreshCodex();
        }

        private void CloseCodex()
        {
            codexPanel.SetActive(false);
        }

        private void RefreshCodex()
        {
            for (int tier = 0; tier < FishingRules.TierCount; tier++)
            {
                for (int species = 0; species < FishingRules.SpeciesPerTier; species++)
                {
                    int i = tier * FishingRules.SpeciesPerTier + species;
                    int record = Manager != null ? Manager.GetFishingRecord(FishingRules.SpeciesId(tier, species)) : 0;

                    // 아직 못 낚은 어종은 검은 그림자와 물음표.
                    SetFish(codexFish[i], i, FishCodexScale);
                    codexFish[i].color = record > 0 ? Color.white : Color.black;
                    codexNames[i].text = record > 0 ? FishingRules.SpeciesNames[tier][species] : "???";
                    codexWeights[i].text = record > 0 ? EventMinigameText.Weight(record) : "-";
                }
            }
        }
    }
}
