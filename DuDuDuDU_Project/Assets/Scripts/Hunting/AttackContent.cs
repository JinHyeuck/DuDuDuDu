using System.Collections;
using System.Collections.Generic;
using OJ.Core;
using OJ.DI;
using UnityEngine;
using OJ.Dice;
using OJ.Equipment;
using OJ.Relic;
using OJ.Utils;
using VContainer;

namespace OJ.Hunting
{
    public class AttackContent : MonoBehaviour
    {
        // 8.3b: 배틀 스코프가 채운다. 이 컴포넌트는 BattleScene 에서만 사니 여기서는 null 이 아니다.
        // 이 컴포넌트는 <b>씬에 놓여 있으므로</b> 스코프의 sceneLoaded 순회로 채워진다 —
        // 즉 자기 Awake 뒤다. Start 부터 쓸 것. (런타임에 Instantiate 되는 것은 반대다.)
        [Inject] private IBattleRefs battle;

        private Dictionary<int, Collider2D[]> _recvColliderPools = new Dictionary<int, Collider2D[]>();
        private List<Monster> _skillHitReceivers = new List<Monster>();
        private List<Monster> hitmonsters = new List<Monster>();
        private readonly Dictionary<DiceType, DiceEffectBase> _diceEffects = new Dictionary<DiceType, DiceEffectBase>();
        private int _currentDamage;
        private int _currentDiceLevel;
        private int _currentShotDicePip;
        private DiceType _currentAttackType = DiceType.Max;
        private Monster _currentRootTarget;
        private bool _currentCritical;
        private float _shotScale = 1f;
        private readonly Dictionary<Monster, float> _targetScale = new Dictionary<Monster, float>();

        /// <summary>이번 타를 쏜 다이스. <c>Bullet</c> 이 PlayHit 직전에 채우고 끝나면 비운다(자기 쿨타임을 만지는 승급 효과가 쓴다).</summary>
        public UIDice CurrentSourceDice { get; set; }

        /// <summary>이번 타에 걸린 일회성 배수(타임 T2). <c>Bullet</c> 이 채우고 PlayHit 이 한 번 쓴다.</summary>
        public float PendingShotScale { get; set; } = 1f;

        /// <summary>이번 타가 크리티컬이었는가.</summary>
        public bool CurrentCritical => _currentCritical;

        /// <summary>이번 타 전체의 최종 대미지에 곱한다. 효과의 BuildTargets 에서 부른다.</summary>
        public void ScaleShot(float multiplier)
        {
            _shotScale *= multiplier;
        }

        /// <summary>이번 타에서 이 대상만 곱한다(폭발 번진 타·중심 등).</summary>
        public void ScaleTarget(Monster target, float multiplier)
        {
            if (target == null)
                return;

            _targetScale.TryGetValue(target, out float current);
            _targetScale[target] = (current <= 0f ? 1f : current) * multiplier;
        }

        private int ScaledFor(Monster target, int damage)
        {
            if (!_targetScale.TryGetValue(target, out float scale))
                return damage;

            return Mathf.Max(1, Mathf.RoundToInt(damage * scale));
        }

        [Header("Tornado Tuning")]
        [SerializeField, Min(0.05f)] private float tornadoPullDuration = 0.5f;

        public float TornadoPullDuration => tornadoPullDuration;
        public int CurrentDamage => _currentDamage;
        public int CurrentDiceLevel => _currentDiceLevel;
        public int CurrentShotDicePip => _currentShotDicePip;
        public DiceType CurrentAttackType => _currentAttackType;
        public Monster CurrentRootTarget => _currentRootTarget;
        private bool _hasWindRangeGizmo;
        private Vector3 _windRangeGizmoCenter;
        private Vector3 _windRangeGizmoSize;

