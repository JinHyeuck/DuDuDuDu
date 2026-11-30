using System.Collections.Generic;
using OJ.Core;
using UnityEngine;
using OJ.Element;
using OJ.Equipment;
using OJ.Hunting;
using OJ.Relic;
using OJ.Utils;

using OJ.DI;
namespace OJ.Dice
{
    public static class DiceMetaDataProvider
    {
        // GlobalDamageBalanceMultiplier / KingDiceDamageMultiplier 는 DamageFormula 로 옮겼다.
        // 여기 복사본을 남겨 두면 둘이 조용히 갈라져 데미지가 어긋나므로 일부러 지웠다.
        // 값이 필요하면 DamageFormula.GlobalDamageBalanceMultiplier 를 참조할 것.
        // 전 다이스 공통 쿨타임 배수. 2 → 1 (2026-10-13, 쿨타임 반토막).
        private const float CooldownBalanceMultiplier = 1f;
        private static DiceMetaDataDatabase database;
        private static bool missingDatabaseLogged;
        private static Dictionary<DiceType, DiceMetaDataDatabase.DiceMeta> defaults;

        public static DiceMetaDataDatabase Database
        {
            get
            {
                if (database != null)
                    return database;

                StaticResource resource = StaticResource.Instance;
                if (resource != null && resource.DiceMetaDataDatabase != null)
                {
                    database = resource.DiceMetaDataDatabase;
                    return database;
                }

                // 예전에는 Resources.Load("DiceMetaDataDatabase") 로 물러섰다. 그런데 그 에셋은
                // Assets/ScriptableObject/ 에 있어 Resources 규약 밖이다 — 이 폴백은 한 번도
                // 성공한 적이 없고, 실패를 조용히 코드 기본값으로 덮기만 했다. (2.2)
                LogMissingDatabaseOnce();
                return null;
            }
        }

        private static void LogMissingDatabaseOnce()
        {
            if (missingDatabaseLogged)
                return;

            missingDatabaseLogged = true;
            Debug.LogError(
                "DiceMetaDataDatabase 를 찾지 못했다. StaticResource 프리팹의 슬롯이 비었거나 " +
                "StaticResource 자체가 만들어지지 않았다. 이 상태에서도 게임은 굴러가지만 " +
                "다이스 수치가 전부 코드 기본값이라 에셋을 고쳐도 반영되지 않는다.");
        }

        /// <summary>
        /// 에셋이 정본이다. (4.3)
        ///
        /// 예전에는 에셋 meta 를 찾은 뒤 <c>MergeMeta</c> 로 코드 기본값과 합쳤다. 그 표는 필드마다
        /// 어느 쪽이 이길지 못박아 뒀는데, 수치(baseAttack / baseCooldown / 강화 비용 4종) · 표시
        /// 문구(displayName / description / milestones) · 등급 플래그
        /// (isMythic / summonable / canMerge / showStarUI)가 <b>전부 코드 쪽</b>이었다.
        /// 에셋에서 이기던 것은 시각 참조(icon / color / projectileSprite / primaryEffect /
        /// effectPrefabs)와 elementType 뿐이다. 즉 에셋의 수치를 고쳐도 게임에는 반영되지 않았고,
        /// 그 사실이 조용했다.
        ///
        /// 이제 에셋에 그 DiceType 이 있으면 <b>에셋 meta 를 그대로</b> 돌려준다. 반환값은 에셋의
        /// 실제 인스턴스다 — 복사본이 아니므로 <b>호출자가 고치면 에셋이 더러워진다.</b> 현재
        /// 호출자는 전부 읽기만 한다(UI 표시 · ElementUpgradeManager 의 원소 합산). 읽기 전용을
        /// 깨는 호출자를 새로 만들지 말 것.
        ///
        /// 코드 기본값은 <b>에셋이 통째로 없거나 그 DiceType 이 등재되지 않은 경우에만</b> 쓴다.
        /// 그때는 위 <see cref="Database"/> 게터가 LogError 로 한 번 크게 운다. (2.2)
        /// </summary>
        public static DiceMetaDataDatabase.DiceMeta GetMeta(DiceType diceType)
        {
            if (Database != null && Database.TryGet(diceType, out var meta))
                return meta;

            EnsureDefaults();
            defaults.TryGetValue(diceType, out var fallback);
            return fallback;
        }

#if UNITY_EDITOR
        /// <summary>
        /// 코드 기본값 표. <b>런타임은 이걸 거의 쓰지 않는다</b> — 에셋이 정본이고, 여기는
        /// 에셋이 없을 때의 방어선일 뿐이다.
        ///
        /// 노출하는 이유는 하나다. 4단계에서 MergeMeta 를 걷어내자 그동안 코드가 덮어쓰고 있던
        /// 표시 문구(description/milestones)가 에셋의 낡은 판으로 드러났다. 그 문구를 에셋으로
        /// 옮기는 에디터 도구가 원본을 읽어야 해서 열어 둔다. UNITY_EDITOR 밖에서는 존재하지 않는다.
        /// </summary>
        public static IReadOnlyDictionary<DiceType, DiceMetaDataDatabase.DiceMeta> EditorOnlyCodeDefaults
        {
            get
            {
                EnsureDefaults();
                return defaults;
            }
        }
#endif

        /// <summary>
        /// 다이스를 한 칸 올리는 비용. <b>카피 장수만 든다 — 골드는 없다.</b>
        ///
        /// 장수는 <see cref="DiceCopyCurve"/> 가 정본이고 <b>다이스 종류와 무관하다</b>(기본·레어·킹
        /// 모두 같은 장수 — 성능 차이는 카피 한 장의 값어치가 갖는다). 예전에는 에셋의
        /// <c>baseGoldCost/goldCostPerLevel/baseScrollCost/scrollCostPerLevel</c> 네 값으로 일차식을
        /// 만들었는데, 그 필드는 에셋에 남아 있어도 <b>더 이상 읽지 않는다</b>.
        /// 반환형의 첫 칸(골드)을 남긴 것은 호출부 여덟 곳의 모양을 지키기 위해서다 — 항상 0 이다.
        /// </summary>
        public static (int goldCost, int scrollCost) GetUpgradeCost(DiceType diceType, int currentLevel)
        {
            if (diceType == DiceType.Max)
                return (0, 0);

            return (0, DiceCopyCurve.CopiesToLevelUp(currentLevel));
        }

