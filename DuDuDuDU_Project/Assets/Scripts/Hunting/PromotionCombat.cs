using System;
using System.Collections.Generic;
using UnityEngine;
using OJ.Core;
using OJ.DI;
using OJ.Dice;

namespace OJ.Hunting
{
    /// <summary>
    /// 승급 효과 중 <b>여러 다이스 효과 파일이 함께 쓰는 것</b>의 자리 — 몬스터가 죽는 순간의 훅과 근처 대상 찾기.
    /// 각 다이스 고유의 효과는 그 다이스의 <c>*DiceEffect</c> 파일에 있고, 여기는 공통 도구만 둔다.
    ///
    /// 단계(T1~T3)는 <see cref="PromotionManager.TierOf"/> 로 읽는다. 단계가 0 이면 여기 코드는 아무 일도 하지 않는다.
    /// </summary>
    public static class PromotionCombat
    {
        /// <summary>킹썬더가 마지막으로 낸 타 대미지. 감전 표식 재전이(T1)가 죽은 자리에서 쓴다.</summary>
        public static int LastKingThunderDamage { get; set; }

        private static int Tier(DiceType diceType)
        {
            return PromotionManager.TierOf(diceType);
        }

        /// <summary>
        /// 반경 안에서 가장 가까운 살아 있는 다른 몬스터. 없으면 null.
        /// <paramref name="filter"/> 가 있으면 통과하는 것만 본다.
        /// </summary>
        public static Monster Nearest(IBattleRefs battle, Vector3 position, float radius, Monster exclude, Predicate<Monster> filter = null)
        {
            List<Monster> active = battle != null && battle.Monsters != null ? battle.Monsters.activeMonsters : null;
            if (active == null)
                return null;

            Monster best = null;
            float bestSqr = radius * radius;
            for (int i = 0; i < active.Count; i++)
            {
                Monster candidate = active[i];
                if (candidate == null || candidate == exclude || !candidate.gameObject.activeInHierarchy || !candidate.IsAlive)
                    continue;

                if (filter != null && !filter(candidate))
                    continue;

                float sqr = ((Vector2)candidate.transform.position - (Vector2)position).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = candidate;
                }
            }

            return best;
        }

        // ── 자리(이웃) 효과 ─────────────────────────────────────────────

        private static readonly List<int> neighborSlotBuffer = new List<int>();

        /// <summary>
        /// <paramref name="source"/> 칸에서 <paramref name="tier"/> 범위 안의 이웃 다이스(빈 칸 제외).
        /// 매번 보드에서 다시 센다 — 옮기거나 합치면 바로 반영된다.
        /// </summary>
        public static void NeighborDice(IBattleRefs battle, UIDice source, int tier, List<UIDice> into)
        {
            into.Clear();
            UIBoard board = battle != null ? battle.Board : null;
            if (board == null || source == null || tier <= 0)
                return;

            PromotionNeighborRules.Neighbors(source.SlotIndex, board.ColumnCount, board.SlotCount, tier, neighborSlotBuffer);
            for (int i = 0; i < neighborSlotBuffer.Count; i++)
            {
                UIDice dice = board.GetDice(neighborSlotBuffer[i]);
                if (dice != null && dice != source)
                    into.Add(dice);
            }
        }

        /// <summary>
        /// <paramref name="self"/> 가 <paramref name="aura"/> 종류 다이스의 자리 효과 범위 안에 있으면 그 단계, 아니면 0.
        /// 단계는 다이스 종류별이라 같은 종류 여러 개에 둘러싸여도 값은 하나 — "같은 효과는 가장 큰 것 하나만".
        /// </summary>
        public static int AuraTier(IBattleRefs battle, UIDice self, DiceType aura)
        {
            UIBoard board = battle != null ? battle.Board : null;
            if (board == null || self == null)
                return 0;

            int tier = Tier(aura);
            if (tier <= 0)
                return 0;

            int columns = board.ColumnCount;
            int count = board.SlotCount;
            for (int slot = 0; slot < count; slot++)
            {
                UIDice dice = board.GetDice(slot);
                if (dice == null || dice == self || dice.Type != aura)
                    continue;

                if (PromotionNeighborRules.IsNeighbor(slot, self.SlotIndex, columns, tier))
                    return tier;
            }

            return 0;
        }