        // 8.6: 다이스 효과 15개가 창구를 생성자로 받게 되면서(DiceEffectBase 에 무인자 생성자가
        // 없다) 효과 생성을 Awake 에 둘 수 없다. 배틀 스코프는 씬의 모든 Awake 뒤에 빌드되므로
        // Awake 시점의 battle 은 아직 null 이고, 거기서 만들면 효과 15개 전부가 null 창구를
        // 들고 태어나 첫 공격에서 터진다. 스코프 빌드는 모든 Start 앞이라 여기서는 채워져 있다.
        private void Start()
        {
            InitializeDiceEffects();
        }

        private void InitializeDiceEffects()
        {
            _diceEffects.Clear();

            // 효과 15개는 컨테이너가 만들지 않는 순수 C# 이라 [Inject] 를 쓸 수 없다.
            // 그래서 만드는 쪽인 여기가 창구를 생성자로 넘겨준다.
            RegisterDiceEffect(new NormalDiceEffect(battle));
            RegisterDiceEffect(new FireDiceEffect(battle));
            RegisterDiceEffect(new IceDiceEffect(battle));
            RegisterDiceEffect(new ThunderDiceEffect(battle));
            RegisterDiceEffect(new PoisonDiceEffect(battle));
            RegisterDiceEffect(new KingNormalDiceEffect(battle));
            RegisterDiceEffect(new KingFireDiceEffect(battle));
            RegisterDiceEffect(new KingIceDiceEffect(battle));
            RegisterDiceEffect(new KingThunderDiceEffect(battle));
            RegisterDiceEffect(new KingPoisonDiceEffect(battle));
            RegisterDiceEffect(new TornadoDiceEffect(battle));
            RegisterDiceEffect(new StunDiceEffect(battle));
            RegisterDiceEffect(new ArmorBreakDiceEffect(battle));
            RegisterDiceEffect(new WindDiceEffect(battle));
            RegisterDiceEffect(new TimeDiceEffect(battle));
        }

        private void RegisterDiceEffect(DiceEffectBase diceEffect)
        {
            if (diceEffect == null)
                return;

            _diceEffects[diceEffect.DiceType] = diceEffect;
        }

        private DiceEffectBase GetDiceEffect(DiceType diceType)
        {
            if (_diceEffects.TryGetValue(diceType, out DiceEffectBase diceEffect))
                return diceEffect;

            DiceType baseType = DiceMetaDataProvider.GetBaseElementType(diceType);
            if (_diceEffects.TryGetValue(baseType, out DiceEffectBase baseEffect))
                return baseEffect;

            return _diceEffects.TryGetValue(DiceType.Normal, out DiceEffectBase normalEffect) ? normalEffect : null;
        }

        public bool TryCastNoTarget(DiceType diceType, int shotDicePip)
        {
            DiceEffectBase diceEffect = GetDiceEffect(diceType);
            if (diceEffect == null)
                return false;

            return diceEffect.TryCastWithoutTarget(this, shotDicePip);
        }

        public void SetWindRangeGizmo(float minX, float maxX, float centerY, float bandHalfHeight)
        {
            _hasWindRangeGizmo = true;
            _windRangeGizmoCenter = new Vector3((minX + maxX) * 0.5f, centerY, 0f);
            _windRangeGizmoSize = new Vector3(
                Mathf.Max(0.1f, maxX - minX),
                Mathf.Max(0.1f, bandHalfHeight * 2f),
                0f);
        }

