using System;
using System.Collections.Generic;

namespace OJ.Dice
{
    /// <summary>
    /// 다이스가 어느 단계에 있는가. 조합식을 걷어내고 남은 유일한 등급 개념이다.
    ///
    /// 예전에는 이 구분이 세 군데에 흩어져 있었다 — <c>isMythic</c> 플래그(킹만),
    /// <c>summonable</c>(특수·킹), 그리고 <c>DiceType</c> 의 숫자 구간(0/100/200).
    /// 셋이 같은 것을 다르게 말해서, 특수 다이스를 "소환 안 되는 것" 으로 부를 수밖에 없었다.
    /// 진화는 단계를 <b>올리는</b> 동작이라 단계 자체에 이름이 필요하다.
    /// </summary>
    public enum DiceTier
    {
        Base,
        Special,
        King,
    }

    /// <summary>
    /// 진화·교환의 규칙표. (조합식 폐기)
    ///
    /// <b>왜 조합식을 버렸는가.</b> 예전 구조는 <c>DiceMetaDataDatabase</c> 의
    /// <c>recipeMaterials</c> 에 "★2 재료 2종을 2개씩" 같은 식을 적어 두고, 보드에서 그
    /// 재료가 다 모였을 때만 상위 다이스를 만들어 줬다. 재료가 <b>두 종류</b>라 유저는
    /// 원하는 상위 다이스 하나를 얻으려고 서로 다른 두 계통을 동시에 키워야 했고,
    /// 그것이 게임을 시작하기 전에 넘어야 하는 허들이 됐다.
    ///
    /// <b>두 갈래다(2026-11-30, 레어·킹 동일 위상).</b> 기본 다이스를 3성까지 머지하면 마석을 내고
    /// 같은 계열의 <b>레어와 킹 중 하나를 골라</b> 진화한다. 레어가 킹의 재료이던 3단 사슬은 없앴다 —
    /// 레어와 킹은 한 기본 다이스에서 갈라지는 같은 급의 두 선택지다.
    ///
    /// <code>
    ///   Normal  → Tornado    | KingNormal
    ///   Fire    → ArmorBreak | KingFire
    ///   Ice     → Wind       | KingIce
    ///   Thunder → Time       | KingThunder
    ///   Poison  → Stun       | KingPoison
    /// </code>
    ///
    /// 계열 짝은 옛 사슬 그대로라 원소도 계통마다 하나로 떨어진다 —
    /// <see cref="DiceMetaDataProvider.GetBaseElementType"/> 참조.
    /// </summary>
    public static class DiceEvolution
    {
        /// <summary>
        /// 진화 비용(마석, <see cref="BattlePointType.EnhanceStone"/>). <b>레어든 킹이든 같다</b> — 같은 위상이다
        /// (사용자 지시 2026-11-30, 30개). 레어 20 / 레어→킹 40 으로 차등하던 옛 값은 폐기.
        /// 같은 재화를 속성강화(<c>ElementUpgradeRules</c>)가 함께 쓴다. 비용 상수는 전부 여기 있다.
        /// </summary>
        public const int EvolveCost = 30;

        /// <summary>기본 다이스를 같은 성급의 다른 기본 다이스로 바꾼다.</summary>
        public const int BaseExchangeCost = 5;

        /// <summary>특수 다이스를 다른 특수 다이스로 바꾼다.</summary>
        public const int SpecialExchangeCost = 10;

        /// <summary>
        /// 진화가 열리는 성급. 기본 다이스는 <b>여기까지 머지해야</b> 진화할 수 있다.
        /// 특수 다이스는 성급 개념이 없어(<c>showStarUI = false</c>, 항상 1) 이 조건을 안 본다.
        ///
        /// <b>3성이다(실시간 전환, 2026-10-17).</b> 예전에는 머지 최대 성급이 4성이라 진화에 닿기 전에 시행 횟수가 너무 많았다.
        /// 4성이 폐지되어(2026-10-20) 이제 머지 최대 성급(<see cref="MergeSystem.MaxStar"/>)과 같은 3성이다.
        /// 두 값은 따로 선언돼 있으니 한쪽을 바꾸면 다른 쪽도 맞출 것.
        /// </summary>
        public const int EvolveRequiredStar = 3;

        private static readonly DiceType[] baseTypes =
        {
            DiceType.Normal,
            DiceType.Fire,
            DiceType.Ice,
            DiceType.Thunder,
            DiceType.Poison,
        };

