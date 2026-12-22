using System.Collections.Generic;
using System.Text;
using UnityEngine;
using OJ.Utils;

namespace OJ.Point
{
    public struct PointRewardEntry
    {
        public PointType PointType;
        public int Amount;

        public PointRewardEntry(PointType pointType, int amount)
        {
            PointType = pointType;
            Amount = amount;
        }
    }

    public static class PointRewardUtility
    {
        /// <summary>랜덤 다이스 표지를 실제 다이스로 바꿔 목록에 적는다. 지급과 결과창이 같은 것을 보게 한다.</summary>
        public static bool ResolveRandom(List<PointRewardEntry> rewards, PointManager points = null)
        {
            points = points ?? PointManager.Instance;
            System.Func<int, int> pick = points != null && points.CopyPick != null
                ? points.CopyPick
                : n => UnityEngine.Random.Range(0, n);
            return DiceCopyRewards.Resolve(rewards, pick);
        }

        /// <summary>
        /// 지급한다. <b><paramref name="rewards"/> 는 실제 지급 내역으로 고쳐진다</b>(랜덤 다이스 → 뽑힌 다이스) —
        /// 호출부는 이 목록을 그대로 결과창에 넘기면 된다.
        /// </summary>
        public static void GrantRewards(List<PointRewardEntry> rewards)
        {
            if (PointManager.Instance == null || rewards == null)
                return;

            ResolveRandom(rewards);

            for (int i = 0; i < rewards.Count; i++)
            {
                PointRewardEntry reward = rewards[i];
                PointManager.Instance.Add(reward.PointType, reward.Amount, false);
            }

            PointManager.Instance.SaveAll();
        }

        public static string BuildRewardSummary(IReadOnlyList<PointRewardEntry> rewards)
        {
            if (rewards == null || rewards.Count == 0)
                return "No rewards";

            var builder = new StringBuilder();
            for (int i = 0; i < rewards.Count; i++)
            {
                if (i > 0)
                    builder.Append(", ");

                builder.Append(rewards[i].PointType);
                builder.Append(" x");
                builder.Append(rewards[i].Amount);
            }

            return builder.ToString();
        }

        public static List<PointRewardEntry> MergeRewards(IReadOnlyList<PointRewardEntry> rewards)
        {
            var merged = new Dictionary<PointType, int>();
            if (rewards != null)
            {
                for (int i = 0; i < rewards.Count; i++)
                {
                    PointRewardEntry reward = rewards[i];
                    if (reward.Amount <= 0)
                        continue;

                    if (!merged.ContainsKey(reward.PointType))
                        merged[reward.PointType] = 0;

                    merged[reward.PointType] += reward.Amount;
                }
            }

            var list = new List<PointRewardEntry>();
            foreach (KeyValuePair<PointType, int> pair in merged)
                list.Add(new PointRewardEntry(pair.Key, pair.Value));

            list.Sort((left, right) =>
            {
                if (left.PointType == PointType.Gold)
                    return -1;
                if (right.PointType == PointType.Gold)
                    return 1;
                return left.PointType.CompareTo(right.PointType);
            });

            return list;
        }

