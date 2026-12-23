using System;
using System.Collections.Generic;
using OJ.Core;
using OJ.Point;

namespace OJ.Bag
{
    /// <summary>재화를 얻거나 쓰는 컨텐츠. 재화 설명 창이 칸 하나로 그리고, 누르면 그곳으로 간다.</summary>
    public enum ItemPlace
    {
        Stage = 0,
        StageReward,
        IdleReward,
        MeatFestival,
        Sweep,
        StageStar,
        Tower,
        Quest,
        Pinball,
        EventMinigame,
        SeasonPass,
        SpecialSevenDays,
        Shop,
        Dice,
        Equipment,
        Relic,
        Synergy,
    }

    /// <summary>
    /// 재화마다 <b>어디서 얻고 어디에 쓰는가</b>. 재화 설명 창(<see cref="UIItemDetailPopup"/>)이 읽는다.
    ///
    /// <b>보상 데이터를 바꾸면 여기도 바꾼다.</b> 빠뜨리면 <c>ItemGuideRulesTests</c> 가 실패한다 —
    /// 보상 에셋과 지급 코드를 직접 읽어 이 표와 견준다.
    ///
    /// static 이고 매니저를 읽지 않는다 — EditMode 테스트가 돈다. 열림 여부와 이동은 <see cref="ItemShortcut"/> 이 맡는다.
    /// </summary>
    public static class ItemGuideRules
    {
        private static readonly ItemPlace[] None = Array.Empty<ItemPlace>();

        private static readonly ItemPlace[] GoldSources =
        {
            ItemPlace.Stage, ItemPlace.StageReward, ItemPlace.IdleReward, ItemPlace.Sweep, ItemPlace.Tower,
            ItemPlace.Quest, ItemPlace.Pinball, ItemPlace.EventMinigame, ItemPlace.SeasonPass,
            ItemPlace.SpecialSevenDays, ItemPlace.Shop,
        };

        private static readonly ItemPlace[] FreeGemSources =
        {
            ItemPlace.StageReward, ItemPlace.StageStar, ItemPlace.Tower, ItemPlace.Quest, ItemPlace.SeasonPass, ItemPlace.Shop,
        };

        private static readonly ItemPlace[] PinballTicketSources =
        {
            ItemPlace.Stage, ItemPlace.StageReward, ItemPlace.IdleReward, ItemPlace.Sweep, ItemPlace.Quest,
            ItemPlace.EventMinigame, ItemPlace.Shop,
        };

        private static readonly ItemPlace[] BasicDiceSources =
        {
            ItemPlace.StageReward, ItemPlace.Pinball, ItemPlace.EventMinigame,
        };

        /// <summary>노멀은 기본 다이스 중 유일하게 퀘스트·시즌 패스·상점에서도 나온다.</summary>
        private static readonly ItemPlace[] NormalDiceSources =
        {
            ItemPlace.StageReward, ItemPlace.Pinball, ItemPlace.EventMinigame, ItemPlace.Quest, ItemPlace.SeasonPass, ItemPlace.Shop,
        };

        private static readonly ItemPlace[] RareDiceSources =
        {
            ItemPlace.StageReward, ItemPlace.Tower, ItemPlace.Pinball, ItemPlace.EventMinigame, ItemPlace.Quest,
            ItemPlace.SeasonPass, ItemPlace.SpecialSevenDays, ItemPlace.Shop,
        };

        private static readonly ItemPlace[] EquipmentScrollSources =
        {
            ItemPlace.Stage, ItemPlace.StageReward, ItemPlace.IdleReward, ItemPlace.Sweep,
        };

        /// <summary>무기 강화권만 퀘스트·상점에서도 나온다.</summary>
        private static readonly ItemPlace[] WeaponScrollSources =
        {
            ItemPlace.Stage, ItemPlace.StageReward, ItemPlace.IdleReward, ItemPlace.Sweep, ItemPlace.Quest, ItemPlace.Shop,
        };

        /// <summary>얻는 곳.</summary>
        public static IReadOnlyList<ItemPlace> Sources(PointType type)
        {
            if (DiceCopyRewards.IsRare(type))
                return RareDiceSources;

            switch (type)
            {
                case PointType.Gold: return GoldSources;
                case PointType.FreeGem: return FreeGemSources;
                case PointType.PaidGem: return new[] { ItemPlace.Shop, ItemPlace.SpecialSevenDays };
                case PointType.Stamina:
                    return new[] { ItemPlace.MeatFestival, ItemPlace.StageReward, ItemPlace.Pinball, ItemPlace.SpecialSevenDays };
                case PointType.RelicTicket:
                    return new[] { ItemPlace.Quest, ItemPlace.Pinball, ItemPlace.EventMinigame, ItemPlace.Shop };
                case PointType.PinballTicket: return PinballTicketSources;
                case PointType.SynergyTicket:
                case PointType.NormalGemTicket:
                case PointType.PremiumGemTicket:
                    return new[] { ItemPlace.Pinball, ItemPlace.EventMinigame, ItemPlace.Shop };
                case PointType.SelectTicket:
                case PointType.OpenEventCurrency:
                case PointType.EventCurrency1:
                case PointType.EventCurrency2:
                case PointType.EventCurrency3:
                    return new[] { ItemPlace.Pinball, ItemPlace.Shop };
                case PointType.NormalScroll: return NormalDiceSources;
                case PointType.FireScroll:
                case PointType.IceScroll:
                case PointType.PoisonScroll:
                case PointType.ThunderScroll:
                case PointType.RandomBasicCopy:
                    return BasicDiceSources;
                case PointType.WeaponScroll: return WeaponScrollSources;
                case PointType.HelmetScroll:
                case PointType.ArmorScroll:
                case PointType.RingScroll:
                case PointType.ShoesScroll:
                case PointType.NecklaceScroll:
                    return EquipmentScrollSources;
                default: return None;
            }
        }