        public static Color GetColor(DiceType diceType)
        {
            var meta = GetMeta(diceType);
            if (meta != null && meta.color.a > 0f)
                return meta.color;

            DiceType baseType = GetBaseElementType(diceType);
            if (baseType != diceType)
            {
                var baseMeta = GetMeta(baseType);
                if (baseMeta != null)
                    return baseMeta.color;
            }

            return Color.white;
        }

        public static Sprite GetIcon(DiceType diceType)
        {
            var meta = GetMeta(diceType);
            if (meta != null && meta.icon != null)
                return meta.icon;

            DiceType baseType = GetBaseElementType(diceType);
            if (baseType != diceType)
            {
                var baseMeta = GetMeta(baseType);
                if (baseMeta != null)
                    return baseMeta.icon;
            }

            return null;
        }

        /// <summary>
        /// 성급을 아는 자리의 아이콘. 그 성급 그림이 있으면 그것, 없으면 <see cref="GetIcon(DiceType)"/>.
        /// </summary>
        public static Sprite GetIcon(DiceType diceType, int star)
        {
            var meta = GetMeta(diceType);
            if (meta != null && meta.starIcons != null)
            {
                int index = star - 1;
                if (index >= 0 && index < meta.starIcons.Length && meta.starIcons[index] != null)
                    return meta.starIcons[index];
            }

            return GetIcon(diceType);
        }

        /// <summary>
        /// 성급이 그림으로 드러나는가. 그렇다면 "x4" 같은 숫자 표기는 겹친다.
        /// </summary>
        public static bool HasStarIcons(DiceType diceType)
        {
            var meta = GetMeta(diceType);
            return meta != null && meta.starIcons != null && meta.starIcons.Length > 1;
        }

        public static Sprite GetProjectileSprite(DiceType diceType)
        {
            var meta = GetMeta(diceType);
            if (meta != null && meta.projectileSprite != null)
                return meta.projectileSprite;

            DiceType baseType = GetBaseElementType(diceType);
            if (baseType != diceType)
            {
                var baseMeta = GetMeta(baseType);
                if (baseMeta != null)
                    return baseMeta.projectileSprite;
            }

            return null;
        }

        public static BulletEffect GetPrimaryEffect(DiceType diceType)
        {
            var meta = GetMeta(diceType);
            if (meta != null && meta.primaryEffect != null)
                return meta.primaryEffect;

            DiceType baseType = GetBaseElementType(diceType);
            if (baseType != diceType)
            {
                var baseMeta = GetMeta(baseType);
                if (baseMeta != null)
                    return baseMeta.primaryEffect;
            }

            return null;
        }

        public static List<BulletEffect> GetEffectPrefabs(DiceType diceType)
        {
            var meta = GetMeta(diceType);
            if (meta != null && meta.effectPrefabs != null && meta.effectPrefabs.Count > 0)
                return meta.effectPrefabs;

            DiceType baseType = GetBaseElementType(diceType);
            if (baseType != diceType)
            {
                var baseMeta = GetMeta(baseType);
                if (baseMeta != null)
                    return baseMeta.effectPrefabs;
            }

            return null;
        }

        public static bool IsMythic(DiceType diceType)
        {
            var meta = GetMeta(diceType);
            return meta != null && meta.isMythic;
        }

        public static bool IsSummonable(DiceType diceType)
        {
            var meta = GetMeta(diceType);
            if (meta == null)
                return true;
            return meta.summonable && !meta.isMythic;
        }

        public static bool CanMerge(DiceType diceType)
        {
            var meta = GetMeta(diceType);
            if (meta == null)
                return true;
            return meta.canMerge;
        }

        public static bool ShowStarUI(DiceType diceType)
        {
            var meta = GetMeta(diceType);
            if (meta == null)
                return true;
            return meta.showStarUI;
        }

        /// <summary>
        /// 이 다이스가 속한 계통의 기본 다이스. <b>진화 배선의 역방향이다.</b>
        ///
        /// 쓰이는 곳이 둘이다. 하나는 아이콘·색·투사체·이펙트의 폴백(위 Get* 들) —
        /// 상위 다이스가 자기 리소스를 안 갖고 있으면 계통의 기본 것을 빌린다.
        /// 다른 하나가 더 중요하다: <c>AttackContent.GetDiceEffect</c> 가 이 함수로
        /// <b>실제 전투 효과를 고른다.</b> 여기가 어긋나면 화면과 데미지가 갈린다.
        ///
        /// <b>Stun 과 Time 을 고쳤다.</b> 예전에는 <c>Stun → Thunder</c>,
        /// <c>Time → Normal</c> 이었는데, 같은 파일의 킹 조합식은
        /// <c>KingPoison ← Stun</c>·<c>KingThunder ← Time</c> 이라고 적고 있었다.
        /// 두 표가 서로 다른 계통을 가리켰고, 특수 다이스가 원소를 두 개씩 들고 있어
        /// (Stun = Light+Dark) 어느 쪽도 틀렸다고 말하기 어려웠던 것이 원인이다.
        /// 이제 원소가 계통마다 하나이므로 표도 하나다 —
        /// <see cref="DiceEvolution"/> 의 진화 배선과 정확히 짝이 맞는다.
        /// </summary>
        public static DiceType GetBaseElementType(DiceType diceType)
        {
            switch (diceType)
            {
                case DiceType.KingNormal:
                case DiceType.Tornado:
                    return DiceType.Normal;
                case DiceType.KingFire:
                case DiceType.ArmorBreak:
                    return DiceType.Fire;
                case DiceType.KingIce:
                case DiceType.Wind:
                    return DiceType.Ice;
                case DiceType.KingThunder:
                case DiceType.Time:
                    return DiceType.Thunder;
                case DiceType.KingPoison:
                case DiceType.Stun:
                    return DiceType.Poison;
                default:
                    return diceType;
            }
        }

