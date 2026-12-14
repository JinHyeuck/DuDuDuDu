using NUnit.Framework;
using OJ.Stage;

namespace OJ.Game.Tests
{
    /// <summary>
    /// 고기 루프의 회수율 <b>r</b> 을 잠근다. (<c>Docs/CurrencyPolicy.md</c> 4.3)
    ///
    /// <b>이 파일이 유일한 방어선이다.</b> 소탕에 일일 상한을 두지 않기로 했으므로
    /// (정책 4.2 — 상방이 닫혀 있지 않다는 느낌이 핀볼의 동력이라서) r 이 새는 것을
    /// 막는 장치가 이것 하나뿐이다.
    ///
    /// <b>r 은 코드 한 곳에 적혀 있지 않다.</b> 소탕 비용 · 클리어당 티켓 · 티켓당 발수 ·
    /// 발당 고기의 곱인데, 넷이 서로 다른 파일에 있고 서로 다른 이유로 만져진다.
    /// 그래서 넷 중 <b>무엇을 고쳐도</b> 이 테스트가 반응한다.
    ///
    /// 터졌다면 "테스트가 낡았다"가 아니라 <b>경제 승수가 바뀌었다</b>는 뜻이다.
    /// 1/(1-r) 은 위로 갈수록 급격해서, r 0.3 → 0.6 은 승수 1.43 → 2.5 다.
    /// </summary>
    public sealed class SweepEconomyTests
    {
        [Test]
        public void 회수율이_상한을_넘지_않는다()
        {
            float r = SweepEconomy.RecoveryRate();

            Assert.LessOrEqual(
                r, SweepEconomy.MaxRecoveryRate,
                $"루프 회수율이 {r:0.###} 로 상한 {SweepEconomy.MaxRecoveryRate} 를 넘었다. " +
                $"경제 승수가 x{SweepEconomy.Multiplier(r):0.##} 가 된다. " +
                "소탕 비용 / 클리어당 티켓 / 핀볼 칸 고기 중 무엇을 고쳤는지 확인할 것.");
        }

        /// <summary>
        /// 목표는 0.3 이다. 위뿐 아니라 <b>아래로도</b> 본다 — r 이 너무 낮으면
        /// "핀볼이 소탕의 연료"라는 인과(정책 4.2)가 유저에게 안 읽힌다.
        /// </summary>
        [Test]
        public void 회수율이_목표_0_3_근처다()
        {
            float r = SweepEconomy.RecoveryRate();
            Assert.That(r, Is.EqualTo(0.30f).Within(0.05f), $"실제 r = {r:0.###}");
        }

        [Test]
        public void 발산하지_않는다()
        {
            float r = SweepEconomy.RecoveryRate();

            Assert.Less(r, 1f, "r 이 1 이상이면 고기가 무한히 늘어난다.");
            Assert.Greater(SweepEconomy.Multiplier(r), 1f);
            Assert.Less(SweepEconomy.Multiplier(r), 2f, "승수가 2 를 넘으면 설계 의도(x1.43)를 벗어난다.");
        }

        /// <summary>
        /// 승수 표. 1/(1-r) 이 위로 갈수록 급격하다는 것을 숫자로 남긴다 —
        /// "조금 올리는 것"이 왜 위험한지가 여기서 보인다.
        /// </summary>
        [TestCase(0.3f, 1.43f)]
        [TestCase(0.5f, 2.00f)]
        [TestCase(0.7f, 3.33f)]
        [TestCase(0.9f, 10.0f)]
        public void 승수는_1_나누기_1빼기r_이다(float r, float expected)
        {
            Assert.That(SweepEconomy.Multiplier(r), Is.EqualTo(expected).Within(0.01f));
        }

        [Test]
        public void 회수율이_1이상이면_승수가_0으로_막힌다()
        {
            Assert.AreEqual(0f, SweepEconomy.Multiplier(1f));
            Assert.AreEqual(0f, SweepEconomy.Multiplier(1.5f));
        }

        /// <summary>
        /// 하루 발수 = (방치 24 + 소탕 72) x 클리어당 티켓 / 발당 티켓.
        /// 티켓 수급처가 클리어 하나뿐이라(StageRewardCalculator.PinballTicketPerClear)
        /// 이 식이 곧 핀볼 시행 횟수다.
        /// </summary>
        [Test]
        public void 하루_발수는_클리어_수에서_나온다()
        {
            Assert.AreEqual(96, SweepEconomy.DailyShots(24, 72, 1, 1));
            Assert.AreEqual(192, SweepEconomy.DailyShots(24, 72, 2, 1), "티켓을 2장씩 주면 두 배다.");
            Assert.AreEqual(48, SweepEconomy.DailyShots(24, 72, 1, 2), "발당 티켓이 2장이면 절반이다.");
        }

