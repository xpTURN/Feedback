using NUnit.Framework;

namespace xpTURN.Feedback.Tests.Motion
{
    // a character's share (mirrored backward) · its Tween window — every character ends inside the item · an Oscillate's lag
    // of s · k turns · the characters Skip Spaces counts
    public sealed class CharacterStaggerTests
    {
        // a character's seconds — its share of the contribution's lag
        static double At(double seconds, float t, float stagger, float share, float frequency)
            => CharacterStagger.Lagged(seconds, CharacterStagger.Lag(seconds, t, stagger, frequency), share);

        [Test]
        public void S1_TheShare()
        {
            Assert.That(CharacterStagger.Share(0, 1, false), Is.EqualTo(0f), "one character");
            Assert.That(CharacterStagger.Share(0, 5, false), Is.EqualTo(0f));
            Assert.That(CharacterStagger.Share(4, 5, false), Is.EqualTo(1f));
            Assert.That(CharacterStagger.Share(1, 5, false), Is.EqualTo(0.25f));
            Assert.That(CharacterStagger.Share(1, 5, true), Is.EqualTo(0.75f), "backward mirrors");
            Assert.That(CharacterStagger.Share(4, 5, true), Is.EqualTo(0f));
        }

        [Test]
        public void S2_TheWindow()
        {
            Assert.That(CharacterStagger.Window(0.3f, 0f, 1f), Is.EqualTo(0.3f), "no stagger — the item's T");
            Assert.That(CharacterStagger.Window(0.5f, 0.5f, 0f), Is.EqualTo(1f), "the first ends at 1 − s");
            Assert.That(CharacterStagger.Window(0.5f, 0.5f, 1f), Is.EqualTo(0f), "the last starts at s");
            Assert.That(CharacterStagger.Window(0.75f, 0.5f, 1f), Is.EqualTo(0.5f));
            for (int i = 0; i <= 10; i++)
            {
                float k = i / 10f;
                Assert.That(CharacterStagger.Window(1f, 0.5f, k), Is.EqualTo(1f), "every character at 1 when the item ends — " + k);
                Assert.That(CharacterStagger.Window(0f, 0.5f, k), Is.EqualTo(0f), "every character at 0 when it starts — " + k);
            }
            Assert.That(CharacterStagger.Window(1f, 1f, 1f), Is.EqualTo(1f), "a stagger past 0.95 is cut — the last still ends");
            Assert.That(CharacterStagger.Window(0.4f, float.NaN, 1f), Is.EqualTo(0.4f), "NaN is no stagger");
            Assert.That(CharacterStagger.Window(float.NaN, 0.5f, 0.5f), Is.EqualTo(0f), "a NaN time is 0");
        }

        [Test]
        public void S3_TheLag()
        {
            Assert.That(At(2.0, 0f, 0.5f, 1f, 2f), Is.EqualTo(1.75).Within(1e-9), "s · k / F seconds");
            Assert.That(At(2.0, 0f, 0.5f, 0f, 2f), Is.EqualTo(2.0), "the first keeps the item's seconds");
            Assert.That(At(2.0, 0f, 0.5f, 1f, 0f), Is.EqualTo(2.0), "a frequency of 0 has no turn");
            Assert.That(At(2.0, 0f, 0f, 1f, 2f), Is.EqualTo(2.0), "no stagger");
            Assert.That(At(2.0, 0f, 2f, 1f, 2f), Is.EqualTo(1.525).Within(1e-6), "a stagger past 0.95 is cut as the window's");
            Assert.That(At(1.0, float.NaN, 0.5f, 1f, 2f), Is.EqualTo(1.0), "a NaN time has no lag");
        }

