using UnityEngine;

namespace OJ.Dice
{
    /// <summary>
    /// 가장자리가 부드럽게 사라지는 둥근 "뭉게" 점. 자리 효과 입자(<see cref="BoardAuraFlow"/>)와
    /// 레어·킹 탄환 불꽃(<c>BulletFx</c>)이 함께 쓴다(2026-12-01 사용자 요청: 네모 말고 뭉게뭉게).
    ///
    /// 그림 파일 없이 한 번 만들어 둔다. 중심이 약간 치우친 두 원을 겹쳐, 완전한 원보다 구름 덩어리처럼 보인다.
    /// 쓰는 쪽이 각도를 무작위로 돌리면 같은 모양이 반복돼 보이지 않는다.
    /// </summary>
    public static class SoftPuffSprite
    {
        private static Sprite sprite;

        public static Sprite Get()
        {
            if (sprite != null)
                return sprite;

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "SoftPuff";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            var pixels = new Color32[size * size];
            Vector2 a = new Vector2(size * 0.46f, size * 0.5f);
            Vector2 b = new Vector2(size * 0.58f, size * 0.56f);
            float radiusA = size * 0.42f;
            float radiusB = size * 0.3f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float fa = 1f - Mathf.Clamp01(Vector2.Distance(p, a) / radiusA);
                    float fb = 1f - Mathf.Clamp01(Vector2.Distance(p, b) / radiusB);
                    float alpha = Mathf.Clamp01(fa * fa * (3f - 2f * fa) + 0.6f * fb * fb);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = "SoftPuff";
            return sprite;
        }
    }
}