        /// <summary>
        /// 산술은 전부 OJ.Core.DamageFormula 로 옮겼다. 여기 남은 일은 "싱글톤에서 값을 긁어모아
        /// 스냅샷을 채우는 것"뿐이다.
        ///
        /// 왜 이렇게 나눴는가: 원본은 계산 도중에 싱글톤 4종을 조회해서, 에디터 밖에서는 물론
        /// 테스트에서도 식만 따로 검증할 수 없었다. 값 수집(여기)과 식(DamageFormula)을 갈라
        /// 놓으면 식은 입력만 주면 재현된다.
        ///
        /// 반드시 지킬 것 — 싱글톤이 null 일 때 중립값이 들어가야 한다. 원본은 null 이면 블록을
        /// 통째로 건너뛰었고, 아래 지역 변수의 초기값(0 / 0f / 1f)이 그 "건너뛰기"와 산술적으로
        /// 같은 역할을 한다. 초기값을 바꾸면 매니저가 없는 상황에서 데미지가 달라진다.
        ///
        /// GetLevelDamageMultiplier / GetKingSynergyDamageMultiplier / IsKingDice 는 DiceType 을
        /// 받으므로 OJ.Core 로 내려보낼 수 없다. 여기서 미리 계산해 결과(배수·플래그)만 넘긴다.
        /// </summary>
        /// <summary>
        /// 싱글톤에서 값을 모아 스냅샷 하나로 만든다. (MIGRATION_BASELINE 5.1)
        ///
        /// <b>수집과 계산을 가르는 경계다.</b> 계산은 <see cref="DamageFormula.Calculate"/> 가
        /// 하고 거기에는 싱글톤이 하나도 없다. 여기만 씬 상태를 읽는다.
        ///
        /// <b>스냅샷은 명중 시점에 뜬다.</b> 발사 시점이 아니다 — 지금 호출부가
        /// <c>AttackContent.PlayHit</c> 이고, 총알이 날아가는 동안 장비를 바꾸거나 웨이브가
        /// 넘어가면 값이 달라진다. 어느 쪽이 옳은지가 아니라 <b>현행 동작이 명중 시점</b>이라는
        /// 것이 중요하다. 옮기면 밸런스가 조용히 바뀐다.
        ///
        /// 조회 순서도 원본 그대로다. 지금은 전부 부작용 없는 게터지만, 순서를 흩뜨려 두면
        /// 나중에 누가 상태를 건드리는 게터를 끼워 넣었을 때 원인을 못 찾는다.
        ///
        /// 매니저가 없으면 <b>산술적으로 중립인 값</b>을 넣는다(0 또는 1f). 블록을 건너뛰는 것과
        /// 중립값을 통과시키는 것이 같음은 <see cref="DamageFormula"/> 주석에 근거가 있다.
        /// </summary>
        /// <summary>레어 5종(회오리·스턴·방깎·바람·시간). 킹은 따로 센다.</summary>
        private static bool IsRareTier(DiceType diceType)
        {
            return diceType == DiceType.Tornado || diceType == DiceType.Stun || diceType == DiceType.ArmorBreak
                   || diceType == DiceType.Wind || diceType == DiceType.Time;
        }

        public static DamageInputs CaptureDamageInputs(DiceType diceType, int dicePip, int bulletLevel)
        {
            var meta = GetMeta(diceType);

            // meta 가 없으면 CalculateDamage 는 0 을 돌려준다. 그 사실은 스냅샷으로 옮겨
            // 담을 수 없다 — 퍼센트 0 으로 넣어도 하한 1 때문에 1 이 나온다.
            // 그래서 "meta 없음"은 호출부가 먼저 걸러야 하고, 여기서는 default 를 준다.
            return meta != null
                ? CaptureDamageInputs(meta, diceType, dicePip, bulletLevel)
                : default;
        }

        private static DamageInputs CaptureDamageInputs(
            DiceMetaDataDatabase.DiceMeta meta, DiceType diceType, int dicePip, int bulletLevel)
        {
            // 원본과 같은 클램프. GetLevelDamageMultiplier 는 클램프된 level 로 조회해야 한다.
            int level = Mathf.Max(1, bulletLevel);

            // 조회 순서도 원본 그대로 둔다. 지금은 전부 부작용 없는 게터지만, 순서를 흩뜨려 두면
            // 나중에 누가 상태를 건드리는 게터를 끼워 넣었을 때 원인을 못 찾는다.
            int equipmentAttackTotal = 0;
            if (EquipmentManager.Instance != null)
                equipmentAttackTotal = EquipmentManager.Instance.GetTotalEquipmentAttack();

            float levelDamageMultiplier = GetLevelDamageMultiplier(diceType, level);
            // 승급 단계마다 최종 대미지 ×1.2 (T1 1.2 / T2 1.44 / T3 1.728). 단계 0 이면 1 이라 그대로다.
            levelDamageMultiplier *= PromotionEffectRules.DamageMultiplier(PromotionManager.TierOf(diceType));
            float kingSynergyMultiplier = GetKingSynergyDamageMultiplier(diceType);
            bool isKingDice = IsKingDice(diceType);

            float attackPercent = 0f;
            int attackFlat = 0;
            int earlyWaveFlat = 0;
            float finalDamagePercent = 0f;

            // 8.3b: static 클래스라 주입받을 자리가 없다. 정적 접근자를 남기는 예외 둘 중
            // 하나가 여기다(다른 하나는 개발 도구). 인스턴스 서비스로 바꾸는 것은 사용처가
            // 148곳/37파일이고 골든으로 잠긴 데미지 경로를 지나므로 8.3b 의 범위가 아니다.
            IBattleRefs battle = GameContainer.Battle;

            if (EquipmentManager.Instance != null)
            {
                attackPercent = EquipmentManager.Instance.GetAttackPercentBonus(diceType);
                attackFlat = EquipmentManager.Instance.GetAttackFlatBonus(diceType);

                // GameManager 가 없으면 0 웨이브로 조회한다. 이 조회 자체를 건너뛰는 게 아니라
                // "웨이브 0"으로 묻는 것이 원본 동작이다 — 초반 웨이브 보너스가 붙을 수 있다.
                int currentWave = 0;
                if (battle.IsActive)
                    currentWave = battle.Game.CurrentWaveIndex;
                earlyWaveFlat = EquipmentManager.Instance.GetFirstNWavesDamageFlatBonus(diceType, currentWave);
                finalDamagePercent = EquipmentManager.Instance.GetFinalDamagePercentBonus(diceType);
            }

            float elementUpgradeMultiplier = 1f;
            if (battle.IsActive)
                elementUpgradeMultiplier = battle.ElementUpgrade.GetTotalBonusMultiplier(diceType);

            float relicDamageMultiplier = 1f;
            if (RelicManager.Instance != null)
                relicDamageMultiplier = RelicManager.Instance.GetDamageMultiplier(diceType);

            // 시너지 버프(공격력·속성·다이스). 유물과 같은 "합산 뒤 한 번 곱" 층이라 같은 칸에 곱한다.
            // 걸린 게 없으면 1 이라 골든 기준선이 그대로다.
            relicDamageMultiplier *= SynergyBuffs.DamageMultiplier(
                (int)diceType, OJ.Synergy.SynergyRunManager.ElementsOf(diceType, meta));

            return new DamageInputs
            {
                DiceBaseAttackPercent = meta.baseAttackPercent,
                DiceAttackPercentPerLevel = meta.attackPercentPerLevel,
                DicePip = dicePip,
                BulletLevel = bulletLevel,
                EquipmentAttackTotal = equipmentAttackTotal,
                LevelDamageMultiplier = levelDamageMultiplier,
                KingSynergyMultiplier = kingSynergyMultiplier,
                IsKingDice = isKingDice,
                DiceTier = isKingDice ? 2 : IsRareTier(diceType) ? 1 : 0,
                AttackPercentBonus = attackPercent,
                AttackFlatBonus = attackFlat,
                EarlyWaveFlatBonus = earlyWaveFlat,
                FinalDamagePercentBonus = finalDamagePercent,
                ElementUpgradeMultiplier = elementUpgradeMultiplier,
                RelicDamageMultiplier = relicDamageMultiplier
            };
        }