        // a late character waits at the press (no time below 0) and the lag closes over the item's last stagger, at most
        // 2s / F seconds — every character starts at the wave's start and ends where the first does, with no step in between
        [Test]
        public void S4_TheLagStartsAndEndsAtRest()
        {
            Assert.That(At(0.05, 0.025f, 0.5f, 1f, 2f), Is.EqualTo(0.0), "the last waits at 0 after the press");
            Assert.That(At(1.0, 0.5f, 0.5f, 1f, 2f), Is.EqualTo(0.75).Within(1e-9), "the whole lag before the last stagger");
            Assert.That(At(1.5, 0.75f, 0.5f, 1f, 2f), Is.EqualTo(1.25).Within(1e-9), "the whole lag before the last 2s / F seconds");
            Assert.That(At(1.75, 0.875f, 0.5f, 1f, 2f), Is.EqualTo(1.625).Within(1e-9), "half the lag half-way through them");
            for (int i = 0; i <= 4; i++)
                Assert.That(At(2.0, 1f, 0.5f, i / 4f, 2f), Is.EqualTo(2.0), "every character at the item's seconds at its end — " + i);
            Assert.That(At(10.0, 0f, 0.5f, 1f, 2f), Is.EqualTo(9.75).Within(1e-9), "an item without an end (T 0) keeps the whole lag");

            // a 0.3 s item at 5 turns a second — each character's seconds never go back and step at most twice the item's pace (the
            // catch-up is 1 + k / (F · D) = 1.67 of it)
            const double d = 0.3;
            const int n = 300;
            for (int i = 0; i <= 4; i++)
            {
                float k = i / 4f;
                double previous = At(0.0, 0f, 0.5f, k, 5f);
                Assert.That(previous, Is.EqualTo(0.0), "every character at 0 at the press — " + k);
                for (int j = 1; j <= n; j++)
                {
                    double v = At(d * j / n, (float)j / n, 0.5f, k, 5f);
                    Assert.That(v - previous, Is.InRange(-1e-12, 2.0 * d / n), $"the step at {j} — {k}");
                    previous = v;
                }
                Assert.That(previous, Is.EqualTo(d).Within(1e-9), "at the item's seconds at its end — " + k);
            }
        }

        // the lag follows the item's turns u = F · D — an item under one turn spreads its share s of the item, a long one
        // keeps the whole lag until the last 2s / F seconds — and a character's seconds never go back, step at most twice the
        // item's pace and end at the item's
        [Test]
        public void S5_TheLagFollowsTheTurns([Values(0.5f, 0.95f)] float s)
        {
            // (seconds, turns a second) — u 0.2 · 0.5 · 1.5 · 4 · 20. Under one turn the last character runs at exactly twice the
            // pace — the step's room is the float T's
            var items = new (double D, float F)[] { (0.2, 1f), (0.25, 2f), (0.3, 5f), (2.0, 2f), (10.0, 2f) };
            const int n = 300;
            foreach (var (d, f) in items)
            {
                double u = f * d;
                for (int i = 0; i <= 4; i++)
                {
                    float k = i / 4f;
                    double previous = At(0.0, 0f, s, k, f);
                    for (int j = 1; j <= n; j++)
                    {
                        double v = At(d * j / n, (float)j / n, s, k, f);
                        Assert.That(v - previous, Is.InRange(-1e-12, 2.0 * d / n + 1e-6 * d), $"u {u} · the step at {j} — {k}");
                        previous = v;
                    }
                    Assert.That(previous, Is.EqualTo(d).Within(1e-9), $"u {u} · at the item's seconds at its end — {k}");
                }
                if (u < 1.0)
                {
                    float t = (1f - s) / 2f;
                    Assert.That(CharacterStagger.Lag(d * t, t, s, f), Is.EqualTo(s * d).Within(1e-6), $"u {u} · the lag is s of the item");
                }
                if (u >= 2.0)
                {
                    double at = d * 0.99 - 2.0 * s / f;
                    Assert.That(CharacterStagger.Lag(at, (float)(at / d), s, f), Is.EqualTo(s / f).Within(1e-6), $"u {u} · the whole lag before the last 2s / F seconds");
                }
            }
        }

        // ---- the Interval stagger

