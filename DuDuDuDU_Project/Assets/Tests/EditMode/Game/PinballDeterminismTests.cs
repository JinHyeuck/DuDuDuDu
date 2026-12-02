using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using BoardData = global::Pinball.BoardData;
using Fx = global::Pinball.Fx;
using HitEvent = global::Pinball.HitEvent;
using PinballBoard = global::Pinball.PinballBoard;
using PinballPeg = global::Pinball.Peg;
using PinballRng = global::Pinball.PinballRng;
using PinballSegment = global::Pinball.Segment;
using PinballSimulator = global::Pinball.PinballSimulator;
using SimResult = global::Pinball.SimResult;

namespace OJ.Game.Tests
{
    /// <summary>
    /// 핀볼 시뮬레이터가 <b>어느 기기에서나 비트 단위로 같은 답</b>을 내는지 잠근다.
    ///
    /// <b>왜 필요한가.</b> 시드 → 착지 칸 표는 에디터(PC·Mono)에서 구워 빌드에 싣는다. 시뮬이 float 이던 시절
    /// Android(IL2CPP·ARM)에서 같은 시드가 다른 칸으로 가 "재현 불일치" 로 공이 안 나가는 사고가 났다.
    /// 지금은 정수(Q8.24) 시뮬이라 기기 차이가 생길 구멍이 없고, 이 파일은 그 구멍이 다시 열리지 않게 한다.
    ///
    /// <b>구성.</b> ① <see cref="Fx"/> 산술 ② 합성 판 위의 골든 지문 — 지문은 Mono 러너와
    /// <c>--coreclr</c> 에서 <b>같은 값</b>이어야 하고 둘이 다르면 시뮬에 플랫폼 의존이 새는 것이다
    /// ③ 결정론 구간에 float·Math 가 끼는 것을 소스에서 막는 경보선 ④ 실제로 출하되는 시드 표를
    /// 이 런타임에서 다시 돌려 구운 값과 대조.
    /// </summary>
    public sealed class PinballDeterminismTests
    {
        // ── 위치 찾기 ───────────────────────────────────────────────────

        private static string PinballDir([CallerFilePath] string self = "")
        {
            // .../Assets/Tests/EditMode/Game/<이 파일> → .../Assets/Pinball
            if (!string.IsNullOrEmpty(self))
            {
                for (var d = new DirectoryInfo(Path.GetDirectoryName(self) ?? ""); d != null; d = d.Parent)
                {
                    string cand = Path.Combine(d.FullName, "Pinball");
                    if (d.Name == "Assets" && Directory.Exists(cand)) return cand;
                }
            }

            // 컴파일러가 상대 경로를 넘겼거나 소스가 옮겨졌다면 작업 디렉터리에서 위로 찾는다.
            for (var d = new DirectoryInfo(Directory.GetCurrentDirectory()); d != null; d = d.Parent)
            {
                string a = Path.Combine(d.FullName, "DuDuDuDU_Project", "Assets", "Pinball");
                if (Directory.Exists(a)) return a;
                string b = Path.Combine(d.FullName, "Assets", "Pinball");
                if (Directory.Exists(b)) return b;
            }

            Assert.Fail("Assets/Pinball 폴더를 찾지 못했다. self=" + self + " cwd=" + Directory.GetCurrentDirectory());
            return null;
        }

        // ── Fx 산술 ─────────────────────────────────────────────────────

        private static long Q(double v) => (long)Math.Round(v * Fx.One);

        [Test]
        public void Mul_Div_는_정확한_값을_낸다()
        {
            Assert.That(Fx.Mul(Q(3), Q(2)), Is.EqualTo(Q(6)));
            Assert.That(Fx.Mul(Q(-1.5), Q(4)), Is.EqualTo(Q(-6)));
            Assert.That(Fx.Mul(Q(0.5), Q(0.5)), Is.EqualTo(Q(0.25)));
            Assert.That(Fx.Div(Q(6), Q(4)), Is.EqualTo(Q(1.5)));
            Assert.That(Fx.Div(Q(-1), Q(4)), Is.EqualTo(Q(-0.25)));
        }

        [Test]
        public void Mul_은_부호와_무관하게_가장_가까운_값으로_반올림한다()
        {
            // 오차는 항상 0.5 단위 이내다. 피연산자를 ±30 유닛 범위에서 고르게 뽑는다.
            var rng = new PinballRng(99u);
            for (int i = 0; i < 20000; i++)
            {
                long a = (long)(rng.NextUInt() % 1000000000u) - 500000000L;
                long b = (long)(rng.NextUInt() % 1000000000u) - 500000000L;
                long m = Fx.Mul(a, b);
                decimal exact = (decimal)a * b / Fx.One;
                Assert.That(Math.Abs((decimal)m - exact), Is.LessThanOrEqualTo(0.5m), $"a={a} b={b}");
            }
        }