        public void HitMonster(Monster target, DiceType diceType, int damage)
        {
            // 시너지 보스 대미지 버프. 걸린 게 없으면 그대로라 골든 기준선이 안 움직인다.
            damage = SynergyBuffs.ApplyBoss(damage, target.IsStageBoss);
            int appliedDamage = target.TakeDamage(damage);

            // 다이스별 기여도. <b>이 한 줄이 전부인 것이 요점이다</b> — 다이스 효과
            // 아홉 개가 전부 이 함수를 지나므로(범위·연쇄·다단 포함) 여기만 잡으면 새지 않는다.
            //
            // <b>0 이하일 때도 부른다.</b> 보호막에 막힌 타격은 0 을 돌려주는데, 그것을
            // 셀지 말지는 추적기가 정한다 — 호출부가 거르면 판단이 두 곳으로 갈린다.
            battle.Contribution.Record(diceType, appliedDamage);

            if (appliedDamage <= 0)
                return;

            GameObject dtObj = battle.DamageTexts.GetDamageText();
            dtObj.transform.position = target.transform.position;
            dtObj.transform.ResetLocalZ();
            Color typeColor = DiceMetaDataProvider.GetColor(diceType);
            dtObj.GetComponent<DamageText>().SetText(appliedDamage, typeColor);
        }

        /// <summary>
        /// 방어력을 무시하는 고정 피해 한 방(방깎 T1). <see cref="HitMonster"/> 와 같이 딜미터·피해 숫자를 남긴다.
        /// </summary>
        public void HitMonsterFixed(Monster target, DiceType diceType, int damage)
        {
            if (target == null || damage <= 0)
                return;

            int appliedDamage = target.TakeDamage(damage, true);
            battle.Contribution.Record(diceType, appliedDamage);
            if (appliedDamage <= 0)
                return;

            GameObject dtObj = battle.DamageTexts.GetDamageText();
            dtObj.transform.position = target.transform.position;
            dtObj.transform.ResetLocalZ();
            dtObj.GetComponent<DamageText>().SetText(appliedDamage, DiceMetaDataProvider.GetColor(diceType));
        }

        /// <summary>다이스 효과 밖(자리 효과 번개 등)에서 이펙트를 한 번 띄운다. 풀이 비면 조용히 넘어간다.</summary>
        public void PlayEffectAt(DiceType diceType, Vector3 position)
        {
            BulletEffect effect = battle.BulletEffects.GetBullet(diceType, EffectID.S);
            if (effect == null)
                return;

            effect.transform.position = position;
            effect.PlayEffect();
        }

