using System.Collections.Generic;
using NUnit.Framework;
using OJ.EventMinigame;

namespace OJ.Game.Tests
{
    /// <summary>보물찾기 규칙: 판 생성, 칸 파기, 스테이지·열쇠·상자, 보상 가치.</summary>
    public sealed class TreasureHuntRulesTests
    {
        private static int ShapeSize(int shape)
        {
            return TreasureHuntRules.ShapeSilhouette(shape).Length / 2;
        }

        [Test]
        public void 모양마다_방향과_칸_수가_맞다()
        {
            // 1×1 / 2×1 / 2×2 / 3×1 / 3×2 / 3×3.
            int[] expectedCells = { 1, 2, 4, 3, 6, 9 };

            for (int shape = 0; shape < TreasureHuntRules.ShapeCount; shape++)
                Assert.AreEqual(expectedCells[shape], ShapeSize(shape), "shape " + shape);
        }

        [TestCase(3, 1, false, 3, 1)]
        [TestCase(1, 3, true, 3, 1)]
        [TestCase(3, 2, false, 3, 2)]
        [TestCase(2, 3, true, 3, 2)]
        [TestCase(2, 2, false, 2, 2)]
        [TestCase(1, 1, false, 1, 1)]
        public void 세로로_놓인_보물은_가로_그림을_90도_돌려_쓴다(int w, int h, bool rotated, int pictureW, int pictureH)
        {
            bool result = TreasureHuntRules.IsPictureRotated(w, h, out int pw, out int ph);
            Assert.That(result, Is.EqualTo(rotated));
            Assert.That(pw, Is.EqualTo(pictureW));
            Assert.That(ph, Is.EqualTo(pictureH));
        }

        [Test]
        public void 보물은_모두_빈틈없는_직사각형이고_모양_크기와_같다()
        {
            int[][] sizes = { new[] { 1, 1 }, new[] { 2, 1 }, new[] { 2, 2 }, new[] { 3, 1 }, new[] { 3, 2 }, new[] { 3, 3 } };

            for (int tier = 1; tier <= TreasureHuntRules.Tiers.Length; tier++)
            {
                TreasureTier data = TreasureHuntRules.Tiers[tier - 1];

                for (int seed = 0; seed < 40; seed++)
                {
                    TreasureBoard board = TreasureHuntRules.Generate(tier, seed);

                    for (int t = 0; t < board.TreasureCount; t++)
                    {
                        TreasureHuntRules.TreasureRect(board, t, out int x, out int y, out int w, out int h);

                        // 틀 안의 칸이 전부 이 보물 칸이어야 한 장의 그림으로 이어진다.
                        Assert.AreEqual(w * h, board.CellCount(t), "tier " + tier + " seed " + seed + " treasure " + t);

                        int[] size = sizes[data.Shapes[t]];
                        bool sameOrSwapped = (w == size[0] && h == size[1]) || (w == size[1] && h == size[0]);
                        Assert.IsTrue(sameOrSwapped, "tier " + tier + " seed " + seed + " treasure " + t);

                        for (int cx = x; cx < x + w; cx++)
                        {
                            for (int cy = y; cy < y + h; cy++)
                                Assert.AreEqual(t, board.Owner[cy * board.Width + cx]);
                        }
                    }
                }
            }
        }

        [Test]
        public void 모든_단계와_여러_시드에서_보물이_겹치지_않고_칸_수가_맞다()
        {
            for (int tier = 1; tier <= TreasureHuntRules.Tiers.Length; tier++)
            {
                TreasureTier data = TreasureHuntRules.Tiers[tier - 1];

                for (int seed = 0; seed < 60; seed++)
                {
                    TreasureBoard board = TreasureHuntRules.Generate(tier, seed);

                    Assert.AreEqual(data.Width, board.Width);
                    Assert.AreEqual(data.Height, board.Height);
                    Assert.AreEqual(data.Shapes.Length, board.TreasureCount);

                    for (int t = 0; t < board.TreasureCount; t++)
                        Assert.AreEqual(ShapeSize(data.Shapes[t]), board.CellCount(t), "tier " + tier + " seed " + seed + " treasure " + t);

                    int occupied = 0;
                    foreach (int owner in board.Owner)
                    {
                        if (owner >= 0)
                            occupied++;
                    }

                    int expectedTotal = 0;
                    foreach (int shape in data.Shapes)
                        expectedTotal += ShapeSize(shape);

                    Assert.AreEqual(expectedTotal, occupied, "tier " + tier + " seed " + seed);
                }
            }
        }

