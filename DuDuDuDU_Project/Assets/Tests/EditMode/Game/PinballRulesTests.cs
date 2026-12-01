using System;
using System.Collections.Generic;
using NUnit.Framework;
using OJ;
using OJ.Pinball;

namespace OJ.Game.Tests
{
    /// <summary>
    /// 핀볼의 판정 규칙을 잠근다.
    ///
    /// <b>왜 여기서만 테스트가 되는가.</b> 헤드리스 러너 안에서는
    /// <c>ScriptableObject.CreateInstance</c> 도 <c>MonoSingleton.Instance</c> 도 돌지 않는다
    /// (<see cref="AssemblyPilotTests"/> 주석). 그래서 규칙을 <c>PinballRules</c> 라는
    /// 상태 없는 <c>static</c> 과 <c>PinballRewardDatabase.Validate</c> 의 목록 오버로드로
    /// 빼 두었고, 이 파일은 그것만 두드린다.
    ///
    /// <b>확률이 왜 중요한가.</b> 이 판은 물리로 칸이 정해지지 않는다 — 여기서 뽑은 칸으로
    /// 가는 궤적을 골라 재생할 뿐이다(<c>Assets/Pinball/README.md</c>). 즉
    /// <see cref="PinballRules.DrawSlot"/> 이 <b>지급 확률 그 자체</b>다.
    /// </summary>
    public sealed class PinballRulesTests
    {
        /// <summary>현재 판(<c>PinballBoard.asset</c>)의 실제 확률표.</summary>
        private static readonly float[] Declared = { 0.2f, 0.2f, 0.2f, 0.2f, 0.2f };

        // ── 칸 추첨 ─────────────────────────────────────────────────────

        /// <summary>
        /// 누적 구간의 경계가 정확히 어느 칸에 속하는지 못 박는다.
        /// 경계가 한 칸씩 밀리면 표기 확률과 실제 지급이 어긋나는데,
        /// <b>그 차이는 수만 판을 돌려야 눈에 보인다.</b>
        /// </summary>
        [TestCase(0f, 0)]
        [TestCase(0.19f, 0)]
        [TestCase(0.21f, 1)]
        [TestCase(0.39f, 1)]
        [TestCase(0.41f, 2)]      // 가운데 칸도 20% 다. 0.4 ~ 0.6
        [TestCase(0.59f, 2)]
        [TestCase(0.61f, 3)]
        [TestCase(0.79f, 3)]
        [TestCase(0.81f, 4)]
        [TestCase(0.9999f, 4)]
        public void 칸_추첨이_누적구간_경계를_지킨다(float roll, int expected)
        {
            Assert.That(PinballRules.DrawSlot(Declared, roll), Is.EqualTo(expected));
        }

        /// <summary>
        /// <c>UnityEngine.Random.value</c> 는 1.0 을 포함한다. 가두지 않으면
        /// 누적 합과 같아져 어느 칸에도 안 걸리고, 그 판은 티켓만 쓰고 끝난다.
        /// </summary>
        [Test]
        public void roll_이_1이어도_마지막_칸이_나온다()
        {
            Assert.That(PinballRules.DrawSlot(Declared, 1f), Is.EqualTo(4));
        }

        [Test]
        public void roll_이_범위를_벗어나도_칸_안에_떨어진다()
        {
            Assert.That(PinballRules.DrawSlot(Declared, -5f), Is.EqualTo(0));
            Assert.That(PinballRules.DrawSlot(Declared, 12f), Is.EqualTo(4));
        }

        /// <summary>
        /// 합이 1이 아니어도 비율은 지켜진다. 합이 어긋난 것 자체는 CI 의
        /// <c>DeclaredProbability_SumsToOne</c> 이 잡으므로, 런타임은 지급을 멈추는 대신
        /// 비율을 지키는 쪽을 택했다.
        /// </summary>
        [Test]
        public void 합이_1이_아니어도_비율로_정규화된다()
        {
            float[] weights = { 1f, 1f, 2f };   // 25 / 25 / 50

            Assert.That(PinballRules.DrawSlot(weights, 0f), Is.EqualTo(0));
            Assert.That(PinballRules.DrawSlot(weights, 0.24f), Is.EqualTo(0));
            Assert.That(PinballRules.DrawSlot(weights, 0.25f), Is.EqualTo(1));
            Assert.That(PinballRules.DrawSlot(weights, 0.49f), Is.EqualTo(1));
            Assert.That(PinballRules.DrawSlot(weights, 0.5f), Is.EqualTo(2));
            Assert.That(PinballRules.DrawSlot(weights, 0.99f), Is.EqualTo(2));
        }