        [Test]
        public void ISqrt_는_완전제곱수에서_정확하고_항상_내림이다()
        {
            Assert.That(Fx.ISqrt(0), Is.EqualTo(0));
            Assert.That(Fx.ISqrt(-5), Is.EqualTo(0));
            Assert.That(Fx.ISqrt(1), Is.EqualTo(1));
            Assert.That(Fx.ISqrt(Q(2) * Q(2)), Is.EqualTo(Q(2)));
            Assert.That(Fx.ISqrt(long.MaxValue), Is.EqualTo(3037000499L));

            // floor 성질: r² ≤ n < (r+1)². 0 ~ 2⁶³ 구간을 고르게 훑는다.
            var rng = new PinballRng(12345u);
            for (int i = 0; i < 20000; i++)
            {
                long n = (long)(((ulong)rng.NextUInt() << 31) ^ rng.NextUInt()) & long.MaxValue;
                n >>= (int)(rng.NextUInt() % 40u);
                long r = Fx.ISqrt(n);
                Assert.That(r * r, Is.LessThanOrEqualTo(n), $"n={n} r={r}");
                if (r < 3037000499L)
                    Assert.That((r + 1) * (r + 1), Is.GreaterThan(n), $"n={n} r={r}");
            }
        }

        [Test]
        public void SinCosDeg_는_모든_사분면에서_정확하다()
        {
            long worst = 0;
            // -725° ~ +725° 를 0.37° 간격으로. 사분면 경계(±45°, 90° 배수)와 360° 감김을 모두 지난다.
            for (double deg = -725.0; deg <= 725.0; deg += 0.37)
            {
                long degQ = Q(deg);
                Fx.SinCosDeg(degQ, out long s, out long c);

                double rad = (degQ / (double)Fx.One) * Math.PI / 180.0;
                long es = Q(Math.Sin(rad)), ec = Q(Math.Cos(rad));
                worst = Math.Max(worst, Math.Max(Math.Abs(s - es), Math.Abs(c - ec)));

                Assert.That(Math.Abs(s - es), Is.LessThanOrEqualTo(6), $"sin({deg})");
                Assert.That(Math.Abs(c - ec), Is.LessThanOrEqualTo(6), $"cos({deg})");

                long norm = Fx.Mul(s, s) + Fx.Mul(c, c);
                Assert.That(Math.Abs(norm - Fx.One), Is.LessThanOrEqualTo(24), $"sin²+cos²({deg})");
            }
            TestContext.WriteLine("SinCosDeg 최대 오차(Q24 단위): " + worst);
        }

        [Test]
        public void SinCosDeg_는_기준각에서_정확한_값을_낸다()
        {
            Fx.SinCosDeg(0, out long s, out long c);
            Assert.That(s, Is.EqualTo(0));
            Assert.That(c, Is.EqualTo(Fx.One));

            Fx.SinCosDeg(Q(90), out s, out c);
            Assert.That(s, Is.EqualTo(Fx.One).Within(2));
            Assert.That(c, Is.EqualTo(0).Within(2));

            Fx.SinCosDeg(Q(180), out s, out c);
            Assert.That(s, Is.EqualTo(0).Within(2));
            Assert.That(c, Is.EqualTo(-Fx.One).Within(2));

            Fx.SinCosDeg(Q(270), out s, out c);
            Assert.That(s, Is.EqualTo(-Fx.One).Within(2));
            Assert.That(c, Is.EqualTo(0).Within(2));

            // 360° 의 정수배는 0° 와 같다
            Fx.SinCosDeg(Q(-720), out s, out c);
            Assert.That(s, Is.EqualTo(0));
            Assert.That(c, Is.EqualTo(Fx.One));
        }

        [Test]
        public void FromFloat_는_정확하게_반올림하고_이상한_값은_거부한다()
        {
            Assert.That(Fx.FromFloat(0f), Is.EqualTo(0));
            Assert.That(Fx.FromFloat(1f), Is.EqualTo(Fx.One));
            Assert.That(Fx.FromFloat(-1.5f), Is.EqualTo(-3L << 23));
            Assert.That(Fx.FromFloat(0.1f), Is.EqualTo(1677722L));
            Assert.That(Fx.FromFloat(32f), Is.EqualTo(32L << 24));

            Assert.Throws<ArgumentException>(() => Fx.FromFloat(float.NaN));
            Assert.Throws<ArgumentException>(() => Fx.FromFloat(float.PositiveInfinity));
            Assert.Throws<ArgumentException>(() => Fx.FromFloat(float.NegativeInfinity));

            // 2의 거듭제곱 분모는 왕복해도 그대로다.
            foreach (float v in new[] { 0.75f, -3.5f, 12.0625f, 0f })
                Assert.That(Fx.ToFloat(Fx.FromFloat(v)), Is.EqualTo(v));
        }

        [Test]
        public void RangeFixed_는_구간_안에서_정수로만_나온다()
        {
            var rng = new PinballRng(7u);
            long min = Q(-2.5), max = Q(2.5);
            long lo = long.MaxValue, hi = long.MinValue;
            for (int i = 0; i < 50000; i++)
            {
                long v = rng.RangeFixed(min, max);
                Assert.That(v, Is.InRange(min, max));
                lo = Math.Min(lo, v);
                hi = Math.Max(hi, v);
            }
            // 구간 전체를 쓴다(한쪽으로 쏠리지 않는다)
            Assert.That(lo, Is.LessThan(Q(-2.4)));
            Assert.That(hi, Is.GreaterThan(Q(2.4)));
        }