        [Test]
        public void 같은_시드는_같은_판이고_시드가_다르면_판이_달라진다()
        {
            TreasureBoard a = TreasureHuntRules.Generate(3, 1234);
            TreasureBoard b = TreasureHuntRules.Generate(3, 1234);
            CollectionAssert.AreEqual(a.Owner, b.Owner);

            bool anyDifferent = false;
            for (int seed = 1; seed <= 10; seed++)
            {
                TreasureBoard other = TreasureHuntRules.Generate(3, 1234 + seed);
                if (!System.Linq.Enumerable.SequenceEqual(a.Owner, other.Owner))
                    anyDifferent = true;
            }

            Assert.IsTrue(anyDifferent);
        }

        [Test]
        public void 범위_밖_단계는_가장_가까운_단계로_가둔다()
        {
            Assert.AreEqual(TreasureHuntRules.Generate(1, 7).Width, TreasureHuntRules.Generate(0, 7).Width);
            Assert.AreEqual(TreasureHuntRules.Generate(8, 7).Width, TreasureHuntRules.Generate(99, 7).Width);
        }

        [Test]
        public void 빈칸을_파면_보물도_클리어도_없다()
        {
            TreasureBoard board = TreasureHuntRules.Generate(1, 1);
            bool[] revealed = new bool[board.Width * board.Height];

            for (int i = 0; i < board.Owner.Length; i++)
            {
                if (board.Owner[i] >= 0)
                    continue;

                DigResult result = TreasureHuntRules.Dig(board, revealed, i % board.Width, i / board.Width);
                Assert.IsTrue(result.Valid);
                Assert.IsFalse(result.IsHit);
                Assert.AreEqual(-1, result.Treasure);
                Assert.IsFalse(result.StageCleared);
            }
        }

        [Test]
        public void 이미_판_칸과_범위_밖은_아무_일도_없다()
        {
            TreasureBoard board = TreasureHuntRules.Generate(1, 1);
            bool[] revealed = new bool[board.Width * board.Height];

            Assert.IsTrue(TreasureHuntRules.Dig(board, revealed, 0, 0).Valid);
            Assert.IsFalse(TreasureHuntRules.Dig(board, revealed, 0, 0).Valid);
            Assert.IsFalse(TreasureHuntRules.Dig(board, revealed, -1, 0).Valid);
            Assert.IsFalse(TreasureHuntRules.Dig(board, revealed, 0, board.Height).Valid);
            Assert.IsFalse(TreasureHuntRules.Dig(null, revealed, 0, 0).Valid);
            Assert.IsFalse(TreasureHuntRules.Dig(board, new bool[3], 0, 0).Valid);
            Assert.IsFalse(TreasureHuntRules.Dig(board, null, 0, 0).Valid);
        }

        [Test]
        public void 보물을_다_찾는_마지막_칸에서만_스테이지가_클리어된다()
        {
            TreasureBoard board = TreasureHuntRules.Generate(2, 99);
            bool[] revealed = new bool[board.Width * board.Height];

            var treasureCells = new List<int>();
            for (int i = 0; i < board.Owner.Length; i++)
            {
                if (board.Owner[i] >= 0)
                    treasureCells.Add(i);
            }

            for (int n = 0; n < treasureCells.Count; n++)
            {
                int cell = treasureCells[n];
                DigResult result = TreasureHuntRules.Dig(board, revealed, cell % board.Width, cell / board.Width);

                Assert.IsTrue(result.Valid);
                Assert.IsTrue(result.IsHit);
                Assert.AreEqual(n == treasureCells.Count - 1, result.StageCleared, "n " + n);
            }

            Assert.IsTrue(TreasureHuntRules.AllFound(board, revealed));
        }