        /// <summary>가중치가 0 인 칸은 절대 나오지 않는다. 기획이 칸을 잠그는 방법이다.</summary>
        [Test]
        public void 가중치가_0인_칸은_나오지_않는다()
        {
            float[] weights = { 0f, 1f, 0f };

            for (int i = 0; i <= 100; i++)
                Assert.That(PinballRules.DrawSlot(weights, i / 100f), Is.EqualTo(1));
        }

        [Test]
        public void 뽑을_수_없는_표는_음수를_돌려준다()
        {
            Assert.That(PinballRules.DrawSlot(null, 0.5f), Is.EqualTo(-1));
            Assert.That(PinballRules.DrawSlot(new float[0], 0.5f), Is.EqualTo(-1));
            Assert.That(PinballRules.DrawSlot(new[] { 0f, 0f }, 0.5f), Is.EqualTo(-1));
            Assert.That(PinballRules.DrawSlot(new[] { -1f, -2f }, 0.5f), Is.EqualTo(-1));
        }

        /// <summary>
        /// 표기 확률이 실제 분포로 나오는지 본다. 고정 시드를 써서 결정론적이다 —
        /// 랜덤 시드로 두면 <b>이 테스트가 가끔 빨개지고, 그러면 아무도 안 믿게 된다.</b>
        /// </summary>
        [Test]
        public void 많이_돌리면_표기_확률에_수렴한다()
        {
            const int Trials = 200000;
            const float Tolerance = 0.005f;

            var random = new Random(12345);
            var counts = new int[Declared.Length];

            for (int i = 0; i < Trials; i++)
            {
                int slot = PinballRules.DrawSlot(Declared, (float)random.NextDouble());
                Assert.That(slot, Is.InRange(0, Declared.Length - 1));
                counts[slot]++;
            }

            for (int i = 0; i < Declared.Length; i++)
            {
                float actual = counts[i] / (float)Trials;
                Assert.That(actual, Is.EqualTo(Declared[i]).Within(Tolerance),
                    i + "번 칸의 실제 비율이 표기와 다르다");
            }
        }

        // ── 특수 핀 게이지 ──────────────────────────────────────────────

        [Test]
        public void 게이지는_임계치_직전까지_쌓인다()
        {
            int gauge = 0;
            for (int i = 1; i < 5; i++)
            {
                gauge = PinballRules.AdvanceGauge(gauge, 5, 1, out int grantCount);
                Assert.That(grantCount, Is.Zero, i + "번째에서 일찍 지급됐다");
                Assert.That(gauge, Is.EqualTo(i));
            }
        }

        [Test]
        public void 임계치에_닿으면_지급하고_0으로_돌아간다()
        {
            int gauge = PinballRules.AdvanceGauge(4, 5, 1, out int grantCount);

            Assert.That(grantCount, Is.EqualTo(1));
            Assert.That(gauge, Is.Zero);
        }

        /// <summary>
        /// 배율이 걸리면 한 번 맞는 것이 그만큼의 적중으로 계산된다. 넘은 횟수를 1회로 깎으면
        /// <b>배율을 올릴수록 특수 핀이 손해</b>가 되어 배율이 불이익이 된다.
        /// </summary>
        [Test]
        public void 배율이_크면_한_번에_여러_번_지급된다()
        {
            // 임계치 10, 이미 5 쌓인 상태에서 x100 으로 한 번 맞았다 → 105
            int gauge = PinballRules.AdvanceGauge(5, 10, 100, out int grantCount);

            Assert.That(grantCount, Is.EqualTo(10));
            Assert.That(gauge, Is.EqualTo(5), "넘고 남은 나머지가 게이지에 남아야 한다");
        }

        [Test]
        public void 넘고_남은_나머지가_다음_판으로_이어진다()
        {
            int gauge = PinballRules.AdvanceGauge(0, 7, 20, out int grantCount);

            Assert.That(grantCount, Is.EqualTo(2));     // 7 × 2 = 14
            Assert.That(gauge, Is.EqualTo(6));          // 20 - 14
        }

