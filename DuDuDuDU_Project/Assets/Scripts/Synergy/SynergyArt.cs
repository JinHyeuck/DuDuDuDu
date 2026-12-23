using OJ.Core;
using UnityEngine;

namespace OJ.Synergy
{
    /// <summary>계열을 나타내는 그림. 시너지 화면과 로비 입구가 같은 그림을 쓴다(사용자 확정 2026-12-23).</summary>
    public static class SynergyArt
    {
        public const string UnifiedPath = "Art/Synergy/Icon_Synergy_Unified";

        /// <summary>계열 그림의 원본 캔버스 한 변(px). 네 장 모두 같다.</summary>
        private const float CanvasPixels = 64f;

        public static Sprite Icon(SynergyCategory category) => Resources.Load<Sprite>(PathOf(category));

        /// <summary>
        /// 그림의 <b>보이는 부분</b>이 <paramref name="visible"/> 크기가 되는 사각형 한 변.
        /// 원본마다 투명 여백이 달라 같은 사각형에 넣으면 번개만 유난히 작다.
        /// </summary>
        public static float RectSize(SynergyCategory category, float visible) => visible * CanvasPixels / ContentPixels(category);

        private static string PathOf(SynergyCategory category)
        {
            switch (category)
            {
                case SynergyCategory.Dice: return "Art/Gem/Gem_SelectTicket";
                case SynergyCategory.Combat: return "Art/Main/Icon_Battle";
                case SynergyCategory.Action: return "Art/Gem/Gem_Thunder";
                default: return UnifiedPath;
            }
        }

        private static float ContentPixels(SynergyCategory category)
        {
            switch (category)
            {
                case SynergyCategory.Dice: return 41f;
                case SynergyCategory.Combat: return 31f;
                case SynergyCategory.Action: return 28f;
                default: return 37f;
            }
        }
    }
}
