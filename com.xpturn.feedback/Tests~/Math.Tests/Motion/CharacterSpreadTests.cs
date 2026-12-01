using System;
using NUnit.Framework;

namespace xpTURN.Feedback.Tests.Motion
{
    // a Spread's shape — Scatter: a unit direction and a turn's sign of the seed and the character, the same for the same pair ·
    // Alternate: the first character from the left down, the next up
    public sealed class CharacterSpreadTests
    {
        [Test]
        public void S8_TheSpreadShape()
        {
            int differ = 0, plus = 0;
            for (int i = 0; i < 10; i++)
            {
                CharacterSpread.Scatter(7u, i, out float x, out float y, out float sign);
                CharacterSpread.Scatter(7u, i, out float x2, out float y2, out float sign2);
                Assert.That(x2, Is.EqualTo(x), "the same seed and character — the same direction");
                Assert.That(y2, Is.EqualTo(y));
                Assert.That(sign2, Is.EqualTo(sign));
                Assert.That(Math.Sqrt(x * x + y * y), Is.EqualTo(1.0).Within(1e-6), "a unit direction");
                Assert.That(sign == 1f || sign == -1f, Is.True, "a sign");
                if (sign > 0f)
                    plus++;
                CharacterSpread.Scatter(8u, i, out float ox, out float oy, out float _);
                if (ox != x || oy != y)
                    differ++;
            }
            Assert.That(differ, Is.GreaterThanOrEqualTo(9), "another seed — another shape");
            Assert.That(plus, Is.InRange(1, 9), "both signs");
            CharacterSpread.Scatter(7u, 0, out float a0, out float b0, out float _);
            CharacterSpread.Scatter(7u, 1, out float a1, out float b1, out float _);
            Assert.That(a0 != a1 || b0 != b1, Is.True, "the characters differ");

            Assert.That(CharacterSpread.Alternate(0), Is.EqualTo(-1f), "the first from the left goes down");
            Assert.That(CharacterSpread.Alternate(1), Is.EqualTo(1f), "the second up");
            Assert.That(CharacterSpread.Alternate(2), Is.EqualTo(-1f));
            Assert.That(CharacterSpread.Alternate(7), Is.EqualTo(1f));
        }
    }
}
