using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OJ.Core;

namespace OJ.Core.Tests
{
    /// <summary>
    /// 저장 파이프라인 잠금. (MIGRATION_BASELINE 7단계 게이트)
    ///
    /// 게이트가 "저장·로드 왕복 후 모든 값이 동일"이라 <b>왕복이 여기서 실제로 돌아야 한다.</b>
    /// <c>JsonUtility</c> 를 쓰지 않고 Newtonsoft 로 간 이유가 이것이다 — 엔진 API 였다면
    /// 이 파일 전체가 에디터 없이는 돌지 못한다.
    ///
    /// 파일 테스트는 진짜 디스크를 쓴다. 임시 폴더에 쓰고 매번 지운다.
    /// <c>File.Replace</c> 의 원자성과 <c>.bak</c> 생성은 실제 파일 시스템에서만 확인된다.
    /// </summary>
    [TestFixture]
    public sealed class SaveStateTests
    {
        private string directory;
        private string savePath;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "oj-save-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            savePath = Path.Combine(directory, "save.json");
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
            catch (IOException)
            {
                // 임시 폴더 정리 실패로 테스트를 떨어뜨리지 않는다.
            }
        }

        /// <summary>모든 필드에 서로 다른 값이 들어간 상태. 기본값과 구별되어야 의미가 있다.</summary>
        private static SaveState MakePopulated()
        {
            var state = new SaveState();

            state.Points["Gold"] = 12345;
            state.Points["Meat"] = 30;
            state.Points["FireScroll"] = 7;

            state.DiceLevels["Fire"] = 12;
            state.DiceLevels["Water"] = 1;
            state.DiceLevels["Thunder"] = 45;

            // 다이스 보유. 값은 항상 1이고 기본 다이스는 오지 않는다 — 그 규칙은 매니저가
            // 지키므로 여기서는 왕복만 본다.
            state.OwnedDice["Tornado"] = 1;
            state.OwnedDice["KingFire"] = 1;

            state.Relics.SummonCount = 987;
            state.Relics.Levels["QuickHands"] = 3;
            state.Relics.Levels["LastWall"] = 1;

            state.Equipment.Levels["Weapon"] = 20;
            state.Equipment.Levels["Helmet"] = 5;
            state.Equipment.GemSlots["Weapon"] = new List<string> { "gem_atk_1", "", "gem_crit_2" };
            state.Equipment.GemSlots["Helmet"] = new List<string> { "", "" };
            state.Equipment.GemInventory["gem_atk_1"] = 4;
            state.Equipment.GemInventory["gem_crit_2"] = 1;

            state.Stage.SelectedIndex = 6;
            state.Stage.HighestUnlockedIndex = 9;
            state.Stage.Records["1"] = new StageRecordSave
            {
                ClaimedRewardFlags = 7,
                BestClearGrade = 3,
                BestClearedWave = 30,
            };
            state.Stage.Records["12"] = new StageRecordSave
            {
                ClaimedRewardFlags = 1,
                BestClearGrade = 1,
                BestClearedWave = 4,
            };
            state.Stage.ClaimedRewardIds.Add("stage_1_gold");
            state.Stage.ClaimedRewardIds.Add("stage_2_meat");
            state.Stage.ClaimedStarRewardIndices.Add(0);
            state.Stage.ClaimedStarRewardIndices.Add(3);

            state.Idle.AutoBattleStartUtcTicks = 638_600_000_000_000_000L;
            state.Idle.MeatFestivalStartUtcTicks = 638_600_000_000_000_001L;

            // 핀볼 특수 핀 게이지. 키는 OJ.Pinball.PinballManager 가 만든다("tag:1" 꼴).
            state.Pinball.SpecialHitCounts["tag:1"] = 7;
            state.Pinball.SpecialHitCounts["tag:2"] = 14;

            // 광고제거권. 상품은 아직 없고 플래그만 있다.
            state.AdFree = true;
            state.Membership.ExpiryUtcTicks = 638_900_000_000_000_000L;
            state.Membership.SweepUsageDate = "2026-10-06";
            state.Membership.SweepUsedCount = 41;

            // 보상 라운드. PinCounts 는 핀볼 게이지와 <b>다른</b> 값이다 —
            // 같은 키에 다른 수를 넣어 둘이 섞이면 바로 터지게 해 둔다.
            state.BonusDice.InProgress = true;
            state.BonusDice.RemainingCycles = 3;
            state.BonusDice.RewardMultiplier = 4;
            state.BonusDice.PinCounts["tag:1"] = 2;
            state.BonusDice.PinCounts["tag:2"] = 5;

            // 핀 위의 보상 추첨 결과(풀 인덱스). PinCounts 와 같은 키 모양이지만 <b>다른 값</b>이다.
            state.BonusDice.PinDraws["tag:1"] = 7;
            state.BonusDice.PinDraws["tag:2"] = 0;

            // 미션. 일일분과 누적분에 <b>같은 키로 다른 수</b>를 넣어 둔다 —
            // 둘을 한 표로 합치거나 서로 덮는 변경이 생기면 그 자리에서 터진다.
            state.Missions.DailyResetDate = "2026-10-01";
            state.Missions.DailyCounts["GamePlay"] = 2;
            state.Missions.DailyCounts["GemMerge"] = 1;
            state.Missions.TotalCounts["GamePlay"] = 417;
            state.Missions.TotalCounts["GemMerge"] = 33;
            state.Missions.TotalCounts["GemMerge:Rare"] = 12;
            state.Missions.ClaimedDailyIds.Add("daily_play");
            state.Missions.ClaimedDailyTiers.Add(3);
            state.Missions.ClaimedAchievementIds.Add("ach_play_10");
            state.Missions.ClaimedAchievementIds.Add("ach_play_50");

            // 시즌 패스. 무료·유료 수령 기록에 <b>다른 레벨</b>을 넣어 둔다 —
            // 둘을 한 목록으로 합치는 변경이 생기면 그 자리에서 터진다.
            state.SeasonPass.SeasonId = "2026-10";
            state.SeasonPass.Points = 4321;
            state.SeasonPass.PremiumUnlocked = true;
            state.SeasonPass.ClaimedFreeLevels.Add(1);
            state.SeasonPass.ClaimedFreeLevels.Add(2);
            state.SeasonPass.ClaimedPremiumLevels.Add(3);

            state.SpecialSevenDays.StartDate = "2026-10-04";
            state.SpecialSevenDays.Purchased = true;
            state.SpecialSevenDays.ClaimedDays.Add(1);
            state.SpecialSevenDays.ClaimedDays.Add(3);
            state.SpecialSevenDays.LastAutoOpenDate = "2026-10-06";

            state.Tutorial.InGameCompleted = true;

            state.ContentUnlock.Initialized = true;
            state.ContentUnlock.Announced.Add("Dice");
            state.ContentUnlock.Announced.Add("Equipment");

            return state;
        }

