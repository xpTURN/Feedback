using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using xpTURN.Feedback.Editor;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Tests.Editor
{
    // the new Character items in the editor: the fields their pivot and pattern show · the Direct Write hidden · the Add
    // menu's defaults · Preset JSON by the same rules · a Character Color's values in an HDR field, above 1 and back
    public sealed class TMPGlyphEditTests
    {
        const string Dir = "Assets/__TMPGlyphTests";
        readonly List<Object> m_Made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in m_Made)
                if (o != null)
                    Object.DestroyImmediate(o);
            m_Made.Clear();
            if (AssetDatabase.IsValidFolder(Dir))
                AssetDatabase.DeleteAsset(Dir);
        }

        static IEnumerable<TargetItem> Characters()
        {
            yield return new TMPCharacterOffsetItem();
            yield return new TMPCharacterScaleItem();
            yield return new TMPCharacterAlphaItem();
            yield return new TMPCharacterScaleXYItem();
            yield return new TMPCharacterRotationItem();
            yield return new TMPCharacterColorItem();
            yield return new TMPCharacterSpreadItem();
        }

        static Vector4 TweenFrom(System.Type item, out TweenMode mode)
        {
            var m = (TweenMotion)MotionDefaults.Create(item, MotionKind.Tween, out _);
            mode = m.m_Params.m_Mode;
            return m.m_Params.m_From;
        }

        static Vector4 Amplitude(System.Type item, MotionKind kind)
        {
            FeedbackMotion m = MotionDefaults.Create(item, kind, out _);
            return m is OscillateMotion o ? o.m_Params.m_Amplitude : ((WiggleMotion)m).m_Params.m_Amplitude;
        }

        // ---- the inspector: a Pivot on the scales and the turn · a Spread's Seed under Scatter, its Alternate Ratio under
        // Alternate · no Direct Write on the seven · the Add menu's Tweens all From (their end the original) · Preset JSON
        // refuses a field the pattern hides, and the new fields go there and back

        [Test]
        public void TF41_TheInspectorDefaultsAndPresetJson()
        {
            foreach (TargetItem item in new TargetItem[] { new TMPCharacterScaleItem(), new TMPCharacterScaleXYItem(), new TMPCharacterRotationItem() })
                Assert.That(ItemRules.Visible(item, "m_Pivot"), Is.True, item.GetType().Name + " · Pivot");
            var spread = new TMPCharacterSpreadItem();
            Assert.That(ItemRules.Visible(spread, "m_Pattern"), Is.True, "the pattern");
            Assert.That(ItemRules.Visible(spread, "m_Seed"), Is.True, "Scatter — Seed");
            Assert.That(ItemRules.Visible(spread, "m_AlternateRatio"), Is.False, "Scatter — no Alternate Ratio");
            spread.m_Pattern = TMPSpreadPattern.Alternate;
            Assert.That(ItemRules.Visible(spread, "m_Seed"), Is.False, "Alternate — no Seed");
            Assert.That(ItemRules.Visible(spread, "m_AlternateRatio"), Is.True, "Alternate — Alternate Ratio");
            foreach (TargetItem item in Characters())
                Assert.That(ItemRules.Visible(item, "m_DirectWrite"), Is.False, item.GetType().Name + " · no Direct Write — one shared slot per text");

            Assert.That(TweenFrom(typeof(TMPCharacterScaleXYItem), out TweenMode xyMode), Is.EqualTo(Vector4.zero), "Scale XY pops in from 0");
            Assert.That(TweenFrom(typeof(TMPCharacterRotationItem), out TweenMode turnMode).x, Is.EqualTo(30f), "Rotation turns in from 30°");
            Assert.That(TweenFrom(typeof(TMPCharacterColorItem), out TweenMode tintMode), Is.EqualTo(new Vector4(1f, 0f, 0f, 1f)), "Color tints in from red");
            Vector4 gather = TweenFrom(typeof(TMPCharacterSpreadItem), out TweenMode spreadMode);
            Assert.That(new Vector2(gather.x, gather.y), Is.EqualTo(new Vector2(1f, 30f)), "Spread gathers from one character away, turned 30°");
            Assert.That(new[] { xyMode, turnMode, tintMode, spreadMode }, Is.All.EqualTo(TweenMode.From), "every Character Tween ends at the original");
            Assert.That(Amplitude(typeof(TMPCharacterRotationItem), MotionKind.Oscillate).x, Is.EqualTo(15f), "a rock of 15°");
            Assert.That(Amplitude(typeof(TMPCharacterRotationItem), MotionKind.Wiggle).x, Is.EqualTo(10f), "a tremble of 10°");
            Vector4 breath = Amplitude(typeof(TMPCharacterSpreadItem), MotionKind.Oscillate);
            Assert.That(new Vector2(breath.x, breath.y), Is.EqualTo(new Vector2(0.15f, 0f)), "a spread's breath, unturned");
            Assert.That(Amplitude(typeof(TMPCharacterScaleXYItem), MotionKind.Oscillate).x, Is.EqualTo(0.15f), "Scale XY pulses by 0.15");
            Assert.That(Amplitude(typeof(TMPCharacterScaleXYItem), MotionKind.Wiggle).x, Is.EqualTo(0.05f), "Scale XY jitters by 0.05");

            AssetDatabase.CreateFolder("Assets", "__TMPGlyphTests");
            const string hidden = "{\"Format\": 1, \"Items\": [{\"Feedback\": \"TMP/Character Spread/Tween\", \"Pattern\": \"Alternate\", \"Seed\": 3}]}";
            FeedbackPresetJsonResult refused = FeedbackPresetJson.Import(hidden, Dir + "/Refused.asset");
            Assert.That(refused.Succeeded, Is.False, "Seed under Alternate is refused");
            Assert.That(refused.ToString(), Does.Contain("Seed"), refused.ToString());

            const string json = "{\"Format\": 1, \"Items\": [{\"Feedback\": \"TMP/Character Spread/Tween\", \"Pattern\": \"Alternate\", \"Alternate Ratio\": 0.5},"
                + " {\"Feedback\": \"TMP/Character Scale XY/Oscillate\", \"Pivot\": [1, 0]}, {\"Feedback\": \"TMP/Character Rotation/Tween\", \"Pivot\": [0, 0]}]}";
            FeedbackPresetJsonResult r = FeedbackPresetJson.Import(json, Dir + "/Shapes.asset");
            Assert.That(r.Succeeded, Is.True, r.ToString());
            string written = FeedbackPresetJson.Export(r.Preset);
            Assert.That(written, Does.Not.Contain("\"Seed\":"), "a hidden field is not written — " + written);
            FeedbackPresetJsonResult back = FeedbackPresetJson.Import(written, Dir + "/Back.asset");
            Assert.That(back.Succeeded, Is.True, back.ToString());
            foreach (FeedbackPreset preset in new[] { r.Preset, back.Preset })
            {
                var s = (TMPCharacterSpreadItem)preset.m_Items[0];
                Assert.That(s.m_Pattern, Is.EqualTo(TMPSpreadPattern.Alternate));
                Assert.That(s.m_AlternateRatio, Is.EqualTo(0.5f));
                Assert.That(((TMPCharacterScaleXYItem)preset.m_Items[1]).m_Pivot, Is.EqualTo(new Vector2(1f, 0f)));
                Assert.That(((TMPCharacterRotationItem)preset.m_Items[2]).m_Pivot, Is.EqualTo(new Vector2(0f, 0f)));
            }
        }

        // ---- a Character Color's values draw in an HDR field (above 1, up to white) — another Color target's do not; a value
        // above 1 goes through Preset JSON and back

        [Test]
        public void TF47_TheTintsHdrField()
        {
            var go = new GameObject("host");
            m_Made.Add(go);
            var host = go.AddComponent<FeedbackPlayer>();
            host.m_Items.Add(new TMPCharacterColorItem { m_Motion = new TweenMotion { m_Params = TweenParams.Default } });
            host.m_Items.Add(new TMPCharacterColorItem { m_Motion = new OscillateMotion { m_Params = OscillateParams.Default } });
            host.m_Items.Add(new GraphicColorItem { m_Motion = new TweenMotion { m_Params = TweenParams.Default } });
            var so = new SerializedObject(host);
            for (int i = 0; i < 3; i++)
            {
                var body = new ItemBody();
                body.Build(so.FindProperty("m_Items").GetArrayElementAtIndex(i), "TF47." + i, host);
                List<ValueField> colors = body.Query<ValueField>().ToList().Where(f => f.ColorInput != null).ToList();
                Assert.That(colors, Is.Not.Empty, "item " + i + " draws a colour");
                foreach (ValueField f in colors)
                    Assert.That(f.ColorInput.hdr, Is.EqualTo(i < 2), "item " + i + " · HDR only on a Character Color");
            }

            AssetDatabase.CreateFolder("Assets", "__TMPGlyphTests");
            const string json = "{\"Format\": 1, \"Items\": [{\"Feedback\": \"TMP/Character Color/Tween\", \"Motion\": { \"To\": [2, 0.5, 0.25, 1] }}]}";
            FeedbackPresetJsonResult r = FeedbackPresetJson.Import(json, Dir + "/Tint.asset");
            Assert.That(r.Succeeded, Is.True, r.ToString());
            var tween = (TweenMotion)((TMPCharacterColorItem)r.Preset.m_Items[0]).m_Motion;
            Assert.That(tween.m_Params.m_To, Is.EqualTo(new Vector4(2f, 0.5f, 0.25f, 1f)), "above 1 in");
            FeedbackPresetJsonResult back = FeedbackPresetJson.Import(FeedbackPresetJson.Export(r.Preset), Dir + "/TintBack.asset");
            Assert.That(back.Succeeded, Is.True, back.ToString());
            Assert.That(((TweenMotion)((TMPCharacterColorItem)back.Preset.m_Items[0]).m_Motion).m_Params.m_To, Is.EqualTo(new Vector4(2f, 0.5f, 0.25f, 1f)), "and back");
        }
    }
}
