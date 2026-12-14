using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using OJ.Core;

namespace OJ.Dice
{
    /// <summary>
    /// 자리(이웃) 승급 효과를 <b>입자 흐름</b>으로 보여 준다(2026-12-01 사용자 요청 — 테두리안은 별로라 이걸로 바꿨다).
    ///
    /// 효과 다이스가 자기 색의 뭉게뭉게한 입자를 뿜고, 입자는 <b>효과 범위 안의 이웃 다이스 쪽으로만</b> 날아가 닿으며 사라진다.
    /// 그래서 누가 누구에게 주는지, 승급으로 범위가 넓어졌는지(T1 좌우 → T2 상하좌우 → T3 8방향)가 움직임으로 보인다.
    /// 이웃이 없으면 효과 다이스 둘레에서만 살짝 반짝인다.
    ///
    /// - 킹파이어·킹아이스·킹썬더: 상시 효과라 계속 흐른다.
    /// - 타임: 공격 때 쿨타임을 실제로 당겨 준 이웃에게만 한 번 쏜다(<see cref="NotifyTimePull"/>) — 효과가 터진 순간이 보인다.
    ///
    /// 판정은 전투 코드(<c>PromotionCombat.AuraTier</c>/<c>OnNeighborHit</c>)와 같다: 킹파이어 T1~, 킹아이스·킹썬더 T2~ 이고
    /// 킹아이스·킹썬더는 같은 종류에는 안 건다.
    ///
    /// 입자는 uGUI 이미지다. 보드 캔버스 모드와 무관하게 그려지고, 칸 그리드 <b>바로 다음 형제</b> 층에 두어
    /// 모든 칸·다이스보다 위에 그린다(칸 밑에 두면 다이스 그림과 뒤 칸에 가려진다). raycastTarget 은 끈다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BoardAuraFlow : MonoBehaviour
    {
        private struct Aura
        {
            public DiceType Type;
            public int MinTier;
            public bool SkipSameType;

            public Aura(DiceType type, int minTier, bool skipSameType)
            {
                Type = type;
                MinTier = minTier;
                SkipSameType = skipSameType;
            }
        }

        // 상시 흐르는 셋. 타임은 사건형이라 여기 없다.
        private static readonly Aura[] StreamAuras =
        {
            new Aura(DiceType.KingFire, 1, false),
            new Aura(DiceType.KingIce, 2, true),
            new Aura(DiceType.KingThunder, 2, true),
        };

        private const float EmitInterval = 0.22f;
        private const float FlightSeconds = 0.6f;
        private const float IdleSeconds = 0.45f;
        private const int MaxParticles = 160;

        private static BoardAuraFlow instance;

        private UIBoard board;
        private RectTransform layer;
        private float nextEmit;

        private readonly List<int> neighborBuffer = new List<int>();
        private readonly List<Particle> live = new List<Particle>();
        private readonly Stack<Particle> pool = new Stack<Particle>();

        private sealed class Particle
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 From;
            public Vector2 To;
            public Vector2 Bend;
            public float Start;
            public float Duration;
            public float Size;
            public Color Color;
        }

        /// <summary>타임이 이웃의 쿨타임을 당긴 순간. <c>PlayerController</c> 가 부른다. 보드가 없으면 조용히 넘어간다.</summary>
        public static void NotifyTimePull(UIDice from, UIDice to)
        {
            if (instance == null || from == null || to == null)
                return;

            instance.Burst(from.SlotIndex, to.SlotIndex, DiceMetaDataProvider.GetColor(DiceType.Time), 4);
        }

