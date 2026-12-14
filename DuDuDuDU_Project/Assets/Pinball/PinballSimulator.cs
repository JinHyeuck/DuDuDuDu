using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pinball
{
    /// <summary>
    /// 충돌이 일어난 스텝과 대상. 프리팹의 개별 핀을 정확히 반짝이게 하려면 이게 필요하다.
    /// pegIndex >= 0 이면 핀, -1 이면 벽.
    /// </summary>
    public struct HitEvent
    {
        public int step;
        public int pegIndex;
        public float impact;   // 충돌 직전 법선 속도 크기. 연출 세기에 쓴다.
    }

    public struct SimResult
    {
        public uint seed;
        public int slot;          // -1 = 무효 (끼임 / 슬롯 밖 착지)
        public int steps;
        public int pegHits;
        public int wallHits;
        public int slotSwitches;  // 바닥 근처에서 칸을 넘나든 횟수 = 니어미스 지표
        public int specialHits;   // specialTag != 0 인 핀에 맞은 총 횟수

        /// <summary>어느 태그를 맞았는지. 비트 i = BoardData.tagByBit[i] 태그에 한 번이라도 맞음.</summary>
        public int specialMask;
        public float fun;

        public bool Valid => slot >= 0;
    }

    /// <summary>
    /// 정수(Q8.24 고정소수) 전용 시뮬레이터. <b>같은 시드는 어느 기기에서나 같은 궤적을 만든다.</b>
    ///
    /// 시드 → 착지 칸 표를 에디터에서 구워 빌드에 싣는 구조라, 시뮬이 기기마다 달라지면
    /// "칸을 정해 놓고 그 칸으로 가는 궤적을 재생"하는 방식이 통째로 깨진다(재현 불일치).
    /// float 시뮬은 PC(Mono)에서 구운 표가 Android(IL2CPP·ARM)에서 어긋났다 — 카오스 계라
    /// 마지막 비트 하나가 핀 수십 번 뒤에는 다른 칸이다. 그래서 <see cref="Fx"/> 위에서만 계산한다.
    ///
    /// float 이 닿는 곳은 경계 둘뿐이다: 판 데이터를 읽을 때(<c>FixedBoard</c> 생성)와
    /// 결과를 내보낼 때(궤적 좌표·<see cref="HitEvent.impact"/>·<see cref="SimResult.fun"/>).
    /// 둘 다 시뮬 상태로 되돌아오지 않는다. 경계 밖(<c>deterministic</c> 표시 구간)에 float 이
    /// 끼면 <c>PinballDeterminismTests</c> 가 소스를 훑어 막는다.
    ///
    /// 인스턴스 상태가 없다(<c>_f</c> 는 생성 후 불변, Run 은 지역변수만 사용).
    /// 따라서 한 인스턴스를 여러 스레드에서 동시에 Run 해도 안전하다.
    /// </summary>
    public sealed class PinballSimulator
    {
        /// <summary>
        /// 시뮬 규칙의 버전. 물리 식·고정소수 형식·난수 사용 순서 중 하나라도 바꾸면 올린다.
        /// <see cref="PinballBoard.LayoutHash"/> 에 섞여 들어가므로 올리는 순간 기존 시드 테이블은
        /// 낡은 것(<c>IsStale</c>)이 되어 재베이크를 강제한다.
        /// 1 = float 시뮬(폐기), 2 = Q8.24 정수 시뮬.
        /// </summary>
        public const int Version = 2;

        private readonly BoardData _b;
        private readonly FixedBoard _f;

        public PinballSimulator(BoardData board)
        {
            _b = board;
            _f = new FixedBoard(board);
        }

        public BoardData Board => _b;

        /// <param name="trajectory">null 이 아니면 스텝마다 위치를 기록한다. 베이크 때는 반드시 null.</param>
        /// <param name="hits">null 이 아니면 충돌 이벤트를 기록한다. 베이크 때는 반드시 null.</param>
        public SimResult Run(uint seed, List<Vector2> trajectory = null, List<HitEvent> hits = null)
        {
            // <deterministic>
            FixedBoard f = _f;
            var rng = new PinballRng(seed);

            long angleDeg = f.launchAngleDeg + rng.RangeFixed(-f.angleJitterDeg, f.angleJitterDeg);
            long speed0 = f.launchSpeed + rng.RangeFixed(-f.speedJitter, f.speedJitter);
            Fx.SinCosDeg(angleDeg, out long sin, out long cos);

            long px = f.launchX, py = f.launchY;
            long vx = Fx.Mul(cos, speed0), vy = Fx.Mul(sin, speed0);

            var r = new SimResult { seed = seed, slot = -1 };
            int lastSlot = int.MinValue;

            // 발사 지점은 캐치 라인보다 아래에 있다.
            // armHeightY 를 한 번 넘기 전까지는 착지 판정을 하지 않는다.
            bool armed = false;

            trajectory?.Add(Point(px, py));

            for (int step = 0; step < f.maxSteps; step++)
            {
                // 터널링 방지용 서브스텝. 개수가 '현재 속도'로만 결정되므로 여전히 결정론적이다.
                long sp = Fx.ISqrt(vx * vx + vy * vy);
                long sub = 1 + Fx.Mul(sp, f.dt) / f.halfBall;
                if (sub > 8) sub = 8;
                long h = (f.dt + sub / 2) / sub;

                for (long s = 0; s < sub; s++)
                {
                    vx += Fx.Mul(f.gravityX, h);
                    vy += Fx.Mul(f.gravityY, h);

                    long damp = Fx.One - Fx.Mul(f.drag, h);
                    vx = Fx.Mul(vx, damp);
                    vy = Fx.Mul(vy, damp);

                    long v2 = vx * vx + vy * vy;
                    if (v2 > f.maxSpeedSq)
                    {
                        long k = Fx.Div(f.maxSpeed, Fx.ISqrt(v2));
                        vx = Fx.Mul(vx, k);
                        vy = Fx.Mul(vy, k);
                    }

                    px += Fx.Mul(vx, h);
                    py += Fx.Mul(vy, h);

                    // 판 밖으로 날아간 공. 되돌아올 길이 없고, 계속 두면 제곱이 long 을 넘을 수 있다.
                    if (px > f.posLimit || px < -f.posLimit || py > f.posLimit || py < -f.posLimit)
                        return r;

                    ResolvePegs(f, ref px, ref py, ref vx, ref vy, ref r, step, hits);
                    ResolveSegments(f, ref px, ref py, ref vx, ref vy, ref r, step, hits);
                }

                r.steps = step + 1;
                trajectory?.Add(Point(px, py));

                if (!armed && py > f.armY) armed = true;
                if (!armed) continue;

                // 바닥 위 1.6 유닛 구간에서 칸을 넘나든 횟수를 센다
                if (py > f.catchY && py < f.catchTopY)
                {
                    int cur = f.SlotOf(px);
                    if (lastSlot != int.MinValue && cur != lastSlot) r.slotSwitches++;
                    lastSlot = cur;
                }

                if (py <= f.catchY)
                {
                    if (px < f.slotMinX || px > f.slotMaxX)
                        return r;                       // 발사 레인 등으로 빠짐 -> 폐기

                    r.slot = f.SlotOf(px);
                    r.fun = Fun(r);
                    return r;
                }
            }

            return r;                                   // maxSteps 초과 -> 폐기
            // </deterministic>
        }

        private static Vector2 Point(long x, long y)
        {
            return new Vector2(Fx.ToFloat(x), Fx.ToFloat(y));
        }

        /// <summary>
        /// 연출 점수의 정수 표현. 0 ~ <see cref="FunScoreMax"/>.
        /// 0.45·clamp(핀 충돌/18) + 0.40·clamp(칸 넘나듦/4) + 0.15·clamp(스텝/420) 에
        /// 126000 을 곱한 값이다(세 분모의 공배수 — 나눗셈 없이 정확히 떨어진다).
        /// </summary>
        public static int FunScore(in SimResult r)
        {
            // <deterministic>
            int hits = r.pegHits < 18 ? r.pegHits : 18;
            int near = r.slotSwitches < 4 ? r.slotSwitches : 4;
            int len = r.steps < 420 ? r.steps : 420;
            return 3150 * hits + 12600 * near + 45 * len;
            // </deterministic>
        }

        public const int FunScoreMax = 126000;

        /// <summary>연출 점수 0~1. 많이 튀고, 마지막에 칸을 넘나들수록 높다.</summary>
        public static float Fun(in SimResult r)
        {
            return FunScore(r) / (float)FunScoreMax;
        }

        // <deterministic>

        private static void ResolvePegs(FixedBoard f, ref long px, ref long py, ref long vx, ref long vy,
                                        ref SimResult r, int step, List<HitEvent> hits)
        {
            FixedBoard.FxPeg[] pegs = f.pegs;
            for (int i = 0; i < pegs.Length; i++)
            {
                long dx = px - pegs[i].x;
                if (dx >= pegs[i].rSum || dx <= -pegs[i].rSum) continue;
                long dy = py - pegs[i].y;
                if (dy >= pegs[i].rSum || dy <= -pegs[i].rSum) continue;

                long sq = dx * dx + dy * dy;
                if (sq >= pegs[i].rSumSq) continue;

                long dist = Fx.ISqrt(sq);
                long nx = 0, ny = Fx.One;
                if (dist > FixedBoard.Eps)
                {
                    nx = Fx.Div(dx, dist);
                    ny = Fx.Div(dy, dist);
                }

                px = pegs[i].x + Fx.Mul(nx, pegs[i].rSum);      // 파고든 만큼 밀어냄
                py = pegs[i].y + Fx.Mul(ny, pegs[i].rSum);

                long vn = Fx.Mul(vx, nx) + Fx.Mul(vy, ny);
                if (vn < 0)
                {
                    long k = Fx.Mul(Fx.One + pegs[i].e, vn);
                    vx -= Fx.Mul(k, nx);
                    vy -= Fx.Mul(k, ny);
                    r.pegHits++;
                    int bit = pegs[i].tagBit;
                    if (bit >= 0)
                    {
                        r.specialHits++;
                        r.specialMask |= 1 << bit;
                    }
                    hits?.Add(new HitEvent { step = step, pegIndex = i, impact = Fx.ToFloat(-vn) });
                }
            }
        }

        private static void ResolveSegments(FixedBoard f, ref long px, ref long py, ref long vx, ref long vy,
                                            ref SimResult r, int step, List<HitEvent> hits)
        {
            FixedBoard.FxSeg[] segs = f.segs;
            for (int i = 0; i < segs.Length; i++)
            {
                if (px < segs[i].minX || px > segs[i].maxX || py < segs[i].minY || py > segs[i].maxY) continue;

                // 선분 위에서 공 중심에 가장 가까운 점
                long s = Fx.Mul(px - segs[i].ax, segs[i].ux) + Fx.Mul(py - segs[i].ay, segs[i].uy);
                long cx, cy;
                if (s <= 0)
                {
                    cx = segs[i].ax; cy = segs[i].ay;
                }
                else if (s >= segs[i].len)
                {
                    cx = segs[i].bx; cy = segs[i].by;
                }
                else
                {
                    cx = segs[i].ax + Fx.Mul(segs[i].ux, s);
                    cy = segs[i].ay + Fx.Mul(segs[i].uy, s);
                }

                long dx = px - cx, dy = py - cy;
                long sq = dx * dx + dy * dy;
                if (sq >= f.ballRadiusSq) continue;

                long dist = Fx.ISqrt(sq);
                long nx, ny;
                if (dist > FixedBoard.Eps)
                {
                    nx = Fx.Div(dx, dist);
                    ny = Fx.Div(dy, dist);
                }
                else
                {
                    nx = -segs[i].uy;       // 선분 위에 정확히 겹침: 선분의 왼쪽 수직
                    ny = segs[i].ux;
                }

                px = cx + Fx.Mul(nx, f.ballRadius);
                py = cy + Fx.Mul(ny, f.ballRadius);

                long vn = Fx.Mul(vx, nx) + Fx.Mul(vy, ny);
                if (vn < 0)
                {
                    long k = Fx.Mul(Fx.One + segs[i].e, vn);
                    vx -= Fx.Mul(k, nx);
                    vy -= Fx.Mul(k, ny);
                    r.wallHits++;
                    hits?.Add(new HitEvent { step = step, pegIndex = -1, impact = Fx.ToFloat(-vn) });
                }
            }
        }

        // </deterministic>

        /// <summary>
        /// 점 p 에서 선분 ab 위의 가장 가까운 점. <b>시뮬이 쓰지 않는다</b> — 시뮬은 고정소수 판본을 따로 가진다.
        /// 에디터 창이 핀/벽을 집을 때 쓰는 float 보조 함수다.
        /// </summary>
        public static Vector2 ClosestOnSegment(Vector2 a, Vector2 b, Vector2 p)
        {
            Vector2 ab = b - a;
            float l2 = ab.x * ab.x + ab.y * ab.y;
            if (l2 < 1e-8f) return a;

            float t = ((p.x - a.x) * ab.x + (p.y - a.y) * ab.y) / l2;
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;

            return new Vector2(a.x + ab.x * t, a.y + ab.y * t);
        }

        /// <summary>
        /// <see cref="BoardData"/>(float)를 고정소수로 한 번 옮겨 둔 불변 스냅샷.
        /// 여기가 float 이 시뮬로 들어오는 <b>유일한 입구</b>다. 변환은 <see cref="Fx.FromFloat"/> 의
        /// 정확한 반올림 하나뿐이고, 파생값(단위벡터·길이·제곱 문턱)은 전부 정수 연산으로 만든다.
        /// </summary>
        private sealed class FixedBoard
        {
            // 법선을 정할 때 "거의 0" 으로 보는 거리. 1e-6 유닛 ≈ Q24 로 16.
            public const long Eps = 16;

            // 속도·초기 속도의 한계(유닛/초). vx²+vy² 가 long 을 넘지 않게 하는 상한이다.
            private const int VelLimit = 48;

            public struct FxPeg
            {
                public long x, y;
                public long rSum, rSumSq;       // 공 반지름 + 핀 반지름, 그리고 그 제곱(Q48)
                public long e;
                public int tagBit;
            }

            public struct FxSeg
            {
                public long ax, ay, bx, by;
                public long ux, uy, len;        // 단위 방향(Q24)과 길이
                public long e;
                public long minX, maxX, minY, maxY;     // 공 반지름만큼 부풀린 경계 — 멀리 있으면 거리 계산을 건너뛴다
            }

            public readonly long gravityX, gravityY, drag;
            public readonly long ballRadius, ballRadiusSq, halfBall;
            public readonly long maxSpeed, maxSpeedSq;
            public readonly long dt;
            public readonly long posLimit = Fx.PosLimit * Fx.One;
            public readonly int maxSteps;

            public readonly long launchX, launchY, launchSpeed, launchAngleDeg, angleJitterDeg, speedJitter;
            public readonly long catchY, catchTopY, armY, slotMinX, slotMaxX;
            public readonly long[] dividers;

            public readonly FxPeg[] pegs;
            public readonly FxSeg[] segs;

            public FixedBoard(BoardData b)
            {
                if (b == null) throw new ArgumentNullException(nameof(b));

                gravityX = Q(b.gravity.x, "gravity.x", Fx.BoardLimit * 8);
                gravityY = Q(b.gravity.y, "gravity.y", Fx.BoardLimit * 8);

                int sps = b.stepsPerSecond;
                if (sps < 1 || sps > 100000)
                    throw new ArgumentOutOfRangeException(nameof(b.stepsPerSecond), sps, "1 ~ 100000 이어야 한다");
                dt = (Fx.One + sps / 2) / sps;

                // 감쇠 계수 1 - drag*h 가 음수가 되지 않게 한다(h ≤ dt).
                drag = Q(b.linearDrag, "linearDrag", 50f);
                if (drag < 0) throw new ArgumentOutOfRangeException(nameof(b.linearDrag), b.linearDrag, "0 이상이어야 한다");
                if (drag * dt >= Fx.One * Fx.One)
                    throw new ArgumentOutOfRangeException(nameof(b.linearDrag), b.linearDrag, "한 스텝에 속도가 전부 사라진다");

                ballRadius = Q(b.ballRadius, "ballRadius", 8f);
                if (ballRadius <= 0) throw new ArgumentOutOfRangeException(nameof(b.ballRadius), b.ballRadius, "0 보다 커야 한다");
                ballRadiusSq = ballRadius * ballRadius;
                halfBall = ballRadius / 2;
                if (halfBall <= 0) throw new ArgumentOutOfRangeException(nameof(b.ballRadius), b.ballRadius, "너무 작다");

                maxSpeed = Q(b.maxSpeed, "maxSpeed", VelLimit);
                if (maxSpeed <= 0) throw new ArgumentOutOfRangeException(nameof(b.maxSpeed), b.maxSpeed, "0 보다 커야 한다");
                maxSpeedSq = maxSpeed * maxSpeed;

                maxSteps = b.maxSteps;

                launchX = Q(b.launchPos.x, "launchPos.x");
                launchY = Q(b.launchPos.y, "launchPos.y");
                launchSpeed = Q(b.launchSpeed, "launchSpeed", VelLimit);
                launchAngleDeg = Q(b.launchAngleDeg, "launchAngleDeg", 3600f);
                angleJitterDeg = Q(b.angleJitterDeg, "angleJitterDeg", 360f);
                speedJitter = Q(b.speedJitter, "speedJitter", VelLimit / 3);

                catchY = Q(b.catchLineY, "catchLineY");
                catchTopY = catchY + Fx.FromFloat(1.6f);
                armY = Q(b.armHeightY, "armHeightY");
                slotMinX = Q(b.slotMinX, "slotMinX");
                slotMaxX = Q(b.slotMaxX, "slotMaxX");

                dividers = new long[b.dividersX.Length];
                for (int i = 0; i < dividers.Length; i++)
                    dividers[i] = Q(b.dividersX[i], "dividersX[" + i + "]");

                long pegE = E(b.pegRestitution, "pegRestitution");
                long wallE = E(b.wallRestitution, "wallRestitution");

                pegs = new FxPeg[b.pegs.Length];
                for (int i = 0; i < pegs.Length; i++)
                {
                    FxPeg p = default;
                    p.x = Q(b.pegs[i].center.x, "pegs[" + i + "].center.x");
                    p.y = Q(b.pegs[i].center.y, "pegs[" + i + "].center.y");
                    long pr = Q(b.pegs[i].radius, "pegs[" + i + "].radius", 8f);
                    if (pr < 0) throw new ArgumentOutOfRangeException("pegs[" + i + "].radius", b.pegs[i].radius, "0 이상이어야 한다");
                    p.rSum = ballRadius + pr;
                    p.rSumSq = p.rSum * p.rSum;
                    p.e = b.pegs[i].restitution > 0f ? E(b.pegs[i].restitution, "pegs[" + i + "].restitution") : pegE;
                    p.tagBit = b.pegTagBit[i];
                    pegs[i] = p;
                }

                segs = new FxSeg[b.segments.Length];
                for (int i = 0; i < segs.Length; i++)
                {
                    FxSeg s = default;
                    s.ax = Q(b.segments[i].a.x, "segments[" + i + "].a.x");
                    s.ay = Q(b.segments[i].a.y, "segments[" + i + "].a.y");
                    s.bx = Q(b.segments[i].b.x, "segments[" + i + "].b.x");
                    s.by = Q(b.segments[i].b.y, "segments[" + i + "].b.y");

                    long abx = s.bx - s.ax, aby = s.by - s.ay;
                    long l2 = abx * abx + aby * aby;
                    // 길이 ≈ 0 인 선분은 점으로 취급한다 (float 시절의 l2 < 1e-8 과 같은 문턱, Q48 로 환산).
                    if (l2 >= 2800000L)
                    {
                        s.len = Fx.ISqrt(l2);
                        s.ux = Fx.Div(abx, s.len);
                        s.uy = Fx.Div(aby, s.len);
                    }

                    s.e = b.segments[i].restitution > 0f ? E(b.segments[i].restitution, "segments[" + i + "].restitution") : wallE;
                    s.minX = (s.ax < s.bx ? s.ax : s.bx) - ballRadius;
                    s.maxX = (s.ax > s.bx ? s.ax : s.bx) + ballRadius;
                    s.minY = (s.ay < s.by ? s.ay : s.by) - ballRadius;
                    s.maxY = (s.ay > s.by ? s.ay : s.by) + ballRadius;
                    segs[i] = s;
                }
            }

            public int SlotOf(long x)
            {
                for (int i = 0; i < dividers.Length; i++)
                    if (x < dividers[i]) return i;
                return dividers.Length;
            }

            private static long Q(float v, string what, float limit = Fx.BoardLimit)
            {
                // NaN 도 이 비교에서 걸린다.
                if (!(Math.Abs(v) <= limit))
                    throw new ArgumentOutOfRangeException(what, v, "고정소수 시뮬이 받는 범위는 |값| ≤ " + limit + " 이다");
                return Fx.FromFloat(v);
            }

            private static long E(float v, string what)
            {
                if (!(v >= 0f && v <= 1f))
                    throw new ArgumentOutOfRangeException(what, v, "반발계수는 0 ~ 1 이어야 한다");
                return Fx.FromFloat(v);
            }
        }
    }
}
