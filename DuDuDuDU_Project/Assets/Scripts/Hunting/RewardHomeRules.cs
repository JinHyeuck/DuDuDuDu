namespace OJ.Hunting
{
    /// <summary>
    /// 받은 것이 날아 들어갈 곳 — <b>그것을 쓰는 곳</b>이다.
    ///
    /// 골드·젬·고기는 상단 HUD 의 칸으로, 다이스 카피는 다이스 탭으로, 보석 상자 열쇠는 장비 탭(보석 상자가 거기서 열린다)으로 간다.
    /// "어디에 쌓이는가"(가방)가 아니라 "어디서 쓰는가"를 가리켜야 유저가 받은 직후에 갈 곳을 안다.
    /// </summary>
    public enum RewardHome
    {
        /// <summary>날리지 않는다. 쓰는 곳이 로비에 없다.</summary>
        None = 0,

        HudGold,
        HudGem,
        HudStamina,

        Dice,
        Equipment,
        Relic,
        Pinball,
        Synergy,
        EventMinigame,
    }

    /// <summary>
    /// 재화 → 목적지. 순수 규칙이라 EditMode 테스트가 돈다(<c>RewardHomeRulesTests</c>).
    /// <b>새 재화를 만들면 여기도 정할 것</b> — 빠뜨리면 그 재화만 결과창에서 날지 않고 사라진다(None).
    /// </summary>
    public static class RewardHomeRules
    {
        public static RewardHome Of(PointType pointType)
        {
            switch (pointType)
            {
                case PointType.Gold:
                    return RewardHome.HudGold;

                // 젬 칸은 하나다. 유료젬도 같은 칸으로 들어간다.
                case PointType.FreeGem:
                case PointType.PaidGem:
                    return RewardHome.HudGem;

                case PointType.Stamina:
                    return RewardHome.HudStamina;

                // 다이스 카피·선택권은 다이스 탭에서 쓴다. 레거시 석도 같은 자리로 보낸다(쓸 곳이 없을 뿐 다이스 재료였다).
                case PointType.NormalScroll:
                case PointType.FireScroll:
                case PointType.IceScroll:
                case PointType.PoisonScroll:
                case PointType.ThunderScroll:
                case PointType.MythicStone:
                case PointType.RareStone:
                case PointType.TornadoCopy:
                case PointType.StunCopy:
                case PointType.ArmorBreakCopy:
                case PointType.WindCopy:
                case PointType.TimeCopy:
                case PointType.KingNormalCopy:
                case PointType.KingFireCopy:
                case PointType.KingIceCopy:
                case PointType.KingPoisonCopy:
                case PointType.KingThunderCopy:
                case PointType.SelectTicket:
                case PointType.RandomBasicCopy:
                case PointType.RandomRareCopy:
                case PointType.RandomKingCopy:
                case PointType.RandomRareKingCopy:
                    return RewardHome.Dice;

                // 보석 상자는 장비 화면에서 연다(UIEquipmentPage 의 ContentPass.Gem).
                case PointType.NormalGemTicket:
                case PointType.PremiumGemTicket:
                case PointType.WeaponScroll:
                case PointType.HelmetScroll:
                case PointType.ArmorScroll:
                case PointType.RingScroll:
                case PointType.ShoesScroll:
                case PointType.NecklaceScroll:
                    return RewardHome.Equipment;

                case PointType.RelicTicket:
                    return RewardHome.Relic;

                case PointType.PinballTicket:
                    return RewardHome.Pinball;

                case PointType.SynergyTicket:
                    return RewardHome.Synergy;

                case PointType.OpenEventCurrency:
                case PointType.EventCurrency1:
                case PointType.EventCurrency2:
                case PointType.EventCurrency3:
                    return RewardHome.EventMinigame;

                default:
                    return RewardHome.None;
            }
        }

        /// <summary>HUD 칸이 있는 목적지면 그 칸의 재화. 칸은 <c>UIPointItem.pointType</c> 으로 찾는다.</summary>
        public static bool TryGetHudPoint(RewardHome home, out PointType pointType)
        {
            switch (home)
            {
                case RewardHome.HudGold: pointType = PointType.Gold; return true;
                case RewardHome.HudGem: pointType = PointType.FreeGem; return true;
                case RewardHome.HudStamina: pointType = PointType.Stamina; return true;
                default: pointType = default; return false;
            }
        }
    }
}