        private static readonly DiceType[] specialTypes =
        {
            DiceType.Tornado,
            DiceType.ArmorBreak,
            DiceType.Wind,
            DiceType.Time,
            DiceType.Stun,
        };

        private static readonly DiceType[] kingTypes =
        {
            DiceType.KingNormal,
            DiceType.KingFire,
            DiceType.KingIce,
            DiceType.KingThunder,
            DiceType.KingPoison,
        };

        /// <summary>
        /// 진화 배선: 기본 → (레어, 킹). 위 배열과 <b>순서로 짝짓지 않고</b> 표를 따로 적는다 — 배열 하나만 고치면 어긋난다.
        /// </summary>
        private static readonly Dictionary<DiceType, (DiceType rare, DiceType king)> evolveMap =
            new Dictionary<DiceType, (DiceType rare, DiceType king)>
            {
                { DiceType.Normal, (DiceType.Tornado, DiceType.KingNormal) },
                { DiceType.Fire, (DiceType.ArmorBreak, DiceType.KingFire) },
                { DiceType.Ice, (DiceType.Wind, DiceType.KingIce) },
                { DiceType.Thunder, (DiceType.Time, DiceType.KingThunder) },
                { DiceType.Poison, (DiceType.Stun, DiceType.KingPoison) },
            };

        public static IReadOnlyList<DiceType> BaseTypes => baseTypes;
        public static IReadOnlyList<DiceType> SpecialTypes => specialTypes;
        public static IReadOnlyList<DiceType> KingTypes => kingTypes;

        /// <summary>
        /// 이 다이스를 <b>처음부터 보유</b>하는가. <b>기본 5종뿐이다</b>(2026-11-30).
        /// 레어 5종과 킹 5종은 같은 위상이라 둘 다 해금 대상이다 — 자기 카피 1장으로 사거나
        /// 컨텐츠 보상으로 연다(<c>DiceUnlockDatabase</c>). 타임은 튜토리얼이 준다.
        /// 옛 판단("레어는 판마다 고르는 전술이라 처음부터 준다, 킹은 성장")은 폐기됐다.
        ///
        /// <b>규칙이지 세이브가 아니다.</b> 보유 목록에 적지 않는다 — 적으면 정본이 둘이
        /// 되고, 옛 세이브와 새 세이브가 다른 답을 낸다.
        /// </summary>
        public static bool IsOwnedFromStart(DiceType diceType)
        {
            return diceType != DiceType.Max && GetTier(diceType) == DiceTier.Base;
        }

        public static DiceTier GetTier(DiceType diceType)
        {
            // 숫자 구간으로 판정한다. Define.cs 의 DiceType 이 0/100/200 으로 끊어 놓은 것이
            // 원래 이 뜻이었고, 다른 판정 근거(isMythic·summonable)는 에셋에서 오므로
            // 에셋이 비면 조용히 답이 바뀐다. 단계는 그래선 안 된다.
            int value = (int)diceType;
            if (value >= (int)DiceType.KingNormal)
                return DiceTier.King;
            if (value >= (int)DiceType.Tornado)
                return DiceTier.Special;
            return DiceTier.Base;
        }

        /// <summary>
        /// 이 다이스가 진화할 수 있는가 — 기본 다이스이고, 3성이고, 갈 수 있는 쪽(레어·킹)이 <b>하나라도</b> 보유돼 있다.
        /// <paramref name="isOwned"/> 가 null 이면 보유는 보지 않는다.
        /// </summary>
        public static bool CanEvolve(DiceType diceType, int star, Func<DiceType, bool> isOwned = null)
        {
            if (!evolveMap.TryGetValue(diceType, out var targets) || star < EvolveRequiredStar)
                return false;

            return isOwned == null || isOwned(targets.rare) || isOwned(targets.king);
        }

        /// <summary>그 대상으로 진화할 수 있는가 — <see cref="CanEvolve"/> 에 더해, 대상이 이 다이스의 갈래이고 보유돼 있다.</summary>
        public static bool CanEvolveTo(DiceType diceType, int star, DiceType target, Func<DiceType, bool> isOwned = null)
        {
            if (!evolveMap.TryGetValue(diceType, out var targets) || star < EvolveRequiredStar)
                return false;

            if (target != targets.rare && target != targets.king)
                return false;

            return isOwned == null || isOwned(target);
        }

