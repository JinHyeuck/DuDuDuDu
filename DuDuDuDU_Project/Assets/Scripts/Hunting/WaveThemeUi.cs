using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.Battle;
using OJ.Core;
using OJ.UI;

namespace OJ.Hunting
{
    /// <summary>
    /// 웨이브 테마 화면(상단 웨이브 현황 · 시작 문구 · 보스/현상금 체력바 · 선택 창)을 <b>코드로 만든다</b>.
    /// 씬·프리팹 YAML 을 손대지 않는 규칙(AGENTS 절대 규칙 3)이라 런타임에 캔버스 아래 붙인다(<c>LobbyUpgradeBadges</c> 와 같은 방식).
    /// 스프라이트 에셋을 새로 들이지 않고 원·둥근 사각형을 한 번 그려 쓴다.
    /// </summary>
    public static class WaveThemeUi
    {
        private static Sprite circle;
        private static Sprite rounded;

        public static readonly Color Navy = new Color(0.10f, 0.13f, 0.24f, 1f);
        public static readonly Color Red = new Color(0.86f, 0.18f, 0.18f, 1f);
        public static readonly Color Gold = new Color(1f, 0.82f, 0.18f, 1f);
        public static readonly Color Panel = new Color(0.11f, 0.13f, 0.22f, 0.98f);

        public static Sprite Circle()
        {
            if (circle != null)
                return circle;

            const int n = 96;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float r = n * 0.5f - 1f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = x - n * 0.5f + 0.5f;
                    float dy = y - n * 0.5f + 0.5f;
                    float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 1f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }

            tex.Apply();
            circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return circle;
        }

