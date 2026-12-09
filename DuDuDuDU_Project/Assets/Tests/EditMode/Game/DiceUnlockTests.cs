using System.Collections.Generic;
using NUnit.Framework;
using OJ;
using OJ.Core;
using OJ.Dice;
using OJ.Point;

namespace OJ.Game.Tests
{
    /// <summary>
    /// 다이스 언락의 규칙을 잠근다.
    ///
    /// <b>여기서 못 두드리는 것이 무엇인지 알고 쓴 테스트다.</b> 헤드리스 러너 안에서는
    /// <c>ScriptableObject.CreateInstance</c> 도 <c>MonoSingleton.Instance</c> 도 돌지 않는다
    /// (<see cref="AssemblyPilotTests"/> 주석). 그래서 SO 인스턴스와 <c>StaticResource</c> 를
    /// 타는 경로는 여기 없고, <b>규칙은 전부 그 바깥에 두었다</b> —
    /// <c>DiceUnlockDatabase.Validate</c>/<c>BuildDefaults</c> 는 목록을 받는 <c>static</c> 이고,
    /// 컨텐츠 지급의 결정표는 <c>DiceOwnershipManager.ShouldGrant</c> 라는 상태 없는 <c>static</c> 이다.
    /// 에디터를 열어야만 확인되는 것은 "에셋에 값이 실려 있는가" 하나로 줄어 있다.
    /// </summary>
    public sealed class DiceUnlockTests
    {
        // 실제 환경 수치. 에셋이 아니라 코드 상수·데이터베이스 크기에서 온다.
        private const int StageCount = 30;
        private const int MaxStarCount = 90;   // 30스테이지 × 3별
        private const int StarsPerReward = 3;

        private static List<string> ValidateDefaults()
        {
            return DiceUnlockDatabase.Validate(
                DiceUnlockDatabase.BuildDefaults(), StageCount, MaxStarCount, StarsPerReward);
        }

        // ── 기본 표 ─────────────────────────────────────────────────────

        /// <summary>
        /// 코드 기본값이 스스로의 검사를 통과한다.
        ///
        /// 에셋이 비었을 때 이 표가 그대로 찍히므로, 여기가 깨지면 <b>새 프로젝트가
        /// 잘못된 언락 표로 시작한다.</b>
        /// </summary>
        [Test]
        public void 기본표가_검사를_통과한다()
        {
            Assert.That(ValidateDefaults(), Is.Empty);
        }

        /// <summary>
        /// 킹 5종이 빠짐없이 있고 <b>그 다섯뿐</b>이다.
        ///
        /// 빠진 다이스는 가격도 보상처도 없어 <b>영영 못 얻는다</b>. 반대로 처음부터 보유인
        /// 것(기본 5종·특수 5종)이 들어 있으면 이미 가진 것을 파는 화면이 만들어진다.
        /// </summary>
        [Test]
        public void 기본표가_레어와_킹_열_종을_덮는다()
        {
            // 레어·킹 같은 위상(2026-11-30) — 둘 다 해금 대상이다.
            List<DiceUnlockDefinition> defaults = DiceUnlockDatabase.BuildDefaults();

            Assert.That(defaults, Has.Count.EqualTo(10));

            var covered = new HashSet<DiceType>();
            foreach (DiceUnlockDefinition definition in defaults)
            {
                Assert.That(DiceEvolution.IsOwnedFromStart(definition.diceType), Is.False,
                    definition.diceType + " 는 처음부터 보유라 언락 대상이 아니다");
                covered.Add(definition.diceType);
            }

            foreach (DiceType king in DiceEvolution.KingTypes)
                Assert.That(covered, Contains.Item(king));
            foreach (DiceType rare in DiceEvolution.SpecialTypes)
                Assert.That(covered, Contains.Item(rare));
        }

        /// <summary>
        /// 킹 5종 전부 가격을 갖는다.
        ///
        /// <b>환급 규칙이 이것을 강제한다.</b> 컨텐츠가 이미 보유한 다이스를 줬을 때
        /// 돌려줄 금액이 곧 가격이라, 가격 없는 줄이 하나라도 있으면 그 다이스는
        /// "보상을 받았는데 아무 일도 없는" 상태를 만들 수 있다.
        /// </summary>
        [Test]
        public void 모든_다이스가_가격을_갖는다()
        {
            foreach (DiceUnlockDefinition definition in DiceUnlockDatabase.BuildDefaults())
                Assert.That(definition.price, Is.GreaterThan(0), definition.diceType.ToString());
        }

