using NUnit.Framework;
using OJ;
using OJ.Point;

namespace OJ.Game.Tests
{
    /// <summary>카피 재화 → 다이스 역매핑. 카피 아이콘이 다이스 그림을 쓰는 근거다.</summary>
    public sealed class CopyDiceMappingTests
    {
        [Test]
        public void EveryDiceCopyMapsBackToItsDice()
        {
            foreach (DiceType dice in System.Enum.GetValues(typeof(DiceType)))
            {
                if (dice == DiceType.Max)
                    continue;

                Assert.IsTrue(PointRewardUtility.TryGetCopyDice(PointManager.ToScrollType(dice), out DiceType back), dice.ToString());
                Assert.AreEqual(dice, back);
            }
        }

        [Test]
        public void NonCopiesAndRandomMarkersAreNotCopies()
        {
            Assert.IsFalse(PointRewardUtility.TryGetCopyDice(PointType.Gold, out _));
            Assert.IsFalse(PointRewardUtility.TryGetCopyDice(PointType.SelectTicket, out _));
            Assert.IsFalse(PointRewardUtility.TryGetCopyDice(PointType.RandomRareKingCopy, out _));
        }
    }
}