        // ── 합성 판 ─────────────────────────────────────────────────────

        /// <summary>
        /// 실제 판과 비슷한 모양(발사 레인 + 천장 아치 + 핀 격자 + 칸막이)의 합성 판.
        /// 출하 판이 바뀌어도 이 값은 변하지 않아야 하므로 에셋을 읽지 않고 코드로 만든다.
        /// </summary>
        private static BoardData MakeBoard()
        {
            var pegs = new List<PinballPeg>();
            for (int row = 0; row < 9; row++)
            {
                int cols = row % 2 == 0 ? 5 : 4;
                for (int col = 0; col < cols; col++)
                {
                    // 정수를 100 으로 나누는 한 번의 연산만 쓴다. 0.55f + col * 0.98f 같은 float 식은
                    // Mono(확장 정밀도)와 CoreCLR(엄격 float)이 마지막 비트를 다르게 내서 입력 자체가 갈린다.
                    float x = (55 + col * 98 + (row % 2) * 49) / 100f;
                    float y = (240 + row * 72) / 100f;
                    var p = new PinballPeg { center = new Vector2(x, y), radius = 0.095f };
                    if (row == 3 && col == 1) p.specialTag = 7;
                    if (row == 5 && col == 2) p.specialTag = 9;
                    if (row == 7 && col == 3) { p.specialTag = 7; p.restitution = 0.95f; }   // 핀별 반발계수 덮어쓰기
                    pegs.Add(p);
                }
            }

            var segs = new List<PinballSegment>
            {
                Seg(0.05f, 0.3f, 0.05f, 8.6f),
                Seg(5.95f, 0.3f, 5.95f, 8.6f),
                Seg(0.05f, 0.3f, 5.95f, 0.3f),
                Seg(5.25f, 0.45f, 5.25f, 7.4f),
                // 천장 아치: 발사 레인을 올라온 공을 왼쪽으로 꺾는다
                Seg(5.95f, 8.6f, 5.75f, 9.15f),
                Seg(5.75f, 9.15f, 5.3f, 9.55f),
                Seg(5.3f, 9.55f, 4.6f, 9.85f),
                Seg(4.6f, 9.85f, 3.6f, 9.97f),
                Seg(3.6f, 9.97f, 2.4f, 9.97f),
                Seg(2.4f, 9.97f, 1.2f, 9.8f),
                Seg(1.2f, 9.8f, 0.05f, 9.3f),
                Seg(0.05f, 9.3f, 0.05f, 8.6f),
            };

            float[] dividers = { 1.13f, 2.14f, 3.16f, 4.17f };
            foreach (float d in dividers)
                segs.Add(new PinballSegment { a = new Vector2(d, 0.3f), b = new Vector2(d, 1.35f), restitution = 0f });

            // 길이 0 인 선분(점) 하나 — 퇴화 처리 경로를 지나게 한다.
            segs.Add(new PinballSegment { a = new Vector2(3.1f, 1.6f), b = new Vector2(3.1f, 1.6f), restitution = 0.3f });

            return new BoardData
            {
                gravity = new Vector2(0f, -26f),
                linearDrag = 0.45f,
                ballRadius = 0.16f,
                pegRestitution = 0.7f,
                wallRestitution = 0.55f,
                maxSpeed = 36f,
                stepsPerSecond = 120,
                dt = 1f / 120f,
                maxSteps = 3000,
                launchPos = new Vector2(5.62f, 0.6f),
                launchSpeed = 27f,
                launchAngleDeg = 90f,
                angleJitterDeg = 2.5f,
                speedJitter = 0.85f,
                catchLineY = 0.85f,
                armHeightY = 3.0f,
                slotMinX = 0.12f,
                slotMaxX = 5.18f,
                dividersX = dividers,
                pegs = pegs.ToArray(),
                segments = segs.ToArray(),
                pegTagBit = TagBits(pegs, out int[] tagByBit),
                tagByBit = tagByBit,
            };
        }

        private static PinballSegment Seg(float ax, float ay, float bx, float by)
        {
            return new PinballSegment { a = new Vector2(ax, ay), b = new Vector2(bx, by), restitution = 0f };
        }

        private static int[] TagBits(List<PinballPeg> pegs, out int[] tagByBit)
        {
            var tags = new List<int>();
            foreach (var p in pegs)
                if (p.specialTag != 0 && !tags.Contains(p.specialTag)) tags.Add(p.specialTag);
            tags.Sort();
            tagByBit = tags.ToArray();

            var bits = new int[pegs.Count];
            for (int i = 0; i < bits.Length; i++)
                bits[i] = pegs[i].specialTag == 0 ? -1 : tags.IndexOf(pegs[i].specialTag);
            return bits;
        }

        // ── 지문 ────────────────────────────────────────────────────────