        /// <summary>
        /// 킹 5종은 컨텐츠 보상처를 하나씩 갖는다. 레어 5종은 <b>카피 1장으로만</b> 연다(사용자 결정 2026-11-30) —
        /// 핀볼의 랜덤 레어·킹 카피로 자연히 열리고, 타임은 튜토리얼이 준다.
        /// </summary>
        [Test]
        public void 킹은_컨텐츠_보상처를_갖고_레어는_카피로만_연다()
        {
            foreach (DiceUnlockDefinition definition in DiceUnlockDatabase.BuildDefaults())
            {
                bool isKing = DiceEvolution.GetTier(definition.diceType) == DiceTier.King;
                Assert.That(definition.HasContentSource, Is.EqualTo(isKing), definition.diceType.ToString());
            }
        }

        /// <summary>
        /// 기획서에 박힌 값. 5.2 목표 배너와 5.6 해금 진행도가 이 문구를 그린다.
        /// 옮기면 두 화면이 같이 틀어지므로 못 박아 둔다.
        /// </summary>
        [Test]
        public void KingFire_는_삼십층이다()
        {
            var byType = new Dictionary<DiceType, DiceUnlockDefinition>();
            foreach (DiceUnlockDefinition definition in DiceUnlockDatabase.BuildDefaults())
                byType[definition.diceType] = definition;

            Assert.That(byType[DiceType.KingFire].towerFloor, Is.EqualTo(30));
        }

        // ── 검사 ────────────────────────────────────────────────────────

        /// <summary>
        /// 요구 별이 보상 간격의 배수가 아니면 잡는다.
        ///
        /// 별 보상은 3별 간격으로만 존재한다. 20 을 적으면 그 다이스는 <b>영영 그 경로로
        /// 안 열리는데</b>, 화면에는 "별 20개" 라고 멀쩡히 뜬다 — 조용히 죽는 종류다.
        /// </summary>
        [Test]
        public void 요구_별이_보상_간격에_안_맞으면_문제로_잡는다()
        {
            List<DiceUnlockDefinition> definitions = DiceUnlockDatabase.BuildDefaults();
            definitions[0].starRequirement = 20;

            List<string> problems = DiceUnlockDatabase.Validate(
                definitions, StageCount, MaxStarCount, StarsPerReward);

            Assert.That(problems, Is.Not.Empty);
        }

        /// <summary>가격 0 은 환급을 불가능하게 만드는 값이라 문제로 잡는다.</summary>
        [Test]
        public void 가격이_없으면_문제로_잡는다()
        {
            List<DiceUnlockDefinition> definitions = DiceUnlockDatabase.BuildDefaults();
            definitions[0].price = 0;

            Assert.That(
                DiceUnlockDatabase.Validate(definitions, StageCount, MaxStarCount, StarsPerReward),
                Is.Not.Empty);
        }

        /// <summary>같은 층이 둘을 열면 결과 화면이 하나만 보여 준다.</summary>
        [Test]
        public void 해금_층이_겹치면_문제로_잡는다()
        {
            List<DiceUnlockDefinition> definitions = DiceUnlockDatabase.BuildDefaults();
            definitions[0].towerFloor = 100;
            definitions[1].towerFloor = 100;

            Assert.That(
                DiceUnlockDatabase.Validate(definitions, StageCount, MaxStarCount, StarsPerReward),
                Is.Not.Empty);
        }

        /// <summary>한 종이라도 빠지면 그 다이스는 영영 못 얻는다.</summary>
        [Test]
        public void 다이스가_빠지면_문제로_잡는다()
        {
            List<DiceUnlockDefinition> definitions = DiceUnlockDatabase.BuildDefaults();
            definitions.RemoveAt(0);

            Assert.That(
                DiceUnlockDatabase.Validate(definitions, StageCount, MaxStarCount, StarsPerReward),
                Is.Not.Empty);
        }

        // ── 처음부터 보유하는 열 종 ─────────────────────────────────────

