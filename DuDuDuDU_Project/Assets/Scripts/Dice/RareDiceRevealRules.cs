using System.Collections.Generic;
using OJ.Point;

namespace OJ.Dice
{
    /// <summary>
    /// 보상 목록에서 <b>전체 화면으로 먼저 보여 줄 레어 다이스</b>를 고른다(<see cref="UIRareDiceReveal"/>).
    /// 종류마다 한 번씩, 목록에 처음 나온 순서대로다. 같은 종류는 장수를 합친다. 매니저를 읽지 않는다.
    /// </summary>
    public static class RareDiceRevealRules
    {
        /// <param name="rewards">
        /// <b>실제 지급 내역</b>이어야 한다(<c>PointRewardUtility.GrantRewards</c> 가 고쳐 쓴 목록).
        /// 무작위 표지가 남아 있으면 무엇이 나왔는지 모르므로 건너뛴다.
        /// </param>
        /// <param name="diceRewards">다이스 자체를 받은 것. 재화로 환급된 것은 다이스를 얻은 게 아니라 뺀다.</param>
        public static List<PointRewardEntry> Collect(
            IReadOnlyList<PointRewardEntry> rewards, IReadOnlyList<DiceRewardView> diceRewards = null)
        {
            var result = new List<PointRewardEntry>();

            for (int i = 0; diceRewards != null && i < diceRewards.Count; i++)
            {
                if (diceRewards[i].WasNew)
                    Add(result, PointManager.ToScrollType(diceRewards[i].DiceType), 1);
            }

            for (int i = 0; rewards != null && i < rewards.Count; i++)
                Add(result, rewards[i].PointType, rewards[i].Amount);

            return result;
        }

        private static void Add(List<PointRewardEntry> result, PointType type, int amount)
        {
            if (amount <= 0 || DiceCopyRewards.IsRandom(type) || !DiceCopyRewards.IsRare(type))
                return;

            for (int i = 0; i < result.Count; i++)
            {
                if (result[i].PointType != type)
                    continue;

                result[i] = new PointRewardEntry(type, result[i].Amount + amount);
                return;
            }

            result.Add(new PointRewardEntry(type, amount));
        }
    }
}
