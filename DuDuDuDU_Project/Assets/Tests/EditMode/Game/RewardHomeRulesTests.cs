using System;
using NUnit.Framework;
using OJ;
using OJ.Hunting;

namespace OJ.Game.Tests
{
    /// <summary>받은 것이 날아갈 곳(<see cref="RewardHomeRules"/>).</summary>
    public sealed class RewardHomeRulesTests
    {
        /// <summary>새 재화를 만들고 목적지를 안 정하면 결과창에서 그것만 날지 않는다. 여기서 잡는다.</summary>
        [Test]
        public void EveryPointTypeHasAHome()
        {
            foreach (PointType type in (PointType[])Enum.GetValues(typeof(PointType)))
            {
                if (type == PointType.Max)
                    continue;

                Assert.AreNotEqual(RewardHome.None, RewardHomeRules.Of(type), type + " 의 목적지가 없다.");
            }
        }

        [TestCase(PointType.Gold, RewardHome.HudGold)]
        [TestCase(PointType.PaidGem, RewardHome.HudGem)]
        [TestCase(PointType.FreeGem, RewardHome.HudGem)]
        [TestCase(PointType.Stamina, RewardHome.HudStamina)]
        [TestCase(PointType.FireScroll, RewardHome.Dice)]
        [TestCase(PointType.KingThunderCopy, RewardHome.Dice)]
        [TestCase(PointType.RandomRareCopy, RewardHome.Dice)]
        [TestCase(PointType.NormalGemTicket, RewardHome.Equipment)]
        [TestCase(PointType.RelicTicket, RewardHome.Relic)]
        [TestCase(PointType.PinballTicket, RewardHome.Pinball)]
        [TestCase(PointType.SynergyTicket, RewardHome.Synergy)]
        [TestCase(PointType.OpenEventCurrency, RewardHome.EventMinigame)]
        public void GoesWhereItIsSpent(PointType type, RewardHome expected)
        {
            Assert.AreEqual(expected, RewardHomeRules.Of(type));
        }

        [Test]
        public void HudHomesNameTheirHudCurrency()
        {
            Assert.IsTrue(RewardHomeRules.TryGetHudPoint(RewardHome.HudGem, out PointType gem));
            Assert.AreEqual(PointType.FreeGem, gem);
            Assert.IsFalse(RewardHomeRules.TryGetHudPoint(RewardHome.Dice, out _));
        }
    }
}