        /// <summary>이 기본 다이스가 갈 수 있는 두 갈래. 기본 다이스가 아니면 false.</summary>
        public static bool TryGetEvolveTargets(DiceType diceType, out DiceType rare, out DiceType king)
        {
            if (evolveMap.TryGetValue(diceType, out var targets))
            {
                rare = targets.rare;
                king = targets.king;
                return true;
            }

            rare = DiceType.Max;
            king = DiceType.Max;
            return false;
        }

        /// <summary>이 다이스에 진화 갈래가 있는가(기본 다이스인가).</summary>
        public static bool HasEvolvePath(DiceType diceType)
        {
            return evolveMap.ContainsKey(diceType);
        }

        /// <summary>
        /// 레어·킹이 어느 기본 다이스에서 갈라져 나왔는가. 기본 다이스면 자기 자신, 그 밖이면 false.
        /// 튜토리얼·안내 문구가 "어디서 진화하는가" 를 말할 때 쓴다.
        /// </summary>
        public static bool TryGetEvolveSource(DiceType diceType, out DiceType source)
        {
            foreach (var pair in evolveMap)
            {
                if (pair.Key == diceType || pair.Value.rare == diceType || pair.Value.king == diceType)
                {
                    source = pair.Key;
                    return true;
                }
            }

            source = DiceType.Max;
            return false;
        }

        /// <summary>진화 비용. 기본 다이스면 <see cref="EvolveCost"/>(레어·킹 같은 값), 아니면 0(진화가 없다).</summary>
        public static int GetEvolveCost(DiceType diceType)
        {
            return evolveMap.ContainsKey(diceType) ? EvolveCost : 0;
        }

        /// <summary>
        /// 교환 비용. 킹은 교환 대상이 아니다 — 다섯 종이 전부 최종이라
        /// "다른 것으로 바꾼다"가 등가 교환이 아니라 계통 갈아타기가 되고,
        /// 그러면 재료로 쓴 4성 머지 전부가 재화 10개로 되사지는 셈이 된다.
        /// </summary>
        public static int GetExchangeCost(DiceType diceType)
        {
            switch (GetTier(diceType))
            {
                case DiceTier.Base:
                    return BaseExchangeCost;
                case DiceTier.Special:
                    return SpecialExchangeCost;
                default:
                    return 0;
            }
        }

        public static bool CanExchange(DiceType diceType)
        {
            return GetTier(diceType) != DiceTier.King;
        }

        /// <summary>
        /// 같은 단계의 <b>다른</b> 다이스를 하나 고른다. 자기 자신은 후보에서 빠지므로
        /// 재화를 내고 제자리에 남는 일이 없다.
        ///
        /// 난수는 호출부가 넘긴다. <c>UnityEngine.Random</c> 을 여기서 직접 부르면
        /// 이 클래스가 엔진에 묶여 테스트에서 두드릴 수 없게 된다.
        /// </summary>
        public static bool TryGetExchangeCandidates(DiceType diceType, List<DiceType> buffer)
        {
            return TryGetExchangeCandidates(diceType, buffer, null);
        }

        /// <summary>
        /// 보유한 것만 후보로 남기는 형태. <b>여기서 걸리는 것은 특수↔특수뿐이다</b> —
        /// 기본 5종은 전부 처음부터 보유라 걸러질 것이 없다.
        ///
        /// 후보가 하나도 안 남으면 <c>false</c> 다. 호출부가 <b>재화를 깎기 전에</b> 이것을
        /// 먼저 묻고 있어(<c>MergeSystem.TryExchange</c>) 순서가 이미 맞다 —
        /// 내고 나서 "바꿀 것이 없다"가 되는 경로는 없다.
        /// </summary>
        public static bool TryGetExchangeCandidates(DiceType diceType, List<DiceType> buffer, Func<DiceType, bool> isOwned)
        {
            if (buffer == null)
                return false;

            buffer.Clear();

            DiceType[] pool;
            switch (GetTier(diceType))
            {
                case DiceTier.Base:
                    pool = baseTypes;
                    break;
                case DiceTier.Special:
                    pool = specialTypes;
                    break;
                default:
                    return false;
            }

            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] == diceType)
                    continue;

                if (isOwned != null && !isOwned(pool[i]))
                    continue;

                buffer.Add(pool[i]);
            }

            return buffer.Count > 0;
        }
    }
}
