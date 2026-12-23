using NUnit.Framework;
using OJ.Synergy;

namespace OJ.Game.Tests
{
    /// <summary>시너지 줄의 강조 규칙. 지속 시간은 세기가 아니라서 칠하지 않는다.</summary>
    public sealed class SynergyTextTests
    {
        private static string Gold(string value) => "<color=" + SynergyText.EmphasisColor + ">" + value + "</color>";

        [Test]
        public void 수치와_단위를_금색으로_칠한다()
        {
            StringAssert.Contains(Gold("11회"), SynergyText.Emphasize("노멀 속성 다이스 11회 공격 시"));
            StringAssert.Contains(Gold("1200%"), SynergyText.Emphasize("맨 앞 적에게 공격력의 1200% 피해"));
        }

        [Test]
        public void 지속_시간은_칠하지_않는다()
        {
            string text = SynergyText.Emphasize("18초간 보스 대미지 25% 증가(5회 중첩)");

            StringAssert.Contains("<nobr>18초간</nobr>", text);
            StringAssert.Contains(Gold("25%"), text);
            StringAssert.Contains("증가(" + Gold("5회"), text);
        }

        [Test]
        public void 빈_문구는_빈_문자열이다()
        {
            Assert.AreEqual(string.Empty, SynergyText.Emphasize(null));
        }
    }
}
