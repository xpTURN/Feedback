namespace xpTURN.Feedback
{
    // a Spread's shape for character i (characterInfo's order) — Scatter: a direction and a turn's sign of the seed and the
    // character, the same every play · Alternate: the first character from the left down, the next up · Step: the turn at a
    // place along the line
    internal static class CharacterSpread
    {
        internal static void Scatter(uint seed, int index, out float x, out float y, out float sign)
        {
            uint h = Hash32.Tagged(seed, Hash32.Spread, (uint)index);
            double angle = (h >> 8) * (2.0 * System.Math.PI / 16777216.0);
            x = (float)System.Math.Cos(angle);
            y = (float)System.Math.Sin(angle);
            sign = (h & 1u) != 0u ? 1f : -1f;
        }

        internal static float Alternate(int index) => (index & 1) == 0 ? -1f : 1f;

        // place × turn degrees, cut by its size to the limit — a limit of 0 or below (or NaN) cuts nothing
        internal static float StepTurn(int place, float turn, float limit)
        {
            float t = place * turn;
            if (limit > 0f && (t > limit || t < -limit))
                return t > 0f ? limit : -limit;
            return t;
        }
    }
}