        private void Awake()
        {
            board = GetComponent<UIBoard>();
            instance = this;
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        private void Update()
        {
            if (board == null || board.diceMap == null)
                return;

            if (Time.unscaledTime >= nextEmit)
            {
                nextEmit = Time.unscaledTime + EmitInterval;
                EmitStreams();
            }

            Animate();
        }

        // ── 뿜기 ───────────────────────────────────────────────────────

        private void EmitStreams()
        {
            int count = board.SlotCount;
            int columns = board.ColumnCount;

            for (int a = 0; a < StreamAuras.Length; a++)
            {
                Aura aura = StreamAuras[a];
                int tier = PromotionManager.TierOf(aura.Type);
                if (tier < aura.MinTier)
                    continue;

                Color color = DiceMetaDataProvider.GetColor(aura.Type);
                for (int slot = 0; slot < count; slot++)
                {
                    UIDice source = board.GetDice(slot);
                    if (source == null || source.Type != aura.Type)
                        continue;

                    PromotionNeighborRules.Neighbors(slot, columns, count, tier, neighborBuffer);
                    bool any = false;
                    for (int n = 0; n < neighborBuffer.Count; n++)
                    {
                        UIDice target = board.GetDice(neighborBuffer[n]);
                        if (target == null || (aura.SkipSameType && target.Type == aura.Type))
                            continue;

                        Spawn(slot, neighborBuffer[n], color, FlightSeconds);
                        any = true;
                    }

                    if (!any)
                        Spawn(slot, -1, color, IdleSeconds);
                }
            }
        }

        private void Burst(int fromSlot, int toSlot, Color color, int amount)
        {
            for (int i = 0; i < amount; i++)
                Spawn(fromSlot, toSlot, color, FlightSeconds * Random.Range(0.75f, 1.05f));
        }

        private void Spawn(int fromSlot, int toSlot, Color color, float duration)
        {
            if (live.Count >= MaxParticles)
                return;

            RectTransform fromRect = board.GetSlotRect(fromSlot);
            if (fromRect == null)
                return;

            RectTransform host = EnsureLayer(fromRect);
            if (host == null)
                return;

            Vector2 from = CenterIn(host, fromRect, out float cell);
            Vector2 jitter = Random.insideUnitCircle * cell * 0.25f;

            Vector2 to;
            if (toSlot >= 0)
            {
                RectTransform toRect = board.GetSlotRect(toSlot);
                if (toRect == null)
                    return;

                to = CenterIn(host, toRect, out _) + Random.insideUnitCircle * cell * 0.22f;
            }
            else
            {
                // 이웃이 없을 때: 자기 둘레로 짧게 흩어지는 반짝임.
                to = from + Random.insideUnitCircle.normalized * cell * 0.55f;
            }

            Particle p = pool.Count > 0 ? pool.Pop() : CreateParticle(host);
            p.Rect.SetParent(host, false);
            p.Rect.gameObject.SetActive(true);
            p.Rect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)); // 같은 덩어리 모양이 반복돼 보이지 않게.
            p.From = from + jitter;
            p.To = to;
            // 곧게 가면 줄처럼 보인다. 옆으로 살짝 휘게 한다.
            Vector2 dir = to - p.From;
            Vector2 side = new Vector2(-dir.y, dir.x).normalized;
            p.Bend = side * Random.Range(-0.18f, 0.18f) * dir.magnitude;
            p.Start = Time.unscaledTime;
            p.Duration = duration;
            p.Size = cell * Random.Range(0.28f, 0.4f);
            p.Color = Color.Lerp(color, Color.white, Random.Range(0.1f, 0.45f));
            live.Add(p);
        }

        private void Animate()
        {
            float now = Time.unscaledTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                Particle p = live[i];
                float t = p.Duration > 0f ? (now - p.Start) / p.Duration : 1f;
                if (t >= 1f || p.Rect == null)
                {
                    Release(p);
                    live.RemoveAt(i);
                    continue;
                }

                // 처음엔 빠르게 나가고 끝에서 느려진다.
                float e = 1f - (1f - t) * (1f - t);
                Vector2 pos = Vector2.Lerp(p.From, p.To, e) + p.Bend * Mathf.Sin(e * Mathf.PI);
                p.Rect.anchoredPosition = new Vector2(Mathf.Round(pos.x), Mathf.Round(pos.y)); // 픽셀 아트: 반 픽셀에 안 걸치게.

                // 연기처럼 날아가며 조금씩 부풀고 옅어진다.
                float size = p.Size * Mathf.Lerp(0.7f, 1.35f, e);
                p.Rect.sizeDelta = new Vector2(size, size);

                Color c = p.Color;
                c.a = 0.9f * (t < 0.2f ? t / 0.2f : (t > 0.6f ? Mathf.Lerp(1f, 0f, (t - 0.6f) / 0.4f) : 1f));
                p.Image.color = c;
            }
        }

        private void Release(Particle p)
        {
            if (p.Rect == null)
                return; // 층이 통째로 파괴됐다(씬 종료). 풀에 넣지 않는다.

            p.Rect.gameObject.SetActive(false);
            pool.Push(p);
        }

        private static Particle CreateParticle(RectTransform host)
        {
            var go = new GameObject("AuraSpark", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(host, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);

            var image = go.GetComponent<Image>();
            image.sprite = SoftPuffSprite.Get();
            image.raycastTarget = false; // 다이스 드래그·클릭을 가로채면 안 된다.
            return new Particle { Rect = rect, Image = image };
        }

        // ── 층과 좌표 ───────────────────────────────────────────────────

        /// <summary>칸 그리드의 바로 다음 형제 층. 그리드를 다시 만들어도(ConfigureColumns) 그리드의 부모 밑이라 살아남는다.</summary>
        private RectTransform EnsureLayer(RectTransform anySlot)
        {
            if (layer != null)
                return layer;

            Transform grid = anySlot.parent;
            if (grid == null || grid.parent == null)
                return null;

            var go = new GameObject("AuraFlowLayer", typeof(RectTransform), typeof(LayoutElement));
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            layer = (RectTransform)go.transform;
            layer.SetParent(grid.parent, false);
            layer.SetSiblingIndex(grid.GetSiblingIndex() + 1);
            layer.anchorMin = new Vector2(0.5f, 0.5f);
            layer.anchorMax = new Vector2(0.5f, 0.5f);
            layer.sizeDelta = Vector2.zero;

            // 층이 새로 생겼으면 옛 입자는 버린다(옛 층과 함께 파괴됐다).
            live.Clear();
            pool.Clear();
            return layer;
        }

        private static Vector2 CenterIn(RectTransform host, RectTransform slotRect, out float cellSize)
        {
            Vector3 center = host.InverseTransformPoint(slotRect.TransformPoint(slotRect.rect.center));
            float scale = host.lossyScale.x != 0f ? slotRect.lossyScale.x / host.lossyScale.x : 1f;
            cellSize = slotRect.rect.width * scale;
            return new Vector2(center.x, center.y);
        }
    }
}
