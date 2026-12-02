using NUnit.Framework;
using OJ.Core;

namespace OJ.Core.Tests
{
    /// <summary>다이스 수에 따른 발사 간격. 2개까지는 기본(0.5초), 3개부터 0.5/개수.</summary>
    public sealed class FireIntervalRulesTests
    {
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void UpToTwoDiceKeepTheBaseInterval(int count)
        {
            Assert.That(FireIntervalRules.Interval(0.5f, count), Is.EqualTo(0.5f));
        }

        [TestCase(3)]
        [TestCase(4)]
        [TestCase(8)]
        public void FromThreeDiceTheIntervalIsBaseDividedByCount(int count)
        {
            Assert.That(FireIntervalRules.Interval(0.5f, count), Is.EqualTo(0.5f / count).Within(1e-6f));
        }

        [Test]
        public void MoreDiceNeverSlowTheShots()
        {
            float previous = float.MaxValue;
            for (int count = 0; count <= 15; count++)
            {
                float interval = FireIntervalRules.Interval(0.5f, count);
                Assert.That(interval, Is.LessThanOrEqualTo(previous));
                previous = interval;
            }
        }

        [Test]
        public void NonPositiveBaseGivesZero()
        {
            Assert.That(FireIntervalRules.Interval(0f, 5), Is.EqualTo(0f));
        }

        [Test]
        public void BossContactDamageIsTwenty()
        {
            Assert.That(WallLeakFormula.BossContactDamagePerSecond, Is.EqualTo(20));
        }
    }
}