        /// <summary>
        /// 레어 5종은 킹처럼 언락 표에 있고 처음부터 보유가 아니다(2026-11-30, 같은 위상).
        /// </summary>
        [Test]
        public void 레어_다이스는_언락_표에_있고_처음부터_보유가_아니다()
        {
            var covered = new HashSet<DiceType>();
            foreach (DiceUnlockDefinition definition in DiceUnlockDatabase.BuildDefaults())
                covered.Add(definition.diceType);

            foreach (DiceType special in DiceEvolution.SpecialTypes)
            {
                Assert.That(covered.Contains(special), Is.True, special.ToString());
                Assert.That(DiceEvolution.IsOwnedFromStart(special), Is.False, special.ToString());
            }
        }

        /// <summary>처음부터 보유인 다이스를 표에 넣으면 검사가 잡는다.</summary>
        [Test]
        public void 처음부터_보유인_다이스가_표에_있으면_문제로_잡는다()
        {
            List<DiceUnlockDefinition> definitions = DiceUnlockDatabase.BuildDefaults();
            definitions.Add(new DiceUnlockDefinition
            {
                diceType = DiceType.Tornado,
                price = 120,
                starRequirement = 15,
            });

            Assert.That(
                DiceUnlockDatabase.Validate(definitions, StageCount, MaxStarCount, StarsPerReward),
                Is.Not.Empty);
        }

        /// <summary>
        /// 스테이지 3 은 KingThunder 다(2026-10-20 개정, 전엔 14) — 3성 썬더에서 바로 킹썬더로 진화할 수 있어
        /// 3스테이지를 깨면 그 킹을 바로 체감시키려는 흐름이다.
        /// </summary>
        [Test]
        public void 스테이지_3_은_Thunder_의_킹_갈래_KingThunder_다()
        {
            Assert.That(DiceEvolution.TryGetEvolveTargets(DiceType.Thunder, out _, out DiceType king), Is.True);

            DiceUnlockDefinition atStage3 = null;
            foreach (DiceUnlockDefinition definition in DiceUnlockDatabase.BuildDefaults())
            {
                if (definition.stageRequirement == 3)
                    atStage3 = definition;
            }

            Assert.That(atStage3, Is.Not.Null);
            Assert.That(atStage3.diceType, Is.EqualTo(king));
        }

        /// <summary>바깥 수치를 0 으로 넘기면 그 검사만 건너뛴다 — 나머지는 그대로 돈다.</summary>
        [Test]
        public void 바깥_수치가_0_이면_그_검사만_건너뛴다()
        {
            List<DiceUnlockDefinition> definitions = DiceUnlockDatabase.BuildDefaults();
            definitions[0].starRequirement = 900;   // 최대 별을 한참 넘는 값

            Assert.That(
                DiceUnlockDatabase.Validate(definitions, StageCount, maxStarCount: 0, starsPerReward: StarsPerReward),
                Is.Empty);

            Assert.That(
                DiceUnlockDatabase.Validate(definitions, StageCount, MaxStarCount, StarsPerReward),
                Is.Not.Empty);
        }

        // ── 보유 판정 ───────────────────────────────────────────────────

        private static DiceOwnershipManager MakeOwnership()
        {
            return new DiceOwnershipManager(new PointManager());
        }

        /// <summary>
        /// 기본 5종만 상태 없이 보유다. 세이브가 비어도 참이라 게임이 시작 불가로 떨어지지 않는다.
        /// 레어 5종과 킹 5종은 해금 대상이다(2026-11-30).
        /// </summary>
        [Test]
        public void 기본만_처음부터_보유다()
        {
            DiceOwnershipManager ownership = MakeOwnership();

            foreach (DiceType baseType in DiceEvolution.BaseTypes)
                Assert.That(ownership.IsOwned(baseType), Is.True, baseType.ToString());

            foreach (DiceType special in DiceEvolution.SpecialTypes)
                Assert.That(ownership.IsOwned(special), Is.False, special.ToString());

            foreach (DiceType king in DiceEvolution.KingTypes)
                Assert.That(ownership.IsOwned(king), Is.False, king.ToString());

            Assert.That(ownership.IsOwned(DiceType.Max), Is.False);
        }

