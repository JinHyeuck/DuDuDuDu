namespace OJ.Lobby
{
    /// <summary>
    /// 로비 탭마다 상단에 보일 재화 — <b>그 탭에서 실제로 내는 것</b>이다.
    /// 탭에서 받는 비용이 바뀌면 여기도 고친다.
    /// </summary>
    public static class LobbyCurrencyRules
    {
        private static readonly PointType[] Home = { PointType.Stamina, PointType.Gold, PointType.FreeGem };

        // 상점의 값은 유료젬(교환·일일 상점)과 무료젬(보석 상자)뿐이다. 나머지는 현금이다.
        private static readonly PointType[] Shop = { PointType.PaidGem, PointType.FreeGem };

        // 부위별 스크롤 여섯 종은 줄에 다 못 담는다. 강화 창이 그 부위 것을 보유/필요로 보여 준다.
        private static readonly PointType[] Equipment = { PointType.Gold };

        // 다이스 강화는 그 다이스 자신만 쓴다(골드 없음). 칸마다 보유/필요가 있으니 위에는 고를 수 있는 선택권만 둔다.
        private static readonly PointType[] Dice = { PointType.SelectTicket };

        private static readonly PointType[] Relic = { PointType.RelicTicket, PointType.Gold };

        public static PointType[] Of(LobbyTab tab)
        {
            switch (tab)
            {
                case LobbyTab.Shop: return Shop;
                case LobbyTab.Equipment: return Equipment;
                case LobbyTab.Bullet: return Dice;
                case LobbyTab.Helper: return Relic;
                default: return Home;
            }
        }
    }
}