        public static Sprite GetPointIcon(PointType pointType)
        {
            // "열린 이벤트 재화" 는 전용 그림이 없다 — 그날 열린 이벤트의 재화 그림으로 보인다.
            // 지급(PointManager.Add)과 같은 규칙·같은 시계로 풀어야 보이는 것과 받는 것이 같다.
            pointType = EventCurrencyRules.ResolveReward(pointType, OJ.EventMinigame.EventMinigameClock.UtcNow);

            // 다이스 카피는 다이스 그림 그대로 보인다(2026-12-01 사용자 요청). 에셋에는 옛 진화석 그림이 박혀 있다 —
            // 카피가 무슨 다이스 것인지는 다이스 그림이 가장 빨리 말한다.
            if (TryGetCopyDice(pointType, out DiceType copyDice))
                return OJ.Dice.DiceMetaDataProvider.GetIcon(copyDice);

            // 랜덤 카피 표지는 후보 다이스 중 하나. 핀볼처럼 오래 보이는 자리는 RandomDiceIconCycle 이 0.7초마다 바꿔 끼운다.
            if (DiceCopyRewards.IsRandom(pointType))
            {
                IReadOnlyList<PointType> candidates = DiceCopyRewards.Candidates(pointType);
                return candidates.Count > 0 && TryGetCopyDice(candidates[0], out DiceType first)
                    ? OJ.Dice.DiceMetaDataProvider.GetIcon(first)
                    : null;
            }

            // 아직 그림이 없는 재화는 임시 그림(진화석) 대신 그림 없이 둔다 — 시너지 티켓처럼 이름이 보이거나 빈칸이 된다.
            if (HasNoArtYet(pointType))
                return null;

            if (!StaticResource.isAlive || StaticResource.Instance == null || StaticResource.Instance.PointMetadataDatabase == null)
                return null;

            PointMetadataDatabase.PointMetadata metadata = StaticResource.Instance.PointMetadataDatabase.Get(pointType);
            return metadata != null ? metadata.icon : null;
        }

        private static Dictionary<PointType, DiceType> copyToDice;

        /// <summary>그 재화가 어느 다이스의 카피인가(기본 5종 스크롤 포함). <see cref="PointManager.ToScrollType"/> 의 역.</summary>
        public static bool TryGetCopyDice(PointType pointType, out DiceType diceType)
        {
            if (copyToDice == null)
            {
                var map = new Dictionary<PointType, DiceType>();
                foreach (DiceType dice in System.Enum.GetValues(typeof(DiceType)))
                {
                    if (dice == DiceType.Max)
                        continue;

                    try { map[PointManager.ToScrollType(dice)] = dice; }
                    catch (System.ArgumentOutOfRangeException) { }
                }

                copyToDice = map;
            }

            return copyToDice.TryGetValue(pointType, out diceType);
        }

