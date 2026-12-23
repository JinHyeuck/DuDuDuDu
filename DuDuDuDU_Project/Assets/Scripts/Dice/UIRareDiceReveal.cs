using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.Point;
using OJ.SceneFlow;
using OJ.UI;

namespace OJ.Dice
{
    /// <summary>
    /// 레어 다이스를 얻으면 <b>보상 화면보다 먼저</b> 전체 화면으로 하나씩 보여 준다(2026-12-23 사용자 요청).
    /// 여러 종류면 종류마다 한 번씩 이어서 나온다. 무엇을 보여 줄지는 <see cref="RareDiceRevealRules"/> 가 고른다.
    ///
    /// <b>보상 창이 부른다</b>(<c>UIRewardResultDialog</c>·<c>UIStageResultDialog</c>·<c>UITowerResultDialog</c>). 지급하는 쪽은
    /// 이것을 몰라도 되고, 새 보상 창을 만들 때만 열기 직전에 <see cref="Play"/> 로 감싼다.
    ///
    /// <b>프리팹이 없다.</b> 로비·전투 어디서든 뜨고 그림이 몇 장뿐이라 자기 캔버스째 코드로 만든다. 씬과 함께 사라진다.
    /// 시간은 실제 시간이다 — 배속·일시정지를 타지 않는다.
    /// </summary>
    public sealed class UIRareDiceReveal : DialogBase
    {
        private const float SlamTime = 0.24f;
        private const float HoldTime = 1.15f;
        private const float OutTime = 0.12f;
        private const float ShakeTime = 0.22f;
        private const float ShakeSize = 26f;
        private const float DiceSize = 520f;
        private const float SlamScale = 2.6f;

        /// <summary>이보다 많으면 건너뛰기를 띄운다. 두세 종류는 금방 지나간다.</summary>
        private const int SkipButtonOver = 3;

        private static readonly Color Gold = new Color(1f, 0.83f, 0.25f, 1f);

        private static UIRareDiceReveal instance;

        /// <summary>지금 보여 주는 중인가. 로비 가이드가 "보상 창이 떠 있다" 와 같은 뜻으로 기다린다.</summary>
        public static bool IsPlaying => instance != null && instance.isEnter;

        private RectTransform stage;
        private Image dim;
        private Image flash;
        private Image light1;
        private Image light2;
        private Image dice;
        private TMP_Text title;
        private TMP_Text nameText;
        private TMP_Text amountText;
        private GameObject skipButton;

        private Action done;
        private bool advance;
        private int sequence;

        /// <summary>
        /// 레어 다이스가 있으면 다 보여 준 뒤, 없으면 곧바로 <paramref name="onDone"/> 을 부른다.
        /// 도중에 씬이 바뀌면 부르지 않는다 — 열 창도 함께 사라졌다.
        /// </summary>
        public static void Play(IReadOnlyList<PointRewardEntry> rewards, IReadOnlyList<DiceRewardView> diceRewards, Action onDone)
        {
            List<PointRewardEntry> rares = RareDiceRevealRules.Collect(rewards, diceRewards);
            if (rares.Count == 0)
            {
                onDone?.Invoke();
                return;
            }

            if (instance == null)
                instance = Create();

            // 앞의 것이 아직 나오는 중이면 마저 끝내고 그 뒤의 일을 먼저 하게 한다.
            if (instance.isEnter)
                instance.Exit();

            instance.done = onDone;
            instance.Enter();
            instance.RunAsync(rares, ++instance.sequence).Forget();
        }

        protected override void OnExit()
        {
            sequence++;
            Action callback = done;
            done = null;
            callback?.Invoke();
        }

        protected override void OnDestroy()
        {
            done = null;
            base.OnDestroy();
        }

        private void Advance()
        {
            advance = true;
        }

        private async UniTaskVoid RunAsync(List<PointRewardEntry> rares, int mine)
        {
            skipButton.SetActive(rares.Count > SkipButtonOver);
            SetAlpha(dim, 0f);

            for (int i = 0; i < rares.Count; i++)
            {
                Show(rares[i]);
                advance = false;

                // 크게 떨어져 박힌다. 박히는 순간 번쩍이고 흔들린다.
                for (float t = 0f; t < SlamTime;)
                {
                    float k = Mathf.Clamp01(t / SlamTime);
                    dice.rectTransform.localScale = Vector3.one * Mathf.Lerp(SlamScale, 1f, k * k);
                    SetAlpha(dice, UIEase.OutQuad(Mathf.Clamp01(k * 2f)));
                    if (i == 0)
                        SetAlpha(dim, 0.94f * UIEase.OutQuad(k));
                    if (!await NextFrame(mine))
                        return;
                    t += Time.unscaledDeltaTime;
                }

                SetAlpha(dim, 0.94f);
                SetAlpha(dice, 1f);
                float hit = Time.unscaledTime;

                // 박히는 도중에 누른 것은 "넘기기" 로 치지 않는다 — 무엇이 나왔는지는 보여 준다.
                advance = false;
                while (Time.unscaledTime - hit < HoldTime && !advance)
                {
                    float passed = Time.unscaledTime - hit;
                    float punch = Mathf.Clamp01(passed / ShakeTime);
                    float fade = 1f - punch;

                    stage.anchoredPosition = punch < 1f
                        ? new Vector2(Mathf.Sin(passed * 90f), Mathf.Cos(passed * 77f)) * (ShakeSize * fade)
                        : Vector2.zero;
                    dice.rectTransform.localScale = Vector3.one * (1f + 0.14f * UIEase.Punch(punch));
                    SetAlpha(flash, 0.85f * fade * fade);

                    float reveal = UIEase.OutBack(Mathf.Clamp01(passed / 0.2f));
                    title.transform.localScale = nameText.transform.localScale = amountText.transform.localScale = Vector3.one * reveal;
                    light1.rectTransform.localScale = light2.rectTransform.localScale = Vector3.one * UIEase.OutQuad(Mathf.Clamp01(passed / 0.25f));
                    light1.rectTransform.localRotation = Quaternion.Euler(0f, 0f, passed * 28f);
                    light2.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f - passed * 18f);

                    if (!await NextFrame(mine))
                        return;
                }

                stage.anchoredPosition = Vector2.zero;
                SetAlpha(flash, 0f);

                for (float t = 0f; t < OutTime;)
                {
                    float k = Mathf.Clamp01(t / OutTime);
                    dice.rectTransform.localScale = Vector3.one * (1f + k * 0.25f);
                    SetAlpha(dice, 1f - k);
                    if (!await NextFrame(mine))
                        return;
                    t += Time.unscaledDeltaTime;
                }
            }