        // character k is the item of the character's length started k intervals later: held at its start before its turn,
        // at its end after; the starts of neighbours one interval apart at every count; no end — T 0; a length of 0 is at its
        // end once its turn came
        [Test]
        public void S6_TheIntervalTime()
        {
            const double d = 0.2, step = 0.1;
            foreach (int count in new[] { 2, 5, 7 })
            {
                for (int k = 0; k < count; k++)
                {
                    double start = k * step;
                    CharacterStagger.IntervalTime(start - 1e-6, k * step, d, out double before, out float tBefore);
                    Assert.That(before, Is.EqualTo(0.0), $"{count} · {k} waits at its start");
                    Assert.That(tBefore, Is.EqualTo(0f));
                    CharacterStagger.IntervalTime(start + 1e-6, k * step, d, out double after, out float tAfter);
                    Assert.That(after, Is.EqualTo(1e-6).Within(1e-9), $"{count} · {k} moves one interval after the one before it");
                    Assert.That(tAfter, Is.GreaterThan(0f));
                    CharacterStagger.IntervalTime(start + d / 2, k * step, d, out double half, out float tHalf);
                    Assert.That(half, Is.EqualTo(d / 2).Within(1e-12));
                    Assert.That(tHalf, Is.EqualTo(0.5f).Within(1e-6f));
                    double end = (count - 1) * step + d;
                    CharacterStagger.IntervalTime(end, k * step, d, out double last, out float tLast);
                    Assert.That(last, Is.EqualTo(d).Within(1e-12), $"{count} · {k} at its end when the item ends");
                    Assert.That(tLast, Is.EqualTo(1f), $"{count} · {k} T 1 when the item ends");
                }
            }
            CharacterStagger.IntervalTime(3.0, 0.5, double.PositiveInfinity, out double endless, out float tEndless);
            Assert.That(endless, Is.EqualTo(2.5), "no end — the lagged seconds");
            Assert.That(tEndless, Is.EqualTo(0f), "no end — T 0");
            CharacterStagger.IntervalTime(0.4, 0.5, 0.0, out double _, out float tWaiting);
            CharacterStagger.IntervalTime(0.5, 0.5, 0.0, out double _, out float tTurn);
            Assert.That(tWaiting, Is.EqualTo(0f), "a length of 0 before its turn");
            Assert.That(tTurn, Is.EqualTo(1f), "a length of 0 at its turn is at its end");
            CharacterStagger.IntervalTime(double.NaN, 0.1, d, out double nan, out float tNan);
            Assert.That(nan, Is.EqualTo(0.0), "NaN seconds wait at the start");
            Assert.That(tNan, Is.EqualTo(0f));
        }