        /// <summary>
        /// 컨텐츠 지급의 결정표 — 처음엔 해금, 두 번째부터는 <b>가격만큼 환급</b>.
        /// 이 분기가 기획의 "중복 보상 시 재화 지급" 전부다.
        ///
        /// <c>ShouldGrant</c> 를 두드리는 이유는 실제 지급이 저장(<c>GameContainer.SaveService</c>)을
        /// 밟아 이 러너에서 못 돌기 때문이다. 규칙은 전부 여기 있다 — 매니저 쪽에 남은 것은
        /// "HashSet 에 넣고 저장한다" 뿐이다.
        /// </summary>
        [Test]
        public void 목록_정렬은_획득_레어리티_승급_레벨_순이다()
        {
            long ownedBasicLv30 = OJ.Core.DiceListSortRules.SortKey(true, false, 3, 30);
            long ownedRareLv1 = OJ.Core.DiceListSortRules.SortKey(true, true, 0, 1);
            long lockedRare = OJ.Core.DiceListSortRules.SortKey(false, true, 3, 30);
            long rareTier1 = OJ.Core.DiceListSortRules.SortKey(true, true, 1, 1);
            long rareTier0Lv30 = OJ.Core.DiceListSortRules.SortKey(true, true, 0, 30);
            long rareTier0Lv5 = OJ.Core.DiceListSortRules.SortKey(true, true, 0, 5);

            Assert.That(ownedBasicLv30, Is.GreaterThan(lockedRare), "보유가 레어리티·단계·레벨보다 먼저다");
            Assert.That(ownedRareLv1, Is.GreaterThan(ownedBasicLv30), "같은 보유면 레어가 일반보다 앞이다");
            Assert.That(rareTier1, Is.GreaterThan(rareTier0Lv30), "같은 레어면 승급 단계가 레벨보다 먼저다");
            Assert.That(rareTier0Lv30, Is.GreaterThan(rareTier0Lv5), "마지막으로 레벨이 높은 쪽이 앞이다");
        }

        [Test]
        public void 카피가_가격만큼_모이면_자동_해금한다()
        {
            Assert.That(DiceOwnershipManager.ShouldAutoUnlock(false, 1, 1), Is.True, "1장이면 열린다");
            Assert.That(DiceOwnershipManager.ShouldAutoUnlock(false, 1, 5), Is.True);
            Assert.That(DiceOwnershipManager.ShouldAutoUnlock(false, 1, 0), Is.False, "카피가 없으면 안 열린다");
            Assert.That(DiceOwnershipManager.ShouldAutoUnlock(true, 1, 5), Is.False, "이미 보유면 다시 안 연다");
            Assert.That(DiceOwnershipManager.ShouldAutoUnlock(false, 0, 5), Is.False, "가격이 없으면 살 수 없다");
        }

        [Test]
        public void 컨텐츠_지급은_처음엔_해금_두번째엔_환급이다()
        {
            var rewards = new List<PointRewardEntry>();

            bool first = DiceOwnershipManager.ShouldGrant(DiceType.KingIce, alreadyOwned: false, price: 280, rewards);

            Assert.That(first, Is.True, "미보유면 지급한다");
            Assert.That(rewards, Is.Empty, "새로 얻었으면 환급할 것이 없다");

            bool second = DiceOwnershipManager.ShouldGrant(DiceType.KingIce, alreadyOwned: true, price: 280, rewards);

            Assert.That(second, Is.False, "이미 보유면 새로 얻은 것이 아니다");
            Assert.That(rewards, Has.Count.EqualTo(1));
            Assert.That(rewards[0].PointType, Is.EqualTo(PointType.KingIceCopy));
            Assert.That(rewards[0].Amount, Is.EqualTo(280));
        }

        /// <summary>킹은 <b>그 킹의 카피</b>로 환급된다 — 강화에 쓰는 재화와 같은 것이다.</summary>
        [Test]
        public void 킹_환급은_자기_카피다()
        {
            var rewards = new List<PointRewardEntry>();

            DiceOwnershipManager.ShouldGrant(DiceType.KingFire, alreadyOwned: true, price: 1, rewards);

            Assert.That(rewards, Has.Count.EqualTo(1));
            Assert.That(rewards[0].PointType, Is.EqualTo(PointType.KingFireCopy));
            Assert.That(rewards[0].Amount, Is.EqualTo(1));
        }

        /// <summary>
        /// 킹 해금 가격은 전부 카피 1장이다. 중복이 곧 카피 1장이라는 가챠 문법이 성립하려면
        /// 환급액(= 가격)이 1 이어야 한다.
        /// </summary>
        [Test]
        public void 킹_해금_가격은_카피_한_장이다()
        {
            foreach (DiceUnlockDefinition definition in DiceUnlockDatabase.BuildDefaults())
                Assert.That(definition.price, Is.EqualTo(1), definition.diceType.ToString());
        }

