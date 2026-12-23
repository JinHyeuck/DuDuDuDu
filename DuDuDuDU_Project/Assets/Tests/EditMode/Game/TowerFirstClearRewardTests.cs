using System.Linq;
using NUnit.Framework;
using OJ;
using OJ.Core;
using OJ.Tower;

namespace OJ.Game.Tests
{
    /// <summary>탑 1층은 다이스를 주지 않고(2026-12-23), 구간 마지막 층이 레어 10종 무작위를 준다.</summary>
    public sealed class TowerFirstClearRewardTests
    {
        [Test]
        public void FirstFloorGivesNoDice()
        {
            var rewards = TowerRunManager.BuildClearRewards(1, firstClear: true);

            Assert.IsTrue(rewards.Any(r => r.PointType == PointType.Gold));
            Assert.IsFalse(rewards.Any(r => r.PointType == PointType.KingThunderCopy || r.PointType == PointType.RandomRareKingCopy));
        }

        [Test]
        public void FirstFloorRepeatGivesNothing()
        {
            Assert.AreEqual(0, TowerRunManager.BuildClearRewards(1, firstClear: false).Count);
        }

        [Test]
        public void BandLastFloorGivesRandomRareDice()
        {
            var rewards = TowerRunManager.BuildClearRewards(5, firstClear: true);
            Assert.AreEqual(1, rewards.Single(r => r.PointType == PointType.RandomRareKingCopy).Amount);
        }
    }
}
