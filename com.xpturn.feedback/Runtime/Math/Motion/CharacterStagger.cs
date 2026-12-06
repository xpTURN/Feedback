namespace xpTURN.Feedback
{
    // a character's share of the item — k = i / (n − 1), mirrored for a backward order. A Tween runs a character on its
    // window of the item, T_i = clamp01((T − s · k) / (1 − s)), so every character ends inside the item's length; an
    // Oscillate lags a character by s · k turns (the text holds s turns; an item of u < 1 turns holds u · s — its share s of
    // the item). A late character waits at the wave's start (the first character's value at the press) until its turn, and
    // the lag closes over the item's last s, at most 2s / F seconds, so a character never runs more than twice the wave's
    // pace and, in an item that runs to its end, ends where the first does
    internal static class CharacterStagger
    {
        internal const float MaxStagger = 0.95f;

        // a character Skip Spaces numbers and counts — not a space, a line break, a control character, a zero-width space or a
        // soft hyphen (the characters a text draws nothing for); one a Reveal hides counts
        internal static bool Counts(char c) => !(char.IsWhiteSpace(c) || char.IsControl(c) || c == '\u200B' || c == '\u00AD');

        internal static float Share(int index, int count, bool backward)
        {
            if (count <= 1)
                return 0f;
            float k = (float)index / (count - 1);
            return backward ? 1f - k : k;
        }

        internal static float Window(float t, float stagger, float share)
        {
            if (!(stagger > 0f))
                return t;
            float s = stagger > MaxStagger ? MaxStagger : stagger;
            return MotionKernels.Clamp01((t - s * share) / (1f - s));
        }

        // the lag of share 1 — the item's turns u = F · Seconds / T (T 0 is an item without an end: the whole lag)
        internal static double Lag(double seconds, float t, float stagger, float frequency)
        {
            if (!(stagger > 0f) || !(frequency > 0f))
                return 0.0;
            float s = stagger > MaxStagger ? MaxStagger : stagger;
            double lag = (double)s / frequency;
            float window = s;
            if (t > 0f)
            {
                double turns = frequency * seconds / t;
                if (turns < 1.0)
                    lag *= turns;
                else if (turns > 2.0)
                    window = (float)(2.0 * s / turns);
            }
            return lag * MotionKernels.Clamp01((1f - t) / window);
        }

        internal static double Lagged(double seconds, double lag, float share)
        {
            double lagged = seconds - lag * share;
            return lagged > 0.0 ? lagged : 0.0;
        }

        // ---- the Interval stagger: character k is an item of the character's length started k intervals later. The item
        // runs length(count) = duration + (count − 1) · interval; a play's own length stretches the duration and the interval
        // alike

        // k from the left — backward from the right of the text as it is now — cut to the play's count (a character past it,
        // grown during the play or past the nominal count, takes the last place)
        internal static int IntervalIndex(int index, int count, int playCount, bool backward)
        {
            int k = backward ? count - 1 - index : index;
            if (k < 0)
                return 0;
            int last = playCount > 1 ? playCount - 1 : 0;
            return k > last ? last : k;
        }

        internal static float IntervalLength(float duration, float interval, int count)
        {
            float d = duration > 0f ? duration : 0f;
            return count > 1 && interval > 0f ? d + (count - 1) * interval : d;
        }

        // the stretch of a play's item over its length at count — the item's length recovered as seconds / t (t 0: not
        // started, or an item without an end — none)
        internal static double IntervalScale(double seconds, float t, float duration, float interval, int count)
        {
            float length = IntervalLength(duration, interval, count);
            if (!(t > 0f) || !(length > 0f) || !(seconds > 0.0))
                return 1.0;
            return seconds / t / length;
        }

        // character k's seconds and T: the item's seconds less its lag, held at 0 before its turn and at its length after
        // (+∞: no end — T 0); a character of length 0 is at its end once its turn came
        internal static void IntervalTime(double seconds, double lag, double length, out double characterSeconds, out float characterT)
        {
            double s = seconds - lag;
            if (!(s > 0.0))
                s = 0.0;
            if (double.IsPositiveInfinity(length))
            {
                characterSeconds = s;
                characterT = 0f;
                return;
            }
            if (!(length > 0.0))
            {
                characterSeconds = 0.0;
                characterT = seconds - lag >= 0.0 ? 1f : 0f;
                return;
            }
            if (s > length)
                s = length;
            characterSeconds = s;
            characterT = (float)(s / length);
        }

        // ---- a character's turn on a Tween: its time there reached 0 — the Interval's seconds less its place's lag, the
        // window's T less s · k. Before it the character waits at the Tween's start; the first place has it from the start, a
        // stagger of 0 (or NaN) gives it to every character at once

        internal static bool IntervalReached(double seconds, double lag, int index) => index <= 0 || seconds - index * lag >= 0.0;

        internal static bool ShareReached(float t, float stagger, float share)
        {
            if (!(stagger > 0f))
                return true;
            float s = stagger > MaxStagger ? MaxStagger : stagger;
            return t >= s * share;
        }
    }
}
