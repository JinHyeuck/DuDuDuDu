using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using OJ;
using OJ.Bag;
using OJ.Core;
using OJ.Dice;
using OJ.Point;
using OJ.Shop;
using OJ.Stage;
using OJ.Tower;

namespace OJ.Game.Tests
{
    /// <summary>
    /// 재화 설명 창의 획득처 표가 <b>실제 보상 데이터와 갈라지지 않게</b> 잠근다. 보상 에셋(YAML)과 지급 코드를 직접 읽는다.
    /// </summary>
    public sealed class ItemGuideRulesTests
    {
        private static string AssetText(string name)
        {
            for (DirectoryInfo dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir != null; dir = dir.Parent)
            {
                foreach (string root in new[] { dir.FullName, Path.Combine(dir.FullName, "DuDuDuDU_Project") })
                {
                    string path = Path.Combine(root, "Assets", "ScriptableObject", name + ".asset");
                    if (File.Exists(path))
                        return File.ReadAllText(path);
                }
            }

            Assert.Ignore(name + ".asset 을 찾지 못했다.");
            return null;
        }

        private static IEnumerable<PointType> TypesIn(string asset)
        {
            return Regex.Matches(AssetText(asset), @"\bpointType: (\d+)").Cast<Match>()
                .Select(m => (PointType)int.Parse(m.Groups[1].Value));
        }

        /// <summary>표지는 받을 때 풀리는 것들로 편다. 표에는 표지도 그대로 있어야 한다.</summary>
        private static HashSet<PointType> Expand(IEnumerable<PointType> types)
        {
            var result = new HashSet<PointType>();
            foreach (PointType type in types)
            {
                result.Add(type);
                foreach (PointType candidate in DiceCopyRewards.Candidates(type))
                    result.Add(candidate);
                if (type == PointType.OpenEventCurrency)
                    result.UnionWith(new[] { PointType.EventCurrency1, PointType.EventCurrency2, PointType.EventCurrency3 });
            }

            return result;
        }

        private static void AssertGives(ItemPlace place, IEnumerable<PointType> granted)
        {
            HashSet<PointType> expected = Expand(granted);
            Assert.IsNotEmpty(expected, place + " 의 보상을 하나도 못 읽었다");

            foreach (PointType type in Enum.GetValues(typeof(PointType)))
            {
                // 표지끼리는 한쪽만 데이터에 있을 수 있다(예: RandomRareCopy). 푼 것으로 충분히 견준다.
                if (type == PointType.Max || DiceCopyRewards.IsRandom(type) || type == PointType.OpenEventCurrency)
                    continue;

                Assert.AreEqual(expected.Contains(type), ItemGuideRules.Sources(type).Contains(place),
                    place + " 와 " + type + ": 실제 보상과 ItemGuideRules.Sources 가 다르다");
            }
        }

        [Test]
        public void Sources_MatchRewardAssets()
        {
            AssertGives(ItemPlace.StageReward, TypesIn("StageRewardDatabase"));
            AssertGives(ItemPlace.SeasonPass, TypesIn("SeasonPassDatabase"));
            AssertGives(ItemPlace.Quest, TypesIn("DailyMissionDatabase").Concat(TypesIn("AchievementDatabase")));
            AssertGives(ItemPlace.Pinball, TypesIn("PinballRewardDatabase").Concat(TypesIn("BonusDiceDatabase")));

            // 젬은 데이터에 재화 종류로 적히지 않는다(유료젬 판매·무료젬 교환).
            AssertGives(ItemPlace.Shop, TypesIn("ShopDatabase").Concat(new[] { PointType.PaidGem, PointType.FreeGem }));
        }

        [Test]
        public void Sources_MatchRewardCode()
        {
            var auto = new HashSet<PointType>();
            for (int seed = 0; seed < 40; seed++)
                auto.UnionWith(StageRewardCalculator.BuildAutoBattleRewards(5, 24d, seed).Select(r => r.PointType));

            AssertGives(ItemPlace.IdleReward, auto);
            AssertGives(ItemPlace.Stage, auto);
            AssertGives(ItemPlace.Sweep, auto);

            AssertGives(ItemPlace.Tower, Enumerable.Range(1, 60)
                .SelectMany(floor => TowerRunManager.BuildClearRewards(floor, true)).Select(r => r.PointType));

            AssertGives(ItemPlace.SpecialSevenDays, new ShopDatabase.SpecialSevenDaysOffer().days
                .SelectMany(day => day.rewards).Select(r => r.pointType));

            var bundle = new OJ.EventMinigame.EventBundle(1, 1, 1, 1, 1, 1, 1, 1);
            AssertGives(ItemPlace.EventMinigame, bundle.ToRewards(1).Select(r => r.PointType));
        }