        public void PlayHit(Monster rootTarget, DiceType diceType, int shotDicePip)
        {
            if (rootTarget == null)
                return;

            DiceType attackType = diceType;
            DiceEffectBase diceEffect = GetDiceEffect(attackType);

            // 승급 효과의 타 단위 배수. 타임 T2 가 건 일회성 배수를 받아 쓰고 비운다.
            _shotScale = PendingShotScale > 0f ? PendingShotScale : 1f;
            PendingShotScale = 1f;

            // 킹파이어 자리 효과(T1~): 이웃 다이스 공격력 +30%. 여러 킹파이어에 둘러싸여도 한 번만.
            _shotScale *= PromotionCombat.KingFireAura(battle, CurrentSourceDice);
            _targetScale.Clear();
            _currentCritical = false;

            hitmonsters.Clear();
            hitmonsters.Add(rootTarget);
            diceEffect?.BuildTargets(this, rootTarget, hitmonsters);

            // 시너지 다이스계는 "N회 공격" 을 샷 단위로 센다(범위·연쇄로 여러 마리를 쳐도 1회).
            battle.Game?.Synergy?.NotifyShot(attackType);

            int myDicePip = Mathf.Max(1, shotDicePip);
            int diceLevel = DiceLevelManager.Instance != null ? DiceLevelManager.Instance.GetLevel(attackType) : 1;
            int damage = DiceMetaDataProvider.CalculateDamage(attackType, myDicePip, diceLevel);

            // 배수 3단(크리 → 일반 lv12 더블 → 유물)의 산술은 OJ.Core 의 CriticalFormula 로 내려갔다.
            // 여기 남은 것은 순수 함수가 될 수 없는 것뿐이다 — 난수, 싱글톤 조회, DiceType 판정,
            // 그리고 ConsumeAttackDamageMultiplier(읽기가 아니라 쓰기다).
            //
            // <b>아래 네 줄의 차례를 바꾸지 마라.</b> 크리 난수 → 크리배수 조회 → 더블 난수 →
            // 유물 소모 순서가 원본(141~147줄)과 같아야 한다. 값이 아니라 난수열과 유물
            // 1회성 효과가 여기에 걸려 있다. 단축평가(&&)도 그대로다 — 크리 확률이 0 이면
            // 난수를 뽑지 않고, 일반 다이스가 아니거나 lv<12 면 역시 뽑지 않는다.
            float critChance = DiceMetaDataProvider.GetGlobalCriticalChancePercent();

            // 스턴 T2: 기절한 적을 맞히는 공격은 크리티컬 확률 +30%p. 조건이 안 맞으면 값이 그대로라 난수열도 그대로다.
            if (rootTarget.IsStunnedNow && OJ.Dice.PromotionManager.TierOf(DiceType.Stun) >= 2)
                critChance += OJ.Core.PromotionEffectRules.StunCritBonus * 100f;

            bool criticalHit = CriticalFormula.IsCriticalChanceActive(critChance)
                               && CriticalFormula.RollHitsCritical(Random.value, critChance);

            // 크리가 안 떴으면 배수를 조회하지 않는다(원본도 if 안에서만 불렀다).
            // 이때 넘기는 1f 는 ApplyCritical 이 criticalHit=false 라 쓰지 않는 자리채움이다.
            float criticalDamageMultiplier = criticalHit
                ? DiceMetaDataProvider.GetGlobalCriticalDamageMultiplier()
                : 1f;

            bool doubleHit = attackType == DiceType.Normal
                             && CriticalFormula.IsDoubleHitLevel(diceLevel)
                             && CriticalFormula.RollHitsDoubleHit(Random.value);

            // 매니저 유무를 bool 로 따로 넘긴다. 3단은 곱만 하는 것이 아니라 하한 1 을 같이
            // 걸기 때문에 "유물 없음"과 "배수 1f"가 damage=0 에서 갈린다.
            bool relicMultiplierApplies = RelicManager.Instance != null;
            float relicDamageMultiplier = relicMultiplierApplies
                ? RelicManager.Instance.ConsumeAttackDamageMultiplier()
                : 1f;

            damage = CriticalFormula.ApplyCritical(
                damage, criticalHit, criticalDamageMultiplier, doubleHit, relicMultiplierApplies, relicDamageMultiplier);
            _currentCritical = criticalHit;
            if (_shotScale != 1f)
                damage = Mathf.Max(1, Mathf.RoundToInt(damage * _shotScale));

            // 아래는 데미지가 아니라 SP 다. 임계 9 와 0.2f 를 CriticalFormula 로 끌어오지 않은 것은
            // 값이 우연히 겹칠 뿐 다른 기능이기 때문이다 — 합치면 한쪽 조정이 양쪽을 움직인다.
            // 8.3b: 기존 ?. 는 지웠다. 소환 시스템은 같은 씬에 상주하므로 여기서 null 이면
            // 그것은 사고다 — 조용히 SP 를 삼키는 대신 터져야 한다. 난수를 뽑는 조건식은
            // 그대로라 SP 판정의 난수열은 바뀌지 않는다.
            if (attackType == DiceType.Normal && diceLevel >= OJ.Core.DiceMilestoneLevels.Second && Random.value <= 0.2f)
                battle.Summon.AddSP(5);

            _currentDamage = damage;
            _currentDiceLevel = diceLevel;
            _currentShotDicePip = myDicePip;
            _currentAttackType = attackType;
            _currentRootTarget = rootTarget;

            if (attackType == DiceType.KingNormal && diceEffect is KingNormalDiceEffect kingNormalEffect)
            {
                PlayKingNormalMultiHit(rootTarget, attackType, damage, kingNormalEffect);
            }
            else
            {
                for (int i = 0; i < hitmonsters.Count; ++i)
                {
                    Monster target = hitmonsters[i];
                    if (target == null || target.gameObject.activeInHierarchy == false)
                        continue;

                    if (diceEffect == null || diceEffect.ShouldApplyDamage)
                        HitMonster(target, attackType, ScaledFor(target, damage));

                    diceEffect?.ApplyOnHit(this, target);
                }
            }

            // 킹아이스·킹썬더 자리 효과(T2~): 이웃 다이스의 타는 첫 대상에게 한 번 둔화·번개를 더한다.
            PromotionCombat.OnNeighborHit(battle, CurrentSourceDice, rootTarget, damage);

            _currentDamage = 0;
            _currentDiceLevel = 1;
            _currentShotDicePip = 1;
            _currentAttackType = DiceType.Max;
            _currentRootTarget = null;
            _currentCritical = false;
            _shotScale = 1f;
            _targetScale.Clear();
            CurrentSourceDice = null;
        }

