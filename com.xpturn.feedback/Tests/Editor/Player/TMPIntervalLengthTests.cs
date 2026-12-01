using System.Collections.Generic;
using NUnit.Framework;

namespace xpTURN.Feedback.Tests.Editor
{
    // the Interval stagger's nominal length — what the conversion gives the timeline (the preview, a Timeline clip, a driven
    // play and the player's length)
    public sealed class TMPIntervalLengthTests
    {
        static IEnumerable<TargetItem> Items()
        {
            yield return new TMPCharacterOffsetItem();
            yield return new TMPCharacterScaleItem();
            yield return new TMPCharacterAlphaItem();
        }

        static IEnumerable<TargetItem> NewItems()
        {
            yield return new TMPCharacterScaleXYItem();
            yield return new TMPCharacterRotationItem();
            yield return new TMPCharacterColorItem();
            yield return new TMPCharacterSpreadItem();
        }

        static void SetInterval(TargetItem item, float interval, int characters)
        {
            switch (item)
            {
                case TMPCharacterOffsetItem o:
                    o.m_StaggerMode = TMPStaggerMode.Interval;
                    o.m_Interval = interval;
                    o.m_Characters = characters;
                    break;
                case TMPCharacterScaleItem s:
                    s.m_StaggerMode = TMPStaggerMode.Interval;
                    s.m_Interval = interval;
                    s.m_Characters = characters;
                    break;
                case TMPCharacterAlphaItem a:
                    a.m_StaggerMode = TMPStaggerMode.Interval;
                    a.m_Interval = interval;
                    a.m_Characters = characters;
                    break;
                case TMPCharacterScaleXYItem xy:
                    xy.m_StaggerMode = TMPStaggerMode.Interval;
                    xy.m_Interval = interval;
                    xy.m_Characters = characters;
                    break;
                case TMPCharacterRotationItem r:
                    r.m_StaggerMode = TMPStaggerMode.Interval;
                    r.m_Interval = interval;
                    r.m_Characters = characters;
                    break;
                case TMPCharacterColorItem c:
                    c.m_StaggerMode = TMPStaggerMode.Interval;
                    c.m_Interval = interval;
                    c.m_Characters = characters;
                    break;
                case TMPCharacterSpreadItem sp:
                    sp.m_StaggerMode = TMPStaggerMode.Interval;
                    sp.m_Interval = interval;
                    sp.m_Characters = characters;
                    break;
            }
        }

        static float Length(TargetItem item)
        {
            Assert.That(TimelineConversion.TryDescribe(item, out TimelineItemDesc desc), Is.True);
            return desc.Duration;
        }

        // ---- the conversion's length: Share the Duration · Interval the Duration + (Characters − 1) × Interval · an endless
        // item endless

        [Test]
        public void TF05_TheNominalLength()
        {
            foreach (TargetItem item in Items())
                Nominal(item);
        }

        // ---- the new Character items take the same stagger fields and the same length

        [Test]
        public void TF45_TheNewItemsNominalLength()
        {
            foreach (TargetItem item in NewItems())
                Nominal(item);
        }

        static void Nominal(TargetItem item)
        {
            string name = item.GetType().Name;
            item.m_Motion = new TweenMotion { m_Params = TweenParams.Default };
            item.m_Timing.m_Duration = 0.2f;
            Assert.That(((ITMPCharacterStagger)item).StaggerMode, Is.EqualTo(TMPStaggerMode.Share), name + " · Share by default");
            Assert.That(((ITMPCharacterStagger)item).Interval, Is.EqualTo(0.05f), name + " · the default interval");
            Assert.That(((ITMPCharacterStagger)item).Characters, Is.EqualTo(5), name + " · the default count");
            Assert.That(Length(item), Is.EqualTo(0.2f), name + " · Share");
            SetInterval(item, 0.1f, 5);
            Assert.That(Length(item), Is.EqualTo(0.6f).Within(1e-6f), name + " · Interval");
            SetInterval(item, 0.1f, 1);
            Assert.That(Length(item), Is.EqualTo(0.2f), name + " · one character");
            SetInterval(item, 0f, 9);
            Assert.That(Length(item), Is.EqualTo(0.2f), name + " · no interval");
            SetInterval(item, 0.1f, 5);
            item.m_Motion = new OscillateMotion { m_Params = OscillateParams.Default };
            item.m_Timing.m_Infinite = true;
            Assert.That(float.IsPositiveInfinity(Length(item)), Is.True, name + " · endless");
        }
    }
}