        /// <summary>
        /// 임계치가 0 이면 "매번 지급"이 되어 보상 설정을 빠뜨린 태그가 무한 지급으로 샌다.
        /// 설정 실수를 사고로 키우지 않도록 게이지도 올리지 않는다.
        /// </summary>
        [TestCase(0)]
        [TestCase(-3)]
        public void 임계치가_없으면_지급도_적립도_없다(int requiredHits)
        {
            int gauge = PinballRules.AdvanceGauge(7, requiredHits, 1, out int grantCount);

            Assert.That(grantCount, Is.Zero);
            Assert.That(gauge, Is.EqualTo(7));
        }

        [Test]
        public void 배율이_0이하면_게이지가_움직이지_않는다()
        {
            int gauge = PinballRules.AdvanceGauge(3, 5, 0, out int grantCount);

            Assert.That(grantCount, Is.Zero);
            Assert.That(gauge, Is.EqualTo(3));
        }

        /// <summary>손상된 세이브가 음수를 들고 와도 0부터 다시 센다.</summary>
        [Test]
        public void 음수_게이지는_0으로_보정된다()
        {
            int gauge = PinballRules.AdvanceGauge(-5, 3, 1, out int grantCount);

            Assert.That(grantCount, Is.Zero);
            Assert.That(gauge, Is.EqualTo(1));
        }

        // ── 배율 ────────────────────────────────────────────────────────

        [Test]
        public void 배율이_수량에_곱해진다()
        {
            Assert.That(PinballRules.ScaleAmount(1000, 1), Is.EqualTo(1000));
            Assert.That(PinballRules.ScaleAmount(1000, 100), Is.EqualTo(100000));
        }

        /// <summary>
        /// 넘겨서 음수가 되면 <c>PointManager.Add</c> 가 <c>amount &lt;= 0</c> 을 조용히 무시해
        /// <b>지급이 통째로 사라진다.</b> 그래서 최대값에서 멈춘다.
        /// </summary>
        [Test]
        public void 곱셈이_넘치면_최대값에서_멈춘다()
        {
            Assert.That(PinballRules.ScaleAmount(int.MaxValue, 100), Is.EqualTo(int.MaxValue));
            Assert.That(PinballRules.ScaleAmount(int.MaxValue, 2), Is.EqualTo(int.MaxValue));
        }

        [TestCase(0, 1)]
        [TestCase(-5, 3)]
        [TestCase(100, 0)]
        [TestCase(100, -2)]
        public void 수량이나_배율이_0이하면_0이다(int amount, int multiplier)
        {
            Assert.That(PinballRules.ScaleAmount(amount, multiplier), Is.Zero);
        }

        /// <summary>조건은 <b>보유량</b>이다. 딱 맞게 들고 있어도 열린다.</summary>
        [TestCase(0, 0, true)]
        [TestCase(119, 120, false)]
        [TestCase(120, 120, true)]
        [TestCase(12000, 12000, true)]
        [TestCase(11999, 12000, false)]
        public void 배율_해금은_보유량으로_판정한다(int ticketCount, int required, bool expected)
        {
            Assert.That(PinballRules.IsMultiplierUnlocked(ticketCount, required), Is.EqualTo(expected));
        }

        // ── 경품표 검사 ─────────────────────────────────────────────────

        private static List<PinballSlotReward> Slots(int count)
        {
            var list = new List<PinballSlotReward>();
            for (int i = 0; i < count; i++)
            {
                var slot = new PinballSlotReward();
                slot.rewards.Add(new PinballReward(PointType.Gold, 100));
                list.Add(slot);
            }

            return list;
        }

        private static PinballSpecialReward Special(int tag, int requiredHits)
        {
            var rule = new PinballSpecialReward { tag = tag, requiredHits = requiredHits };
            rule.rewards.Add(new PinballReward(PointType.FreeGem, 5));
            return rule;
        }

        [Test]
        public void 판과_짝이_맞는_경품표는_통과한다()
        {
            bool ok = PinballRewardDatabase.Validate(
                Slots(5), new List<PinballSpecialReward> { Special(1, 10), Special(2, 20) },
                5, out string error);

            Assert.That(ok, Is.True, error);
            Assert.That(error, Is.Empty);
        }

        /// <summary>
        /// 칸 수가 어긋나면 그 칸에 떨어진 공이 빈손으로 끝난다.
        /// 판을 고치고 경품표를 안 고쳤을 때 여기가 잡는다.
        /// </summary>
        [Test]
        public void 칸_수가_판과_다르면_잡힌다()
        {
            Assert.That(PinballRewardDatabase.Validate(Slots(4), null, 5, out _), Is.False);
            Assert.That(PinballRewardDatabase.Validate(Slots(6), null, 5, out _), Is.False);
            Assert.That(PinballRewardDatabase.Validate(null, null, 5, out _), Is.False);
        }