        public static int CalculateDamage(DiceType diceType, int dicePip, int bulletLevel)
        {
            // meta 를 여기서 한 번만 읽어 넘긴다. 공개 오버로드를 부르면 GetMeta 가 두 번
            // 불리는데, 원본은 한 번이었다. 지금은 부작용 없는 조회라 값이 같지만 호출
            // 횟수를 바꾸지 않는 편이 맞다 — 나중에 누가 GetMeta 에 부작용을 넣으면 두 배가 된다.
            var meta = GetMeta(diceType);
            if (meta == null)
                return 0;

            return DamageFormula.Calculate(CaptureDamageInputs(meta, diceType, dicePip, bulletLevel));
        }

        private static bool IsKingDice(DiceType diceType)
        {
            switch (diceType)
            {
                case DiceType.KingNormal:
                case DiceType.KingFire:
                case DiceType.KingIce:
                case DiceType.KingThunder:
                case DiceType.KingPoison:
                    return true;
                default:
                    return false;
            }
        }

        public static float GetBaseCooldown(DiceType diceType)
        {
            var meta = GetMeta(diceType);
            if (meta != null && meta.baseCooldown > 0f)
                return meta.baseCooldown;

            return 3f;
        }

        public static float GetCooldown(DiceType diceType, int diceStar)
        {
            float baseCooldown = Mathf.Clamp(GetBaseCooldown(diceType), 0.1f, 10f);
            int star = Mathf.Max(1, diceStar);
            float cooldown = baseCooldown * Mathf.Pow(1.2f, star - 1) * CooldownBalanceMultiplier;
            if (BalanceProfile.Active)
                cooldown *= BalanceProfile.CooldownMultiplier;

            // 웨이브 이벤트의 "다음 웨이브 공격 속도" 효과. 아무것도 안 걸렸으면 1 이다.
            cooldown *= WaveBuffs.CooldownMultiplier;
            int level = DiceLevelManager.Instance != null ? DiceLevelManager.Instance.GetLevel(diceType) : 1;
            cooldown *= GetLevelCooldownMultiplier(diceType, level);

            if (EquipmentManager.Instance != null)
            {
                float reducePercent = EquipmentManager.Instance.GetCooldownReductionPercent(diceType);
                cooldown *= Mathf.Max(0.05f, 1f - reducePercent);
            }

            if (RelicManager.Instance != null)
            {
                float relicReducePercent = RelicManager.Instance.GetCooldownReductionPercent() * 0.01f;
                cooldown *= Mathf.Max(0.05f, 1f - relicReducePercent);
            }

            return cooldown;
        }

        /// <summary>
        /// 이 다이스가 지금 장비 공격력의 몇 배를 때리는가. <b>UI 표기용</b>이다.
        ///
        /// 데미지 자체는 <see cref="CalculateDamage"/> 가 내놓고 그 안에 이 비율이 이미
        /// 들어 있다. 이것을 따로 여는 것은 화면에 "장비 공격력의 150%" 처럼 비율을
        /// 같이 적기 위해서다 — 개편 뒤에는 그 비율이 다이스의 정체성이라, 숫자만 보여 주면
        /// 왜 커졌는지(장비를 올렸는가 다이스를 올렸는가)가 안 보인다.
        ///
        /// meta 가 없으면 0 이다. 1f 를 돌려주면 "100%" 가 화면에 떠서 에셋 사고가
        /// 정상값으로 보인다.
        /// </summary>
        public static float GetAttackPercent(DiceType diceType, int level)
        {
            var meta = GetMeta(diceType);
            if (meta == null)
                return 0f;

            return DamageFormula.AttackPercent(meta.baseAttackPercent, meta.attackPercentPerLevel, level);
        }

        public static float GetLevelDamageMultiplier(DiceType diceType, int level)
        {
            // 옛 Lv3 마일스톤(최종 대미지 +10~30%)은 <b>기본 수치로 합쳤다</b> — 레벨과 무관한 상수다.
            float multiplier = 1f;
            switch (diceType)
            {
                case DiceType.Normal:
                case DiceType.Thunder:
                case DiceType.Fire:
                case DiceType.Ice:
                case DiceType.Poison:
                case DiceType.Stun:
                case DiceType.ArmorBreak:
                    multiplier *= 1.1f;
                    break;
                case DiceType.KingNormal:
                    multiplier *= 1.3f;
                    break;
                case DiceType.KingFire:
                case DiceType.KingIce:
                case DiceType.KingPoison:
                    multiplier *= 1.2f;
                    break;
            }

            if (diceType == DiceType.Tornado && level >= OJ.Core.DiceMilestoneLevels.Third)
                multiplier *= 1.3f;
            if (diceType == DiceType.KingFire && level >= OJ.Core.DiceMilestoneLevels.Third)
                multiplier *= 1.3f;

            // 기본 5종 전용 Lv30 마일스톤. 노말은 최종 대미지 +30%.
            if (diceType == DiceType.Normal && level >= OJ.Core.DiceMilestoneLevels.Final)
                multiplier *= 1.3f;

            return multiplier;
        }