        /// <summary>킹파이어 자리 효과(T1~): 이 다이스의 공격력 배수. 범위 밖이면 1.</summary>
        public static float KingFireAura(IBattleRefs battle, UIDice self)
        {
            return AuraTier(battle, self, DiceType.KingFire) > 0 ? PromotionEffectRules.KingFireNeighborAttackMultiplier : 1f;
        }

        /// <summary>
        /// 이웃 다이스가 적을 맞힌 순간의 자리 효과. <c>AttackContent.PlayHit</c> 가 첫 대상에 한 번 부른다.
        /// 킹아이스 T2: 1.5초 둔화. 킹썬더 T2: 30% 확률로 주변 1명에게 번개(그 타 피해의 80%).
        /// 번개는 <c>HitMonster</c> 로 바로 때려 <c>PlayHit</c> 를 다시 타지 않는다 — 번개가 번개를 부르는 고리가 없다.
        /// </summary>
        public static void OnNeighborHit(IBattleRefs battle, UIDice source, Monster target, int damage)
        {
            if (battle == null || source == null || target == null || !target.IsAlive)
                return;

            if (source.Type != DiceType.KingIce && AuraTier(battle, source, DiceType.KingIce) >= 2)
                target.ApplySlow(PromotionEffectRules.KingIceNeighborSlowSeconds, PromotionEffectRules.KingIceNeighborSlowFactor, DiceType.KingIce);

            if (source.Type != DiceType.KingThunder
                && AuraTier(battle, source, DiceType.KingThunder) >= 2
                && damage > 0
                && UnityEngine.Random.value <= PromotionEffectRules.KingThunderNeighborChance)
            {
                Monster next = Nearest(battle, target.transform.position, PromotionEffectRules.KingThunderNeighborRadius, target);
                if (next != null)
                {
                    int bolt = Mathf.Max(1, Mathf.RoundToInt(damage * PromotionEffectRules.KingThunderNeighborRatio));
                    battle.Attack.HitMonster(next, DiceType.KingThunder, bolt);
                    battle.Attack.PlayEffectAt(DiceType.KingThunder, next.transform.position);
                }
            }
        }

        /// <summary>반경 안의 살아 있는 다른 몬스터 전부.</summary>
        public static List<Monster> Around(IBattleRefs battle, Vector3 position, float radius, Monster exclude)
        {
            var result = new List<Monster>();
            List<Monster> active = battle != null && battle.Monsters != null ? battle.Monsters.activeMonsters : null;
            if (active == null)
                return result;

            float sqrRadius = radius * radius;
            for (int i = 0; i < active.Count; i++)
            {
                Monster candidate = active[i];
                if (candidate == null || candidate == exclude || !candidate.gameObject.activeInHierarchy || !candidate.IsAlive)
                    continue;

                if (((Vector2)candidate.transform.position - (Vector2)position).sqrMagnitude <= sqrRadius)
                    result.Add(candidate);
            }

            return result;
        }