        private static ulong Mix(ulong h, long v)
        {
            unchecked
            {
                for (int i = 0; i < 8; i++)
                {
                    h ^= (byte)(v >> (8 * i));
                    h *= 1099511628211UL;
                }
                return h;
            }
        }

        private static ulong Mix(ulong h, float f)
        {
            return Mix(h, (long)BitConverter.ToInt32(BitConverter.GetBytes(f), 0));
        }

        private const ulong FnvBasis = 14695981039346656037UL;

        /// <summary>시드 1..count 의 결과 전부(칸·횟수·연출 점수·궤적 끝점·충돌 이벤트)를 한 값으로 접는다.</summary>
        private static ulong Digest(PinballSimulator sim, int count, out int[] perSlot, out int discarded)
        {
            perSlot = new int[sim.Board.SlotCount];
            discarded = 0;
            ulong h = FnvBasis;

            for (uint seed = 1; seed <= (uint)count; seed++)
            {
                var traj = new List<Vector2>();
                var hits = new List<HitEvent>();
                SimResult r = sim.Run(seed, traj, hits);

                if (r.slot >= 0) perSlot[r.slot]++; else discarded++;

                h = Mix(h, r.slot);
                h = Mix(h, r.steps);
                h = Mix(h, r.pegHits);
                h = Mix(h, r.wallHits);
                h = Mix(h, r.slotSwitches);
                h = Mix(h, r.specialHits);
                h = Mix(h, r.specialMask);
                h = Mix(h, PinballSimulator.FunScore(r));
                h = Mix(h, r.fun);

                h = Mix(h, traj.Count);
                Vector2 last = traj[traj.Count - 1];
                h = Mix(h, last.x);
                h = Mix(h, last.y);
                h = Mix(h, hits.Count);
                foreach (var e in hits) { h = Mix(h, e.step); h = Mix(h, e.pegIndex); h = Mix(h, e.impact); }
            }
            return h;
        }

        // ── 시뮬레이터 ──────────────────────────────────────────────────

        private const int DigestSeeds = 4000;

        // Mono 러너에서 뽑은 값이다. CoreCLR 에서도 같아야 하고, 다르면 시뮬에 플랫폼 의존이 샌 것이다.
        // 시뮬 규칙을 일부러 바꿨다면(PinballSimulator.Version 도 같이 올릴 것) 러너가 보여 주는 값으로 갱신한다.
        private const ulong GoldenDigest = 0x13F5C56E28DCFE4BUL;

        [Test]
        public void 합성_판의_지문이_골든과_같다()
        {
            var sim = new PinballSimulator(MakeBoard());
            ulong d = Digest(sim, DigestSeeds, out int[] perSlot, out int discarded);

            TestContext.WriteLine($"digest=0x{d:X16}UL discarded={discarded} perSlot=[{string.Join(",", perSlot)}]");
            Assert.That(d, Is.EqualTo(GoldenDigest),
                $"digest=0x{d:X16}UL discarded={discarded} perSlot=[{string.Join(",", perSlot)}]");
        }

        [Test]
        public void 합성_판은_모든_칸에_떨어지고_대부분_유효하다()
        {
            var sim = new PinballSimulator(MakeBoard());
            Digest(sim, DigestSeeds, out int[] perSlot, out int discarded);

            for (int s = 0; s < perSlot.Length; s++)
                Assert.That(perSlot[s], Is.GreaterThan(0), $"slot {s} 에 떨어진 시드가 없다. perSlot=[{string.Join(",", perSlot)}]");
            Assert.That(discarded, Is.LessThan(DigestSeeds / 2), $"폐기 {discarded}/{DigestSeeds}");
        }

        [Test]
        public void 같은_시드는_몇_번을_돌려도_같고_기록_여부와_무관하다()
        {
            var sim = new PinballSimulator(MakeBoard());
            for (uint seed = 1; seed <= 300; seed++)
            {
                SimResult plain = sim.Run(seed);
                SimResult again = sim.Run(seed);
                SimResult recorded = sim.Run(seed, new List<Vector2>(), new List<HitEvent>());

                Assert.That(again, Is.EqualTo(plain), $"seed {seed}");
                Assert.That(recorded, Is.EqualTo(plain), $"seed {seed}");
            }
        }

        [Test]
        public void 인스턴스가_달라도_같은_판이면_같은_답이다()
        {
            var a = new PinballSimulator(MakeBoard());
            var b = new PinballSimulator(MakeBoard());
            for (uint seed = 1; seed <= 300; seed++)
                Assert.That(b.Run(seed), Is.EqualTo(a.Run(seed)), $"seed {seed}");
        }

        [Test]
        public void 시드가_다르면_결과가_흩어진다()
        {
            var sim = new PinballSimulator(MakeBoard());
            var steps = new HashSet<int>();
            for (uint seed = 1; seed <= 200; seed++) steps.Add(sim.Run(seed).steps);
            Assert.That(steps.Count, Is.GreaterThan(30), "시드를 바꿔도 궤적이 거의 같다 — 난수가 안 먹는다");
        }

