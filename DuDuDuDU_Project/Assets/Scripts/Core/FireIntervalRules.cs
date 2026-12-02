namespace OJ.Core
{
    /// <summary>
    /// 다이스 발사 사이의 간격 (2026-12-03 사용자 지시).
    ///
    /// 보드에 다이스가 많으면 한 번에 하나씩만 쏘는 간격 때문에 자기 차례가 오지 못하는 다이스가 생겼다.
    /// 그래서 기본 간격(0.5초)은 <b>다이스 2개까지만</b> 그대로 두고, 3개부터는 개수에 반비례해 줄인다
    /// (3개 = 0.5/3, 4개 = 0.5/4 …). 개수가 늘어도 다이스 하나당 발사 빈도는 지켜진다.
    /// </summary>
    public static class FireIntervalRules
    {
        /// <summary>이 개수까지는 기본 간격 그대로다.</summary>
        public const int FullIntervalMaxDice = 2;

        /// <summary>기본 간격을 다이스 개수에 맞춘 값. 개수가 0 이하면 기본 간격.</summary>
        public static float Interval(float baseInterval, int diceCount)
        {
            if (baseInterval <= 0f)
                return 0f;

            return diceCount <= FullIntervalMaxDice ? baseInterval : baseInterval / diceCount;
        }
    }
}