        /// <summary>가방에 보이거나 보상으로 받는 재화는 획득처가 있어야 한다. 소비처가 빈 것은 열쇠 둘뿐이다.</summary>
        [Test]
        public void EveryLiveCurrency_HasGuide()
        {
            foreach (PointType type in Enum.GetValues(typeof(PointType)))
            {
                if (type == PointType.Max || type == PointType.MythicStone || type == PointType.RareStone)
                    continue;

                Assert.IsNotEmpty(ItemGuideRules.Sources(type), type + " 의 획득처가 없다");

                bool key = type == PointType.NormalGemTicket || type == PointType.PremiumGemTicket;
                Assert.AreEqual(key, ItemGuideRules.Uses(type).Count == 0, type + " 의 소비처");
            }
        }

        [Test]
        public void PlaceNames_MatchUnlockTable()
        {
            List<ContentUnlockDefinition> table = ContentUnlockRules.BuildDefaults();
            foreach (ItemPlace place in Enum.GetValues(typeof(ItemPlace)))
            {
                if (ItemGuideRules.TryGetContent(place, out ContentId id))
                    Assert.AreEqual(table.First(d => d.contentId == id).displayName, ItemGuideRules.Name(place));
                else
                    Assert.IsTrue(place == ItemPlace.Stage || place == ItemPlace.Synergy, place + " 의 해금 컨텐츠가 없다");
            }
        }

        [Test]
        public void ConditionText_SaysTheFastestWay()
        {
            List<ContentUnlockDefinition> table = ContentUnlockRules.BuildDefaults();
            string Of(ContentId id) => ContentUnlockRules.ConditionText(table.First(d => d.contentId == id));

            Assert.AreEqual("4스테이지를 클리어하면 열려요.", Of(ContentId.Sweep));
            Assert.AreEqual("2스테이지 10웨이브를 클리어하면 열려요.", Of(ContentId.Equipment));
            Assert.AreEqual("첫 전투를 마치면 열려요.", Of(ContentId.StageReward));
            Assert.AreEqual("다이스 하나가 Lv5가 되면 열려요.", Of(ContentId.Promotion));
        }

        // ── 레어 다이스 전체 화면 ─────────────────────────────

        [Test]
        public void Reveal_OncePerRareKind_InOrder_Merged()
        {
            var rewards = new[]
            {
                new PointRewardEntry(PointType.Gold, 100),
                new PointRewardEntry(PointType.KingFireCopy, 1),
                new PointRewardEntry(PointType.FireScroll, 5),
                new PointRewardEntry(PointType.StunCopy, 2),
                new PointRewardEntry(PointType.KingFireCopy, 3),
                new PointRewardEntry(PointType.RandomRareKingCopy, 1),
                new PointRewardEntry(PointType.WindCopy, 0),
            };

            List<PointRewardEntry> shown = RareDiceRevealRules.Collect(rewards);

            Assert.AreEqual(2, shown.Count, "일반 다이스·재화·안 풀린 표지·0장은 뺀다");
            Assert.AreEqual(PointType.KingFireCopy, shown[0].PointType);
            Assert.AreEqual(4, shown[0].Amount);
            Assert.AreEqual(PointType.StunCopy, shown[1].PointType);
        }

        [Test]
        public void Reveal_NewDice_ButNotRefunded()
        {
            var dice = new[]
            {
                DiceRewardView.NewlyOwned(DiceType.KingIce),
                DiceRewardView.Refunded(DiceType.KingFire, PointType.KingFireCopy, 1),
            };

            List<PointRewardEntry> shown = RareDiceRevealRules.Collect(null, dice);
            Assert.AreEqual(1, shown.Count);
            Assert.AreEqual(PointType.KingIceCopy, shown[0].PointType);
            Assert.IsEmpty(RareDiceRevealRules.Collect(null));
        }
    }
}