        /// <summary>가치 장부가 하루 2,000발을 기준으로 잡혀 있다 — 실제 공급이 크게 벗어나지 않는지.</summary>
        [Test]
        public void 하루_발수가_장부의_2천발_근처다()
        {
            int shots = SweepEconomy.DailyShots(
                SweepEconomy.DailyIdleClears, SweepEconomy.DailySweepClears,
                OJ.Stage.StageRewardCalculator.PinballTicketPerClear, SweepEconomy.DeclaredTicketCost);

            Assert.That(shots, Is.EqualTo(2000).Within(50));
        }

        [Test]
        public void 하루_고기_소모는_소탕_횟수에서_나온다()
        {
            Assert.AreEqual(360, SweepEconomy.DailyStaminaSpent(72, 5));
            Assert.AreEqual(
                SweepEconomy.DailySweepClears * SweepRules.StaminaCostPerSweep,
                SweepEconomy.DailyStaminaSpent(SweepEconomy.DailySweepClears, SweepRules.StaminaCostPerSweep));
        }

        /// <summary>
        /// 발당 고기는 칸 확률의 가중 평균에 지급 확률을 곱한 값이다. 하루 2,016발이라 발당 0.11 —
        /// 모든 칸이 1개를 11% 확률로 준다. 정수 1 을 확정으로 걸면 발당 1.0 이 돼 r 이 상한을 넘는다.
        /// </summary>
        [Test]
        public void 발당_고기는_칸_확률의_가중평균이다()
        {
            float perShot = SweepEconomy.StaminaPerShot();
            Assert.That(perShot, Is.EqualTo(0.11f).Within(0.001f)); // 3번 칸 1개 확정 × 칸 확률 0.11
        }

        /// <summary>
        /// 칸마다 재화 한 종류(2026-12-01) — 고기는 한 칸이 1개를 확률로 준다. 한 번에 받는 고기는 늘 1개라 몰아 주는 잭팟이 아니다.
        /// </summary>
        [Test]
        public void 고기는_한_칸이_1개를_확정으로_준다()
        {
            // 칸 확률 위에 지급 확률을 또 걸지 않는다(2026-12-01 사용자: "2중 확률 에바"). 0 = 확정.
            Assert.AreEqual(0, SweepEconomy.DeclaredStaminaChancePercent);

            int slots = 0;
            foreach (int stamina in SweepEconomy.DeclaredSlotStamina)
            {
                Assert.LessOrEqual(stamina, 1, "한 번에 받는 고기는 1개다.");
                if (stamina > 0)
                    slots++;
            }

            Assert.AreEqual(1, slots);
        }

        /// <summary>핀볼 보상표(PinballRewardDatabase)의 고기 칸이 이 선언값과 같아야 한다 — 어긋나면 r 이 어긋난다.</summary>
        [Test]
        public void 핀볼_보상표의_고기가_선언값과_같다()
        {
            CollectionAssert.AreEqual(SweepEconomy.DeclaredSlotStamina, OJ.Pinball.PinballRewardDatabase.StaminaPerSlot);
            Assert.AreEqual(SweepEconomy.DeclaredStaminaChancePercent, OJ.Pinball.PinballRewardDatabase.StaminaChancePercent);
        }

        [Test]
        public void 칸_확률의_합은_1이다()
        {
            float sum = 0f;
            foreach (float p in SweepEconomy.DeclaredSlotProbability)
                sum += p;

            Assert.That(sum, Is.EqualTo(1f).Within(0.0001f));
        }