        private static void AssertSame(SaveState expected, SaveState actual)
        {
            Assert.That(actual.Version, Is.EqualTo(expected.Version), "version");
            CollectionAssert.AreEqual(expected.Points, actual.Points, "points");
            CollectionAssert.AreEqual(expected.DiceLevels, actual.DiceLevels, "diceLevels");
            CollectionAssert.AreEqual(expected.OwnedDice, actual.OwnedDice, "ownedDice");

            Assert.That(actual.Relics.SummonCount, Is.EqualTo(expected.Relics.SummonCount), "relics.summonCount");
            CollectionAssert.AreEqual(expected.Relics.Levels, actual.Relics.Levels, "relics.levels");

            CollectionAssert.AreEqual(expected.Equipment.Levels, actual.Equipment.Levels, "equipment.levels");
            CollectionAssert.AreEqual(expected.Equipment.GemInventory, actual.Equipment.GemInventory, "equipment.gemInventory");
            CollectionAssert.AreEqual(
                new List<string>(expected.Equipment.GemSlots.Keys),
                new List<string>(actual.Equipment.GemSlots.Keys),
                "equipment.gemSlots keys");
            foreach (KeyValuePair<string, List<string>> pair in expected.Equipment.GemSlots)
                CollectionAssert.AreEqual(pair.Value, actual.Equipment.GemSlots[pair.Key], "equipment.gemSlots[" + pair.Key + "]");

            Assert.That(actual.Stage.SelectedIndex, Is.EqualTo(expected.Stage.SelectedIndex), "stage.selectedIndex");
            Assert.That(actual.Stage.HighestUnlockedIndex, Is.EqualTo(expected.Stage.HighestUnlockedIndex), "stage.highestUnlockedIndex");
            CollectionAssert.AreEqual(expected.Stage.ClaimedRewardIds, actual.Stage.ClaimedRewardIds, "stage.claimedRewardIds");
            CollectionAssert.AreEqual(expected.Stage.ClaimedStarRewardIndices, actual.Stage.ClaimedStarRewardIndices, "stage.claimedStarRewardIndices");
            CollectionAssert.AreEqual(
                new List<string>(expected.Stage.Records.Keys),
                new List<string>(actual.Stage.Records.Keys),
                "stage.records keys");
            foreach (KeyValuePair<string, StageRecordSave> pair in expected.Stage.Records)
            {
                StageRecordSave a = actual.Stage.Records[pair.Key];
                Assert.That(a.ClaimedRewardFlags, Is.EqualTo(pair.Value.ClaimedRewardFlags), "records[" + pair.Key + "].claimedRewardFlags");
                Assert.That(a.BestClearGrade, Is.EqualTo(pair.Value.BestClearGrade), "records[" + pair.Key + "].bestClearGrade");
                Assert.That(a.BestClearedWave, Is.EqualTo(pair.Value.BestClearedWave), "records[" + pair.Key + "].bestClearedWave");
            }

            Assert.That(actual.Idle.AutoBattleStartUtcTicks, Is.EqualTo(expected.Idle.AutoBattleStartUtcTicks), "idle.autoBattleStartUtcTicks");
            Assert.That(actual.Idle.MeatFestivalStartUtcTicks, Is.EqualTo(expected.Idle.MeatFestivalStartUtcTicks), "idle.meatFestivalStartUtcTicks");

            CollectionAssert.AreEqual(
                expected.Pinball.SpecialHitCounts, actual.Pinball.SpecialHitCounts, "pinball.specialHitCounts");

            Assert.That(actual.AdFree, Is.EqualTo(expected.AdFree), "adFree");
            Assert.That(actual.Membership.ExpiryUtcTicks,
                Is.EqualTo(expected.Membership.ExpiryUtcTicks), "membership.expiry");
            Assert.That(actual.Membership.SweepUsageDate,
                Is.EqualTo(expected.Membership.SweepUsageDate), "membership.sweepUsageDate");
            Assert.That(actual.Membership.SweepUsedCount,
                Is.EqualTo(expected.Membership.SweepUsedCount), "membership.sweepUsedCount");

            Assert.That(actual.BonusDice.InProgress,
                Is.EqualTo(expected.BonusDice.InProgress), "bonusDice.inProgress");
            Assert.That(actual.BonusDice.RemainingCycles,
                Is.EqualTo(expected.BonusDice.RemainingCycles), "bonusDice.remainingCycles");
            Assert.That(actual.BonusDice.RewardMultiplier,
                Is.EqualTo(expected.BonusDice.RewardMultiplier), "bonusDice.rewardMultiplier");
            CollectionAssert.AreEqual(
                expected.BonusDice.PinCounts, actual.BonusDice.PinCounts, "bonusDice.pinCounts");
            CollectionAssert.AreEqual(
                expected.BonusDice.PinDraws, actual.BonusDice.PinDraws, "bonusDice.pinDraws");

            Assert.That(actual.Missions.DailyResetDate,
                Is.EqualTo(expected.Missions.DailyResetDate), "missions.dailyResetDate");
            CollectionAssert.AreEqual(
                expected.Missions.DailyCounts, actual.Missions.DailyCounts, "missions.dailyCounts");
            CollectionAssert.AreEqual(
                expected.Missions.TotalCounts, actual.Missions.TotalCounts, "missions.totalCounts");
            CollectionAssert.AreEqual(
                expected.Missions.ClaimedDailyIds, actual.Missions.ClaimedDailyIds, "missions.claimedDailyIds");
            CollectionAssert.AreEqual(
                expected.Missions.ClaimedDailyTiers, actual.Missions.ClaimedDailyTiers, "missions.claimedDailyTiers");
            CollectionAssert.AreEqual(
                expected.Missions.ClaimedAchievementIds, actual.Missions.ClaimedAchievementIds,
                "missions.claimedAchievementIds");

            Assert.That(actual.SeasonPass.SeasonId,
                Is.EqualTo(expected.SeasonPass.SeasonId), "seasonPass.seasonId");
            Assert.That(actual.SeasonPass.Points,
                Is.EqualTo(expected.SeasonPass.Points), "seasonPass.points");
            Assert.That(actual.SeasonPass.PremiumUnlocked,
                Is.EqualTo(expected.SeasonPass.PremiumUnlocked), "seasonPass.premiumUnlocked");
            CollectionAssert.AreEqual(
                expected.SeasonPass.ClaimedFreeLevels, actual.SeasonPass.ClaimedFreeLevels,
                "seasonPass.claimedFreeLevels");
            CollectionAssert.AreEqual(
                expected.SeasonPass.ClaimedPremiumLevels, actual.SeasonPass.ClaimedPremiumLevels,
                "seasonPass.claimedPremiumLevels");

            Assert.That(actual.SpecialSevenDays.StartDate,
                Is.EqualTo(expected.SpecialSevenDays.StartDate), "specialSevenDays.startDate");
            Assert.That(actual.SpecialSevenDays.Purchased,
                Is.EqualTo(expected.SpecialSevenDays.Purchased), "specialSevenDays.purchased");
            CollectionAssert.AreEqual(
                expected.SpecialSevenDays.ClaimedDays, actual.SpecialSevenDays.ClaimedDays,
                "specialSevenDays.claimedDays");
            Assert.That(actual.SpecialSevenDays.LastAutoOpenDate,
                Is.EqualTo(expected.SpecialSevenDays.LastAutoOpenDate), "specialSevenDays.lastAutoOpenDate");

            Assert.That(actual.Tutorial.InGameCompleted,
                Is.EqualTo(expected.Tutorial.InGameCompleted), "tutorial.inGameCompleted");

            Assert.That(actual.ContentUnlock.Initialized,
                Is.EqualTo(expected.ContentUnlock.Initialized), "contentUnlock.initialized");
            CollectionAssert.AreEqual(
                expected.ContentUnlock.Announced, actual.ContentUnlock.Announced, "contentUnlock.announced");
        }