        // the place k — backward from the right of the text as it is now, cut to the play's count; the item's length at a
        // count; a play's stretch, recovered from seconds / t, the same for the duration and the interval
        [Test]
        public void S7_TheIntervalPlaceLengthAndStretch()
        {
            Assert.That(CharacterStagger.IntervalIndex(3, 7, 7, false), Is.EqualTo(3));
            Assert.That(CharacterStagger.IntervalIndex(3, 7, 7, true), Is.EqualTo(3), "the middle of seven both ways");
            Assert.That(CharacterStagger.IntervalIndex(0, 7, 7, true), Is.EqualTo(6), "backward: the first is last");
            Assert.That(CharacterStagger.IntervalIndex(6, 7, 7, true), Is.EqualTo(0), "backward: the last is first");
            Assert.That(CharacterStagger.IntervalIndex(6, 7, 4, false), Is.EqualTo(3), "grown past the play's count — the last place");
            Assert.That(CharacterStagger.IntervalIndex(0, 7, 4, true), Is.EqualTo(3), "backward, grown — the last place");
            Assert.That(CharacterStagger.IntervalIndex(5, 7, 4, true), Is.EqualTo(1), "backward counts from the text as it is now, not from the play's count");
            Assert.That(CharacterStagger.IntervalIndex(2, 7, 1, false), Is.EqualTo(0), "a count of 1 — every character together");
            Assert.That(CharacterStagger.IntervalIndex(2, 7, 0, false), Is.EqualTo(0), "no count — every character together");

            Assert.That(CharacterStagger.IntervalLength(0.2f, 0.1f, 5), Is.EqualTo(0.6f).Within(1e-6f));
            Assert.That(CharacterStagger.IntervalLength(0.2f, 0.1f, 1), Is.EqualTo(0.2f), "one character — the duration");
            Assert.That(CharacterStagger.IntervalLength(0.2f, 0f, 9), Is.EqualTo(0.2f), "no interval — the duration");
            Assert.That(CharacterStagger.IntervalLength(-1f, 0.1f, 3), Is.EqualTo(0.2f).Within(1e-6f), "a negative duration is 0");

            Assert.That(CharacterStagger.IntervalScale(0.3, 0.5f, 0.2f, 0.1f, 5), Is.EqualTo(1.0).Within(1e-6), "the nominal length");
            Assert.That(CharacterStagger.IntervalScale(0.6, 0.5f, 0.2f, 0.1f, 5), Is.EqualTo(2.0).Within(1e-6), "a doubled play");
            Assert.That(CharacterStagger.IntervalScale(0.0, 0f, 0.2f, 0.1f, 5), Is.EqualTo(1.0), "not started — none");
            Assert.That(CharacterStagger.IntervalScale(5.0, 0f, 0.2f, 0.1f, 5), Is.EqualTo(1.0), "no end — none");
            Assert.That(CharacterStagger.IntervalScale(0.3, 0.5f, 0f, 0f, 1), Is.EqualTo(1.0), "a length of 0 — none");

            // stretched by 2: the character k starts 2 · k · interval in and runs 2 · duration
            double f = CharacterStagger.IntervalScale(0.6, 0.5f, 0.2f, 0.1f, 5);
            CharacterStagger.IntervalTime(2 * 3 * 0.1 + 1e-6, 3 * 0.1 * f, 0.2 * f, out double s3, out float _);
            Assert.That(s3, Is.EqualTo(1e-6).Within(1e-7), "the fourth starts at twice its interval (float inputs)");
            CharacterStagger.IntervalTime(2 * 3 * 0.1 + 0.2, 3 * 0.1 * f, 0.2 * f, out double _, out float t3);
            Assert.That(t3, Is.EqualTo(0.5f).Within(1e-6f), "and runs twice the duration");
        }

        // ---- a character's turn on a record: its time on the record reached 0 — the Interval's seconds less its place's lag,
        // the Share's T less its window's start; the first place has it from the start, a stagger of 0 (or NaN) gives it to
        // every character at once

        [Test]
        public void S9_TheIntervalTurn()
        {
            Assert.That(CharacterStagger.IntervalReached(0.0, 0.125, 0), Is.True, "the first at the start");
            Assert.That(CharacterStagger.IntervalReached(0.0, double.PositiveInfinity, 0), Is.True, "the first whatever the lag");
            Assert.That(CharacterStagger.IntervalReached(0.25, 0.125, 2), Is.True, "at its turn exactly");
            Assert.That(CharacterStagger.IntervalReached(0.25 - 1e-9, 0.125, 2), Is.False, "just before its turn");
            Assert.That(CharacterStagger.IntervalReached(0.0, 0.0, 6), Is.True, "no interval — every character at once");
            Assert.That(CharacterStagger.IntervalReached(double.NaN, 0.125, 1), Is.False, "NaN seconds wait");
            Assert.That(CharacterStagger.IntervalReached(0.375, 0.125, CharacterStagger.IntervalIndex(6, 7, 4, false)), Is.True,
                "grown past the play's count — the last place's turn");
            Assert.That(CharacterStagger.IntervalReached(0.375 - 1e-9, 0.125, CharacterStagger.IntervalIndex(6, 7, 4, false)), Is.False);
            Assert.That(CharacterStagger.IntervalReached(0.0, 0.125, CharacterStagger.IntervalIndex(4, 5, 5, true)), Is.True, "backward: the last is first");
            Assert.That(CharacterStagger.IntervalReached(0.375, 0.125, CharacterStagger.IntervalIndex(0, 5, 5, true)), Is.False, "backward: the first is last");
            // the turn is where the character's time leaves its start — a length of 0 jumps to its end there, an item without an
            // end starts its seconds there
            for (int k = 0; k < 6; k++)
                for (int n = 0; n <= 80; n++)
                {
                    double seconds = n / 80.0 * 0.75;
                    bool reached = CharacterStagger.IntervalReached(seconds, 0.1, k);
                    CharacterStagger.IntervalTime(seconds, k == 0 ? 0.0 : k * 0.1, 0.0, out double _, out float jumped);
                    Assert.That(reached, Is.EqualTo(jumped == 1f), $"{k} at {seconds} — a length of 0");
                    CharacterStagger.IntervalTime(seconds, k == 0 ? 0.0 : k * 0.1, double.PositiveInfinity, out double endless, out float _);
                    if (endless > 0.0)
                        Assert.That(reached, Is.True, $"{k} at {seconds} — no end");
                }
        }

