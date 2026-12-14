using NUnit.Framework;

namespace OJ.Core.Tests
{
    /// <summary>
    /// 카피 선택상자의 게이지. 꽉 차는 값은 다음 승급 요구 레벨(5/15/30)까지 드는 카피 합이다.
    /// </summary>
    public class DiceCopyGaugeRulesTests
    {
        private const int MaxLevel = 30;

        [Test]
        public void FreshDiceAimsAtLevelFive()
        {
            Assert.AreEqual(5, DiceCopyGaugeRules.NextPromotionLevel(1, 0, 3, MaxLevel));
            Assert.AreEqual(12, DiceCopyGaugeRules.CopiesToLevel(1, 5)); // 1+2+4+5
        }

        [Test]
        public void ReachedLevelSkipsToNextRequirement()
        {
            // Lv5 에 닿았지만 아직 1단계를 안 했어도 게이지는 다음 요구 레벨(15)을 본다 — Lv5 는 이미 모였다.
            Assert.AreEqual(15, DiceCopyGaugeRules.NextPromotionLevel(5, 0, 3, MaxLevel));
            Assert.AreEqual(15, DiceCopyGaugeRules.NextPromotionLevel(9, 1, 3, MaxLevel));
            Assert.AreEqual(87 - 12, DiceCopyGaugeRules.CopiesToLevel(5, 15));
        }

        [Test]
        public void LastTierAimsAtThirty()
        {
            Assert.AreEqual(30, DiceCopyGaugeRules.NextPromotionLevel(15, 2, 3, MaxLevel));
            Assert.AreEqual(267 - 87, DiceCopyGaugeRules.CopiesToLevel(15, 30));
        }

        [Test]
        public void NoPromotionLeftAimsAtMaxLevel()
        {
            Assert.AreEqual(MaxLevel, DiceCopyGaugeRules.NextPromotionLevel(20, 3, 3, MaxLevel));
            // 기본 다이스(최대 1단계)가 Lv5 를 넘으면 남은 승급이 없다.
            Assert.AreEqual(MaxLevel, DiceCopyGaugeRules.NextPromotionLevel(7, 0, 1, MaxLevel));
            Assert.AreEqual(0, DiceCopyGaugeRules.CopiesToLevel(MaxLevel, MaxLevel));
        }

        [Test]
        public void FillSplitsOwnedAndPreviewAndClamps()
        {
            DiceCopyGaugeRules.Fill(3, 3, 12, out float owned, out float added);
            Assert.AreEqual(0.25f, owned, 1e-5f);
            Assert.AreEqual(0.25f, added, 1e-5f);

            DiceCopyGaugeRules.Fill(10, 10, 12, out owned, out added);
            Assert.AreEqual(10f / 12f, owned, 1e-5f);
            Assert.AreEqual(1f, owned + added, 1e-5f);

            DiceCopyGaugeRules.Fill(5, 0, 0, out owned, out added);
            Assert.AreEqual(1f, owned, 1e-5f);
            Assert.AreEqual(0f, added, 1e-5f);
        }
    }
}