        // --- 직렬화 왕복 ------------------------------------------------------------------

        [Test]
        public void 채워진_상태가_왕복해도_모든_값이_같다()
        {
            SaveState original = MakePopulated();

            SaveState restored = SaveSerializer.Deserialize(SaveSerializer.Serialize(original));

            AssertSame(original, restored);
        }

        [Test]
        public void 빈_상태도_왕복한다()
        {
            SaveState original = new SaveState();

            SaveState restored = SaveSerializer.Deserialize(SaveSerializer.Serialize(original));

            AssertSame(original, restored);
        }

        /// <summary>
        /// 저장→로드→저장이 바이트까지 같아야 한다. 다르면 왕복 어딘가에서 값이 바뀌었거나
        /// 순서가 흔들린다는 뜻이고, 세이브 파일을 diff 로 볼 수 없게 된다.
        /// </summary>
        [Test]
        public void 두_번_직렬화해도_바이트가_같다()
        {
            string once = SaveSerializer.Serialize(MakePopulated());

            string twice = SaveSerializer.Serialize(SaveSerializer.Deserialize(once));

            Assert.That(twice, Is.EqualTo(once));
        }

        /// <summary>
        /// 넣은 순서와 무관하게 출력이 같아야 한다. <see cref="SortedDictionary{TKey,TValue}"/>
        /// 를 고른 이유가 이것이다.
        /// </summary>
        [Test]
        public void 넣은_순서가_달라도_출력이_같다()
        {
            var a = new SaveState();
            a.Points["Gold"] = 1;
            a.Points["Meat"] = 2;
            a.Points["Zinc"] = 3;

            var b = new SaveState();
            b.Points["Zinc"] = 3;
            b.Points["Gold"] = 1;
            b.Points["Meat"] = 2;

            Assert.That(SaveSerializer.Serialize(b), Is.EqualTo(SaveSerializer.Serialize(a)));
        }