        [Test]
        public void 보물_하나를_다_드러내면_그_보물만_완료다()
        {
            TreasureBoard board = TreasureHuntRules.Generate(2, 5);
            bool[] revealed = new bool[board.Width * board.Height];

            int dug = 0;
            DigResult last = default(DigResult);
            for (int i = 0; i < board.Owner.Length; i++)
            {
                if (board.Owner[i] != 0)
                    continue;

                last = TreasureHuntRules.Dig(board, revealed, i % board.Width, i / board.Width);
                dug++;
                if (dug < board.CellCount(0))
                    Assert.IsFalse(last.TreasureCompleted);
            }

            Assert.IsTrue(last.TreasureCompleted);
            Assert.IsFalse(last.StageCleared);
            Assert.IsTrue(TreasureHuntRules.IsTreasureFound(board, revealed, 0));
            Assert.IsFalse(TreasureHuntRules.IsTreasureFound(board, revealed, 1));
        }

        [Test]
        public void 남은_보물_목록은_찾은_보물을_뺀다()
        {
            TreasureBoard board = TreasureHuntRules.Generate(2, 5);
            bool[] revealed = new bool[board.Width * board.Height];

            Assert.AreEqual(board.TreasureCount, TreasureHuntRules.RemainingShapes(board, revealed).Count);

            for (int i = 0; i < board.Owner.Length; i++)
            {
                if (board.Owner[i] == 0)
                    TreasureHuntRules.Dig(board, revealed, i % board.Width, i / board.Width);
            }

            var expected = new List<int>(board.TreasureShapes);
            expected.RemoveAt(0);

            List<int> remaining = TreasureHuntRules.RemainingShapes(board, revealed);
            CollectionAssert.AreEquivalent(expected, remaining);
        }

        [Test]
        public void 단계는_3판마다_오르고_8단계에서_멈춘다()
        {
            Assert.AreEqual(1, TreasureHuntRules.TierOfStage(0));
            Assert.AreEqual(1, TreasureHuntRules.TierOfStage(1));
            Assert.AreEqual(1, TreasureHuntRules.TierOfStage(3));
            Assert.AreEqual(2, TreasureHuntRules.TierOfStage(4));
            Assert.AreEqual(4, TreasureHuntRules.TierOfStage(12));
            Assert.AreEqual(8, TreasureHuntRules.TierOfStage(500));
        }

        [Test]
        public void 판_번호는_상자_순번과_페이즈로_정해진다()
        {
            Assert.AreEqual(1, TreasureHuntRules.StageOf(0, 0));
            Assert.AreEqual(3, TreasureHuntRules.StageOf(0, 2));
            Assert.AreEqual(4, TreasureHuntRules.StageOf(1, 0));
            Assert.AreEqual(12, TreasureHuntRules.StageOf(3, 2));

            // 범위 밖은 가장 가까운 칸으로 가둔다.
            Assert.AreEqual(1, TreasureHuntRules.StageOf(-1, -1));
            Assert.AreEqual(12, TreasureHuntRules.StageOf(9, 9));
        }

        [Test]
        public void 곡괭이_비용은_1라운드에_1_1_2_2이고_2라운드부터_2배다()
        {
            Assert.AreEqual(1, TreasureHuntRules.DigCost(1, 1));
            Assert.AreEqual(1, TreasureHuntRules.DigCost(6, 1));
            Assert.AreEqual(2, TreasureHuntRules.DigCost(7, 1));
            Assert.AreEqual(2, TreasureHuntRules.DigCost(12, 1));

            Assert.AreEqual(2, TreasureHuntRules.DigCost(1, 2));
            Assert.AreEqual(4, TreasureHuntRules.DigCost(12, 2));
            Assert.AreEqual(4, TreasureHuntRules.DigCost(12, 5));
        }

        [Test]
        public void 라운드_기대_곡괭이는_1라운드_약_365개_2라운드부터_2배다()
        {
            Assert.AreEqual(3648L, TreasureHuntRules.RoundPicksTenths(1));
            Assert.AreEqual(7296L, TreasureHuntRules.RoundPicksTenths(2));
            Assert.AreEqual(7296L, TreasureHuntRules.RoundPicksTenths(3));
        }