        [Test]
        public void S10_TheShareTurn()
        {
            Assert.That(CharacterStagger.ShareReached(0f, 0.5f, 0f), Is.True, "the first at the start");
            Assert.That(CharacterStagger.ShareReached(0.25f, 0.5f, 0.5f), Is.True, "at its window's start");
            Assert.That(CharacterStagger.ShareReached(0.2499f, 0.5f, 0.5f), Is.False, "just before it");
            Assert.That(CharacterStagger.ShareReached(0.5f, 0.5f, 1f), Is.True, "the last at s");
            Assert.That(CharacterStagger.ShareReached(0.4999f, 0.5f, 1f), Is.False);
            Assert.That(CharacterStagger.ShareReached(0.97f, 1f, 1f), Is.True, "a stagger past 0.95 is cut — the last at 0.95");
            Assert.That(CharacterStagger.ShareReached(0.94f, 1f, 1f), Is.False);
            Assert.That(CharacterStagger.ShareReached(0f, 0f, 1f), Is.True, "no stagger — every character at once");
            Assert.That(CharacterStagger.ShareReached(0f, -0.5f, 1f), Is.True, "a negative stagger is none");
            Assert.That(CharacterStagger.ShareReached(0f, float.NaN, 1f), Is.True, "NaN is no stagger");
            Assert.That(CharacterStagger.ShareReached(0.25f, 0.5f, CharacterStagger.Share(4, 5, true)), Is.True, "backward: the last is first");
            Assert.That(CharacterStagger.ShareReached(0.25f, 0.5f, CharacterStagger.Share(0, 5, true)), Is.False, "backward: the first is last");
            // the turn is where the character's window leaves 0
            foreach (float s in new[] { 0.25f, 0.5f, 0.95f, 1f })
                for (int k = 0; k <= 8; k++)
                    for (int n = 0; n <= 100; n++)
                    {
                        float share = k / 8f, t = n / 100f;
                        bool reached = CharacterStagger.ShareReached(t, s, share);
                        if (CharacterStagger.Window(t, s, share) > 0f)
                            Assert.That(reached, Is.True, $"s {s} · share {share} · T {t} moves");
                        if (!reached)
                            Assert.That(CharacterStagger.Window(t, s, share), Is.EqualTo(0f), $"s {s} · share {share} · T {t} waits at its start");
                    }
        }

        // ---- Skip Spaces counts a character a text draws: not a space (a no-break or an en space too), a tab, a line break,
        // a control character (the overflow's end mark), a zero-width space or a soft hyphen · a letter, a digit, a sprite's
        // private-use code, the missing-glyph square and a word joiner count

        [Test]
        public void S8_TheCountedCharacters()
        {
            foreach (char c in new[] { ' ', '\u00A0', '\u2002', '\u3000', '\t', '\n', '\r', '\u0003', '\u200B', '\u00AD' })
                Assert.That(CharacterStagger.Counts(c), Is.False, $"U+{(int)c:X4} is left out");
            foreach (char c in new[] { 'A', 'g', '1', ',', '-', '\uE000', '\u25A1', '\u2060', '\u4E00' })
                Assert.That(CharacterStagger.Counts(c), Is.True, $"U+{(int)c:X4} counts");
        }
    }
}