        /// <summary>
        /// 키 비교가 Ordinal 이어야 한다. 대소문자를 무시하면 enum 이름 두 개가 한 칸으로
        /// 합쳐져 값 하나가 조용히 사라진다.
        /// </summary>
        [Test]
        public void 대소문자가_다른_키는_다른_키다()
        {
            var state = new SaveState();
            state.Points["gold"] = 1;
            state.Points["Gold"] = 2;

            SaveState restored = SaveSerializer.Deserialize(SaveSerializer.Serialize(state));

            Assert.That(restored.Points.Count, Is.EqualTo(2));
            Assert.That(restored.Points["gold"], Is.EqualTo(1));
            Assert.That(restored.Points["Gold"], Is.EqualTo(2));
        }

        /// <summary>
        /// 컬렉션은 get-only 라 역직렬화 뒤에도 null 이 될 수 없다. 기존 매니저들이 손으로
        /// 넣던 null 방어를 대신하는 성질이라 잠가 둔다.
        /// </summary>
        [Test]
        public void 빈_JSON_을_읽어도_컬렉션이_null_이_아니다()
        {
            SaveState state = SaveSerializer.Deserialize("{}");

            Assert.That(state.Points, Is.Not.Null);
            Assert.That(state.DiceLevels, Is.Not.Null);
            Assert.That(state.OwnedDice, Is.Not.Null);
            Assert.That(state.Relics, Is.Not.Null);
            Assert.That(state.Relics.Levels, Is.Not.Null);
            Assert.That(state.Equipment, Is.Not.Null);
            Assert.That(state.Equipment.Levels, Is.Not.Null);
            Assert.That(state.Equipment.GemSlots, Is.Not.Null);
            Assert.That(state.Equipment.GemInventory, Is.Not.Null);
            Assert.That(state.Stage, Is.Not.Null);
            Assert.That(state.Stage.Records, Is.Not.Null);
            Assert.That(state.Stage.ClaimedRewardIds, Is.Not.Null);
            Assert.That(state.Stage.ClaimedStarRewardIndices, Is.Not.Null);
            Assert.That(state.Idle, Is.Not.Null);
        }

        /// <summary>
        /// 빈 슬롯은 위치를 지켜야 한다. 하나 빠지면 뒤가 당겨져 다른 슬롯에 낀 보석이 된다.
        /// </summary>
        [Test]
        public void 보석_빈_슬롯이_자리를_지킨다()
        {
            var state = new SaveState();
            state.Equipment.GemSlots["Weapon"] = new List<string> { "", "gem_b", "" };

            SaveState restored = SaveSerializer.Deserialize(SaveSerializer.Serialize(state));

            CollectionAssert.AreEqual(
                new List<string> { "", "gem_b", "" },
                restored.Equipment.GemSlots["Weapon"]);
        }