        [Test]
        public void 페이즈_보상에는_카피와_시너지와_최고급이_없다()
        {
            for (int stage = 1; stage <= TreasureHuntRules.StagesPerRound; stage++)
            {
                EventBundle reward = TreasureHuntRules.PhaseReward(stage);

                Assert.Greater(reward.ValueDeci, 0L, "stage " + stage);
                Assert.AreEqual(0, reward.BasicCopies, "stage " + stage);
                Assert.AreEqual(0, reward.RareKingCopies, "stage " + stage);
                Assert.AreEqual(0, reward.SynergyTickets, "stage " + stage);
                Assert.AreEqual(0, reward.PremiumGemTickets, "stage " + stage);
            }
        }

        [Test]
        public void 네_상자는_가치가_같고_구성이_다르다()
        {
            EventBundle pinball = TreasureHuntRules.BoxReward(0);
            EventBundle gold = TreasureHuntRules.BoxReward(1);
            EventBundle gem = TreasureHuntRules.BoxReward(2);
            EventBundle copy = TreasureHuntRules.BoxReward(3);

            for (int box = 1; box < TreasureHuntRules.BoxCount; box++)
                Assert.That(TreasureHuntRules.BoxReward(box).ValueDeci, Is.EqualTo(pinball.ValueDeci).Within(20L), "box " + box);

            Assert.Greater(pinball.PinballShots, gold.PinballShots);
            Assert.Greater(gold.Gold, pinball.Gold);
            Assert.Greater(gem.NormalGemTickets, 0);
            Assert.Greater(copy.BasicCopies, 0);

            // 레어·킹 카피와 최고급 뽑기권은 최종 상자에만 있다.
            for (int box = 0; box < TreasureHuntRules.BoxCount; box++)
            {
                Assert.AreEqual(0, TreasureHuntRules.BoxReward(box).RareKingCopies, "box " + box);
                Assert.AreEqual(0, TreasureHuntRules.BoxReward(box).PremiumGemTickets, "box " + box);
            }
        }

        [Test]
        public void 최종_상자에는_카피와_최고급_뽑기권이_들어_있다()
        {
            EventBundle final = TreasureHuntRules.FinalReward(1);

            Assert.Greater(final.PremiumGemTickets, 0);
            Assert.Greater(final.BasicCopies, 0);
            Assert.Greater(final.RareKingCopies, 0);
        }

        [Test]
        public void 최종_상자는_2라운드부터_2_2배다()
        {
            long first = TreasureHuntRules.FinalReward(1).ValueDeci;

            Assert.That(TreasureHuntRules.FinalReward(2).ValueDeci, Is.EqualTo(first * 22 / 10).Within(20L));
            Assert.AreEqual(TreasureHuntRules.FinalReward(2).ValueDeci, TreasureHuntRules.FinalReward(7).ValueDeci);
        }

        /// <summary>라운드 하나(페이즈 12 + 상자 4 + 최종)의 가치.</summary>
        private static long RoundValue(int round)
        {
            long total = TreasureHuntRules.FinalReward(round).ValueDeci;
            for (int box = 0; box < TreasureHuntRules.BoxCount; box++)
                total += TreasureHuntRules.BoxReward(box).ValueDeci;
            for (int stage = 1; stage <= TreasureHuntRules.StagesPerRound; stage++)
                total += TreasureHuntRules.PhaseReward(stage).ValueDeci;
            return total;
        }

        [Test]
        public void 첫_라운드_보상_합은_기대_소모의_107퍼센트다()
        {
            long expected = TreasureHuntRules.RoundPicksTenths(1) * EventLedger.ReturnPerCurrency * 107 / (10L * 100);

            // 묶음마다 10데시원 미만을 버리고, 예산도 정수로 내림한다.
            Assert.That(RoundValue(1), Is.EqualTo(expected).Within(300L));
        }

        [Test]
        public void 둘째_라운드_효율은_첫_라운드의_약_68퍼센트다()
        {
            // 곡괭이 2배에 보상은 상자·페이즈 그대로(70%) + 최종 2.2배(30% × 2.2) = 1.36배 → 곡괭이당 0.68배.
            double perPickFirst = (double)RoundValue(1) / TreasureHuntRules.RoundPicksTenths(1);
            double perPickRepeat = (double)RoundValue(2) / TreasureHuntRules.RoundPicksTenths(2);

            Assert.That(perPickRepeat / perPickFirst, Is.EqualTo(0.68).Within(0.005));
        }
    }
}