        /// <summary>
        /// 처음부터 보유인 열 종과 Max 는 컨텐츠가 줄 것이 없다. 환급도 없다.
        ///
        /// <b>가격 0 으로 들어와도 조용해야 한다.</b> 그 열 종은 언락 표에 없어 가격이 0 인데,
        /// "보유인데 가격이 없다" 분기는 LogError 를 내므로 그 앞에서 걸러져야 한다 —
        /// 안 그러면 정상 동작이 에러 로그가 된다.
        /// </summary>
        [Test]
        public void 처음부터_보유인_다이스는_컨텐츠_지급_대상이_아니다()
        {
            var rewards = new List<PointRewardEntry>();

            Assert.That(DiceOwnershipManager.ShouldGrant(DiceType.Normal, alreadyOwned: true, price: 0, rewards), Is.False);
            Assert.That(DiceOwnershipManager.ShouldGrant(DiceType.Fire, alreadyOwned: true, price: 0, rewards), Is.False);
            Assert.That(DiceOwnershipManager.ShouldGrant(DiceType.Max, alreadyOwned: false, price: 100, rewards), Is.False);
            Assert.That(rewards, Is.Empty);
        }

        // ── 진화·교환 게이팅 ────────────────────────────────────────────

        /// <summary>
        /// 진화는 <b>대상</b>의 보유를 본다. 지금은 특수 5종이 처음부터 보유라 기본→특수
        /// 경로에서 이 게이트가 실제로 걸리는 일은 없지만, 규칙은 살아 있어야 한다 —
        /// 특수→킹 경로가 그것으로 막혀 있다. 여기서는 판정을 인자로 넘겨 규칙만 본다.
        ///
        /// 자기 자신의 보유를 보면 안 된다 — 기본 다이스는 늘 보유라 그 판정은 언제나 참이고,
        /// 게이팅이 통째로 무력해진다.
        /// </summary>
        [Test]
        public void 진화는_대상의_보유를_본다()
        {
            var owned = new HashSet<DiceType>();

            Assert.That(
                DiceEvolution.CanEvolve(DiceType.Normal, DiceEvolution.EvolveRequiredStar, owned.Contains),
                Is.False, "Tornado 미보유면 4성이어도 못 간다");

            owned.Add(DiceType.Tornado);

            Assert.That(
                DiceEvolution.CanEvolve(DiceType.Normal, DiceEvolution.EvolveRequiredStar, owned.Contains),
                Is.True);
        }

        /// <summary>성급 조건은 보유와 별개로 그대로 남는다. 둘 다 만족해야 열린다.</summary>
        [Test]
        public void 보유해도_성급이_모자라면_못_간다()
        {
            var owned = new HashSet<DiceType> { DiceType.Tornado };

            Assert.That(
                DiceEvolution.CanEvolve(DiceType.Normal, DiceEvolution.EvolveRequiredStar - 1, owned.Contains),
                Is.False);
        }

        /// <summary>필터를 안 넘기면 예전 그대로 — 로비의 진화 경로 표시가 이 형태를 쓴다.</summary>
        [Test]
        public void 필터가_없으면_보유를_보지_않는다()
        {
            Assert.That(DiceEvolution.CanEvolve(DiceType.Normal, DiceEvolution.EvolveRequiredStar), Is.True);
            Assert.That(
                DiceEvolution.CanEvolve(DiceType.Normal, DiceEvolution.EvolveRequiredStar, null),
                Is.True);
        }

        /// <summary>
        /// 교환 후보에서 미보유가 빠지고, 하나도 안 남으면 <c>false</c> 다.
        ///
        /// <b>false 가 중요하다.</b> 호출부가 이 검사를 재화 차감보다 먼저 하므로,
        /// 여기서 참을 주면 마석을 내고도 바꿀 것이 없는 상태가 만들어진다.
        /// </summary>
        [Test]
        public void 교환_후보에서_미보유가_빠진다()
        {
            var buffer = new List<DiceType>();
            var owned = new HashSet<DiceType> { DiceType.Wind };

            Assert.That(DiceEvolution.TryGetExchangeCandidates(DiceType.Tornado, buffer, owned.Contains), Is.True);
            Assert.That(buffer, Is.EqualTo(new[] { DiceType.Wind }));

            owned.Clear();

            Assert.That(DiceEvolution.TryGetExchangeCandidates(DiceType.Tornado, buffer, owned.Contains), Is.False,
                "후보가 0이면 거짓이어야 재화를 안 깎는다");
            Assert.That(buffer, Is.Empty);
        }