        public static float GetLevelCooldownMultiplier(DiceType diceType, int level)
        {
            float multiplier = 1f;
            switch (diceType)
            {
                case DiceType.Normal:
                    if (level >= OJ.Core.DiceMilestoneLevels.First) multiplier *= 0.9f;
                    break;
                case DiceType.Thunder:
                    if (level >= OJ.Core.DiceMilestoneLevels.Second) multiplier *= 0.9f;
                    break;
                case DiceType.Fire:
                    if (level >= OJ.Core.DiceMilestoneLevels.Third) multiplier *= 0.8f;
                    break;
                case DiceType.Ice:
                    if (level >= OJ.Core.DiceMilestoneLevels.Third) multiplier *= 0.8f;
                    break;
                case DiceType.Tornado:
                    if (level >= OJ.Core.DiceMilestoneLevels.Second) multiplier *= 0.8f;
                    break;
                case DiceType.Stun:
                    if (level >= OJ.Core.DiceMilestoneLevels.Second) multiplier *= 0.9f;
                    break;
                case DiceType.ArmorBreak:
                    if (level >= OJ.Core.DiceMilestoneLevels.Second) multiplier *= 0.8f;
                    break;
                case DiceType.Time:
                    if (level >= OJ.Core.DiceMilestoneLevels.Second) multiplier *= 0.9f;
                    break;
            }

            return multiplier;
        }

        public static int GetThunderTargetCount(int level)
        {
            int count = 2;
            if (level >= OJ.Core.DiceMilestoneLevels.First)
                count += 1;
            return count;
        }

        public static float GetFireExplosionRangeMultiplier(int level)
        {
            float multiplier = level >= OJ.Core.DiceMilestoneLevels.Second ? 1.1f : 1f;
            int kingFireLevel = GetKingLevel(DiceType.KingFire);
            if (IsKingSummoned(DiceType.KingFire) && kingFireLevel >= OJ.Core.DiceMilestoneLevels.First)
                multiplier *= 1.2f;
            return multiplier;
        }

        public static float GetWindPushChancePercent(int level)
        {
            float chance = 40f + Mathf.Max(1, level) * 1f;
            if (level >= OJ.Core.DiceMilestoneLevels.Second)
                chance += 10f;
            return chance;
        }

        public static float GetWindPushChancePercent(DiceType diceType, int level)
        {
            float chance = GetWindPushChancePercent(level);
            IBattleRefs battle = GameContainer.Battle;
            if (battle.IsActive)
                chance *= battle.ElementUpgrade.GetTotalBonusMultiplier(diceType);

            return chance;
        }

        public static int GetWindTargetCount(int level)
        {
            return level >= OJ.Core.DiceMilestoneLevels.Third ? 3 : 2;
        }

        public static float GetWindDistanceMultiplier(int level)
        {
            // 옛 Lv3 마일스톤(밀어내는 거리 +10%) — 기본 수치로 합쳤다.
            return 1.1f;
        }

        public static float GetTimeCooldownReducePercent(int level)
        {
            float percent = 10f + Mathf.Max(1, level) * 1f;
            // 옛 Lv3 마일스톤(감소량 +5%)은 기본 수치로 합쳤다.
            percent += 5f;
            if (level >= OJ.Core.DiceMilestoneLevels.Third)
                percent += 10f;
            return percent;
        }

        public static float GetTimeCooldownReducePercent(DiceType diceType, int level)
        {
            float percent = GetTimeCooldownReducePercent(level);
            IBattleRefs battle = GameContainer.Battle;
            if (battle.IsActive)
                percent *= battle.ElementUpgrade.GetTotalBonusMultiplier(diceType);

            return percent;
        }

        public static int GetTimeTargetCount(int level)
        {
            return level >= OJ.Core.DiceMilestoneLevels.First ? 3 : 2;
        }

        public static float GetStunChancePercent(int level)
        {
            return level >= OJ.Core.DiceMilestoneLevels.First ? 50f : 40f;
        }

        public static int GetArmorBreakPercent(int level)
        {
            return level >= OJ.Core.DiceMilestoneLevels.First ? 40 : 30;
        }

        public static float GetGlobalCriticalChancePercent()
        {
            if (!IsKingSummoned(DiceType.KingNormal))
                return 0f;

            int kingNormalLevel = GetKingLevel(DiceType.KingNormal);
            return kingNormalLevel >= OJ.Core.DiceMilestoneLevels.Second ? 10f : 0f;
        }

        public static float GetGlobalCriticalDamageMultiplier()
        {
            if (!IsKingSummoned(DiceType.KingNormal))
                return 2f;

            int kingNormalLevel = GetKingLevel(DiceType.KingNormal);
            return kingNormalLevel >= OJ.Core.DiceMilestoneLevels.Third ? 2.2f : 2f;
        }

        public static float GetKingSynergyDamageMultiplier(DiceType diceType)
        {
            switch (diceType)
            {
                case DiceType.Normal:
                    return IsKingSummoned(DiceType.KingNormal) && GetKingLevel(DiceType.KingNormal) >= OJ.Core.DiceMilestoneLevels.First ? 1.2f : 1f;
                case DiceType.Thunder:
                    return IsKingSummoned(DiceType.KingThunder) && GetKingLevel(DiceType.KingThunder) >= OJ.Core.DiceMilestoneLevels.First ? 1.2f : 1f;
                case DiceType.Fire:
                    return 1f;
                case DiceType.Ice:
                    return 1f;
                case DiceType.Poison:
                    return 1f;
                default:
                    return 1f;
            }
        }

        public static float GetPoisonDamageMultiplier(DiceType diceType, int level)
        {
            float multiplier = level >= OJ.Core.DiceMilestoneLevels.First ? 1.5f : 1f;
            if (diceType == DiceType.Poison && IsKingSummoned(DiceType.KingPoison) && GetKingLevel(DiceType.KingPoison) >= OJ.Core.DiceMilestoneLevels.First)
                multiplier *= 1.5f;
            return multiplier;
        }