        /// <summary>
        /// 쓰는 곳. 보석 상자 열쇠는 <b>비어 있다</b> — 상자는 젬으로만 열리고 열쇠를 받는 코드가 아직 없다
        /// (<c>ShopPurchaseManager.TryDrawGemBox</c>). 생기면 여기에 상점을 적는다.
        /// </summary>
        public static IReadOnlyList<ItemPlace> Uses(PointType type)
        {
            if (DiceCopyRewards.IsRare(type) || DiceCopyRewards.IsBasic(type))
                return new[] { ItemPlace.Dice };

            switch (type)
            {
                case PointType.Gold:
                    return new[] { ItemPlace.Dice, ItemPlace.Equipment, ItemPlace.Relic, ItemPlace.Synergy };
                // 다이스에서는 레벨 초기화에 쓴다.
                case PointType.FreeGem: return new[] { ItemPlace.Shop, ItemPlace.Dice };
                case PointType.PaidGem: return new[] { ItemPlace.Shop };
                case PointType.Stamina: return new[] { ItemPlace.Stage, ItemPlace.Sweep };
                case PointType.RelicTicket: return new[] { ItemPlace.Relic };
                case PointType.PinballTicket: return new[] { ItemPlace.Pinball };
                case PointType.SynergyTicket: return new[] { ItemPlace.Synergy };
                case PointType.SelectTicket: return new[] { ItemPlace.Dice };
                case PointType.OpenEventCurrency:
                case PointType.EventCurrency1:
                case PointType.EventCurrency2:
                case PointType.EventCurrency3:
                    return new[] { ItemPlace.EventMinigame };
                case PointType.WeaponScroll:
                case PointType.HelmetScroll:
                case PointType.ArmorScroll:
                case PointType.RingScroll:
                case PointType.ShoesScroll:
                case PointType.NecklaceScroll:
                    return new[] { ItemPlace.Equipment };
                default: return None;
            }
        }

        /// <summary>설명 창에 획득처·소비처를 그릴 재화인가. 폐기된 석은 둘 다 없어 그리지 않는다.</summary>
        public static bool HasGuide(PointType type)
        {
            return Sources(type).Count > 0 || Uses(type).Count > 0;
        }

        /// <summary>그 장소의 해금을 정하는 컨텐츠. 언제나 열린 전투와, 해금표 밖에서 열리는 시너지는 false.</summary>
        public static bool TryGetContent(ItemPlace place, out ContentId id)
        {
            switch (place)
            {
                case ItemPlace.StageReward: id = ContentId.StageReward; return true;
                case ItemPlace.IdleReward: id = ContentId.IdleReward; return true;
                case ItemPlace.MeatFestival: id = ContentId.MeatFestival; return true;
                case ItemPlace.Sweep: id = ContentId.Sweep; return true;
                case ItemPlace.StageStar: id = ContentId.StageStar; return true;
                case ItemPlace.Tower: id = ContentId.Tower; return true;
                case ItemPlace.Quest: id = ContentId.Quest; return true;
                case ItemPlace.Pinball: id = ContentId.Pinball; return true;
                case ItemPlace.EventMinigame: id = ContentId.EventMinigame; return true;
                case ItemPlace.SeasonPass: id = ContentId.SeasonPass; return true;
                case ItemPlace.SpecialSevenDays: id = ContentId.SpecialSevenDays; return true;
                case ItemPlace.Shop: id = ContentId.Shop; return true;
                case ItemPlace.Dice: id = ContentId.Dice; return true;
                case ItemPlace.Equipment: id = ContentId.Equipment; return true;
                case ItemPlace.Relic: id = ContentId.Relic; return true;
                default: id = default; return false;
            }
        }

        /// <summary>칸에 적을 이름. 해금표의 이름과 같게 둔다(테스트가 견준다).</summary>
        public static string Name(ItemPlace place)
        {
            switch (place)
            {
                case ItemPlace.Stage: return "스테이지";
                case ItemPlace.StageReward: return "웨이브 보상";
                case ItemPlace.IdleReward: return "방치 보상";
                case ItemPlace.MeatFestival: return "고기 축제";
                case ItemPlace.Sweep: return "소탕";
                case ItemPlace.StageStar: return "별의 시련";
                case ItemPlace.Tower: return "무한의 탑";
                case ItemPlace.Quest: return "퀘스트";
                case ItemPlace.Pinball: return "핀볼";
                case ItemPlace.EventMinigame: return "이벤트";
                case ItemPlace.SeasonPass: return "시즌 패스";
                case ItemPlace.SpecialSevenDays: return "특별한 7일";
                case ItemPlace.Shop: return "상점";
                case ItemPlace.Dice: return "다이스";
                case ItemPlace.Equipment: return "장비";
                case ItemPlace.Relic: return "유물";
                case ItemPlace.Synergy: return "시너지";
                default: return place.ToString();
            }
        }
    }
}
