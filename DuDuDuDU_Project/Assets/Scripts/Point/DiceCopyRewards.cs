using System;
using System.Collections.Generic;

namespace OJ.Point
{
    /// <summary>
    /// "랜덤 카피" 지급용 재화를 구체적인 다이스 카피로 푸는 규칙. 엔진을 쓰지 않는다.
    ///
    /// <b>왜 있나.</b> 카피는 다이스마다 따로인데, 보상표는 "레어 카피 3장" 처럼 등급만 말하고 싶은
    /// 자리가 많다(스테이지·탑·시즌 패스·핀볼). 그래서 <see cref="PointType.RandomRareCopy"/> 같은
    /// 지급용 표지를 두고, <b>지급 순간</b>에 장수마다 후보 중 하나를 무작위로 골라 구체적인 카피로
    /// 바꾼다. 보관은 구체적인 카피로만 된다.
    ///
    /// <b>규칙을 인자로 받는 static 으로 둔 이유.</b> 헤드리스 러너에서는 매니저·난수 엔진이 안 돈다 —
    /// 난수는 <c>pick</c> 으로 받아 테스트가 고정값을 넣을 수 있게 한다.
    /// </summary>
    public static class DiceCopyRewards
    {
        private static readonly PointType[] Basic =
        {
            PointType.NormalScroll, PointType.FireScroll, PointType.IceScroll,
            PointType.PoisonScroll, PointType.ThunderScroll,
        };

        private static readonly PointType[] Rare =
        {
            PointType.TornadoCopy, PointType.StunCopy, PointType.ArmorBreakCopy,
            PointType.WindCopy, PointType.TimeCopy,
        };

        private static readonly PointType[] King =
        {
            PointType.KingNormalCopy, PointType.KingFireCopy, PointType.KingIceCopy,
            PointType.KingPoisonCopy, PointType.KingThunderCopy,
        };

        private static readonly PointType[] RareKing = Concat(Rare, King);

        /// <summary>지급용 표지인가. true 면 <see cref="PointManager"/> 가 보관하지 않고 풀어서 넣는다.</summary>
        public static bool IsRandom(PointType pointType)
        {
            return pointType == PointType.RandomBasicCopy
                   || pointType == PointType.RandomRareCopy
                   || pointType == PointType.RandomKingCopy
                   || pointType == PointType.RandomRareKingCopy;
        }

        /// <summary>레어 다이스인가(킹 포함 — 둘은 같은 위상이다). 레어가 나오는 무작위 표지도 true.</summary>
        public static bool IsRare(PointType pointType)
        {
            return Array.IndexOf(RareKing, pointType) >= 0
                   || pointType == PointType.RandomRareCopy
                   || pointType == PointType.RandomKingCopy
                   || pointType == PointType.RandomRareKingCopy;
        }

        /// <summary>일반(기본 5종) 다이스인가. 일반이 나오는 무작위 표지도 true.</summary>
        public static bool IsBasic(PointType pointType)
        {
            return Array.IndexOf(Basic, pointType) >= 0 || pointType == PointType.RandomBasicCopy;
        }

        /// <summary>그 표지가 풀릴 수 있는 구체적인 카피들. 표지가 아니면 빈 배열.</summary>
        public static IReadOnlyList<PointType> Candidates(PointType pointType)
        {
            switch (pointType)
            {
                case PointType.RandomBasicCopy: return Basic;
                case PointType.RandomRareCopy: return Rare;
                case PointType.RandomKingCopy: return King;
                case PointType.RandomRareKingCopy: return RareKing;
                default: return Array.Empty<PointType>();
            }
        }

        /// <summary>
        /// <paramref name="amount"/> 장을 후보에 한 장씩 나눠 구체적인 카피별 장수로 돌려준다.
        /// 합계는 항상 <paramref name="amount"/> 와 같다. 표지가 아니거나 장수가 0 이하면 빈 사전이다.
        /// </summary>
        /// <param name="pick">0 이상 n 미만의 정수를 돌려주는 난수. 실제로는 <c>Random.Range(0, n)</c>.</param>
        public static Dictionary<PointType, int> Distribute(PointType pointType, int amount, Func<int, int> pick)
        {
            var result = new Dictionary<PointType, int>();
            IReadOnlyList<PointType> candidates = Candidates(pointType);
            if (candidates.Count == 0 || amount <= 0 || pick == null)
                return result;

            for (int i = 0; i < amount; i++)
            {
                int index = pick(candidates.Count);
                if (index < 0)
                    index = 0;
                else if (index >= candidates.Count)
                    index = candidates.Count - 1;

                PointType concrete = candidates[index];
                result[concrete] = (result.TryGetValue(concrete, out int held) ? held : 0) + 1;
            }

            return result;
        }

        /// <summary>
        /// 목록 안의 랜덤 표지를 <b>실제로 받을 다이스</b>로 바꿔 쓴다(목록 자체를 고친다). 지급 전에 부르면
        /// 지급되는 것과 결과창에 보이는 것이 같은 목록이 된다. 표지가 없으면 목록을 건드리지 않는다.
        /// 표지가 있었으면 같은 재화는 한 줄로 합치고 true.
        /// </summary>
        public static bool Resolve(List<PointRewardEntry> rewards, Func<int, int> pick)
        {
            if (rewards == null || pick == null || !rewards.Exists(r => IsRandom(r.PointType)))
                return false;

            var order = new List<PointType>();
            var amounts = new Dictionary<PointType, int>();
            void Add(PointType type, int amount)
            {
                if (amount <= 0)
                    return;

                if (!amounts.ContainsKey(type))
                {
                    order.Add(type);
                    amounts[type] = 0;
                }

                amounts[type] += amount;
            }

            foreach (PointRewardEntry reward in rewards)
            {
                if (!IsRandom(reward.PointType))
                {
                    Add(reward.PointType, reward.Amount);
                    continue;
                }

                Dictionary<PointType, int> drawn = Distribute(reward.PointType, reward.Amount, pick);
                foreach (PointType candidate in Candidates(reward.PointType))
                {
                    if (drawn.TryGetValue(candidate, out int count))
                        Add(candidate, count);
                }
            }

            rewards.Clear();
            foreach (PointType type in order)
                rewards.Add(new PointRewardEntry(type, amounts[type]));

            return true;
        }

        private static PointType[] Concat(PointType[] first, PointType[] second)
        {
            var all = new PointType[first.Length + second.Length];
            Array.Copy(first, 0, all, 0, first.Length);
            Array.Copy(second, 0, all, first.Length, second.Length);
            return all;
        }
    }
}
