using System;

namespace Pinball
{
    /// <summary>
    /// Q8.24 고정소수점(<c>long</c> 에 담은 정수). 핀볼 시뮬레이터의 모든 산술이 이 위에서 돈다.
    ///
    /// <b>왜 float 이 아닌가.</b> 시드 → 착지 칸 표는 에디터(PC·Mono·x64)에서 구워 빌드에 싣는다.
    /// 그런데 float 시뮬은 CPU·컴파일러마다 마지막 비트가 갈린다 — 융합 곱셈-덧셈(FMA),
    /// 확장 정밀도, Sin/Cos/Sqrt 구현 차이. 이 판은 핀을 수십 번 맞는 카오스 계라
    /// 그 한 비트가 ±2° 지터처럼 증폭되어 <b>다른 칸에 떨어진다.</b>
    /// 정수 연산은 어느 기기에서나 비트 단위로 같다 — 이것이 이 파일의 존재 이유다.
    ///
    /// <b>규칙</b>: <c>deterministic</c> 표시 구간 안에서는 <c>float</c>/<c>double</c>/<c>Mathf</c>/
    /// <c>Math</c> 를 쓰지 않는다(<c>PinballDeterminismTests</c> 가 소스를 훑어 잠근다).
    /// float 은 경계(<see cref="FromFloat"/>, <see cref="ToFloat"/>)에서만 만난다.
    ///
    /// <b>범위</b>: 판 좌표·속도는 절댓값 <see cref="BoardLimit"/> 이내여야 한다. 그래야 제곱의 합이
    /// <c>long</c> 을 넘지 않는다. 시뮬레이터가 생성 시점에 검사하고, 실행 중에는 공이
    /// <see cref="PosLimit"/> 밖으로 나가면 폐기한다.
    /// </summary>
    public static class Fx
    {
        public const int Frac = 24;
        public const long One = 1L << Frac;

        /// <summary>판 데이터(좌표·반지름·속도 상한 등)가 가져도 되는 최대 절댓값(유닛).</summary>
        public const int BoardLimit = 32;

        /// <summary>실행 중 공 위치의 절댓값 상한(유닛). 넘으면 폐기한다 — 판은 6×10 이다.</summary>
        public const int PosLimit = 40;

        // <deterministic>

        private const long Half = 1L << (Frac - 1);
        private const long Deg90 = 90L << Frac;
        private const long Deg45 = 45L << Frac;
        private const long Deg360 = 360L << Frac;

        // round(pi / 180 * 2^36). 도 → 라디안 변환은 Q36 으로 곱해 정밀도를 지킨다.
        private const long PiOver180Q36 = 1199381129L;
        private const long Half36 = 1L << 35;

        /// <summary>Q24 × Q24 → Q24. 반올림(.5 는 +방향).</summary>
        public static long Mul(long a, long b)
        {
            return (a * b + Half) >> Frac;
        }

        /// <summary>Q24 ÷ Q24 → Q24. 0 쪽으로 버림. b 는 0 이 아니어야 한다.</summary>
        public static long Div(long a, long b)
        {
            return (a << Frac) / b;
        }

        /// <summary>floor(sqrt(n)). Q48 값의 제곱근은 Q24 가 된다. 자릿수별로 비트를 맞춰 가는 정수 알고리즘.</summary>
        public static long ISqrt(long n)
        {
            if (n <= 0) return 0;

            ulong x = (ulong)n;
            ulong res = 0;
            ulong bit = 1UL << 62;
            while (bit > x) bit >>= 2;

            while (bit != 0)
            {
                ulong t = res + bit;
                if (x >= t)
                {
                    x -= t;
                    res = (res >> 1) + bit;
                }
                else
                {
                    res >>= 1;
                }
                bit >>= 2;
            }

            return (long)res;
        }

        /// <summary>
        /// sin/cos(도). 입력은 Q24 도, 출력은 Q24. 임의의 각을 받는다.
        /// 사분면으로 [-45°, 45°) 에 접은 뒤 테일러 급수를 Horner 로 푼다(x⁹/x¹⁰ 항까지, 오차 &lt; 2⁻²⁴).
        /// </summary>
        public static void SinCosDeg(long degQ, out long sin, out long cos)
        {
            long d = degQ % Deg360;
            if (d < 0) d += Deg360;

            long q = (d + Deg45) / Deg90;           // 0..4. 4 는 315° 이상 = 0 과 같은 사분면
            long r = d - q * Deg90;                 // [-45°, 45°)
            int quad = (int)(q & 3);

            long x = (r * PiOver180Q36 + Half36) >> 36;     // 라디안, Q24
            long x2 = Mul(x, x);

            long t = One - Mul(x2, One) / 72;
            t = One - Mul(x2, t) / 42;
            t = One - Mul(x2, t) / 20;
            t = One - Mul(x2, t) / 6;
            long s = Mul(x, t);

            t = One - Mul(x2, One) / 90;
            t = One - Mul(x2, t) / 56;
            t = One - Mul(x2, t) / 30;
            t = One - Mul(x2, t) / 12;
            t = One - Mul(x2, t) / 2;
            long c = t;

            switch (quad)
            {
                case 0: sin = s; cos = c; break;
                case 1: sin = c; cos = -s; break;
                case 2: sin = -s; cos = -c; break;
                default: sin = -c; cos = s; break;
            }
        }

        // </deterministic>

        // ── 경계: float 이 드나드는 유일한 자리 ────────────────────────────

        /// <summary>
        /// float → Q24. float 은 double 로 정확히 늘어나고 2²⁴ 곱도 정확하다 — 반올림은
        /// <c>Math.Round</c> 한 번뿐이라 모든 플랫폼에서 같은 결과가 나온다.
        /// 입력 float 이 기기마다 같은 비트인 한(직렬화된 값이다) 결과도 같다.
        /// </summary>
        public static long FromFloat(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v))
                throw new ArgumentException("고정소수로 바꿀 수 없는 값: " + v);

            return (long)Math.Round((double)v * 16777216.0);
        }

        /// <summary>Q24 → float. 표시·궤적 출력 전용이다. 시뮬 내부로 되돌려 쓰지 않는다.</summary>
        public static float ToFloat(long raw)
        {
            return (float)raw * (1f / 16777216f);
        }
    }
}