        /// <summary>
        /// Newtonsoft 기본값은 날짜처럼 생긴 문자열을 DateTime 으로 바꾼다. 보상 id 가
        /// 그렇게 생겼으면 왕복이 깨진다. DateParseHandling.None 을 잠근다.
        /// </summary>
        [Test]
        public void 날짜처럼_생긴_id_도_문자열_그대로_왕복한다()
        {
            var state = new SaveState();
            state.Stage.ClaimedRewardIds.Add("2024-01-15T00:00:00Z");
            state.Equipment.GemInventory["2024-01-15"] = 2;

            SaveState restored = SaveSerializer.Deserialize(SaveSerializer.Serialize(state));

            Assert.That(restored.Stage.ClaimedRewardIds[0], Is.EqualTo("2024-01-15T00:00:00Z"));
            Assert.That(restored.Equipment.GemInventory["2024-01-15"], Is.EqualTo(2));
        }

        /// <summary>tick 은 int 범위를 넘는다. long 으로 살아남아야 한다.</summary>
        [Test]
        public void 큰_tick_값이_잘리지_않는다()
        {
            var state = new SaveState();
            state.Idle.AutoBattleStartUtcTicks = long.MaxValue;
            state.Idle.MeatFestivalStartUtcTicks = DateTime.MaxValue.Ticks;

            SaveState restored = SaveSerializer.Deserialize(SaveSerializer.Serialize(state));

            Assert.That(restored.Idle.AutoBattleStartUtcTicks, Is.EqualTo(long.MaxValue));
            Assert.That(restored.Idle.MeatFestivalStartUtcTicks, Is.EqualTo(DateTime.MaxValue.Ticks));
        }

        /// <summary>새 빌드에서 지운 필드가 옛 세이브에 남아 있어도 읽혀야 한다.</summary>
        [Test]
        public void 모르는_키는_무시한다()
        {
            SaveState state = SaveSerializer.Deserialize("{\"version\":1,\"이건없는필드\":123}");

            Assert.That(state.Version, Is.EqualTo(1));
        }

        [Test]
        public void 버전이_JSON_에_나간다()
        {
            string json = SaveSerializer.Serialize(new SaveState());

            Assert.That(json, Does.Contain("\"version\""));
        }