        private void PlayKingNormalMultiHit(Monster rootTarget, DiceType attackType, int totalDamage, KingNormalDiceEffect diceEffect)
        {
            int firstHitDamage = Mathf.Max(1, Mathf.RoundToInt(totalDamage * 0.7f));
            int followUpDamage = Mathf.Max(1, Mathf.RoundToInt(totalDamage * 0.1f));
            Vector3 areaCenter = rootTarget.transform.position;
            List<Monster> fixedTargets = new List<Monster>(hitmonsters);

            // 승급 T3(★): 크리티컬이 뜨면 4연타(첫 타 70% 포함)를 통째로 한 번 더 한다. 이 타는 크리 피해로 계산돼
            // 있으므로 이어지는 4연타도 전부 크리다.
            int kingNormalTier = OJ.Dice.PromotionManager.TierOf(DiceType.KingNormal);
            int rounds = kingNormalTier >= 3 && _currentCritical
                ? 1 + OJ.Core.PromotionEffectRules.KingNormalCritExtraRounds
                : 1;
            int totalHits = KingNormalDiceEffect.TotalHitCount * rounds;

            diceEffect.PlayImpactEffect(areaCenter);
            ApplyKingNormalHit(attackType, firstHitDamage, diceEffect, fixedTargets, kingNormalTier, areaCenter);

            if (totalHits > 1)
                StartCoroutine(PlayKingNormalFollowUpHits(attackType, firstHitDamage, followUpDamage, diceEffect, fixedTargets, totalHits, kingNormalTier, areaCenter));
        }

        private IEnumerator PlayKingNormalFollowUpHits(
            DiceType attackType, int firstHitDamage, int damage, KingNormalDiceEffect diceEffect, List<Monster> fixedTargets,
            int totalHits, int tier, Vector3 areaCenter)
        {
            WaitForSeconds delay = new WaitForSeconds(KingNormalDiceEffect.MultiHitInterval);

            for (int i = 1; i < totalHits; i++)
            {
                yield return delay;

                // 다음 4연타의 첫 타(승급 T3 크리 추가분)는 70% 로 다시 시작한다.
                bool roundStart = i % KingNormalDiceEffect.TotalHitCount == 0;
                if (roundStart)
                    diceEffect.PlayImpactEffect(areaCenter);
                ApplyKingNormalHit(attackType, roundStart ? firstHitDamage : damage, diceEffect, fixedTargets, tier, areaCenter);

                // 승급 T1: 4연타의 마지막 타는 근처의 다른 적 한 명도 관통한다.
                if (tier >= 1 && i == totalHits - 1)
                {
                    Monster pierced = PromotionCombat.Nearest(
                        battle, areaCenter, OJ.Core.PromotionEffectRules.KingNormalPierceRadius, null,
                        m => !fixedTargets.Contains(m));
                    if (pierced != null)
                        HitMonster(pierced, attackType, damage);
                }
            }
        }

