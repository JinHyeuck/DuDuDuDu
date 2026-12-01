namespace OJ.Core
{
    /// <summary>
    /// 승급 효과의 <b>수치와 순수 규칙</b>. 전투 코드(<c>Hunting</c>)는 여기 상수만 읽는다 —
    /// 수치를 고칠 때 효과 파일 열다섯 개를 뒤지지 않게 한 곳에 모았다.
    ///
    /// 단계(T1~T3) 효과는 <c>PromotionManager.TierOf(dice) &gt;= N</c> 으로 열린다. 레벨 마일스톤과
    /// 별개 축이다(<see cref="DiceMilestoneLevels"/>). 문구·수치는 계획서 부록 A 가 정본이고,
    /// 계획서가 "최종 다듬기"로 남긴 값(<c>TimeBoardChance</c> 등)은 잠정이다.
    /// </summary>
    public static class PromotionEffectRules
    {
        /// <summary>단계마다 곱해지는 비율. T1 1.2 / T2 1.44 / T3 1.728.</summary>
        public const float DamagePerTier = 1.2f;

        /// <summary>승급 단계에 따른 최종 대미지 배수. 단계 0 이면 1.</summary>
        public static float DamageMultiplier(int tier)
        {
            float multiplier = 1f;
            for (int i = 0; i < tier && i < 3; i++)
                multiplier *= DamagePerTier;

            return multiplier;
        }

        // ── 기본 5종 (T1) ───────────────────────────────────────────────
        public const float NormalPierceRatio = 0.5f;
        public const float NormalPierceRadius = 1.4f;

        public const int FireBigExplosionMinTargets = 5;
        public const float FireBigExplosionMultiplier = 1.3f;

        public const float IceFreezeChance = 0.2f;
        public const float IceFreezeSeconds = 0.5f;

        public const float ThunderReturnRatio = 0.5f;

        // ── 기본 5종 Lv30 마일스톤 ──────────────────────────────────────
        /// <summary>파이어 Lv30: 폭발(번진 타) 최종 피해.</summary>
        public const float FireExplosionFinalMultiplier = 1.3f;

        /// <summary>아이스 Lv30: 둔화된 적이 받는 피해 증가(%).</summary>
        public const int IceSlowedDamageTakenPercent = 10;

        /// <summary>썬더 Lv30: 전이 피해.</summary>
        public const float ThunderTransferMultiplier = 1.3f;

        // 2026-12-01 개편: 밋밋한 줄을 자리(이웃) 효과와 새 효과로 바꾸고, 티어마다 "압도" 다이스 3개를 둔다.
        //   압도(★)  T1 타임·킹파이어·방깎 / T2 타임·토네이도·킹썬더 / T3 킹썬더·킹노말·윈드
        //   자리 효과 범위는 PromotionNeighborRules(T1 좌우 → T2 상하좌우 → T3 8방향).

        // ── 레어 5종 ───────────────────────────────────────────────────
        /// <summary>토네이도 T1: 흡입이 끝난 적 둔화.</summary>
        public const float TornadoSlowAfterSeconds = 1.5f;
        /// <summary>토네이도 T2(★): 흡입이 끝날 때 모인 적 1마리당 충격파 피해 비율, 상한.</summary>
        public const float TornadoShockPerTarget = 0.15f;
        public const float TornadoShockMax = 1.5f;
        public const int TornadoMassPullCount = 5;
        public const float TornadoMassPullCooldownCut = 0.3f;

        public const float StunChainRadius = 1.6f;
        /// <summary>스턴 T2: 기절한 적을 맞히는 공격의 크리티컬 확률 가산.</summary>
        public const float StunCritBonus = 0.3f;

        /// <summary>방깎 T1(★): 방깎 걸린 적에게 명중하면 항상 방어 무시 추가 일격(피해 100%).</summary>
        public const float ArmorBreakExtraChance = 1f;
        public const float ArmorBreakExtraRatio = 1f;
        public const float ArmorBreakChainRadius = 1.6f;
        public const int ArmorBreakBossMultiplier = 2;

        public const int WindSplashCount = 2;
        public const float WindSplashDistanceRatio = 0.5f;
        public const float WindSplashRadius = 1.2f;
        /// <summary>윈드 T2: 밀려나는 적이 지나가는 길의 적에게 충돌 피해 비율, 길 폭.</summary>
        public const float WindCollisionRatio = 0.5f;
        public const float WindCollisionRadius = 0.5f;
        /// <summary>윈드 T3(★): 밀치기 확률 배수, 밀린 적 기절.</summary>
        public const float WindKnockChanceMultiplierT3 = 2f;
        public const float WindStunSecondsT3 = 1.5f;

        /// <summary>타임 T1(★, 자리): 공격할 때마다 이웃마다 이 확률로 남은 쿨타임을 이만큼 줄인다.</summary>
        public const float TimeNeighborChance = 0.5f;
        public const float TimeNeighborCooldownCut = 0.5f;
        /// <summary>타임 T2(★): 쿨을 당겨 준 이웃의 다음 공격 피해.</summary>
        public const float TimeNextShotMultiplier = 1.3f;

        // ── 킹 5종 ─────────────────────────────────────────────────────
        public const int KingNormalCritExtraRounds = 1;
        public const float KingNormalPierceRadius = 2.5f;
        public const float KingNormalRetargetRadius = 3f;

        /// <summary>킹파이어 T1(★, 자리): 이웃 다이스 공격력 배수. 여러 킹파이어에 둘러싸여도 한 번만.</summary>
        public const float KingFireNeighborAttackMultiplier = 1.3f;

        public const float KingIceSpreadRadius = 1.6f;
        public const int KingIceChainTargetsBase = 3;
        /// <summary>킹아이스 T2(자리): 이웃 다이스의 공격이 거는 둔화.</summary>
        public const float KingIceNeighborSlowSeconds = 1.5f;
        public const float KingIceNeighborSlowFactor = 0.8f;
        public const int KingIceBossDamageTakenPercent = 20;
        public const float KingIceBossBonusSeconds = 4f;

        public const float KingPoisonSpreadRadius = 1.6f;
        /// <summary>킹포이즌 T2: 중독된 적이 죽은 자리에 남는 독구름.</summary>
        public const float KingPoisonCloudSeconds = 3f;
        public const float KingPoisonCloudRadius = 1.2f;
        public const float KingPoisonCloudTick = 0.5f;
        /// <summary>킹포이즌 T3: 중독된 적이 이만큼 이상이면 모두 둔화. 계획서의 "일정 수"를 잠정 10 으로 둔다.</summary>
        public const int KingPoisonSlowAllThreshold = 10;

        public const float KingThunderMarkSeconds = 6f;
        /// <summary>킹썬더 T2(★, 자리): 이웃이 공격하면 이 확률로 주변 1명에게 번개(그 타 피해의 비율).</summary>
        public const float KingThunderNeighborChance = 0.3f;
        public const float KingThunderNeighborRatio = 0.8f;
        public const float KingThunderNeighborRadius = 2.5f;
        /// <summary>킹썬더 T3(★): 3번째 공격마다 전이 대상 +5.</summary>
        public const int KingThunderEveryNth = 3;
        public const int KingThunderBonusTargets = 5;

        /// <summary>토네이도 T2 충격파의 피해 비율(이 타 피해 대비). 모인 적 1마리당 15%, 최대 150%.</summary>
        public static float TornadoShockRatio(int gatheredCount)
        {
            if (gatheredCount <= 0)
                return 0f;

            float ratio = gatheredCount * TornadoShockPerTarget;
            return ratio > TornadoShockMax ? TornadoShockMax : ratio;
        }

        /// <summary>n 번째마다 켜지는 효과인가(1부터 센다). 0 이하의 n 은 항상 false.</summary>
        public static bool IsEveryNth(int count, int n)
        {
            return n > 0 && count > 0 && count % n == 0;
        }
    }
}