        [Test]
        public void 특수_핀_정보가_결과에_실린다()
        {
            var sim = new PinballSimulator(MakeBoard());
            int withMask = 0;
            for (uint seed = 1; seed <= 500; seed++)
            {
                SimResult r = sim.Run(seed);
                if (!r.Valid) continue;
                if (r.specialMask != 0)
                {
                    withMask++;
                    Assert.That(r.specialHits, Is.GreaterThan(0), $"seed {seed}");
                }
                Assert.That(r.specialMask & ~0b11, Is.EqualTo(0), "태그 2개(7, 9)만 있는 판이다");
            }
            Assert.That(withMask, Is.GreaterThan(0));
        }

        [Test]
        public void 연출_점수는_정수_공식이고_범위_안이다()
        {
            var r = new SimResult();
            Assert.That(PinballSimulator.FunScore(r), Is.EqualTo(0));

            r.pegHits = 18; r.slotSwitches = 4; r.steps = 420;
            Assert.That(PinballSimulator.FunScore(r), Is.EqualTo(PinballSimulator.FunScoreMax));
            Assert.That(PinballSimulator.Fun(r), Is.EqualTo(1f));

            // 상한을 넘겨도 더 오르지 않는다
            r.pegHits = 400; r.slotSwitches = 90; r.steps = 3000;
            Assert.That(PinballSimulator.FunScore(r), Is.EqualTo(PinballSimulator.FunScoreMax));

            r.pegHits = 9; r.slotSwitches = 2; r.steps = 210;
            Assert.That(PinballSimulator.FunScore(r), Is.EqualTo(PinballSimulator.FunScoreMax / 2));
        }

        [Test]
        public void 범위를_벗어난_판은_생성에서_거부된다()
        {
            void Rejects(string what, Action<BoardData> mutate)
            {
                BoardData b = MakeBoard();
                mutate(b);
                Assert.Throws<ArgumentOutOfRangeException>(() => new PinballSimulator(b), what);
            }

            Rejects("중력이 너무 큼", b => b.gravity = new Vector2(0f, -1e6f));
            Rejects("NaN 중력", b => b.gravity = new Vector2(float.NaN, 0f));
            Rejects("핀이 판 범위 밖", b => b.pegs[0].center = new Vector2(100f, 1f));
            Rejects("발사 속도 과대", b => b.launchSpeed = 500f);
            Rejects("최대 속도 0", b => b.maxSpeed = 0f);
            Rejects("공 반지름 0", b => b.ballRadius = 0f);
            Rejects("음수 감쇠", b => b.linearDrag = -1f);
            Rejects("한 스텝에 속도 소멸", b => { b.linearDrag = 50f; b.stepsPerSecond = 1; });
            Rejects("반발계수 > 1", b => b.pegRestitution = 1.5f);
            Rejects("핀 반발계수 > 1", b => b.pegs[0].restitution = 3f);
            Rejects("초당 스텝 0", b => b.stepsPerSecond = 0);
            Rejects("벽 좌표 범위 밖", b => b.segments[0].b = new Vector2(0f, 1e5f));

            Assert.Throws<ArgumentNullException>(() => new PinballSimulator(null));
        }

        // ── 소스 경보선 ─────────────────────────────────────────────────

        private static readonly string[] DeterministicFiles = { "PinballFixed.cs", "PinballRng.cs", "PinballSimulator.cs" };

        /// <summary>줄 주석·블록 주석·문자열을 지운다. 영역 안의 코드만 남기려는 것이다.</summary>
        private static string StripNonCode(string src)
        {
            src = Regex.Replace(src, @"/\*.*?\*/", " ", RegexOptions.Singleline);
            src = Regex.Replace(src, @"//[^\r\n]*", " ");
            src = Regex.Replace(src, "\"(\\\\.|[^\"\\\\])*\"", "\"\"");
            return src;
        }

        private static List<string> RegionsOf(string file, string text)
        {
            var regions = new List<string>();
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            StringBuilder cur = null;
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (t == "// <deterministic>")
                {
                    Assert.That(cur, Is.Null, $"{file}:{i + 1} — 결정론 구간이 중첩됐다");
                    cur = new StringBuilder();
                }
                else if (t == "// </deterministic>")
                {
                    Assert.That(cur, Is.Not.Null, $"{file}:{i + 1} — 열리지 않은 결정론 구간을 닫았다");
                    regions.Add(cur.ToString());
                    cur = null;
                }
                else if (cur != null)
                {
                    cur.AppendLine(lines[i]);
                }
            }
            Assert.That(cur, Is.Null, $"{file} — 결정론 구간이 닫히지 않았다");
            return regions;
        }