        private void ApplyKingNormalHit(
            DiceType attackType, int damage, KingNormalDiceEffect diceEffect, List<Monster> fixedTargets,
            int tier, Vector3 areaCenter)
        {
            if (diceEffect == null || fixedTargets == null)
                return;

            for (int i = 0; i < fixedTargets.Count; i++)
            {
                Monster target = fixedTargets[i];
                bool gone = target == null || target.gameObject.activeInHierarchy == false;

                // 승급 T2: 처치되어 빈 타는 버려지지 않고 다음 적에게 이어진다.
                if (gone && tier >= 2)
                {
                    Monster next = PromotionCombat.Nearest(
                        battle, areaCenter, OJ.Core.PromotionEffectRules.KingNormalRetargetRadius, null,
                        m => !fixedTargets.Contains(m));
                    if (next != null)
                    {
                        fixedTargets[i] = next;
                        target = next;
                        gone = false;
                    }
                }

                if (gone)
                    continue;

                HitMonster(target, attackType, damage);
            }
        }

        public IEnumerator HitColorEffect(Monster target, DiceType elementType)
        {
            yield return null;
        }

        public int GetThunderTargetCount(DiceType diceType)
        {
            int level = DiceLevelManager.Instance != null ? DiceLevelManager.Instance.GetLevel(diceType) : 1;
            int count = DiceMetaDataProvider.GetThunderTargetCount(level);
            if (EquipmentManager.Instance != null)
                count += EquipmentManager.Instance.GetThunderChainExtraCount(DiceType.Thunder);
            if (RelicManager.Instance != null)
                count += RelicManager.Instance.GetThunderExtraTargetCount(diceType);
            return Mathf.Max(0, count);
        }

        public void ShowTrail(Transform start, Transform end)
        {
        }

        public Dictionary<T, List<T>> GetNPerTarget_NoGlobalDup<T>(
            List<T> allMonsters,
            List<T> targetMonsters,
            int pickPerTarget)
        {
            var result = new Dictionary<T, List<T>>();
            var globalUsed = new HashSet<T>();
            var allTargetsSet = new HashSet<T>(targetMonsters);

            foreach (var target in targetMonsters)
            {
                var filtered = new List<T>();

                foreach (var monster in allMonsters)
                {
                    if (allTargetsSet.Contains(monster)) continue;
                    if (globalUsed.Contains(monster)) continue;

                    filtered.Add(monster);
                }

                Shuffle(filtered);

                int countToPick = Mathf.Min(pickPerTarget, filtered.Count);
                var picked = filtered.GetRange(0, countToPick);

                foreach (var p in picked)
                    globalUsed.Add(p);

                result[target] = picked;
            }

            return result;
        }

        private void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        public IFFType GetEnemyIFFType(IFFType iFFType)
        {
            if (iFFType == IFFType.IFF_Foe)
                return IFFType.IFF_Friend;

            return IFFType.IFF_Foe;
        }

        public List<Monster> GetRedHitTarget(Vector2 pos, IFFType ActorType, float range, int targetCount, Monster fixSkillHitReceiver)
        {
            int searchLayer = LayerMask.NameToLayer(GetEnemyIFFType(ActorType).ToString());
            searchLayer = 1 << searchLayer;

            Collider2D[] colliders;
            int colliderCount;

            if (targetCount < 0)
            {
                colliders = Physics2D.OverlapCircleAll(pos, range, searchLayer);
                colliderCount = colliders.Length;
            }
            else
            {
                if (_recvColliderPools.ContainsKey(targetCount) == false)
                {
                    colliders = new Collider2D[targetCount];
                    _recvColliderPools.Add(targetCount, colliders);
                }
                else
                {
                    colliders = _recvColliderPools[targetCount];
                }

                ContactFilter2D filter = new ContactFilter2D();
                filter.SetLayerMask(searchLayer);
                filter.useTriggers = false;
                colliderCount = Physics2D.OverlapCircle(pos, range, filter, colliders);
            }

            if (ActorType == IFFType.IFF_Friend)
            {
                drawGizmoPos = pos;
                drawGizmoRadius = range;
            }

            _skillHitReceivers.Clear();

            bool needAddRecver = fixSkillHitReceiver != null;

            for (int i = 0; i < colliderCount; i++)
            {
                if (colliders[i] == null)
                    continue;

                Monster skillHitReceiver = colliders[i].gameObject.GetComponent<Monster>();
                _skillHitReceivers.Add(skillHitReceiver);

                if (needAddRecver && skillHitReceiver == fixSkillHitReceiver)
                    needAddRecver = false;
            }

            if (needAddRecver)
            {
                if (targetCount < 0)
                    _skillHitReceivers.Add(fixSkillHitReceiver);
                else
                {
                    if (_skillHitReceivers.Count == 0)
                        _skillHitReceivers.Add(fixSkillHitReceiver);
                    else if (_skillHitReceivers.Count < targetCount)
                        _skillHitReceivers.Add(fixSkillHitReceiver);
                    else
                        _skillHitReceivers[_skillHitReceivers.Count - 1] = fixSkillHitReceiver;
                }
            }

            return _skillHitReceivers;
        }