            Exit();
        }

        /// <summary>한 프레임 기다린다. 닫혔거나 다시 열렸으면 false.</summary>
        private async UniTask<bool> NextFrame(int mine)
        {
            await UniTask.Yield(PlayerLoopTiming.Update);
            return this != null && mine == sequence;
        }

        private void Show(PointRewardEntry reward)
        {
            dice.sprite = PointRewardUtility.GetPointIcon(reward.PointType);
            dice.enabled = dice.sprite != null;
            nameText.text = PointRewardUtility.GetPointName(reward.PointType);
            amountText.text = "x" + reward.Amount.ToString("N0");

            // 앞 다이스의 글자와 빛이 다음 다이스가 떨어지는 동안 남아 있지 않게.
            title.transform.localScale = nameText.transform.localScale = amountText.transform.localScale = Vector3.zero;
            light1.rectTransform.localScale = light2.rectTransform.localScale = Vector3.zero;
            SetAlpha(flash, 0f);
        }

        // ── 만들기 ─────────────────────────────────────────────

        private static UIRareDiceReveal Create()
        {
            var root = new GameObject("UIRareDiceReveal", typeof(RectTransform));
            root.layer = 5;

            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // 팝업·가이드 위, 재화 비행(UIRewardFly)과 씬 전환 아래.
            canvas.sortingOrder = FadeView.SortingOrder - 3;

            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            root.AddComponent<GraphicRaycaster>();

            var dialog = root.AddComponent<UIRareDiceReveal>();
            dialog.Build();
            dialog.Load();
            return dialog;
        }

        private void Build()
        {
            RectTransform view = NewRect("View", transform);
            Stretch(view);
            dialogView = view.gameObject;
            BakeOpenStyle(DialogOpenStyle.None);

            UseBackBtn = true;
            BackKeyOverride = () =>
            {
                // 백키는 창을 닫지 않고 다음 다이스로 넘긴다. 스택은 부르기 전에 이 창을 꺼냈으니 되돌려 둔다.
                Advance();
                KeepOnBackStack();
            };

            dim = NewImage("Dim", view, null, new Color(0.03f, 0.02f, 0.07f, 0.94f));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;
            var tap = dim.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(Advance);

            stage = NewRect("Stage", view);
            Stretch(stage);

            Sprite ray = Resources.Load<Sprite>("Art/Clear/GetReward_Bg_Light");
            light1 = NewImage("Light1", stage, ray, new Color(1f, 0.8f, 0.3f, 0.75f));
            light2 = NewImage("Light2", stage, ray, new Color(1f, 0.55f, 0.2f, 0.45f));
            SetRect(light1.rectTransform, 1500f, 1500f, 60f);
            SetRect(light2.rectTransform, 1500f, 1500f, 60f);

            dice = NewImage("Dice", stage, null, Color.white);
            dice.preserveAspect = true;
            SetRect(dice.rectTransform, DiceSize, DiceSize, 60f);

            title = NewText("Title", stage, "레어 다이스 획득!", 84f, Gold, 560f);
            nameText = NewText("Name", stage, string.Empty, 92f, Color.white, -340f);
            amountText = NewText("Amount", stage, string.Empty, 76f, Gold, -450f);

            flash = NewImage("Flash", view, null, new Color(1f, 1f, 1f, 0f));
            Stretch(flash.rectTransform);

            TMP_Text skip = NewText("Skip", view, "모두 건너뛰기", 48f, Color.white, -760f);
            skip.rectTransform.sizeDelta = new Vector2(420f, 110f);
            skip.raycastTarget = true;
            var skipTap = skip.gameObject.AddComponent<Button>();
            skipTap.targetGraphic = skip;
            skipTap.onClick.AddListener(Exit);
            skipButton = skip.gameObject;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            Image image = NewRect(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text NewText(string name, Transform parent, string text, float size, Color color, float y)
        {
            TextMeshProUGUI label = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = TMP_Settings.defaultFontAsset;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            SetRect(label.rectTransform, 1000f, size * 1.4f, y);
            return label;
        }

        private static void SetRect(RectTransform rect, float width, float height, float y)
        {
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(0f, y);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            Color c = graphic.color;
            c.a = alpha;
            graphic.color = c;
        }
    }
}