        /// <summary>
        /// 몬스터가 죽는 순간. <c>Monster.TakeDamage</c> 의 사망 분기에서 부른다.
        /// 이 시점에 상태(기절·둔화·중독 등)는 아직 지워지지 않았다.
        /// </summary>
        public static void OnMonsterKilled(Monster dead, Vector3 position, IBattleRefs battle)
        {
            if (dead == null || battle == null)
                return;

            // 스턴 T1: 기절한 적이 죽으면 주변 적 1명 기절. T3: 그때 자기 쿨타임 즉시 초기화.
            if (dead.StunSourceDice != null && dead.IsStunnedNow)
            {
                int stunTier = Tier(DiceType.Stun);
                if (stunTier >= 1)
                {
                    Monster next = Nearest(battle, position, PromotionEffectRules.StunChainRadius, dead);
                    if (next != null)
                    {
                        next.ApplyStun(StunDiceEffectDuration(stunTier), DiceType.Stun);
                        next.StunSourceDice = dead.StunSourceDice;
                    }
                }

                if (stunTier >= 3)
                    battle.Player?.ResetCooldown(dead.StunSourceDice);
            }

            // 방깎 T2: 방깎 상태의 적이 죽으면 주변 적에게 방깎 전이.
            if (dead.IsDefenseDown && dead.DefenseDownSource == DiceType.ArmorBreak && Tier(DiceType.ArmorBreak) >= 2)
            {
                List<Monster> around = Around(battle, position, PromotionEffectRules.ArmorBreakChainRadius, dead);
                for (int i = 0; i < around.Count; i++)
                    around[i].ApplyDefenseDown(4f, dead.DefenseDownPercent, DiceType.ArmorBreak);
            }

            // 킹아이스 T1: 둔화된 적이 죽으면 주변 적에게 둔화 전이.
            if (dead.IsSlowed() && dead.SlowSource == DiceType.KingIce && Tier(DiceType.KingIce) >= 1)
            {
                List<Monster> around = Around(battle, position, PromotionEffectRules.KingIceSpreadRadius, dead);
                float duration = DiceMetaDataProvider.GetSlowDuration(DiceType.KingIce, 1);
                for (int i = 0; i < around.Count; i++)
                    around[i].ApplySlow(duration, 0.8f, DiceType.KingIce);
            }

            // 킹포이즌 T1: 중독된 적이 죽으면 주변 적의 중독이 갱신되고 남은 시간이 늘어난다.
            if (dead.IsPoisoned() && dead.PoisonSource == DiceType.KingPoison && Tier(DiceType.KingPoison) >= 1)
            {
                List<Monster> around = Around(battle, position, PromotionEffectRules.KingPoisonSpreadRadius, dead);
                float duration = DiceMetaDataProvider.GetPoisonDuration(DiceType.KingPoison) + 2f;
                for (int i = 0; i < around.Count; i++)
                {
                    if (around[i].IsPoisoned())
                        around[i].ApplyPoison(duration, 1f, DiceType.KingPoison);
                }
            }

            // 킹포이즌 T2: 중독된 적이 죽으면 그 자리에 독구름이 3초 남아 지나가는 적을 중독시킨다.
            // 구름이 건 중독으로 죽은 적도 구름을 남기므로(연쇄가 재미다) 동시에 떠 있는 수만 막는다.
            if (dead.IsPoisoned() && dead.PoisonSource == DiceType.KingPoison && Tier(DiceType.KingPoison) >= 2
                && battle.Attack != null && TryReservePoisonCloud())
                battle.Attack.StartCoroutine(CoPoisonCloud(battle, position));

            // 킹썬더 T1: 감전 표식을 가진 적이 죽으면 번개가 근처 적에게 다시 전이된다(표식도 옮겨 간다).
            if (dead.IsThunderMarked && Tier(DiceType.KingThunder) >= 1 && LastKingThunderDamage > 0)
            {
                Monster next = Nearest(battle, position, PromotionEffectRules.StunChainRadius, dead);
                if (next != null)
                {
                    next.MarkThunder(PromotionEffectRules.KingThunderMarkSeconds);
                    battle.Attack.HitMonster(next, DiceType.KingThunder, LastKingThunderDamage);
                }
            }
        }

        private const int MaxPoisonClouds = 6;

        // 떠 있는 구름의 끝나는 시각. 코루틴 종료로 세지 않는 이유: 씬이 바뀌어 코루틴이 끊기면 감소가 안 돌아 수가 샌다.
        private static readonly List<float> poisonCloudEnds = new List<float>();

        private static bool TryReservePoisonCloud()
        {
            float now = Time.time;
            poisonCloudEnds.RemoveAll(end => end <= now || end > now + PromotionEffectRules.KingPoisonCloudSeconds + 1f);
            if (poisonCloudEnds.Count >= MaxPoisonClouds)
                return false;

            poisonCloudEnds.Add(now + PromotionEffectRules.KingPoisonCloudSeconds);
            return true;
        }

        private static System.Collections.IEnumerator CoPoisonCloud(IBattleRefs battle, Vector3 position)
        {
            float duration = DiceMetaDataProvider.GetPoisonDuration(DiceType.KingPoison);
            var tick = new WaitForSeconds(PromotionEffectRules.KingPoisonCloudTick);
            float elapsed = 0f;
            while (elapsed < PromotionEffectRules.KingPoisonCloudSeconds)
            {
                battle.Attack.PlayEffectAt(DiceType.KingPoison, position);
                List<Monster> inside = Around(battle, position, PromotionEffectRules.KingPoisonCloudRadius, null);
                for (int i = 0; i < inside.Count; i++)
                    inside[i].ApplyPoison(duration, 1f, DiceType.KingPoison);

                yield return tick;
                elapsed += PromotionEffectRules.KingPoisonCloudTick;
            }
        }

        /// <summary>스턴 다이스의 기절 시간(기본 1.1초). 2026-12-01 개편으로 T2 의 1.5배는 크리 확률로 바뀌었다.</summary>
        public static float StunDiceEffectDuration(int tier)
        {
            return 1.1f;
        }
    }
}