        [Test]
        public void 경품이_빈_칸은_잡힌다()
        {
            List<PinballSlotReward> slots = Slots(5);
            slots[2].rewards.Clear();

            Assert.That(PinballRewardDatabase.Validate(slots, null, 5, out string error), Is.False);
            Assert.That(error, Does.Contain("2번 칸"));
        }

        /// <summary>
        /// 태그가 중복이면 <c>GetSpecial</c> 이 앞엣것만 돌려주고 뒤엣것은 조용히 무시된다.
        /// 기획은 보상을 넣었다고 생각하는데 안 나오는 상태다.
        /// </summary>
        [Test]
        public void 특수핀_태그_중복이_잡힌다()
        {
            var specials = new List<PinballSpecialReward> { Special(1, 10), Special(1, 20) };

            Assert.That(PinballRewardDatabase.Validate(Slots(5), specials, 5, out string error), Is.False);
            Assert.That(error, Does.Contain("중복"));
        }

        [Test]
        public void 필요_적중수가_0이면_잡힌다()
        {
            var specials = new List<PinballSpecialReward> { Special(1, 0) };

            Assert.That(PinballRewardDatabase.Validate(Slots(5), specials, 5, out string error), Is.False);
            Assert.That(error, Does.Contain("0 이하"));
        }

        // ── 배율 표 ─────────────────────────────────────────────────────

        private static List<PinballMultiplierTier> Tiers(params (int multiplier, int required)[] rows)
        {
            var list = new List<PinballMultiplierTier>();
            for (int i = 0; i < rows.Length; i++)
            {
                list.Add(new PinballMultiplierTier
                {
                    multiplier = rows[i].multiplier,
                    requiredTickets = rows[i].required,
                });
            }

            return list;
        }

        /// <summary>레퍼런스 8단계가 그대로 통과한다. 기본 표가 깨지면 신규 유저가 막힌다.</summary>
        [Test]
        public void 레퍼런스_배율표가_검사를_통과한다()
        {
            List<PinballMultiplierTier> tiers = Tiers(
                (1, 0), (2, 120), (3, 360), (5, 600),
                (10, 1200), (20, 2400), (50, 6000), (100, 12000));

            Assert.That(PinballRewardDatabase.ValidateMultipliers(tiers, out string error), Is.True, error);
        }

        [Test]
        public void 빈_배율표는_잡힌다()
        {
            Assert.That(PinballRewardDatabase.ValidateMultipliers(null, out _), Is.False);
            Assert.That(
                PinballRewardDatabase.ValidateMultipliers(new List<PinballMultiplierTier>(), out _),
                Is.False);
        }

        /// <summary>x1 을 잠그면 티켓을 처음 얻은 사람이 아무것도 못 한다.</summary>
        [Test]
        public void x1_에_조건이_붙으면_잡힌다()
        {
            Assert.That(
                PinballRewardDatabase.ValidateMultipliers(Tiers((1, 50), (2, 120)), out string error),
                Is.False);
            Assert.That(error, Does.Contain("x1"));
        }

        [Test]
        public void x1_이_없으면_잡힌다()
        {
            Assert.That(
                PinballRewardDatabase.ValidateMultipliers(Tiers((2, 120), (3, 360)), out string error),
                Is.False);
            Assert.That(error, Does.Contain("x1 이 없다"));
        }

        [Test]
        public void 배율_중복이_잡힌다()
        {
            Assert.That(
                PinballRewardDatabase.ValidateMultipliers(Tiers((1, 0), (2, 120), (2, 200)), out string error),
                Is.False);
            Assert.That(error, Does.Contain("중복"));
        }

        /// <summary>높은 배율이 더 싸면 낮은 배율을 고를 이유가 없어져 표가 무의미해진다.</summary>
        [Test]
        public void 조건이_역전되면_잡힌다()
        {
            Assert.That(
                PinballRewardDatabase.ValidateMultipliers(Tiers((1, 0), (2, 360), (3, 120)), out string error),
                Is.False);
            Assert.That(error, Does.Contain("앞 단계보다 낮다"));
        }

        // ── 랜덤 1종 뽑기 (PinballSpecialReward.pickOneAtRandom) ──────