        public List<Monster> GetMonstersInOrientedBox(
            Vector2 origin,
            Vector2 direction,
            float halfLength,
            float halfWidth,
            int maxTargets,
            Monster forceInclude = null)
        {
            List<Monster> results = new List<Monster>();

            // 8.3b: 매니저 자체의 null 검사는 지웠다(같은 씬에 상주하므로 없을 수 없다).
            // 반면 activeMonsters 는 매니저의 내부 상태라 창구가 보증하는 것이 아니어서 남긴다.
            if (battle.Monsters.activeMonsters == null)
                return results;

            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.down;
            Vector2 side = new Vector2(-dir.y, dir.x);
            float minForward = -halfLength;
            float maxForward = halfLength;
            float width = Mathf.Max(0.01f, halfWidth);

            float engageLineY = battle.Monsters.EngageLineY;
            for (int i = 0; i < battle.Monsters.activeMonsters.Count; i++)
            {
                Monster monster = battle.Monsters.activeMonsters[i];
                if (monster == null || monster.gameObject.activeInHierarchy == false)
                    continue;

                // 교전선 위에서 막 나온 몬스터는 관통에 휘말려도 죽지 않는다 — 아직 안 보인다.
                if (!OJ.Core.EngageLine.IsEngaged(monster.transform.position.y, engageLineY))
                    continue;

                Vector2 delta = (Vector2)monster.transform.position - origin;
                float forward = Vector2.Dot(delta, dir);
                if (forward < minForward || forward > maxForward)
                    continue;

                float lateral = Mathf.Abs(Vector2.Dot(delta, side));
                if (lateral > width)
                    continue;

                results.Add(monster);
                if (maxTargets > 0 && results.Count >= maxTargets)
                    break;
            }

            if (forceInclude != null
                && forceInclude.gameObject.activeInHierarchy
                && results.Contains(forceInclude) == false)
            {
                if (maxTargets <= 0 || results.Count < maxTargets)
                {
                    results.Add(forceInclude);
                }
                else if (results.Count > 0)
                {
                    results[results.Count - 1] = forceInclude;
                }
            }

            return results;
        }

        public Vector3 drawGizmoPos;
        public float drawGizmoRadius;
        private void OnDrawGizmos()
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(drawGizmoPos, drawGizmoRadius);

            if (_hasWindRangeGizmo)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireCube(_windRangeGizmoCenter, _windRangeGizmoSize);

                float halfWidth = _windRangeGizmoSize.x * 0.5f;
                Gizmos.DrawLine(
                    new Vector3(_windRangeGizmoCenter.x - halfWidth, _windRangeGizmoCenter.y, 0f),
                    new Vector3(_windRangeGizmoCenter.x + halfWidth, _windRangeGizmoCenter.y, 0f));
            }
        }
    }
}