        /// <summary>
        /// 아트가 아직 없어 에셋에 임시 그림(옛 진화석)이 박힌 재화. 아트가 들어오면 여기서 빼고 에셋에 넣는다.
        /// </summary>
        private static bool HasNoArtYet(PointType pointType)
        {
            switch (pointType)
            {
                case PointType.MythicStone:
                case PointType.RareStone:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>재화 설명 한 줄. 에셋에 적힌 것이 전부이고, 비었거나 enum 이름 그대로면 빈 문자열.</summary>
        public static string GetPointDescription(PointType pointType)
        {
            if (!StaticResource.isAlive || StaticResource.Instance == null || StaticResource.Instance.PointMetadataDatabase == null)
                return string.Empty;

            PointMetadataDatabase.PointMetadata metadata = StaticResource.Instance.PointMetadataDatabase.Get(pointType);
            if (metadata == null || string.IsNullOrWhiteSpace(metadata.description) ||
                metadata.description.Trim() == pointType.ToString())
            {
                return string.Empty;
            }

            return metadata.description.Trim();
        }

        /// <summary>
        /// 화면에 적을 재화 이름.
        ///
        /// <b>에셋이 정본이고 코드 표는 폴백이다.</b> <c>PointMetadataDatabase.asset</c> 의
        /// <c>displayName</c> 이 지금은 전부 영문 enum 명이라(기획서 9장 "한글 표시명 및 아이콘
        /// 등록 필요"), 등록되기 전까지는 아래 표가 화면을 한글로 잡아 준다. 등록이 끝나면
        /// 에셋 값이 이기고 이 표는 저절로 안 쓰인다 — <b>표를 지우는 것이 다음 단계지 지금이
        /// 아니다.</b>
        ///
        /// enum 명과 같은 <c>displayName</c> 은 "등록 안 됨"으로 본다. 그러지 않으면 등록되지
        /// 않은 재화가 화면에 <c>NormalScroll</c> 로 뜨는데, 그건 값이 있는 것처럼 보여서
        /// 빠뜨렸다는 사실이 드러나지 않는다.
        /// </summary>
        public static string GetPointName(PointType pointType)
        {
            // 특정 다이스의 카피는 그 다이스 이름으로 부른다 — 화면에 "카피"라는 말을 쓰지 않는다(2026-12-01 사용자 결정).
            if (TryGetCopyDice(pointType, out DiceType copyDice))
            {
                var meta = OJ.Dice.DiceMetaDataProvider.GetMeta(copyDice);
                if (meta != null && !string.IsNullOrEmpty(meta.displayName))
                    return meta.displayName;
            }

            if (StaticResource.isAlive && StaticResource.Instance != null &&
                StaticResource.Instance.PointMetadataDatabase != null)
            {
                PointMetadataDatabase.PointMetadata metadata =
                    StaticResource.Instance.PointMetadataDatabase.Get(pointType);

                if (metadata != null && !string.IsNullOrWhiteSpace(metadata.displayName) &&
                    metadata.displayName != pointType.ToString())
                {
                    return metadata.displayName;
                }
            }

            return FallbackName(pointType);
        }

        private static string FallbackName(PointType pointType)
        {
            switch (pointType)
            {
                case PointType.Gold: return "골드";
                case PointType.FreeGem: return "무료젬";
                case PointType.PaidGem: return "유료젬";
                case PointType.Stamina: return "고기";
                case PointType.RelicTicket: return "유물권";
                case PointType.PinballTicket: return "핀볼 티켓";
                case PointType.SynergyTicket: return "시너지 티켓";
                // 다이스 카피. 기본 5종은 예전 속성 스크롤(소환권)을 카피로 쓴다. 이름은 인게임
                // 다이스 이름(영문)과 맞춘다 — 카피가 어느 다이스 것인지 이름만으로 읽혀야 한다.
                case PointType.NormalScroll: return "Normal";
                case PointType.FireScroll: return "Fire";
                case PointType.IceScroll: return "Ice";
                case PointType.PoisonScroll: return "Poison";
                case PointType.ThunderScroll: return "Thunder";
                case PointType.TornadoCopy: return "Tornado";
                case PointType.StunCopy: return "Stun";
                case PointType.ArmorBreakCopy: return "ArmorBreak";
                case PointType.WindCopy: return "Wind";
                case PointType.TimeCopy: return "Time";
                case PointType.KingNormalCopy: return "King Normal";
                case PointType.KingFireCopy: return "King Fire";
                case PointType.KingIceCopy: return "King Ice";
                case PointType.KingPoisonCopy: return "King Poison";
                case PointType.KingThunderCopy: return "King Thunder";
                case PointType.SelectTicket: return "다이스 선택권";
                case PointType.RandomBasicCopy: return "무작위 일반 다이스";
                case PointType.RandomRareCopy: return "무작위 레어 다이스";
                case PointType.RandomKingCopy: return "무작위 레어 다이스";
                case PointType.RandomRareKingCopy: return "무작위 레어 다이스";
                case PointType.OpenEventCurrency: return "이벤트 재화";
                case PointType.EventCurrency1: return "이벤트 재화 1";
                case PointType.EventCurrency2: return "이벤트 재화 2";
                case PointType.EventCurrency3: return "이벤트 재화 3";
                case PointType.MythicStone: return "신화석";
                case PointType.RareStone: return "레어석";
                case PointType.NormalGemTicket: return "일반 보석 상자 열쇠";
                case PointType.PremiumGemTicket: return "최고급 보석 상자 열쇠";
                case PointType.WeaponScroll: return "무기 강화권";
                case PointType.HelmetScroll: return "투구 강화권";
                case PointType.ArmorScroll: return "갑옷 강화권";
                case PointType.RingScroll: return "반지 강화권";
                case PointType.ShoesScroll: return "신발 강화권";
                case PointType.NecklaceScroll: return "목걸이 강화권";
                default: return pointType.ToString();
            }
        }
    }
}