        /// <summary>
        /// 스크롤핀·장비핀이 쓰는 뽑기다. <b>가중치가 없어야 한다</b> —
        /// 다섯 종 중 무엇이 나올지에 편향을 두면 특정 다이스만 크는데,
        /// 그건 수급 설계가 아니라 사고다.
        /// </summary>
        [TestCase(0.00f, 0)]
        [TestCase(0.19f, 0)]
        [TestCase(0.20f, 1)]
        [TestCase(0.50f, 2)]
        [TestCase(0.99f, 4)]
        public void 고르게_뽑는다(float roll, int expected)
        {
            Assert.AreEqual(expected, PinballRules.PickIndex(5, roll));
        }

        /// <summary>
        /// <c>Random.value</c> 는 1 을 돌려줄 수 있다(경계 포함). 막지 않으면
        /// 아주 드물게 인덱스가 범위를 벗어나 그 판의 보상이 통째로 날아간다.
        /// </summary>
        [Test]
        public void 굴림이_1이어도_범위를_안_벗어난다()
        {
            Assert.AreEqual(4, PinballRules.PickIndex(5, 1f));
            Assert.AreEqual(4, PinballRules.PickIndex(5, 1.5f));
            Assert.AreEqual(0, PinballRules.PickIndex(5, -0.5f));
        }

        // ── 게이지 임박 (센터핀 연출) ─────────────────────────────────

        /// <summary>
        /// Base 핀볼의 최상위 기대는 재화가 아니라 <b>센터핀이 여는 보상 라운드</b>다(정책 1.55).
        /// 이 판정이 화면의 색·굵기를 바꿔 임박을 알린다.
        /// </summary>
        [TestCase(0, 25, false)]
        [TestCase(19, 25, false)]
        [TestCase(20, 25, true)]
        [TestCase(24, 25, true)]
        public void 팔할을_넘으면_임박이다(int gauge, int required, bool expected)
        {
            Assert.AreEqual(expected, PinballRules.IsGaugeNearComplete(gauge, required, 80));
        }

        /// <summary>배율 발사로 임계치를 이미 넘긴 값이 들어와도 임박으로 본다.</summary>
        [Test]
        public void 임계치를_넘겨도_임박이다()
        {
            Assert.IsTrue(PinballRules.IsGaugeNearComplete(30, 25, 80));
        }

        [Test]
        public void 게이지가_0이면_임박이_아니다()
        {
            Assert.IsFalse(PinballRules.IsGaugeNearComplete(0, 25, 80));
            Assert.IsFalse(PinballRules.IsGaugeNearComplete(5, 0, 80), "임계치가 0 이면 판정할 것이 없다.");
        }

        [Test]
        public void 목록이_비면_뽑지_않는다()
        {
            Assert.AreEqual(-1, PinballRules.PickIndex(0, 0.5f));
            Assert.AreEqual(-1, PinballRules.PickIndex(-3, 0.5f));
        }

        /// <summary>모든 칸이 한 번씩은 나와야 한다. 못 나오는 종류가 있으면 그 다이스는 영영 안 큰다.</summary>
        [Test]
        public void 모든_종류가_뽑힐_수_있다()
        {
            const int Count = 6;
            var seen = new HashSet<int>();
            for (int i = 0; i < 1000; i++)
                seen.Add(PinballRules.PickIndex(Count, i / 1000f));

            Assert.AreEqual(Count, seen.Count);
        }

        [Test]
        public void AnyHitChanceWeightsEachSlotPoolBySlotProbability()
        {
            var probs = new[] { 0.5f, 0.5f };
            var masks = new List<int[]>
            {
                new[] { 0b01, 0b00, 0b11, 0b00 }, // 비트0: 2/4
                new[] { 0b00, 0b10 },             // 비트0: 0/2, 비트1: 1/2
            };

            Assert.AreEqual(0.25f, PinballRules.AnyHitChance(probs, masks, 0), 1e-5f);
            Assert.AreEqual(0.5f * 0.25f + 0.5f * 0.5f, PinballRules.AnyHitChance(probs, masks, 1), 1e-5f);
            Assert.AreEqual(0f, PinballRules.AnyHitChance(probs, masks, 5), 1e-5f);
        }

        [Test]
        public void SlotChanceNormalizesByTotal()
        {
            var probs = new[] { 0.2f, 0.2f, 0.2f, 0.2f, 0.2f };
            Assert.AreEqual(0.2f, PinballRules.SlotChance(probs, 2), 1e-5f);
            Assert.AreEqual(0.5f, PinballRules.SlotChance(new[] { 1f, 1f }, 0), 1e-5f);
            Assert.AreEqual(0f, PinballRules.SlotChance(probs, 9), 1e-5f);
        }
    }
}