        /// <summary>모서리가 둥근 사각형(9분할). Image 를 Sliced 로 두고 쓴다.</summary>
        public static Sprite Rounded()
        {
            if (rounded != null)
                return rounded;

            const int n = 64;
            const float radius = 18f;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, n - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, n - radius);
                    float dx = x + 0.5f - cx;
                    float dy = y + 0.5f - cy;
                    float a = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 1f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }

            tex.Apply();
            rounded = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            return rounded;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            // 부모와 같은 레이어. 중첩 캔버스는 자기 오브젝트의 레이어로 카메라에 걸러져서, 기본 레이어면 UI 카메라에 안 보인다.
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static void Anchor(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public static Image Img(string name, Transform parent, Sprite sprite, Color color, bool raycast = false)
        {
            RectTransform rect = Rect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = raycast;
            if (sprite == Rounded())
                image.type = Image.Type.Sliced;
            return image;
        }

        public static TMP_Text Text(string name, Transform parent, TMP_FontAsset font, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool outline = true)
        {
            RectTransform rect = Rect(name, parent);
            var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;

            // 폰트의 기본 머티리얼은 글자를 두껍게(FaceDilate 1) 부풀리고 두꺼운 외곽선을 품고 있어 작은 글자가 번진다.
            // 보통 굵기 머티리얼에 얇은 외곽선만 얹는다.
            if (font != null)
                tmp.fontSharedMaterial = PlainMaterial(font);

            if (outline)
            {
                tmp.outlineColor = new Color32(10, 12, 28, 255);
                tmp.outlineWidth = 0.12f;
                tmp.fontMaterial.EnableKeyword("OUTLINE_ON");
            }

            return tmp;
        }

        /// <summary>게임의 다른 팝업과 같은 두꺼운 글자(폰트의 기본 머티리얼). 큰 제목·버튼에 쓴다.</summary>
        public static TMP_Text BoldText(string name, Transform parent, TMP_FontAsset font, string text, float size, Color color)
        {
            TMP_Text label = Text(name, parent, font, text, size, color, outline: false);
            if (font != null)
                label.fontSharedMaterial = font.material;
            return label;
        }

        private static readonly Dictionary<TMP_FontAsset, Material> plainMaterials = new Dictionary<TMP_FontAsset, Material>();

        /// <summary>외곽선·부풀림·그림자가 없는 보통 굵기 머티리얼(프로젝트의 "NoneOutLine" 머티리얼과 같은 값).</summary>
        private static Material PlainMaterial(TMP_FontAsset font)
        {
            if (plainMaterials.TryGetValue(font, out Material plain) && plain != null)
                return plain;

            plain = new Material(font.material) { name = font.name + " (plain)" };
            plain.SetFloat(ShaderUtilities.ID_FaceDilate, 0f);
            plain.SetFloat(ShaderUtilities.ID_OutlineWidth, 0f);
            plain.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0f);
            plain.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, 0f);
            plain.SetFloat(ShaderUtilities.ID_ScaleRatio_A, 0.8333333f);
            plain.SetFloat(ShaderUtilities.ID_ScaleRatio_C, 0.6770833f);
            plain.DisableKeyword("OUTLINE_ON");
            plain.DisableKeyword("UNDERLAY_ON");
            plainMaterials[font] = plain;
            return plain;
        }

        /// <summary>테두리가 있는 게임 판(9분할). <paramref name="pixelScale"/> 은 그림의 점 하나를 몇 배로 키울지다.</summary>
        public static Image Plate(string name, Transform parent, string art, float pixelScale, bool raycast = false)
        {
            Image image = Img(name, parent, OJ.Bounty.UIBountyUIFactory.LoadSprite(art), Color.white, raycast);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f / pixelScale;
            return image;
        }

        private static Sprite Art(string path) => OJ.Bounty.UIBountyUIFactory.LoadSprite(path);
        private static Sprite Stone() => BattlePointUtility.GetIcon(BattlePointType.EnhanceStone) ?? Art("Gem/LevelStone");
        private static Sprite Sp() => Art("Gem/Gem_Money");

        /// <summary>그림 하나를 놓는다. <paramref name="fill"/> 은 그림 안에서 실제로 그려진 비율 — 여백이 큰 그림도 같은 크기로 보이게 한다.</summary>
        private static void Icon(Transform parent, Sprite sprite, float visible, float fill, float x = 0f, float y = 0f)
        {
            Image image = Img("Icon", parent, sprite, Color.white);
            image.preserveAspect = true;
            float size = visible / fill;
            Anchor(image.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(size, size));
        }

        private static void Mark(Transform parent, TMP_FontAsset font, string text, float size, Color color, float x, float y)
        {
            TMP_Text label = Text("Mark", parent, font, text, size, color);
            Anchor(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(size * 2.4f, size * 1.2f));
        }

        /// <summary>
        /// 이벤트 그림. 상단 웨이브 현황과 이벤트 창이 <b>같은 그림</b>을 쓴다 — 위에서 본 그림이 창에 그대로 나와야 무엇이 올지 배운다.
        /// <paramref name="size"/> 는 보이는 크기.
        /// </summary>
        public static void BuildRewardBadge(Transform parent, TMP_FontAsset font, WaveInterlude kind, float size)
        {
            float s = size;
            switch (kind)
            {
                case WaveInterlude.SoulBonus:
                    Icon(parent, Stone(), s, 0.42f);
                    break;
                case WaveInterlude.BountyChallenge:
                    Icon(parent, Art("Ingame/Warning/Warning_Wanted"), s, 0.81f);
                    break;
                case WaveInterlude.SlotsOrSoul:
                    Icon(parent, Art("Ingame/Ui_Merge_Bagic"), s, 0.72f);
                    Mark(parent, font, "+4", s * 0.5f, Gold, 0f, 0f);
                    break;
                case WaveInterlude.BossReward:
                    Icon(parent, Art("Main/Icon_Reward_Chest_2"), s, 0.75f);
                    break;
                case WaveInterlude.LuckyDice:
                    Icon(parent, Art("Gem/Gem_SelectTicket"), s, 0.64f);
                    break;
                case WaveInterlude.BossChallenge:
                    Icon(parent, Art("Ingame/Warning/Warning_Boss"), s, 1f);
                    break;
                case WaveInterlude.WallHeal:
                    Icon(parent, Art("Ingame/Ingame_Icon_Heart"), s, 0.58f);
                    break;
                case WaveInterlude.DiceGiftBasic:
                    Icon(parent, Art("Ingame/Ui_Merge_Normal_1"), s, 0.72f);
                    break;
                case WaveInterlude.DiceGiftRare:
                    Icon(parent, Art("Ingame/Ui_Merge_Tornado"), s, 0.72f);
                    break;
                case WaveInterlude.SpGamble:
                    Icon(parent, Sp(), s * 0.86f, 0.6f, -s * 0.08f);
                    Mark(parent, font, "?", s * 0.66f, Color.white, s * 0.32f, -s * 0.14f);
                    break;
                case WaveInterlude.StoneGamble:
                    Icon(parent, Stone(), s * 0.9f, 0.42f, -s * 0.08f);
                    Mark(parent, font, "?", s * 0.66f, Color.white, s * 0.32f, -s * 0.14f);
                    break;
                case WaveInterlude.FreeSummons:
                    Icon(parent, Art("Ingame/Ui_Merge_Normal_1"), s * 0.9f, 0.72f, -s * 0.06f, s * 0.04f);
                    Mark(parent, font, "+", s * 0.8f, new Color(0.47f, 1f, 0.1f, 1f), s * 0.34f, -s * 0.22f);
                    break;
                case WaveInterlude.ProbUp:
                    Icon(parent, Art("Ingame/Icon_ProbabilityUp"), s * 1.1f, 0.96f);
                    break;
                case WaveInterlude.WallUpgrade:
                    Icon(parent, Art("Ingame/Ingame_Shield"), s, 1f, 0f, -s * 0.04f);
                    Icon(parent, Art("Upgrade/Icon_Levelup"), s * 0.6f, 0.56f, s * 0.26f, s * 0.12f);
                    break;
                case WaveInterlude.Exchange:
                    Icon(parent, Stone(), s * 0.72f, 0.42f, -s * 0.2f, s * 0.14f);
                    Icon(parent, Sp(), s * 0.66f, 0.6f, s * 0.2f, -s * 0.16f);
                    break;
                case WaveInterlude.AttackSpeedBuff:
                    Icon(parent, Art("Ingame/Icon_SpeedUp"), s, 0.84f);
                    break;
                case WaveInterlude.SlowBuff:
                    Icon(parent, Art("Ingame/Ui_Merge_Ice_1"), s, 0.72f);
                    break;
                case WaveInterlude.WeakenBuff:
                    Icon(parent, Art("Ingame/Ui_Merge_ArmorBreak"), s, 0.72f);
                    break;
                case WaveInterlude.RiskyDeal:
                    Icon(parent, Art("Ingame/Warning/Warning_Icon_1"), s, 1f);
                    break;
                case WaveInterlude.Merchant:
                    Icon(parent, Art("Main/Icon_Shop"), s, 0.8f);
                    break;
            }
        }
    }

    /// <summary>
    /// 상단 웨이브 현황. 번호 판 안에 웨이브 번호, 아래에 그 웨이브가 끝날 때 나오는 이벤트 그림. 보스 웨이브는 빨간 판,
    /// 지금 웨이브는 크고 노란 테두리, 지나온 웨이브는 어두운 판이다. 5웨이브씩 한 쪽으로 보여 주고 뒤에 "…" 와 마지막 웨이브를 붙인다.
    /// </summary>
    public sealed class UIWaveStrip : MonoBehaviour
    {
        private const float NodeSize = 80f;
        private const float Spacing = 96f;
        private const int PageSize = 5;
        private const float BadgeSize = 80f;

        private TMP_FontAsset font;
        private int total;
        private int shownPage = -1;
        private int shownWave = -1;
        private RectTransform content;

        private Func<int, WaveInterlude> after = WaveTheme.After;

        /// <param name="after">웨이브마다 끝난 뒤의 보상(아래 보상 아이콘). 판마다 무작위 이벤트 계획을 넘긴다.</param>
        public static UIWaveStrip Create(Transform canvas, TMP_FontAsset font, int totalWaves, Func<int, WaveInterlude> after = null)
        {
            RectTransform root = WaveThemeUi.Rect("WaveStrip", canvas);
            WaveThemeUi.Anchor(root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(760f, 190f));
            var strip = root.gameObject.AddComponent<UIWaveStrip>();
            strip.font = font;
            strip.total = Mathf.Max(1, totalWaves);
            strip.content = root;
            if (after != null)
                strip.after = after;
            return strip;
        }

        public void SetWave(int wave)
        {
            wave = Mathf.Clamp(wave, 1, total);
            int page = (wave - 1) / PageSize;
            if (page == shownPage && wave == shownWave)
                return;

            shownPage = page;
            shownWave = wave;
            Rebuild(wave, page);
        }

        private void Rebuild(int current, int page)
        {
            for (int i = content.childCount - 1; i >= 0; i--)
                Destroy(content.GetChild(i).gameObject);

            int first = page * PageSize + 1;
            int last = Mathf.Min(first + PageSize - 1, total);
            var waves = new List<int>();
            for (int w = first; w <= last; w++)
                waves.Add(w);

            bool tail = last < total;
            int count = waves.Count + (tail ? 2 : 0);
            float width = (count - 1) * Spacing;
            float x = -width * 0.5f;
            float topY = -NodeSize * 0.5f - 6f;

            // 연결선: 지나온 구간은 노랗게.
            Image line = WaveThemeUi.Plate("Line", content, "Upgrade/Upgrade_Gauge_Bg", 2f);
            WaveThemeUi.Anchor(line.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, topY), new Vector2(width, 26f));
            int passed = Mathf.Clamp(current - first, 0, waves.Count - 1);
            if (passed > 0)
            {
                Image walked = WaveThemeUi.Img("Walked", content, null, WaveThemeUi.Gold);
                WaveThemeUi.Anchor(walked.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(x, topY), new Vector2(passed * Spacing, 12f));
            }

            for (int i = 0; i < waves.Count; i++)
            {
                BuildNode(waves[i], current, new Vector2(x + i * Spacing, topY));
            }

            if (tail)
            {
                TMP_Text dots = WaveThemeUi.Text("Dots", content, font, "...", 46f, Color.white);
                WaveThemeUi.Anchor(dots.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(x + waves.Count * Spacing, topY - 6f), new Vector2(Spacing, 60f));
                BuildNode(total, current, new Vector2(x + (waves.Count + 1) * Spacing, topY));
            }
        }

        private void BuildNode(int wave, int current, Vector2 position)
        {
            bool boss = WaveTheme.IsBossWave(wave);
            bool isCurrent = wave == current;
            bool done = wave < current;

            RectTransform node = WaveThemeUi.Rect("Wave" + wave, content);
            WaveThemeUi.Anchor(node, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), position, new Vector2(NodeSize, NodeSize));

            // 지금 웨이브만 크다. 점 그림이라 배율이 아니라 크기로 키운다.
            float size = isCurrent ? NodeSize + 14f : NodeSize;
            string art = done ? "InfinityMode/Infinity_Popup_Bg_Dark"
                : boss ? "InfinityMode/Infinity_Popup_Number_Special"
                : isCurrent ? "InfinityMode/Infinity_Popup_Number_Mission"
                : "InfinityMode/Infinity_Popup_Number_Normal";
            Image body = WaveThemeUi.Plate("Body", node, art, 3f);
            WaveThemeUi.Anchor(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            if (isCurrent)
                AddFrame(node, Vector2.zero, size, 3f);

            TMP_Text number = WaveThemeUi.Text("Number", node, font, wave.ToString(), isCurrent ? 48f : 40f,
                done ? new Color(1f, 1f, 1f, 0.45f) : Color.white);
            WaveThemeUi.Anchor(number.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(NodeSize, NodeSize));

            // 이벤트가 없는 웨이브(마지막 등)에는 빈 칸을 두지 않는다.
            WaveInterlude kind = after(wave);
            if (kind == WaveInterlude.None)
                return;

            var badgeAt = new Vector2(0f, -NodeSize * 0.5f - 44f);
            Image badge = WaveThemeUi.Plate("Reward", node, "InfinityMode/Infinity_Popup_Bg_Dark", 2.4f);
            WaveThemeUi.Anchor(badge.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), badgeAt, new Vector2(BadgeSize, BadgeSize));
            WaveThemeUi.BuildRewardBadge(badge.transform, font, kind, 52f);
            if (isCurrent)
                AddFrame(node, badgeAt, BadgeSize, 2.4f);

            if (done)
            {
                foreach (Graphic g in badge.GetComponentsInChildren<Graphic>())
                {
                    Color c = g.color;
                    c.a *= 0.45f;
                    g.color = c;
                }
            }
        }

        private static void AddFrame(Transform node, Vector2 position, float size, float pixelScale)
        {
            Image frame = WaveThemeUi.Plate("Highlight", node, "InfinityMode/Infinity_Popup_Bg_Selcet", pixelScale);
            frame.color = WaveThemeUi.Gold;
            WaveThemeUi.Anchor(frame.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(size, size));
        }
    }

    /// <summary>웨이브가 열릴 때 화면 가운데에 "N웨이브 Start" 를 크게 띄운다. 보스 웨이브는 빨갛게 "BOSS".</summary>
    public sealed class UIWaveStartBanner : MonoBehaviour
    {
        private TMP_Text label;
        private CanvasGroup group;
        private Coroutine routine;

        public static UIWaveStartBanner Create(Transform canvas, TMP_FontAsset font)
        {
            RectTransform root = WaveThemeUi.Rect("WaveStartBanner", canvas);
            WaveThemeUi.Anchor(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(1000f, 220f));
            var banner = root.gameObject.AddComponent<UIWaveStartBanner>();
            // 기여도 패널 같은 다이얼로그 캔버스에 가려지지 않게 자기 정렬 순서를 쥔다(선택 창 5000 보다는 아래).
            var sorting = root.gameObject.AddComponent<Canvas>();
            sorting.overrideSorting = true;
            sorting.sortingOrder = 4000;
            banner.group = root.gameObject.AddComponent<CanvasGroup>();
            banner.group.alpha = 0f;
            banner.group.blocksRaycasts = false;
            banner.group.interactable = false;
            banner.label = WaveThemeUi.Text("Label", root, font, string.Empty, 128f, WaveThemeUi.Gold);
            // 큰 글자라 외곽선도 굵게. 어두운 배경에서도 보이게 검정으로.
            banner.label.outlineColor = new Color32(0, 0, 0, 255);
            banner.label.outlineWidth = 0.16f;
            banner.label.fontMaterial.EnableKeyword("OUTLINE_ON");
            WaveThemeUi.Anchor(banner.label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 220f));
            return banner;
        }

        public void Play(int wave, bool boss)
        {
            label.text = boss ? wave + "웨이브 BOSS!" : wave + "웨이브 Start";
            label.color = boss ? new Color(1f, 0.32f, 0.28f, 1f) : WaveThemeUi.Gold;

            if (routine != null)
                StopCoroutine(routine);

            routine = StartCoroutine(Animate(0.9f, 0.45f));
        }

        /// <summary>임의의 문구를 같은 연출로 띄운다(스테이지 클리어 등). 전체 길이는 0.25 + hold + fade 초.</summary>
        public void PlayText(string text, Color color, float hold, float fade)
        {
            label.text = text;
            label.color = color;

            if (routine != null)
                StopCoroutine(routine);

            routine = StartCoroutine(Animate(hold, fade));
        }

        /// <summary>실제 시간으로 돈다 — 배속·일시정지와 상관없이 같은 길이로 보인다.</summary>
        private IEnumerator Animate(float hold, float fade)
        {
            const float popIn = 0.25f;

            float t = 0f;
            while (t < popIn)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / popIn);
                float scale = k < 0.7f ? Mathf.Lerp(0.4f, 1.18f, k / 0.7f) : Mathf.Lerp(1.18f, 1f, (k - 0.7f) / 0.3f);
                label.rectTransform.localScale = Vector3.one * scale;
                group.alpha = Mathf.Clamp01(k * 1.6f);
                yield return null;
            }

            label.rectTransform.localScale = Vector3.one;
            group.alpha = 1f;

            float wait = 0f;
            while (wait < hold)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            t = 0f;
            while (t < fade)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = 1f - Mathf.Clamp01(t / fade);
                yield return null;
            }

            group.alpha = 0f;
            routine = null;
        }

        public void HideNow()
        {
            if (routine != null)
                StopCoroutine(routine);

            routine = null;
            group.alpha = 0f;
        }
    }

    /// <summary>
    /// 보스·현상금 몬스터 체력바. 상단 웨이브 현황 바로 아래에 뜬다. 보스면 그 아래에 <b>남은 시간</b>을 같이 보인다(60초 안에 잡아야 한다).
    /// 매 프레임 살아 있는 보스(없으면 현상금)를 찾아 그린다 — 몬스터는 풀에서 재사용돼 이벤트로 잇기보다 읽는 편이 안전하다.
    /// </summary>
    public sealed class UIEnemyBar : MonoBehaviour
    {
        private MonsterManager monsters;
        private Func<Monster, (string name, float left, float limit)> info;
        private CanvasGroup group;
        private TMP_Text nameText;
        private TMP_Text percentText;
        private TMP_Text timerText;
        private RectTransform fill;
        private Image fillImage;
        private GameObject timerRoot;
        private RectTransform timerFill;
        private Image timerFillImage;

        /// <param name="info">대상 몬스터의 (이름, 남은 시간, 제한 시간). 제한 시간이 없으면 남은 시간을 음수로 돌려준다.</param>
        public static UIEnemyBar Create(Transform canvas, TMP_FontAsset font, MonsterManager monsters, Func<Monster, (string name, float left, float limit)> info)
        {
            RectTransform root = WaveThemeUi.Rect("EnemyBar", canvas);
            WaveThemeUi.Anchor(root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(40f, -262f), new Vector2(620f, 120f));
            var bar = root.gameObject.AddComponent<UIEnemyBar>();
            bar.monsters = monsters;
            bar.info = info;
            bar.group = root.gameObject.AddComponent<CanvasGroup>();
            bar.group.alpha = 0f;
            bar.group.blocksRaycasts = false;

            Image back = WaveThemeUi.Plate("Back", root, "Upgrade/Upgrade_Gauge_Bg", 2f);
            WaveThemeUi.Anchor(back.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(620f, 44f));

            RectTransform fillArea = WaveThemeUi.Rect("FillArea", root);
            WaveThemeUi.Anchor(fillArea, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(604f, 32f));
            Image track = WaveThemeUi.Img("Track", fillArea, null, new Color(0.25f, 0.08f, 0.1f, 1f));
            WaveThemeUi.Anchor(track.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, Vector2.zero);
            track.rectTransform.anchorMax = Vector2.one;
            track.rectTransform.offsetMin = track.rectTransform.offsetMax = Vector2.zero;

            bar.fillImage = WaveThemeUi.Img("Fill", fillArea, null, WaveThemeUi.Red);
            bar.fill = bar.fillImage.rectTransform;
            bar.fill.anchorMin = Vector2.zero;
            bar.fill.anchorMax = Vector2.one;
            bar.fill.offsetMin = bar.fill.offsetMax = Vector2.zero;

            bar.nameText = WaveThemeUi.Text("Name", root, font, "BOSS", 30f, Color.white, TextAlignmentOptions.Left);
            WaveThemeUi.Anchor(bar.nameText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-150f, -10f), new Vector2(300f, 32f));
            bar.percentText = WaveThemeUi.Text("Percent", root, font, "100%", 28f, Color.white, TextAlignmentOptions.Right);
            WaveThemeUi.Anchor(bar.percentText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(150f, -10f), new Vector2(300f, 32f));

            // 남은 시간 게이지. 체력바 바로 아래에서 줄어들고, 그 위에 남은 초를 글자로도 보인다.
            RectTransform timer = WaveThemeUi.Rect("Timer", root);
            WaveThemeUi.Anchor(timer, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(620f, 36f));
            bar.timerRoot = timer.gameObject;
            Image timerBack = WaveThemeUi.Plate("Back", timer, "Upgrade/Upgrade_Gauge_Bg", 2f);
            timerBack.rectTransform.anchorMin = Vector2.zero;
            timerBack.rectTransform.anchorMax = Vector2.one;
            timerBack.rectTransform.offsetMin = timerBack.rectTransform.offsetMax = Vector2.zero;
            RectTransform timerArea = WaveThemeUi.Rect("FillArea", timer);
            timerArea.anchorMin = Vector2.zero;
            timerArea.anchorMax = Vector2.one;
            timerArea.offsetMin = new Vector2(8f, 6f);
            timerArea.offsetMax = new Vector2(-8f, -6f);
            bar.timerFillImage = WaveThemeUi.Img("Fill", timerArea, null, WaveThemeUi.Gold);
            bar.timerFill = bar.timerFillImage.rectTransform;
            bar.timerFill.anchorMin = Vector2.zero;
            bar.timerFill.anchorMax = Vector2.one;
            bar.timerFill.offsetMin = bar.timerFill.offsetMax = Vector2.zero;
            bar.timerText = WaveThemeUi.Text("Label", timer, font, string.Empty, 26f, Color.white);
            bar.timerText.rectTransform.anchorMin = Vector2.zero;
            bar.timerText.rectTransform.anchorMax = Vector2.one;
            bar.timerText.rectTransform.offsetMin = bar.timerText.rectTransform.offsetMax = Vector2.zero;
            timer.gameObject.SetActive(false);
            return bar;
        }

        private void Update()
        {
            Monster target = null;
            bool boss = false;
            if (monsters != null)
            {
                List<Monster> list = monsters.activeMonsters;
                for (int i = 0; i < list.Count; i++)
                {
                    Monster m = list[i];
                    if (m == null || m.HpPercent <= 0)
                        continue;

                    if (m.IsStageBoss)
                    {
                        target = m;
                        boss = true;
                        break;
                    }

                    if (m.IsBounty && target == null)
                        target = m;
                }
            }

            if (target == null)
            {
                group.alpha = 0f;
                return;
            }

            group.alpha = 1f;
            float ratio = Mathf.Clamp01(target.HpPercent / 100f);
            fill.anchorMax = new Vector2(ratio, 1f);
            fillImage.color = boss ? WaveThemeUi.Red : new Color(0.72f, 0.3f, 0.78f, 1f);
            (string name, float left, float limit) shown = info != null ? info(target) : (boss ? "BOSS" : "현상금", -1f, 0f);
            nameText.text = shown.name;
            percentText.text = target.HpPercent + "%";

            float left = shown.left;
            if (left >= 0f)
            {
                int seconds = Mathf.CeilToInt(left);
                bool urgent = left <= 10f;
                timerRoot.SetActive(true);
                timerText.text = "남은 시간 " + seconds + "초";
                timerText.color = urgent ? new Color(1f, 0.3f, 0.25f, 1f) : Color.white;
                timerFill.anchorMax = new Vector2(shown.limit > 0f ? Mathf.Clamp01(left / shown.limit) : 0f, 1f);
                timerFillImage.color = urgent ? WaveThemeUi.Red : WaveThemeUi.Gold;
            }
            else
            {
                timerRoot.SetActive(false);
            }
        }
    }

    /// <summary>
    /// 웨이브 사이의 선택 창. 화면을 딤으로 덮고 가운데에 제목·설명·버튼 몇 개를 띄운다. 고르면 사라지고 선택 번호를 돌려준다.
    /// 바깥을 눌러도 닫히지 않는다 — 다음 웨이브로 가려면 반드시 고른다(영혼 보너스처럼 닫아도 되는 창은 기존 창을 쓴다).
    /// </summary>
    public sealed class UIChoicePopup : MonoBehaviour
    {
        public struct Option
        {
            public string Label;
            public string Sub;
            public Color Color;
            public bool Enabled;

            public Option(string label, string sub, Color color, bool enabled = true)
            {
                Label = label;
                Sub = sub;
                Color = color;
                Enabled = enabled;
            }
        }

        private Action<int> onChosen;
        private RectTransform[] optionRects;

        /// <summary>마지막으로 고른 선택지의 화면 좌표. 이벤트 보상이 거기서 날아오른다(없으면 화면 가운데).</summary>
        public static Vector2 LastChosenScreen { get; private set; } = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        /// <summary>선택지 수. 밸런스 봇이 고를 때 쓴다.</summary>
        public int OptionCount { get; private set; }

        /// <summary>선택지 제목. 밸런스 봇이 어떤 창인지 알아보는 데 쓴다.</summary>
        public string Title { get; private set; }

        public static UIChoicePopup Open(Transform canvas, TMP_FontAsset font, string title, string message, IList<Option> options, Action<int> onChosen,
            WaveInterlude kind = WaveInterlude.None)
        {
            RectTransform root = WaveThemeUi.Rect("ChoicePopup", canvas);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;

            // 다른 UI 위에 오도록 따로 정렬한다.
            var overrideCanvas = root.gameObject.AddComponent<Canvas>();
            overrideCanvas.overrideSorting = true;
            overrideCanvas.sortingOrder = 5000;
            root.gameObject.AddComponent<GraphicRaycaster>();

            var popup = root.gameObject.AddComponent<UIChoicePopup>();
            popup.onChosen = onChosen;
            popup.OptionCount = options.Count;
            popup.Title = title;
            popup.optionRects = new RectTransform[options.Count];

            Image dim = WaveThemeUi.Img("Dim", root, null, new Color(0f, 0f, 0f, 0.7f), raycast: true);
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = Vector2.one;
            dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;

            // 게임의 다른 팝업과 같은 회색 판. 제목 띠 위에 이벤트 그림이 반쯤 걸친다(상단 웨이브 현황과 같은 그림).
            const float buttonHeight = 168f;
            const float gap = 10f;
            const float listTop = 330f;
            float panelHeight = listTop + options.Count * (buttonHeight + gap) + 46f;
            Image panel = WaveThemeUi.Plate("Panel", root, "Upgrade/Ui_Popup_Bg", 5f);
            WaveThemeUi.Anchor(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(940f, panelHeight));

            if (kind != WaveInterlude.None)
            {
                Image badge = WaveThemeUi.Plate("Badge", panel.transform, "InfinityMode/Infinity_Popup_Bg_Dark", 5f);
                WaveThemeUi.Anchor(badge.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 52f), new Vector2(190f, 190f));
                WaveThemeUi.BuildRewardBadge(badge.transform, font, kind, 116f);
            }

            TMP_Text titleText = WaveThemeUi.BoldText("Title", panel.transform, font, title, 56f, Color.white);
            WaveThemeUi.Anchor(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -100f), new Vector2(840f, 80f));

            Image messageBox = WaveThemeUi.Plate("MessageBox", panel.transform, "Upgrade/Ui_Popup_SmallBox", 5f);
            messageBox.color = new Color32(0x45, 0x46, 0x5F, 0xFF);
            WaveThemeUi.Anchor(messageBox.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -232f), new Vector2(900f, 190f));
            TMP_Text messageText = WaveThemeUi.BoldText("Message", panel.transform, font, message, 34f, Color.white);
            WaveThemeUi.Anchor(messageText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -232f), new Vector2(800f, 130f));
            messageText.textWrappingMode = TextWrappingModes.Normal;
            messageText.enableAutoSizing = true;
            messageText.fontSizeMin = 24f;
            messageText.fontSizeMax = 34f;

            for (int i = 0; i < options.Count; i++)
            {
                Option option = options[i];
                float y = -listTop - i * (buttonHeight + gap) - buttonHeight * 0.5f;
                Image button = WaveThemeUi.Plate("Option" + i, panel.transform, ButtonArt(option.Color), 1f / 0.3f, raycast: true);
                if (!option.Enabled)
                    button.color = new Color(0.45f, 0.45f, 0.48f, 1f);
                WaveThemeUi.Anchor(button.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(850f, buttonHeight));

                popup.optionRects[i] = button.rectTransform;
                var ui = button.gameObject.AddComponent<Button>();
                ui.targetGraphic = button;
                ui.interactable = option.Enabled;
                int index = i;
                ui.onClick.AddListener(() => popup.Choose(index));

                bool hasSub = !string.IsNullOrEmpty(option.Sub);
                bool twoLines = hasSub && option.Sub.Contains("\n");
                TMP_Text label = WaveThemeUi.BoldText("Label", button.transform, font, option.Label, twoLines ? 38f : 44f, Color.white);
                WaveThemeUi.Anchor(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, !hasSub ? 6f : twoLines ? 32f : 24f), new Vector2(760f, 60f));
                if (hasSub)
                {
                    TMP_Text sub = WaveThemeUi.BoldText("Sub", button.transform, font, option.Sub, 28f, Color.white);
                    WaveThemeUi.Anchor(sub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, twoLines ? -20f : -24f), new Vector2(760f, 56f));
                    sub.enableAutoSizing = true;
                    sub.fontSizeMin = 20f;
                    sub.fontSizeMax = 28f;
                }
            }

            return popup;
        }

        /// <summary>선택지 색을 게임 버튼 그림으로 옮긴다. 이벤트마다 정해 둔 색의 뜻(초록 회복, 빨강 위험, 노랑 이득, 보라 마석)은 그대로다.</summary>
        private static string ButtonArt(Color color)
        {
            Color.RGBToHSV(color, out float hue, out float saturation, out _);
            if (saturation < 0.4f && hue < 0.68f)
                return "Ingame/Btn_Gray";
            if (hue < 0.05f || hue > 0.93f)
                return "Ingame/Big_Btn_Red";
            if (hue < 0.2f)
                return "Ingame/Big_Btn_Yellow";
            if (hue < 0.47f)
                return "Ingame/Big_Btn_Green";
            return hue < 0.68f ? "Ingame/Btn_Gray" : "InfinityMode/Btn_PurpleGray";
        }

        public void Choose(int index)
        {
            // 창이 사라지기 전에 고른 버튼의 화면 좌표를 적어 둔다 — 보상이 거기서 날아오른다.
            LastChosenScreen = optionRects != null && index >= 0 && index < optionRects.Length && optionRects[index] != null
                ? UIRewardFly.ScreenPointOf(optionRects[index])
                : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            Action<int> callback = onChosen;
            onChosen = null;
            Destroy(gameObject);
            callback?.Invoke(index);
        }

        public void Close()
        {
            onChosen = null;
            Destroy(gameObject);
        }
    }
}