        public static float GetSlowDuration(DiceType diceType, int level)
        {
            float duration = 2f;
            if (diceType == DiceType.Ice && level >= OJ.Core.DiceMilestoneLevels.Second)
                duration *= 1.5f;
            if (diceType == DiceType.KingIce)
                duration *= IsKingSummoned(DiceType.KingIce) && GetKingLevel(DiceType.KingIce) >= OJ.Core.DiceMilestoneLevels.First ? 1.5f : 1f;
            return duration;
        }

        public static float GetPoisonDuration(DiceType diceType)
        {
            return 4f;
        }

        /// <summary>레벨까지 보는 중독 지속시간. 포이즌 Lv30 마일스톤이 지속시간 +50% 다.</summary>
        public static float GetPoisonDuration(DiceType diceType, int level)
        {
            float duration = GetPoisonDuration(diceType);
            if (diceType == DiceType.Poison && level >= OJ.Core.DiceMilestoneLevels.Final)
                duration *= 1.5f;
            return duration;
        }

        public static bool HasKingIceDamageBonus()
        {
            return IsKingSummoned(DiceType.KingIce) && GetKingLevel(DiceType.KingIce) >= OJ.Core.DiceMilestoneLevels.Third;
        }

        public static bool HasKingPoisonDamageBonus()
        {
            return IsKingSummoned(DiceType.KingPoison) && GetKingLevel(DiceType.KingPoison) >= OJ.Core.DiceMilestoneLevels.Third;
        }

        private static int GetKingLevel(DiceType diceType)
        {
            return DiceLevelManager.Instance != null ? DiceLevelManager.Instance.GetLevel(diceType) : 1;
        }

        private static bool IsKingSummoned(DiceType diceType)
        {
            IBattleRefs battle = GameContainer.Battle;
            return battle.IsActive && battle.DiceStars.GetTypeCount(diceType) > 0;
        }