        [Test]
        public void 결정론_구간에는_float_double_Math_가_없다()
        {
            string dir = PinballDir();
            var forbidden = new (string name, Regex rx)[]
            {
                ("float 형", new Regex(@"\bfloat\b")),
                ("double 형", new Regex(@"\bdouble\b")),
                ("decimal 형", new Regex(@"\bdecimal\b")),
                ("Math/MathF/Mathf", new Regex(@"\bMath(f|F)?\s*\.")),
                ("Random", new Regex(@"\bRandom\b")),
                ("실수 리터럴", new Regex(@"(?<![\w.])\d+\.\d+|(?<![\w.])\.\d+|\b\d+[fFdDmM]\b|\b\d+[eE][+-]?\d+\b")),
                ("Vector 연산", new Regex(@"\bVector[234]\b|\bQuaternion\b")),
            };

            int total = 0;
            foreach (string file in DeterministicFiles)
            {
                string path = Path.Combine(dir, file);
                Assert.That(File.Exists(path), Is.True, path + " 가 없다");

                List<string> regions = RegionsOf(file, File.ReadAllText(path));
                Assert.That(regions.Count, Is.GreaterThan(0),
                    $"{file}: 결정론 구간 표시가 하나도 없다 — 표시를 지우면 이 검사가 무력화된다");
                total += regions.Count;

                foreach (string region in regions)
                {
                    string code = StripNonCode(region);
                    foreach (var f in forbidden)
                    {
                        Match m = f.rx.Match(code);
                        Assert.That(m.Success, Is.False,
                            $"{file}: 결정론 구간에 {f.name} 이(가) 있다 → '{m.Value}'. 기기마다 결과가 갈릴 수 있다. " +
                            "정수(Fx)로 계산하고 float 은 경계(Fx.FromFloat/ToFloat)에서만 쓸 것.");
                    }
                }
            }

            // 시뮬레이터 3 + 고정소수 1 + 난수 1. 구간 표시가 사라지거나 합쳐지면 여기서 걸린다.
            Assert.That(total, Is.GreaterThanOrEqualTo(5));
        }

        [Test]
        public void 시뮬레이터_본체는_UnityEngine_Random_이나_시간을_쓰지_않는다()
        {
            string dir = PinballDir();
            foreach (string file in DeterministicFiles)
            {
                string code = StripNonCode(File.ReadAllText(Path.Combine(dir, file)));
                Assert.That(Regex.IsMatch(code, @"\bUnityEngine\.Random\b|\bSystem\.Random\b|\bDateTime\b|\bStopwatch\b|\bTime\.\w+"),
                    Is.False, file + " 가 난수·시간 API 를 쓴다 — 시뮬은 PinballRng 하나만 쓴다");
            }
        }

        // ── 출하되는 시드 표 ────────────────────────────────────────────

        /// <summary>
        /// YAML 에서 판을 읽는다. <see cref="PinballBoard"/> 는 ScriptableObject 라 러너 안에서 만들 수 없어,
        /// 생성자를 건너뛴 객체에 필드만 채운다. <c>CreateSnapshot</c>/<c>LayoutHash</c> 는 엔진을 건드리지 않는
        /// 순수 C# 이라 그대로 호출되고, 그래서 게임이 쓰는 코드 경로를 그대로 탄다.
        /// </summary>
        private static PinballBoard LoadBoard(string path)
        {
            var board = (PinballBoard)RuntimeHelpers.GetUninitializedObject(typeof(PinballBoard));

            var scalars = new Dictionary<string, string>();
            var lists = new Dictionary<string, List<string>>();
            string cur = null;
            foreach (string raw in File.ReadAllLines(path))
            {
                bool topKey = raw.Length > 2 && raw[0] == ' ' && raw[1] == ' ' && raw[2] != ' ' && raw[2] != '-';
                if (topKey)
                {
                    int c = raw.IndexOf(':');
                    string key = raw.Substring(2, c - 2);
                    string val = raw.Substring(c + 1).Trim();
                    if (val.Length == 0) { cur = key; lists[key] = new List<string>(); }
                    else { cur = null; scalars[key] = val; }
                }
                else if (cur != null)
                {
                    lists[cur].Add(raw);
                }
            }

            foreach (var kv in scalars)
            {
                var f = typeof(PinballBoard).GetField(kv.Key);
                if (f == null) continue;
                if (f.FieldType.IsArray && kv.Value == "[]") { f.SetValue(board, Array.CreateInstance(f.FieldType.GetElementType(), 0)); continue; }
                if (TryParse(f.FieldType, kv.Value, out object v)) f.SetValue(board, v);
            }

            foreach (var kv in lists)
            {
                var f = typeof(PinballBoard).GetField(kv.Key);
                if (f == null || !f.FieldType.IsArray) continue;
                Type elem = f.FieldType.GetElementType();

                // "  - " 로 시작하는 줄이 새 원소, 4칸 들여쓴 "key: value" 가 그 원소의 필드.
                var items = new List<List<KeyValuePair<string, string>>>();
                foreach (string line in kv.Value)
                {
                    if (line.StartsWith("  - ", StringComparison.Ordinal))
                    {
                        string body = line.Substring(4);
                        int c = body.IndexOf(':');
                        var entry = new List<KeyValuePair<string, string>>();
                        if (c < 0 || elem.IsPrimitive) entry.Add(new KeyValuePair<string, string>("", body.Trim()));
                        else entry.Add(new KeyValuePair<string, string>(body.Substring(0, c), body.Substring(c + 1).Trim()));
                        items.Add(entry);
                    }
                    else if (line.StartsWith("    ", StringComparison.Ordinal) && items.Count > 0)
                    {
                        string body = line.Trim();
                        int c = body.IndexOf(':');
                        if (c > 0) items[items.Count - 1].Add(new KeyValuePair<string, string>(body.Substring(0, c), body.Substring(c + 1).Trim()));
                    }
                }

                // 특수 핀 규칙·프리팹 설정 같은 시뮬 밖 필드는 건드리지 않는다.
                if (elem != typeof(float) && elem != typeof(PinballPeg) && elem != typeof(PinballSegment)) continue;

                Array arr = Array.CreateInstance(elem, items.Count);
                for (int i = 0; i < items.Count; i++)
                {
                    if (elem.IsPrimitive)
                    {
                        Assert.That(TryParse(elem, items[i][0].Value, out object pv), Is.True, items[i][0].Value);
                        arr.SetValue(pv, i);
                        continue;
                    }

                    object boxed = Activator.CreateInstance(elem);
                    foreach (var field in items[i])
                    {
                        var ef = elem.GetField(field.Key);
                        Assert.That(ef, Is.Not.Null, $"{kv.Key}[{i}].{field.Key} 필드를 모른다 — 판 구조가 바뀌었다");
                        Assert.That(TryParse(ef.FieldType, field.Value, out object ev), Is.True, $"{kv.Key}[{i}].{field.Key}={field.Value}");
                        ef.SetValue(boxed, ev);
                    }
                    arr.SetValue(boxed, i);
                }
                f.SetValue(board, arr);
            }

            return board;
        }

