using System;
using NUnit.Framework;

namespace xpTURN.Feedback.Tests.Motion
{
    // a stepped time: the step in whole microseconds (none for 0, below 0, NaN and below half a microsecond) · the time floored
    // to the last whole step since the start — the end, the start, an endless time and a time on a boundary as they are · T at
    // the boundary has the bits of T read at the boundary itself, for an item shorter than 2^23 µs
    public sealed class MotionStepTests
    {
        static int Bits(float v) => BitConverter.SingleToInt32Bits(v);

        // T as the timeline gives it: the elapsed microseconds over the length, narrowed to a float
        static float TimeOf(long micros, long length) => (float)((double)micros / length);

        [TestCase(0.05f, true, 50000L)]
        [TestCase(1f / 30f, true, 33333L)]
        [TestCase(0.233f, true, 233000L)]
        [TestCase(6e-7f, true, 1L)]
        [TestCase(4e-7f, false, 0L)]
        [TestCase(1e-7f, false, 0L)]
        [TestCase(0f, false, 0L)]
        [TestCase(-1f, false, 0L)]
        [TestCase(float.NaN, false, 0L)]
        [TestCase(float.NegativeInfinity, false, 0L)]
        [TestCase(float.PositiveInfinity, true, long.MaxValue)]
        [TestCase(float.MaxValue, true, long.MaxValue)]
        public void S11_TheStepInMicroseconds(float interval, bool stepped, long micros)
        {
            Assert.That(MotionStep.TryMicros(interval, out long step), Is.EqualTo(stepped));
            Assert.That(step, Is.EqualTo(micros));
        }

        static void Floored(float t, double seconds, long step, out float ft, out double fs) => MotionStep.Floor(t, seconds, step, out ft, out fs);

        static void AsItIs(float t, double seconds, long step, string what)
        {
            Floored(t, seconds, step, out float ft, out double fs);
            Assert.That(Bits(ft), Is.EqualTo(Bits(t)), what + " — T as it is");
            Assert.That(fs.Equals(seconds), Is.True, what + " — the seconds as they are: " + fs);
        }

        [Test]
        public void S12_TheFloor()
        {
            const long L = 233000, Step = 50000;
            // 60 fps: the frames' item times (k × the float 1/60 in whole microseconds) — the boundary frames 3 · 6 · 9 · 12
            // keep their time, the others take the last boundary's; 0.15 s over the widened 0.05f is 2.99999995, its step 3
            double dt = 1f / 60f;
            for (int k = 0; k <= 13; k++)
            {
                long now = (long)Math.Round(k * dt * 1e6);
                long q = now / Step * Step;
                float t = TimeOf(now, L);
                Floored(t, now / 1e6, Step, out float ft, out double fs);
                Assert.That(Bits(ft), Is.EqualTo(Bits(TimeOf(q, L))), $"frame {k} ({now} µs) — the T of {q} µs");
                Assert.That(fs, Is.EqualTo(q / 1e6), $"frame {k} — the seconds of {q} µs");
                if (k % 3 == 0)
                    Assert.That((now, Bits(ft)), Is.EqualTo((q, Bits(t))), $"frame {k} on its boundary");
            }
            Assert.That(0.15 / (double)0.05f, Is.LessThan(3.0), "the widened interval's quotient is below 3");
            AsItIs(TimeOf(150000, L), 0.15, Step, "0.15 s");

            AsItIs(1f, 0.233, Step, "the end");
            AsItIs(1.5f, 0.3, Step, "past the end");
            AsItIs(0f, 0.12, Step, "an endless item's T 0");
            AsItIs(-0.25f, 0.12, Step, "below 0");
            AsItIs(0.5f, 0.0, Step, "no time yet");
            AsItIs(0.5f, 4e-7, Step, "below half a microsecond");
            AsItIs(0.5f, -0.01, Step, "a time before the start");
            AsItIs(0.5f, double.PositiveInfinity, Step, "an endless time");
            AsItIs(0.5f, double.NaN, Step, "no number");

            // a step past the time and an endless step: the start's
            foreach (long step in new[] { 300000L, long.MaxValue })
            {
                Floored(TimeOf(120000, L), 0.12, step, out float ft, out double fs);
                Assert.That((Bits(ft), fs), Is.EqualTo((Bits(0f), 0.0)), "step " + step);
            }

            // a step not of whole microseconds is one rounded step: 1/30 s is 33333 µs, its sixth boundary 199998 µs
            Assert.That(MotionStep.TryMicros(1f / 30f, out long third), Is.True);
            Floored(TimeOf(200000, L), 0.2, third, out float sixth, out double sixthSeconds);
            Assert.That(Bits(sixth), Is.EqualTo(Bits(TimeOf(199998, L))), "the sixth boundary of 33333 µs");
            Assert.That(sixthSeconds, Is.EqualTo(0.199998));
        }

        // every microsecond (every seventh of the longer ones) inside each step of 50 ms: T at the boundary has the bits of T
        // read at the boundary itself — one T a step, the seek's
        [TestCase(233000L, 1)]
        [TestCase(1000000L, 1)]
        [TestCase(4000000L, 7)]
        [TestCase(8000000L, 7)]
        [TestCase(8388607L, 7)]
        public void S13_TheBoundarysTIsTheSeeksBits(long length, int stride)
        {
            const long Step = 50000;
            int wrong = 0;
            string first = null;
            for (long now = 1; now < length; now += stride)
            {
                long q = now / Step * Step;
                Floored(TimeOf(now, length), now / 1e6, Step, out float ft, out double fs);
                if (Bits(ft) != Bits(TimeOf(q, length)) || fs != q / 1e6)
                {
                    wrong++;
                    first ??= $"{now} µs: {ft:R} against {TimeOf(q, length):R} at {q} µs";
                }
            }
            Assert.That(wrong, Is.Zero, first);
        }
    }
}