        /// <summary>
        /// 코드 기본값 표. 에셋이 정본이고 여기는 방어선이다(<see cref="GetMeta"/> 참조).
        ///
        /// <b>공격력 퍼센트 사다리.</b> 두 숫자가 <c>baseAttackPercent</c> ·
        /// <c>attackPercentPerLevel</c> 이고, 레벨 1 이 그대로 base 다
        /// (<c>DamageFormula.AttackPercent</c> 가 <c>(레벨-1)</c> 칸을 센다).
        /// perLevel 은 전부 base 의 10% 라, 레벨 12 에서 base 의 2.1 배가 된다.
        /// 비율로 두면 다이스끼리의 상대 강함이 레벨과 무관하게 유지된다.
        ///
        /// ── 먼저 알아야 할 것: <b>base 끼리 비교하면 안 된다.</b> ─────────────────
        ///
        /// 데미지 식에는 base 말고도 등급마다 다른 배수가 둘 더 있다.
        /// <code>
        ///   기본 5종 : pip = 성급 1~4   (머지로 올린다. MergeSystem.MaxStar = 4)
        ///   레어 5종 : pip = 항상 1     (canMerge = false, 진화 결과는 evolvedStar = 1)
        ///   킹   5종 : pip = 항상 1  +  DamageFormula.KingDiceDamageMultiplier ×2
        /// </code>
        /// 그래서 <b>한 칸이 내는 한 발</b>은 기본이 <c>base × 4</c>, 레어가 <c>base × 1</c>,
        /// 킹이 <c>base × 2</c> 다. 이 표는 그 실효 배수로 짜여 있다.
        ///
        /// 처음 개편할 때 base 끼리 ×2.5 / ×5 로 묶었는데, 그러면 노말 4성(실효 4.00)이
        /// 토네이도(2.50)와 킹썬더(2.00×2 = 4.00)를 잡아먹었다 — <b>머지만 해도 최종 등급과
        /// 맞먹는</b> 사다리였다. pip 4칸을 사다리에 넣지 않은 것이 원인이다.
        ///
        /// ── 축 하나: 등급 (한 칸이 내는 실효 배수, 노말 계열 기준) ────────────────
        /// <code>
        ///   기본 1성   1.00      기본 4성   4.00
        ///   레어       8.00      = 기본 4성의 2배   (base 8.00,  pip 1)
        ///   킹        24.00      = 레어의 3배       (base 12.00, pip 1 × 킹 2배)
        /// </code>
        /// 레어·킹이 한 칸을 차지하고 머지가 안 되므로, <b>기본 4성보다 세지 않으면 그 칸에
        /// 놓을 이유가 없다.</b> 보드가 24칸이고 그것이 실제 상한이라 비교 대상은
        /// "기본 1성"이 아니라 "기본 4성"이다.
        ///
        /// ── 축 둘: 속성 할인 (한 발이 몇 마리에 닿는가) ──────────────────────────
        /// <code>
        ///            기본    레어·킹
        ///   노말     1.00     1.00    단일 · 효과 없음 · 가장 짧은 쿨
        ///   얼음     0.70     0.85    단일 + 둔화
        ///   독       0.60     0.80    단일 + 중독(남은 체력 비례)
        ///   불       0.50     0.75    단일 + 폭발(광역)
        ///   번개     0.40     0.70    단일 + 전이 2~3
        /// </code>
        /// <b>상위 등급에서 할인이 1 쪽으로 눌린 것은 의도다.</b> 할인의 근거는 "여러 마리를
        /// 때리니 한 발이 약해도 된다"인데, 레어·킹은 보드에 한두 개뿐이라 그 논리가 약해진다.
        /// 그리고 할인을 그대로 곱하면 <b>등급 사다리가 속성 할인에 먹힌다</b> — 눌러 두지
        /// 않으면 타임(번개 계열 레어)이 기본 4성 노말보다 약해진다. 공식은
        /// <c>상위할인 = (1 + 기본할인) / 2</c> 다.
        ///
        /// ── 결과 (등급 × 속성) ─────────────────────────────────────────────────
        /// <code>
        ///   토네이도 8.00   킹노말   12.00      (실효 8.00  / 24.00)
        ///   바람     6.80   킹아이스 10.20      (실효 6.80  / 20.40)
        ///   스턴     6.40   킹포이즌  9.60      (실효 6.40  / 19.20)
        ///   방깎     6.00   킹파이어  9.00      (실효 6.00  / 18.00)
        ///   타임     5.60   킹썬더    8.40      (실효 5.60  / 16.80)
        /// </code>
        /// 가장 약한 킹(킹썬더 실효 16.80)이 가장 센 기본 4성(노말 4.00)의 <b>4.2배</b>이고,
        /// 가장 약한 레어(타임 5.60)도 그 1.4배다. 사다리가 어디서도 뒤집히지 않는다.
        ///
        /// <b>속성끼리의 비교에 등급을 섞지 말 것.</b> 타임(5.60)이 노말 4성(4.00)에 겨우
        /// 1.4배인 것은 번개 계열의 할인(0.70)이 들어간 결과이고, 같은 계열로 보면
        /// 번개 4성(1.60)의 3.5배다. 타임의 본체는 보드 전체 쿨 감소지 한 발의 크기가 아니다.
        /// </summary>
        private static void EnsureDefaults()
        {
            if (defaults != null)
                return;

            defaults = new Dictionary<DiceType, DiceMetaDataDatabase.DiceMeta>
            {
                { DiceType.Normal, CreateDefault(DiceType.Normal, "Normal Dice", "가장 가까운 적 하나를 공격합니다. 부가 효과는 없지만 쿨타임이 짧아 꾸준히 피해를 쌓습니다.", 1f, 0.1f, 120, 50, 8, 2, 2.4f, new []{
                    (10, "쿨타임 10% 감소"),
                    (20, "공격 시 20% 확률로 SP +5"),
                    (25, "공격 시 20% 확률로 대미지 2배"),
                    (30, "최종 대미지 30% 증가")
                }) },
                { DiceType.Fire, CreateDefault(DiceType.Fire, "Fire Dice", "적 하나를 공격하고 명중 지점 주변으로 폭발을 일으킵니다. 적이 몰려 있을수록 강해집니다.", 0.5f, 0.05f, 140, 60, 10, 2, 3.1f, new []{
                    (10, "공격 시 20% 확률로 한 번 더 폭발"),
                    (20, "폭발 범위 10% 증가"),
                    (25, "쿨타임 20% 감소"),
                    (30, "폭발 최종 피해 30% 증가")
                }) },
                { DiceType.Ice, CreateDefault(DiceType.Ice, "Ice Dice", "적 하나를 공격하고 둔화를 겁니다. 벽까지 오는 시간을 벌어 주는 방어형 다이스입니다.", 0.7f, 0.07f, 130, 55, 9, 2, 3.8f, new []{
                    (10, "공격 시 30% 확률로 범위 피해"),
                    (20, "둔화 지속시간 50% 증가"),
                    (25, "쿨타임 20% 감소"),
                    (30, "둔화된 적이 받는 피해 10% 증가")
                }) },
                { DiceType.Poison, CreateDefault(DiceType.Poison, "Poison Dice", "적 하나를 공격하고 중독을 겁니다. 중독은 남은 체력에 비례해 피해를 주므로 체력이 두꺼운 적일수록 아픕니다.", 0.6f, 0.06f, 125, 50, 9, 2, 3.4f, new []{
                    (10, "중독 피해량 50% 증가"),
                    (20, "공격 시 40% 확률로 범위 피해"),
                    (25, "중독된 적이 받는 피해 10% 증가"),
                    (30, "중독 지속시간 50% 증가")
                }) },
                { DiceType.Thunder, CreateDefault(DiceType.Thunder, "Thunder Dice", "적 하나를 공격하면 번개가 주변으로 전이됩니다. 넓게 퍼진 적을 훑는 데 좋습니다.", 0.4f, 0.04f, 150, 65, 11, 2, 2.7f, new []{
                    (10, "전이 대상 +1"),
                    (20, "쿨타임 10% 감소"),
                    (25, "공격한 적 주변 1명에게 50% 추가 번개 피해"),
                    (30, "전이 피해 30% 증가")
                }) },
                { DiceType.Tornado, CreateDefault(DiceType.Tornado, "Tornado Dice", "노말 다이스가 진화한 모습입니다. 적을 공격하면서 주변의 적들을 명중 지점으로 끌어당겨, 뒤이어 오는 광역 공격이 한 번에 쓸어 담게 만듭니다.", 13.6f, 1.36f, 145, 62, 10, 2, 3.0f, new []{
                    (10, "적을 2초 동안 흡입"),
                    (20, "쿨타임 20% 감소"),
                    (25, "최종 대미지 30% 증가")
                }, new [] { ElementType.Normal },
                    false, false, false) },
                { DiceType.Stun, CreateDefault(DiceType.Stun, "Stun Dice", "포이즌 다이스가 진화한 모습입니다. 적 하나를 강하게 때리고 확률로 기절시켜 발을 묶습니다. 벽 앞까지 밀려온 적을 끊어 낼 때 믿을 수 있습니다.", 10.88f, 1.088f, 140, 58, 10, 2, 3.5f, new []{
                    (10, "스턴 확률 10% 증가"),
                    (20, "쿨타임 10% 감소"),
                    (25, "스턴된 적이 받는 피해 20% 증가")
                }, new [] { ElementType.Dark },
                    false, false, false) },
                { DiceType.ArmorBreak, CreateDefault(DiceType.ArmorBreak, "Armor Break Dice", "파이어 다이스가 진화한 모습입니다. 적의 방어력을 깎아 그 뒤로 들어가는 모든 공격을 더 아프게 만듭니다. 단단한 적과 보스에게 특히 강합니다.", 10.2f, 1.02f, 150, 64, 11, 2, 3.2f, new []{
                    (10, "방어력 감소 10% 증가"),
                    (20, "쿨타임 20% 감소"),
                    (25, "방깎 상태 적이 받는 피해 10% 증가")
                }, new [] { ElementType.Fire },
                    false, false, false) },
                { DiceType.Wind, CreateDefault(DiceType.Wind, "Wind Dice", "아이스 다이스가 진화한 모습입니다. 벽 앞에 몰린 적들을 한꺼번에 때리고 확률로 뒤쪽까지 밀어냅니다. 총알을 쏘지 않고 벽 앞 전체를 직접 칩니다.", 11.56f, 1.156f, 135, 56, 9, 2, 2.9f, new []{
                    (10, "밀리는 적이 받는 피해 10% 증가"),
                    (20, "밀어내기 확률 10% 추가 증가"),
                    (25, "밀어내는 대상 +1")
                }, new [] { ElementType.Water },
                    false, false, false) },
                { DiceType.Time, CreateDefault(DiceType.Time, "Time Dice", "썬더 다이스가 진화한 모습입니다. 적을 공격하는 동시에 다른 다이스의 남은 쿨타임을 당겨, 보드 전체의 화력을 끌어올립니다.", 9.52f, 0.952f, 170, 70, 12, 3, 4.0f, new []{
                    (10, "대상 +1"),
                    (20, "자신의 쿨타임 10% 감소"),
                    (25, "쿨타임 감소량 10% 추가 증가")
                }, new [] { ElementType.Light },
                    false, false, false) },
                { DiceType.KingNormal, CreateMythicDefault(DiceType.KingNormal, "King Normal", "노말 다이스가 진화한 또 하나의 모습입니다. 적과 그 주변을 첫 타 70%, 이어서 0.2초 간격으로 10%씩 세 번 더 두드립니다.", 13.6f, 1.36f, 3.0f, new []{
                    (10, "소환 중인 동안 NormalDice 최종 대미지 20% 증가"),
                    (20, "소환 중인 동안 모든 다이스 크리티컬 확률 10% 증가"),
                    (25, "소환 중인 동안 모든 다이스 크리티컬 대미지 20% 증가")
                }) },
                { DiceType.KingFire, CreateMythicDefault(DiceType.KingFire, "King Fire", "파이어 다이스가 진화한 또 하나의 모습입니다. 일반 폭발보다 훨씬 넓은 강화 폭발로 무리를 통째로 태웁니다.", 10.2f, 1.02f, 3.3f, new []{
                    (10, "소환 중인 동안 FireDice 폭발 범위 20% 증가"),
                    (20, "폭발이 30% 확률로 한 번 더 발생"),
                    (25, "폭발 최종 피해 30% 증가")
                }) },
                { DiceType.KingIce, CreateMythicDefault(DiceType.KingIce, "King Ice", "아이스 다이스가 진화한 또 하나의 모습입니다. 적과 그 주변을 함께 때리고 강한 둔화를 겁니다.", 11.56f, 1.156f, 3.5f, new []{
                    (10, "IceDice 둔화 지속시간 50% 증가"),
                    (20, "공격 시 빙결 부여"),
                    (25, "둔화된 적이 받는 피해 15% 증가")
                }) },
                { DiceType.KingPoison, CreateMythicDefault(DiceType.KingPoison, "King Poison", "포이즌 다이스가 진화한 또 하나의 모습입니다. 적 하나를 때리고 중독과 둔화를 함께 걸어 오래 붙잡아 둡니다.", 10.88f, 1.088f, 3.3f, new []{
                    (10, "소환 중인 동안 PoisonDice 중독 피해량 50% 증가"),
                    (20, "중독 적용 시 30% 확률로 주변 적 1명에게 전이"),
                    (25, "중독된 적이 받는 피해 15% 증가")
                }) },
                { DiceType.KingThunder, CreateMythicDefault(DiceType.KingThunder, "King Thunder", "썬더 다이스가 진화한 또 하나의 모습입니다. 번개가 더 많은 적에게 전이되어 넓게 퍼진 무리를 한 번에 훑습니다.", 9.52f, 0.952f, 3.0f, new []{
                    (10, "소환 중인 동안 ThunderDice 최종 대미지 20% 증가"),
                    (20, "30% 확률로 추가 1명에게 50% 피해"),
                    (25, "맞은 적이 받는 피해 15% 증가")
                }) }
            };
        }