        /// <summary>
        /// 파일 형식 자체를 못 박는다.
        ///
        /// 위의 왕복 테스트들은 "쓴 것을 내가 다시 읽을 수 있다"만 본다. 그래서 직렬화 설정을
        /// 통째로 바꿔도 (예: 이름 규칙, 들여쓰기, 키 순서) 전부 통과한다 — 그런데 그건
        /// <b>이미 배포된 세이브를 못 읽게 만드는 변경</b>이다. 실제 바이트를 여기 적어 둔다.
        /// 이 테스트가 깨지면 형식이 바뀐 것이고, 그때는 버전을 올려야 하는지 판단해야 한다.
        /// </summary>
        [Test]
        public void 파일_형식이_고정돼_있다()
        {
            var state = new SaveState();
            state.Points["Gold"] = 10;
            state.OwnedDice["Tornado"] = 1;
            state.Relics.Levels["QuickHands"] = 2;
            state.Equipment.GemSlots["Weapon"] = new List<string> { "gem_a", "" };
            state.Stage.Records["3"] = new StageRecordSave { BestClearGrade = 1 };
            state.Stage.ClaimedStarRewardIndices.Add(4);
            state.Idle.AutoBattleStartUtcTicks = 123L;

            string json = SaveSerializer.Serialize(state).Replace("\r\n", "\n");

            Assert.That(json, Is.EqualTo(string.Join("\n", new[]
            {
                "{",
                "  \"version\": 1,",
                "  \"adFree\": false,",
                "  \"membership\": {",
                "    \"expiryUtcTicks\": 0,",
                "    \"sweepUsageDate\": \"\",",
                "    \"sweepUsedCount\": 0",
                "  },",
                "  \"points\": {",
                "    \"Gold\": 10",
                "  },",
                "  \"diceLevels\": {},",
                "  \"ownedDice\": {",
                "    \"Tornado\": 1",
                "  },",
                "  \"relics\": {",
                "    \"summonCount\": 0,",
                "    \"levels\": {",
                "      \"QuickHands\": 2",
                "    }",
                "  },",
                "  \"equipment\": {",
                "    \"levels\": {},",
                "    \"gemSlots\": {",
                "      \"Weapon\": [",
                "        \"gem_a\",",
                "        \"\"",
                "      ]",
                "    },",
                "    \"gemInventory\": {}",
                "  },",
                "  \"stage\": {",
                "    \"selectedIndex\": 1,",
                "    \"highestUnlockedIndex\": 1,",
                "    \"records\": {",
                "      \"3\": {",
                "        \"claimedRewardFlags\": 0,",
                "        \"bestClearGrade\": 1,",
                "        \"bestClearedWave\": 0",
                "      }",
                "    },",
                "    \"claimedRewardIds\": [],",
                "    \"claimedStarRewardIndices\": [",
                "      4",
                "    ]",
                "  },",
                "  \"tower\": {",
                "    \"highestClearedFloor\": 0,",
                "    \"records\": {},",
                "    \"lastLoadout\": [],",
                "    \"emptySlotNoticeShown\": false,",
                "    \"sealStory\": 0,",
                "    \"kingUpgradeGuideDone\": false",
                "  },",
                "  \"idle\": {",
                "    \"autoBattleStartUtcTicks\": 123,",
                "    \"meatFestivalStartUtcTicks\": 0",
                "  },",
                "  \"shop\": {",
                "    \"dailyResetDate\": \"\",",
                "    \"dailyPurchaseCounts\": {}",
                "  },",
                "  \"pinball\": {",
                "    \"specialHitCounts\": {}",
                "  },",
                "  \"bonusDice\": {",
                "    \"inProgress\": false,",
                "    \"remainingCycles\": 0,",
                "    \"rewardMultiplier\": 1,",
                "    \"pinCounts\": {},",
                "    \"pinDraws\": {}",
                "  },",
                "  \"missions\": {",
                "    \"dailyResetDate\": \"\",",
                "    \"dailyCounts\": {},",
                "    \"claimedDailyIds\": [],",
                "    \"claimedDailyTiers\": [],",
                "    \"totalCounts\": {},",
                "    \"claimedAchievementIds\": []",
                "  },",
                "  \"seasonPass\": {",
                "    \"seasonId\": \"\",",
                "    \"points\": 0,",
                "    \"premiumUnlocked\": false,",
                "    \"claimedFreeLevels\": [],",
                "    \"claimedPremiumLevels\": []",
                "  },",
                "  \"specialSevenDays\": {",
                "    \"startDate\": \"\",",
                "    \"purchased\": false,",
                "    \"claimedDays\": [],",
                "    \"lastAutoOpenDate\": \"\"",
                "  },",
                "  \"tutorial\": {",
                "    \"inGameCompleted\": false",
                "  },",
                "  \"contentUnlock\": {",
                "    \"initialized\": false,",
                "    \"firstRunEnded\": false,",
                "    \"starterMeatGranted\": false,",
                "    \"firstDefeated\": false,",
                "    \"synergyOpeningSummonDone\": false,",
                "    \"announced\": []",
                "  },",
                "  \"synergy\": {",
                "    \"totalFires\": 0,",
                "    \"categories\": {}",
                "  },",
                "  \"promotion\": {",
                "    \"tiers\": {},",
                "    \"queuedDice\": \"\",",
                "    \"queuedTargetTier\": 0,",
                "    \"registeredUtcTicks\": 0,",
                "    \"progress\": {}",
                "  },",
                "  \"eventMinigames\": {",
                "    \"occurrenceId\": -2147483648,",
                "    \"fishingScore\": 0,",
                "    \"fishingLuckStacks\": 0,",
                "    \"fishingLuckUntilUtcTicks\": 0,",
                "    \"fishingClaimed\": 0,",
                "    \"fishingOverflowClaimed\": 0,",
                "    \"fishingRecords\": {},",
                "    \"treasureRound\": 1,",
                "    \"treasureCurrentBox\": -1,",
                "    \"treasureBoxes\": {},",
                "    \"raftingDistance\": 0,",
                "    \"raftingClaimed\": 0,",
                "    \"raftingPending\": [],",
                "    \"guided\": []",
                "  }",
                "}",
            })));
        }

        // --- 못 읽는 입력은 예외로 드러난다 ---------------------------------------------

