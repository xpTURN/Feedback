namespace xpTURN.Feedback
{
    // a stepped time: an item's time floored to the last whole step since its start. Steps count in whole microseconds, the
    // timeline's own unit — a frame on a boundary is on it, with no epsilon
    internal static class MotionStep
    {
        // the step in microseconds — none for 0, below 0, NaN and below half a microsecond · +inf is Infinite (never a boundary)
        internal static bool TryMicros(float interval, out long step)
        {
            step = 0;
            if (!(interval > 0f))
                return false;
            step = TimelineTime.FromSeconds(interval);
            return step >= 1;
        }

        // T and the seconds at the last boundary at or before the time. The end (T ≥ 1), the start (T ≤ 0 · no time yet), an
        // endless time and a time on a boundary pass as they are. T at the boundary is q / L, the item's length L found again
        // in whole microseconds from the time and T (T = now / L narrowed to a float) — so every frame of a step has one T,
        // the bits of T read at the boundary itself, for a length below 2^23 µs (about 8.4 s)
        internal static void Floor(float time, double seconds, long step, out float floorTime, out double floorSeconds)
        {
            floorTime = time;
            floorSeconds = seconds;
            if (!(time > 0f) || time >= 1f)
                return;
            long now = TimelineTime.FromSeconds(seconds);
            if (now <= 0 || now == TimelineTime.Infinite)
                return;
            long q = step == TimelineTime.Infinite ? 0 : now - now % step;
            if (q == now)
                return;
            double length = System.Math.Round(now / (double)time);
            floorTime = (float)(q / length);
            floorSeconds = q / TimelineTime.MicrosPerSecond;
        }
    }
}
