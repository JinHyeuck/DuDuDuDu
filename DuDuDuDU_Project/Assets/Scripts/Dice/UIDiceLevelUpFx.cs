using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Coffee.UIExtensions;
using OJ.Bounty;
using OJ.Hunting;

namespace OJ.Dice
{
    /// <summary>
    /// 다이스 카드 레벨업 연출(사용자 참고 영상, 2026-12-24). 카드 하나에 하나씩 붙는다.
    ///
    /// 순서: 빛 알갱이가 카드로 모이며 카드가 밝아지고 줄어든다 → 불꽃 줄기·픽셀 조각이 터진다(목록이 흔들린다)
    /// → 카드가 튀어나오고 그 위에 <b>오른 능력치</b>가 한 줄씩 뜨며 반짝임이 남는다.
    ///
    /// <b>빛은 전부 파티클이다</b>(사용자 지시 2026-12-24 — 도형을 키워 쓰던 첫 판은 덩어리로 보였다). 색·개수·크기는
    /// <c>Resources/Fx/DiceLevelUpFx.prefab</c> 에서 만진다. 여기는 카드 움직임과 터지는 때만 안다.
    ///
    /// <b>연타를 막지 않는다.</b> 도는 중에 또 누르면 줄어드는 앞부분을 건너뛰고 터지는 데서 다시 시작한다. 실제 시간으로 돈다.
    /// </summary>
    public sealed class UIDiceLevelUpFx : MonoBehaviour
    {
        private const float ShrinkEnd = 0.15f;
        private const float RowsStart = 0.38f;
        private const float RowStep = 0.07f;
        private const float RowsEnd = 1.45f;
        private const float FadeTime = 0.2f;
        private const float ShakeTime = 0.22f;
        private const float ShakeAmplitude = 8f;

        /// <summary>카드에 더하는 빛의 세기. 1 에 가까우면 그림이 사라지고 하얀 네모만 보인다.</summary>
        private const float FlashStrength = 0.45f;

        private const string PrefabPath = "Fx/DiceLevelUpFx";

        private RectTransform card;
        private RectTransform shakeTarget;
        private Vector2 shakeHome;
        private bool shaking;

        private RectTransform fx;
        private Image flash;
        private Image shade;
        private UIParticle gather;
        private UIParticle burst;
        private bool burstPlayed;
        private readonly List<RectTransform> rows = new List<RectTransform>();
        private readonly List<TMP_Text> rowTexts = new List<TMP_Text>();
        private int rowCount;
        private CanvasGroup rowGroup;
        private float time = -1f;

        /// <summary>한 번 재생한다. <paramref name="lines"/> 는 카드 위에 띄울 오른 능력치.</summary>
        public static void Play(RectTransform card, RectTransform layer, RectTransform shakeTarget, TMP_FontAsset font, IReadOnlyList<string> lines)
        {
            if (card == null || layer == null)
                return;

            UIDiceLevelUpFx effect = card.GetComponent<UIDiceLevelUpFx>();
            if (effect == null)
            {
                effect = card.gameObject.AddComponent<UIDiceLevelUpFx>();
                effect.card = card;
                effect.shakeTarget = shakeTarget;
                effect.Build(layer, font);
            }

            effect.Begin(lines);
        }

        private void Build(RectTransform layer, TMP_FontAsset font)
        {
            // 카드에 붙는 것: 하얀 번쩍임과 능력치 뒤의 그늘. 카드와 함께 줄고 커진다.
            shade = NewImage("LevelUpShade", card, WaveThemeUi.Rounded(), Color.clear);
            shade.type = Image.Type.Sliced;
            Inset(shade.rectTransform);
            flash = NewImage("LevelUpFlash", card, WaveThemeUi.Rounded(), Color.clear);
            flash.type = Image.Type.Sliced;
            Inset(flash.rectTransform);

            // 화면 위에 뜨는 것: 목록 칸의 마스크에 잘리지 않게 따로 둔다.
            var go = new GameObject("LevelUpFx", typeof(RectTransform));
            go.layer = card.gameObject.layer;
            fx = (RectTransform)go.transform;
            fx.SetParent(layer, false);
            fx.sizeDelta = Vector2.zero;

            GameObject prefab = Resources.Load<GameObject>(PrefabPath);
            if (prefab == null)
                throw new System.InvalidOperationException("[레벨업 연출] 프리팹이 없다: Resources/" + PrefabPath);

            Transform particles = Instantiate(prefab, fx, false).transform;
            gather = particles.Find("Gather").GetComponent<UIParticle>();
            burst = particles.Find("Burst").GetComponent<UIParticle>();

            // 하얗게 덮지 않고 빛을 더한다 — 카드 그림이 비치면서 밝아진다.
            flash.material = particles.Find("Burst/Pixels").GetComponent<ParticleSystemRenderer>().sharedMaterial;

            var rowRoot = new GameObject("Rows", typeof(RectTransform), typeof(CanvasGroup));
            rowRoot.layer = go.layer;
            rowRoot.transform.SetParent(fx, false);
            rowGroup = rowRoot.GetComponent<CanvasGroup>();
            rowGroup.blocksRaycasts = false;
            for (int i = 0; i < 3; i++)
            {
                Image back = NewImage("Row" + i, rowRoot.transform, UIBountyUIFactory.LoadSprite("InfinityMode/Infinity_Popup_Bg_Dark"), Color.white);
                back.type = Image.Type.Sliced;
                back.pixelsPerUnitMultiplier = 0.45f;
                back.rectTransform.sizeDelta = new Vector2(220f, 68f);

                TMP_Text text = WaveThemeUi.Text("Text", back.transform, font, string.Empty, 34f, Color.white);
                text.rectTransform.anchorMin = Vector2.zero;
                text.rectTransform.anchorMax = Vector2.one;
                text.rectTransform.offsetMin = new Vector2(12f, 4f);
                text.rectTransform.offsetMax = new Vector2(-12f, 0f);
                text.enableAutoSizing = true;
                text.fontSizeMin = 18f;
                text.fontSizeMax = 34f;
                rows.Add(back.rectTransform);
                rowTexts.Add(text);
            }

            fx.gameObject.SetActive(false);
        }