        private static readonly Regex Vec2 = new Regex(@"^\{x:\s*(\S+),\s*y:\s*(\S+)\}$");

        private static bool TryParse(Type t, string s, out object v)
        {
            v = null;
            if (t == typeof(float)) { v = float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture); return true; }
            if (t == typeof(int)) { v = int.Parse(s, CultureInfo.InvariantCulture); return true; }
            if (t.IsEnum) { v = Enum.ToObject(t, int.Parse(s, CultureInfo.InvariantCulture)); return true; }
            if (t == typeof(Vector2))
            {
                Match m = Vec2.Match(s);
                if (!m.Success) return false;
                v = new Vector2(
                    float.Parse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture),
                    float.Parse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture));
                return true;
            }
            return false;
        }

        private sealed class ParsedPool
        {
            public uint[] seeds;
            public List<float> fun = new List<float>();
            public byte[] specialHits;
            public int[] hitMask;
            public int sampled;
        }

        private sealed class ParsedTable
        {
            public string boardGuid;
            public string bakedLayoutHash;
            public int sampledCount, discardedCount;
            public List<ParsedPool> pools = new List<ParsedPool>();
        }

        private static byte[] Hex(string s)
        {
            var b = new byte[s.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
            return b;
        }

        private static ParsedTable LoadTable(string path)
        {
            var t = new ParsedTable();
            ParsedPool pool = null;
            bool inFun = false;

            foreach (string line in File.ReadAllLines(path))
            {
                string s = line.TrimEnd();
                if (s.StartsWith("  board:", StringComparison.Ordinal))
                {
                    Match m = Regex.Match(s, @"guid:\s*([0-9a-f]{32})");
                    Assert.That(m.Success, Is.True, "board 참조에서 guid 를 못 읽었다: " + s);
                    t.boardGuid = m.Groups[1].Value;
                }
                else if (s.StartsWith("  bakedLayoutHash:", StringComparison.Ordinal)) t.bakedLayoutHash = s.Substring(s.IndexOf(':') + 1).Trim();
                else if (s.StartsWith("  sampledCount:", StringComparison.Ordinal)) t.sampledCount = int.Parse(s.Substring(s.IndexOf(':') + 1).Trim());
                else if (s.StartsWith("  discardedCount:", StringComparison.Ordinal)) t.discardedCount = int.Parse(s.Substring(s.IndexOf(':') + 1).Trim());
                else if (s.StartsWith("  - seeds:", StringComparison.Ordinal))
                {
                    pool = new ParsedPool();
                    t.pools.Add(pool);
                    inFun = false;
                    byte[] raw = Hex(s.Substring(s.IndexOf(':') + 1).Trim());
                    pool.seeds = new uint[raw.Length / 4];
                    for (int i = 0; i < pool.seeds.Length; i++) pool.seeds[i] = BitConverter.ToUInt32(raw, i * 4);
                }
                else if (pool != null && s == "    fun:") inFun = true;
                else if (pool != null && inFun && s.StartsWith("    - ", StringComparison.Ordinal))
                {
                    pool.fun.Add(float.Parse(s.Substring(6), NumberStyles.Float, CultureInfo.InvariantCulture));
                }
                else if (pool != null && s.StartsWith("    specialHits:", StringComparison.Ordinal))
                {
                    inFun = false;
                    pool.specialHits = Hex(s.Substring(s.IndexOf(':') + 1).Trim());
                }
                else if (pool != null && s.StartsWith("    hitMask:", StringComparison.Ordinal))
                {
                    inFun = false;
                    byte[] raw = Hex(s.Substring(s.IndexOf(':') + 1).Trim());
                    pool.hitMask = new int[raw.Length / 4];
                    for (int i = 0; i < pool.hitMask.Length; i++) pool.hitMask[i] = BitConverter.ToInt32(raw, i * 4);
                }
                else if (pool != null && s.StartsWith("    sampled:", StringComparison.Ordinal))
                {
                    inFun = false;
                    pool.sampled = int.Parse(s.Substring(s.IndexOf(':') + 1).Trim());
                }
            }
            return t;
        }

        [TestCase("PinballSeedTable.asset", "PinballBoard.asset")]
        [TestCase("BonusSeedTable.asset", "BonusBoard.asset")]
        public void 출하되는_시드_표가_이_런타임에서_그대로_재현된다(string tableFile, string boardFile)
        {
            string dir = PinballDir();
            ParsedTable table = LoadTable(Path.Combine(dir, tableFile));
            PinballBoard board = LoadBoard(Path.Combine(dir, boardFile));

            string guid = Regex.Match(File.ReadAllText(Path.Combine(dir, boardFile + ".meta")), @"guid:\s*([0-9a-f]{32})").Groups[1].Value;
            Assert.That(table.boardGuid, Is.EqualTo(guid), $"{tableFile} 이 {boardFile} 이 아닌 다른 판을 가리킨다");

            BoardData snapshot = board.CreateSnapshot();
            Assert.That(table.bakedLayoutHash, Is.EqualTo(board.LayoutHash()),
                $"{tableFile}: 구운 뒤 판이나 시뮬 규칙(PinballSimulator.Version)이 바뀌었다. Sim Lab 에서 다시 베이크할 것.");

            Assert.That(table.pools.Count, Is.EqualTo(snapshot.SlotCount), "칸 수와 풀 수가 다르다");

            int sampledSum = 0;
            for (int s = 0; s < table.pools.Count; s++)
            {
                ParsedPool p = table.pools[s];
                Assert.That(p.seeds.Length, Is.GreaterThan(0), $"slot {s} 풀이 비었다");
                Assert.That(p.fun.Count, Is.EqualTo(p.seeds.Length), $"slot {s} fun 길이");
                Assert.That(p.specialHits.Length, Is.EqualTo(p.seeds.Length), $"slot {s} specialHits 길이");
                Assert.That(p.hitMask.Length, Is.EqualTo(p.seeds.Length), $"slot {s} hitMask 길이");
                Assert.That(p.sampled, Is.GreaterThanOrEqualTo(p.seeds.Length), $"slot {s} sampled");
                sampledSum += p.sampled;

                for (int k = 1; k < p.fun.Count; k++)
                    if (p.fun[k] > p.fun[k - 1]) Assert.Fail($"slot {s}: fun 이 내림차순이 아니다 (k={k})");
            }
            Assert.That(sampledSum + table.discardedCount, Is.EqualTo(table.sampledCount),
                "칸별 표본 + 폐기 = 전체 표본 이어야 한다 — 표가 반쯤만 써졌을 수 있다");

            var sim = new PinballSimulator(snapshot);
            int checkedCount = 0;
            var bad = new StringBuilder();
            int badCount = 0;

            for (int s = 0; s < table.pools.Count; s++)
            {
                ParsedPool p = table.pools[s];

                // 앞쪽 32개(튜토리얼이 고르는 가장 화려한 시드)와 풀 전체를 고르게 훑는 200개
                var picks = new SortedSet<int>();
                for (int k = 0; k < Math.Min(32, p.seeds.Length); k++) picks.Add(k);
                int stride = Math.Max(1, p.seeds.Length / 200);
                for (int k = 0; k < p.seeds.Length; k += stride) picks.Add(k);

                foreach (int k in picks)
                {
                    checkedCount++;
                    SimResult r = sim.Run(p.seeds[k]);

                    string why = null;
                    if (r.slot != s) why = $"slot {s} -> {r.slot}";
                    else if (r.specialMask != p.hitMask[k]) why = $"mask {p.hitMask[k]} -> {r.specialMask}";
                    else if (Math.Min(255, r.specialHits) != p.specialHits[k]) why = $"specialHits {p.specialHits[k]} -> {Math.Min(255, r.specialHits)}";
                    else if (Math.Abs(r.fun - p.fun[k]) > 1e-6f) why = $"fun {p.fun[k]} -> {r.fun}";

                    if (why != null)
                    {
                        badCount++;
                        if (badCount <= 10) bad.AppendLine($"seed {p.seeds[k]} (slot {s}, k={k}): {why}");
                    }
                }
            }

            Assert.That(badCount, Is.EqualTo(0), $"{tableFile}: {checkedCount}개 중 {badCount}개가 구운 값과 다르다\n{bad}");
            TestContext.WriteLine($"{tableFile}: {checkedCount}개 재현 확인");
        }
    }
}