        /// <summary>기본 다이스끼리의 교환은 필터를 걸어도 그대로다 — 5종 전부 보유이기 때문이다.</summary>
        [Test]
        public void 기본_교환은_게이팅에_영향받지_않는다()
        {
            DiceOwnershipManager ownership = MakeOwnership();
            var buffer = new List<DiceType>();

            Assert.That(DiceEvolution.TryGetExchangeCandidates(DiceType.Normal, buffer, ownership.IsOwned), Is.True);
            Assert.That(buffer, Has.Count.EqualTo(4));
        }

        // ── 저장 ────────────────────────────────────────────────────────

        /// <summary>
        /// 보유가 세이브를 왕복한다. 기본 다이스는 파일에 나가지 않는다.
        ///
        /// 씨를 <c>ReadFrom</c> 으로 뿌린다 — 실제 지급은 저장을 밟아 이 러너에서 못 돈다.
        /// </summary>
        [Test]
        public void 보유가_세이브를_왕복한다()
        {
            var seed = new SaveState();
            seed.OwnedDice["KingNormal"] = 1;
            seed.OwnedDice["KingIce"] = 1;
            seed.OwnedDice["Tornado"] = 1;      // 레어도 해금 대상이라 파일에 남는다

            DiceOwnershipManager written = MakeOwnership();
            written.ReadFrom(seed);

            var state = new SaveState();
            written.WriteTo(state);

            Assert.That(state.OwnedDice, Has.Count.EqualTo(3));
            Assert.That(state.OwnedDice.ContainsKey("KingNormal"), Is.True);
            Assert.That(state.OwnedDice.ContainsKey("KingIce"), Is.True);
            Assert.That(state.OwnedDice.ContainsKey("Tornado"), Is.True);

            DiceOwnershipManager read = MakeOwnership();
            read.ReadFrom(state);

            Assert.That(read.IsOwned(DiceType.KingNormal), Is.True);
            Assert.That(read.IsOwned(DiceType.KingIce), Is.True);
            Assert.That(read.IsOwned(DiceType.KingFire), Is.False);

            Assert.That(read.IsOwned(DiceType.Tornado), Is.True);
            Assert.That(read.IsOwned(DiceType.Wind), Is.False);
        }

        /// <summary>
        /// 세이브의 쓰레기 줄이 멀쩡한 보유를 같이 죽이지 않는다.
        ///
        /// enum 에서 사라진 이름, 정수 문자열, 처음부터 보유인 다이스, 값 0 — 넷 다 조용히 버린다.
        /// 특히 <b>처음부터 보유인 것을 버리는 것이 중요하다</b>: 담으면 <c>WriteTo</c> 가
        /// 그것을 다시 뱉어 "정본이 셋" 인 상태가 파일에 굳는다.
        /// </summary>
        [Test]
        public void 손상된_세이브_줄을_조용히_버린다()
        {
            var state = new SaveState();
            state.OwnedDice["KingThunder"] = 1;
            state.OwnedDice["없어진다이스"] = 1;
            state.OwnedDice["999"] = 1;
            state.OwnedDice["Normal"] = 1;      // 기본 다이스
            state.OwnedDice["Tornado"] = 1;     // 레어 — 해금 대상이라 남는다
            state.OwnedDice["KingFire"] = 0;    // 값이 0

            DiceOwnershipManager ownership = MakeOwnership();
            ownership.ReadFrom(state);

            Assert.That(ownership.IsOwned(DiceType.KingThunder), Is.True);
            Assert.That(ownership.IsOwned(DiceType.KingFire), Is.False);

            var rewritten = new SaveState();
            ownership.WriteTo(rewritten);

            Assert.That(rewritten.OwnedDice, Has.Count.EqualTo(2));
            Assert.That(rewritten.OwnedDice.ContainsKey("KingThunder"), Is.True);
            Assert.That(rewritten.OwnedDice.ContainsKey("Tornado"), Is.True);
        }
    }
}