        private static DiceMetaDataDatabase.DiceMeta CreateDefault(
            DiceType diceType,
            string displayName,
            string description,
            float baseAttackPercent,
            float attackPercentPerLevel,
            int baseGoldCost,
            int goldCostPerLevel,
            int baseScrollCost,
            int scrollCostPerLevel,
            float baseCooldown,
            (int level, string desc)[] milestones,
            ElementType[] elementTypes = null,
            bool summonable = true,
            bool canMerge = true,
            bool showStarUI = true)
        {
            var meta = new DiceMetaDataDatabase.DiceMeta
            {
                diceType = diceType,
                elementType = elementTypes ?? new ElementType[0],
                displayName = displayName,
                description = description,
                summonable = summonable,
                canMerge = canMerge,
                showStarUI = showStarUI,
                baseAttackPercent = baseAttackPercent,
                attackPercentPerLevel = attackPercentPerLevel,
                baseGoldCost = baseGoldCost,
                goldCostPerLevel = goldCostPerLevel,
                baseScrollCost = baseScrollCost,
                scrollCostPerLevel = scrollCostPerLevel,
                baseCooldown = baseCooldown
            };

            for (int i = 0; i < milestones.Length; i++)
            {
                meta.milestones.Add(new DiceMetaDataDatabase.DiceLevelMilestone
                {
                    level = milestones[i].level,
                    description = milestones[i].desc
                });
            }

            return meta;
        }

        private static DiceMetaDataDatabase.DiceMeta CreateMythicDefault(
            DiceType diceType,
            string displayName,
            string description,
            float baseAttackPercent,
            float attackPercentPerLevel,
            float baseCooldown,
            (int level, string desc)[] milestones)
        {
            var meta = new DiceMetaDataDatabase.DiceMeta
            {
                diceType = diceType,
                displayName = displayName,
                description = description,
                baseAttackPercent = baseAttackPercent,
                attackPercentPerLevel = attackPercentPerLevel,
                baseGoldCost = 0,
                goldCostPerLevel = 0,
                baseScrollCost = 0,
                scrollCostPerLevel = 0,
                baseCooldown = baseCooldown,
                isMythic = true,
                summonable = false,
                canMerge = false,
                showStarUI = false
            };

            for (int i = 0; i < milestones.Length; i++)
            {
                meta.milestones.Add(new DiceMetaDataDatabase.DiceLevelMilestone
                {
                    level = milestones[i].level,
                    description = milestones[i].desc
                });
            }

            return meta;
        }
    }
}