        [TestCase("")]
        [TestCase("   ")]
        [TestCase(null)]
        [TestCase("null")]
        [TestCase("{ 잘린")]
        [TestCase("[1,2,3]")]
        [TestCase("\"문자열\"")]
        public void 못_읽는_입력은_예외를_던진다(string json)
        {
            Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(json));
        }

        /// <summary>
        /// 타입이 안 맞는 값은 조용히 기본값이 되면 안 된다. 그게 진행도가 사라지는 경로다.
        /// </summary>
        [Test]
        public void 타입이_틀리면_예외를_던진다()
        {
            Assert.Throws<SaveFormatException>(
                () => SaveSerializer.Deserialize("{\"version\":\"하나\"}"));
        }

        // --- 버전 정책 --------------------------------------------------------------------

        [Test]
        public void 현재_버전은_통과한다()
        {
            var state = new SaveState { Version = SaveState.CurrentVersion };

            string error;
            Assert.That(SaveStateMigration.TryUpgrade(state, out error), Is.True, error);
            Assert.That(state.Version, Is.EqualTo(SaveState.CurrentVersion));
        }

        /// <summary>
        /// 앱을 롤백한 유저의 세이브. 읽어서 그대로 저장하면 새 빌드가 쓴 필드가 전부 사라진다.
        /// </summary>
        [Test]
        public void 미래_버전은_거부한다()
        {
            var state = new SaveState { Version = SaveState.CurrentVersion + 1 };

            string error;
            Assert.That(SaveStateMigration.TryUpgrade(state, out error), Is.False);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void 버전이_1_미만이면_거부한다(int version)
        {
            var state = new SaveState { Version = version };

            string error;
            Assert.That(SaveStateMigration.TryUpgrade(state, out error), Is.False);
        }

        // --- 파일 왕복 --------------------------------------------------------------------

        [Test]
        public void 파일에_저장하고_읽으면_값이_같다()
        {
            SaveState original = MakePopulated();

            SaveFile.Save(savePath, original);
            SaveLoadResult result = SaveFile.Load(savePath);

            Assert.That(result.Source, Is.EqualTo(SaveSource.Primary));
            Assert.That(result.IsUsable, Is.True);
            AssertSame(original, result.State);
        }

        [Test]
        public void 세이브가_없으면_None_이다()
        {
            SaveLoadResult result = SaveFile.Load(savePath);

            Assert.That(result.Source, Is.EqualTo(SaveSource.None));
            Assert.That(result.State, Is.Null);
            Assert.That(result.IsUsable, Is.False);
        }

        [Test]
        public void 없는_폴더에도_저장된다()
        {
            string nested = Path.Combine(directory, "a", "b", "save.json");

            SaveFile.Save(nested, MakePopulated());

            Assert.That(File.Exists(nested), Is.True);
        }

        /// <summary>쓰기가 끝나면 <c>.writing</c> 이 남아 있으면 안 된다.</summary>
        [Test]
        public void 저장_뒤_writing_찌꺼기가_없다()
        {
            SaveFile.Save(savePath, MakePopulated());
            SaveFile.Save(savePath, MakePopulated());

            Assert.That(File.Exists(SaveFile.WritingPathOf(savePath)), Is.False);
        }

        /// <summary>중단된 쓰기가 남긴 <c>.writing</c> 이 다음 저장을 막으면 안 된다.</summary>
        [Test]
        public void 중단된_writing_찌꺼기가_있어도_저장된다()
        {
            File.WriteAllText(SaveFile.WritingPathOf(savePath), "반쯤 쓰이다 만 내용");

            SaveState original = MakePopulated();
            SaveFile.Save(savePath, original);

            Assert.That(File.Exists(SaveFile.WritingPathOf(savePath)), Is.False);
            AssertSame(original, SaveFile.Load(savePath).State);
        }

        [Test]
        public void 첫_저장은_백업을_만들지_않는다()
        {
            SaveFile.Save(savePath, MakePopulated());

            Assert.That(File.Exists(SaveFile.BackupPathOf(savePath)), Is.False);
        }

        /// <summary>두 번째 저장부터 직전 내용이 <c>.bak</c> 에 남는다.</summary>
        [Test]
        public void 두_번째_저장은_직전_내용을_백업한다()
        {
            var first = new SaveState();
            first.Points["Gold"] = 111;
            SaveFile.Save(savePath, first);

            var second = new SaveState();
            second.Points["Gold"] = 222;
            SaveFile.Save(savePath, second);

            SaveState backup = SaveSerializer.Deserialize(File.ReadAllText(SaveFile.BackupPathOf(savePath)));
            Assert.That(backup.Points["Gold"], Is.EqualTo(111));
            Assert.That(SaveFile.Load(savePath).State.Points["Gold"], Is.EqualTo(222));
        }

        // --- 깨진 파일 ----------------------------------------------------------------------

        /// <summary>본 파일이 잘렸을 때 백업으로 살아난다. 이 클래스가 존재하는 이유다.</summary>
        [Test]
        public void 본_파일이_깨지면_백업에서_읽는다()
        {
            var first = new SaveState();
            first.Points["Gold"] = 111;
            SaveFile.Save(savePath, first);

            var second = new SaveState();
            second.Points["Gold"] = 222;
            SaveFile.Save(savePath, second);

            // 전원이 끊겨 파일이 잘린 상황.
            File.WriteAllText(savePath, "{\"version\":1,\"points\":{\"Gol");

            SaveLoadResult result = SaveFile.Load(savePath);

            Assert.That(result.Source, Is.EqualTo(SaveSource.Backup));
            Assert.That(result.State.Points["Gold"], Is.EqualTo(111));
            Assert.That(result.Message, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void 본_파일이_0바이트여도_백업에서_읽는다()
        {
            SaveFile.Save(savePath, new SaveState());
            SaveFile.Save(savePath, MakePopulated());
            File.WriteAllText(savePath, string.Empty);

            SaveLoadResult result = SaveFile.Load(savePath);

            Assert.That(result.Source, Is.EqualTo(SaveSource.Backup));
        }

        /// <summary>
        /// 둘 다 못 읽으면 <see cref="SaveSource.Unreadable"/> 이고 State 는 null 이다.
        /// 호출부가 "새 게임"과 구별해서 <b>덮어쓰지 않도록</b> 하기 위한 구분이다.
        /// </summary>
        [Test]
        public void 본_파일과_백업이_둘_다_깨지면_Unreadable_이다()
        {
            SaveFile.Save(savePath, new SaveState());
            SaveFile.Save(savePath, MakePopulated());

            File.WriteAllText(savePath, "{ 깨짐");
            File.WriteAllText(SaveFile.BackupPathOf(savePath), "{ 이것도 깨짐");

            SaveLoadResult result = SaveFile.Load(savePath);

            Assert.That(result.Source, Is.EqualTo(SaveSource.Unreadable));
            Assert.That(result.State, Is.Null);
            Assert.That(result.IsUsable, Is.False);
        }

        [Test]
        public void 백업_없이_본_파일만_깨지면_Unreadable_이다()
        {
            File.WriteAllText(savePath, "{ 깨짐");

            SaveLoadResult result = SaveFile.Load(savePath);

            Assert.That(result.Source, Is.EqualTo(SaveSource.Unreadable));
            Assert.That(result.State, Is.Null);
        }

        /// <summary>본 파일이 없고 백업만 있으면 백업으로 읽는다.</summary>
        [Test]
        public void 본_파일이_없으면_백업으로_읽는다()
        {
            SaveState original = MakePopulated();
            SaveFile.WriteText(SaveFile.BackupPathOf(savePath), SaveSerializer.Serialize(original));

            SaveLoadResult result = SaveFile.Load(savePath);

            Assert.That(result.Source, Is.EqualTo(SaveSource.Backup));
            AssertSame(original, result.State);
        }

        /// <summary>미래 버전 파일은 백업이 없으면 Unreadable 이다. 덮어쓰면 안 되는 쪽이다.</summary>
        [Test]
        public void 미래_버전_파일은_읽지_않는다()
        {
            SaveFile.WriteText(savePath, "{\"version\":" + (SaveState.CurrentVersion + 1) + "}");

            SaveLoadResult result = SaveFile.Load(savePath);

            Assert.That(result.Source, Is.EqualTo(SaveSource.Unreadable));
            Assert.That(result.State, Is.Null);
        }

        // --- 초기화 (7.6) -------------------------------------------------------------------

        [Test]
        public void Delete_는_본_파일과_백업과_찌꺼기를_모두_지운다()
        {
            SaveFile.Save(savePath, new SaveState());
            SaveFile.Save(savePath, MakePopulated());
            File.WriteAllText(SaveFile.WritingPathOf(savePath), "찌꺼기");

            SaveFile.Delete(savePath);

            Assert.That(File.Exists(savePath), Is.False);
            Assert.That(File.Exists(SaveFile.BackupPathOf(savePath)), Is.False);
            Assert.That(File.Exists(SaveFile.WritingPathOf(savePath)), Is.False);
            Assert.That(SaveFile.Load(savePath).Source, Is.EqualTo(SaveSource.None));
        }

        [Test]
        public void Delete_는_없는_파일에도_던지지_않는다()
        {
            Assert.DoesNotThrow(() => SaveFile.Delete(savePath));
        }

        // --- File.Replace 를 못 쓰는 플랫폼용 대체 경로 -------------------------------------
        //
        // 안드로이드·iOS 실기에서만 탈 수 있는 경로라 Windows 에디터 실행으로는 절대 안 걸린다.
        // 확인할 수 없는 코드를 남겨 두지 않으려고 internal 로 열어 직접 부른다.

        [Test]
        public void 대체_경로도_같은_결과를_만든다()
        {
            var first = new SaveState();
            first.Points["Gold"] = 111;
            SaveFile.Save(savePath, first);

            var second = new SaveState();
            second.Points["Gold"] = 222;
            SaveFile.WriteText(SaveFile.WritingPathOf(savePath), SaveSerializer.Serialize(second));

            SaveFile.ReplaceByMove(savePath);

            Assert.That(SaveFile.Load(savePath).State.Points["Gold"], Is.EqualTo(222));
            SaveState backup = SaveSerializer.Deserialize(File.ReadAllText(SaveFile.BackupPathOf(savePath)));
            Assert.That(backup.Points["Gold"], Is.EqualTo(111));
            Assert.That(File.Exists(SaveFile.WritingPathOf(savePath)), Is.False);
        }

        /// <summary>
        /// 대체 경로가 원자적이지 않다는 것을 인정하고, <b>그 중간 상태가 안전한지</b>를 본다.
        /// 1단계(본 파일 -> 백업)까지만 되고 죽으면 본 파일이 없고 백업만 남는데,
        /// 그건 <c>Load</c> 가 이미 다루는 상태여야 한다. 가장 나쁜 결과가 "직전 저장분으로
        /// 되돌아감"이지 소실이 아니라는 것이 이 설계의 근거다.
        /// </summary>
        [Test]
        public void 대체_경로가_중간에_죽어도_직전_저장분이_남는다()
        {
            var first = new SaveState();
            first.Points["Gold"] = 111;
            SaveFile.Save(savePath, first);

            // 1단계만 수행한 상태를 손으로 만든다.
            File.Move(savePath, SaveFile.BackupPathOf(savePath));

            SaveLoadResult result = SaveFile.Load(savePath);

            Assert.That(result.Source, Is.EqualTo(SaveSource.Backup));
            Assert.That(result.State.Points["Gold"], Is.EqualTo(111));
        }
    }
}