        /// <summary>
        /// 잭팟 칸은 없다(2026-11 사용자 결정 — "대박"은 보너스 라운드 입구인 대박핀의 이름이다).
        /// 칸 보상이 칸 사이에서 2배 넘게 벌어지면 다시 가운데 칸이 튀는 판이 된 것이다.
        /// 골드가 가장 큰 칸이 가장 작은 칸의 2배를 넘지 않고, 기본 판 보상표에 "대박" 이름이 없어야 한다.
        /// </summary>
        [Test]
        public void 핀볼_칸에는_잭팟이_없다()
        {
            int min = int.MaxValue;
            int max = int.MinValue;
            foreach (int gold in OJ.Pinball.PinballRewardDatabase.GoldPerSlot)
            {
                if (gold <= 0) continue; // 골드를 안 주는 칸(다른 재화 칸)은 비교하지 않는다.
                if (gold < min) min = gold;
                if (gold > max) max = gold;
            }

            Assert.LessOrEqual(max, min * 2, "칸 사이 골드 차이가 2배를 넘는다 — 잭팟이 다시 생겼다.");

            foreach (OJ.Pinball.PinballSlotReward slot in OJ.Pinball.PinballRewardDatabase.BuildDefaultSlotRewards())
                StringAssert.DoesNotContain("대박", slot.label);
        }

        /// <summary>고기를 주는 칸의 보상표에 고기가 선언 확률로 들어 있다 — 에셋을 굽는 표와 선언값이 같다.</summary>
        [Test]
        public void 기본_보상표의_고기_칸에_고기가_확률로_들어_있다()
        {
            var slots = OJ.Pinball.PinballRewardDatabase.BuildDefaultSlotRewards();
            Assert.AreEqual(SweepEconomy.DeclaredSlotProbability.Length, slots.Count);

            foreach (OJ.Pinball.PinballSlotReward slot in slots)
            {
                int found = 0;
                foreach (OJ.Pinball.PinballReward reward in slot.rewards)
                {
                    if (reward.pointType != OJ.PointType.Stamina)
                        continue;

                    found++;
                    Assert.AreEqual(1, reward.amount);
                    Assert.AreEqual(SweepEconomy.DeclaredStaminaChancePercent, reward.chancePercent);
                }

                Assert.AreEqual(SweepEconomy.DeclaredSlotStamina[slots.IndexOf(slot)] > 0 ? 1 : 0, found, slot.label);
            }
        }

        [Test]
        public void 칸_수와_고기표_길이가_같다()
        {
            Assert.AreEqual(
                SweepEconomy.DeclaredSlotProbability.Length,
                SweepEconomy.DeclaredSlotStamina.Length,
                "판이 바뀌면 고기표도 같이 늘려야 한다.");
        }

        // ── 상위 재화 페이스 ─────────────────────────────────────────

        /// <summary>
        /// 상위 재화 4종의 일일 페이스를 잠근다.
        ///
        /// <b>이것이 게임 전체의 성장 속도다.</b> 티어 4~6 재화의 반복 수급처가
        /// Pinball_Bonus 하나뿐이라(정책 3.2), 보너스 라운드 지급량 하나가 곧
        /// 무료젬·레어석·신화석·유물권의 하루치 전부다.
        ///
        /// 근거는 각각 이렇다.
        /// <list type="bullet">
        /// <item>무료젬 300 — 보석뽑기 1회 값(상점 8.2)</item>
        /// <item>레어석 50 — 레어 5종을 전부 lv12 까지 3주. 기본 다이스(열흘)보다 느려야 한다</item>
        /// <item>신화석 40 — 킹 5종을 전부 lv12 까지 6주. 최상위 축이라 가장 느리다</item>
        /// </list>
        /// </summary>
        [Test]
        public void 상위_재화_일일_페이스가_고정돼_있다()
        {
            Assert.AreEqual(300, SweepEconomy.DailyFromBonus(SweepEconomy.BonusFreeGemPerRound), "무료젬");
            Assert.AreEqual(4, SweepEconomy.DailyFromBonus(SweepEconomy.BonusRelicTicketPerRound), "유물권");
        }

        /// <summary>
        /// 무료젬 하루치가 보석뽑기 1회(300)를 넘지 않는다.
        ///
        /// 무료젬은 1:1 로 유료젬과 같은 값이라(정책 6.1) 하루 300은 현금 3,000원어치다.
        /// 여기가 넘어가면 패키지 가격 앵커(10원 = 1젬)가 흔들린다.
        /// </summary>
        [Test]
        public void 무료젬_하루치가_뽑기_한_번을_넘지_않는다()
        {
            const int GemBoxSingleCost = 300;
            Assert.LessOrEqual(SweepEconomy.DailyFromBonus(SweepEconomy.BonusFreeGemPerRound), GemBoxSingleCost);
        }

        [Test]
        public void 보너스_라운드_가정값이_1회_이상이다()
        {
            Assert.GreaterOrEqual(
                SweepEconomy.AssumedBonusRoundsPerDay, 1,
                "0 이면 상위 재화의 반복 수급이 통째로 멈춘다.");
        }
    }
}