        private void Begin(IReadOnlyList<string> lines)
        {
            bool restart = time >= 0f;
            time = restart ? ShrinkEnd : 0f;

            rowCount = Mathf.Min(lines != null ? lines.Count : 0, rows.Count);
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].gameObject.SetActive(i < rowCount);
                if (i < rowCount)
                {
                    rowTexts[i].text = lines[i];
                    rows[i].anchoredPosition = new Vector2(0f, ((rowCount - 1) * 0.5f - i) * 62f);
                }
            }

            fx.gameObject.SetActive(true);
            fx.SetAsLastSibling();
            flash.transform.SetAsLastSibling();
            burstPlayed = false;
            if (!restart)
                gather.Play();
            Apply();
        }

        private void LateUpdate()
        {
            if (time < 0f)
                return;

            // 레벨업 저장이 몰린 프레임에 연출이 통째로 건너뛰지 않게 한 걸음을 묶는다.
            time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (time >= RowsEnd + FadeTime)
                Finish();
            else
                Apply();
        }

        private void OnDisable()
        {
            if (time >= 0f)
                Finish();
        }

        private void OnDestroy()
        {
            if (fx != null)
                Destroy(fx.gameObject);
        }

        private void Finish()
        {
            time = -1f;
            card.localScale = Vector3.one;
            flash.color = Color.clear;
            shade.color = Color.clear;
            if (fx != null)
            {
                gather.Stop();
                gather.Clear();
                burst.Stop();
                burst.Clear();
                fx.gameObject.SetActive(false);
            }

            StopShake();
        }

        private void Apply()
        {
            fx.position = card.TransformPoint(card.rect.center);
            ApplyCard();
            if (!burstPlayed && time >= ShrinkEnd)
            {
                burstPlayed = true;
                burst.Play();
            }

            ApplyRows();
            ApplyShake();
        }

        private void ApplyCard()
        {
            float scale;
            float white;
            if (time < 0.07f)
            {
                float k = time / 0.07f;
                scale = Mathf.Lerp(1f, 1.05f, k);
                white = k * 0.9f;
            }
            else if (time < ShrinkEnd)
            {
                float k = (time - 0.07f) / (ShrinkEnd - 0.07f);
                scale = Mathf.Lerp(1.05f, 0.62f, k);
                white = 1f;
            }
            else
            {
                float k = Mathf.Clamp01((time - ShrinkEnd) / 0.22f);
                scale = k < 0.6f ? Mathf.Lerp(0.62f, 1.13f, k / 0.6f) : Mathf.Lerp(1.13f, 1f, (k - 0.6f) / 0.4f);
                white = 1f - Mathf.Clamp01((time - ShrinkEnd) / 0.25f);
            }

            card.localScale = Vector3.one * scale;
            flash.color = new Color(1f, 0.92f, 0.75f, white * FlashStrength);
            float dark = Mathf.Clamp01((time - RowsStart) / 0.1f) * (1f - Mathf.Clamp01((time - RowsEnd) / FadeTime));
            shade.color = new Color(0.12f, 0.05f, 0.2f, rowCount > 0 ? dark * 0.6f : 0f);
        }

        private void ApplyRows()
        {
            rowGroup.alpha = 1f - Mathf.Clamp01((time - RowsEnd) / FadeTime);
            for (int i = 0; i < rowCount; i++)
            {
                float k = Mathf.Clamp01((time - RowsStart - i * RowStep) / 0.13f);
                rows[i].localScale = Vector3.one * (k <= 0f ? 0f : Mathf.Lerp(1.7f, 1f, k));
            }
        }

        private void ApplyShake()
        {
            float t = time - ShrinkEnd;
            if (shakeTarget == null || t < 0f)
                return;

            if (t >= ShakeTime)
            {
                StopShake();
                return;
            }

            if (!shaking)
            {
                // 두 카드가 겹쳐 흔들어도 제자리를 잃지 않게, 아무도 안 흔들 때의 자리만 적는다.
                if (activeShaker != null)
                    activeShaker.StopShake();
                shakeHome = shakeTarget.anchoredPosition;
                shaking = true;
                activeShaker = this;
            }

            float power = (1f - t / ShakeTime) * ShakeAmplitude;
            shakeTarget.anchoredPosition = shakeHome + new Vector2(Mathf.Sin(t * 95f), Mathf.Cos(t * 78f)) * power;
        }

        private static UIDiceLevelUpFx activeShaker;

        private void StopShake()
        {
            if (!shaking)
                return;

            shaking = false;
            if (activeShaker == this)
                activeShaker = null;
            if (shakeTarget != null)
                shakeTarget.anchoredPosition = shakeHome;
        }

        // ── 만들기 ─────────────────────────────────────────────────────

        /// <summary>카드 그림이 보이는 크기. 칸(그리드 셀)은 이보다 넓다.</summary>
        private static void Inset(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(216f, 242f);
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }
}
