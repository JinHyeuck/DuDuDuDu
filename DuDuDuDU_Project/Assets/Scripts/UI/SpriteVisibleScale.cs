using System.Collections.Generic;
using UnityEngine;

namespace OJ.UI
{
    /// <summary>
    /// 스프라이트 둘레 투명 여백만큼 크기를 키우는 배율. 재화 아이콘은 그림마다 여백이 달라서 같은 칸 크기로 그리면
    /// 어떤 것(열쇠·골드)은 반 크기로 보인다(2026-12-01 사용자: 핀볼 보상 아이콘이 너무 작다).
    ///
    /// 여백은 스프라이트 메시(<see cref="Sprite.vertices"/>)의 외곽으로 잰다 — 메시 타입이 Tight 면 그림에 딱 붙는다.
    /// 텍스처를 읽을 수 있을 필요가 없다. Full Rect 메시면 여백을 못 재고 1 이 나온다.
    /// </summary>
    public static class SpriteVisibleScale
    {
        private static readonly Dictionary<Sprite, float> Cache = new Dictionary<Sprite, float>();

        /// <summary>보이는 부분이 칸을 채우도록 곱할 배율. 1 이상, <paramref name="max"/> 이하.</summary>
        public static float Of(Sprite sprite, float max = 2.2f)
        {
            if (sprite == null)
                return 1f;

            if (!Cache.TryGetValue(sprite, out float scale))
            {
                scale = Measure(sprite);
                Cache[sprite] = scale;
            }

            return Mathf.Min(scale, max);
        }

        private static float Measure(Sprite sprite)
        {
            Vector2[] vertices = sprite.vertices;
            if (vertices == null || vertices.Length == 0 || sprite.pixelsPerUnit <= 0f)
                return 1f;

            Vector2 min = vertices[0];
            Vector2 max = vertices[0];
            for (int i = 1; i < vertices.Length; i++)
            {
                min = Vector2.Min(min, vertices[i]);
                max = Vector2.Max(max, vertices[i]);
            }

            Vector2 visible = max - min;
            Vector2 full = sprite.rect.size / sprite.pixelsPerUnit;
            float visibleSide = Mathf.Max(visible.x, visible.y);
            float fullSide = Mathf.Max(full.x, full.y);
            return visibleSide > 0.0001f ? Mathf.Max(1f, fullSide / visibleSide) : 1f;
        }
    }
}
