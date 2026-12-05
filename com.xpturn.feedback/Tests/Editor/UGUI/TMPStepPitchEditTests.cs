using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using xpTURN.Feedback.Editor;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Tests.Editor
{
    // a Spread's Step pattern, Pitch, Place Order and Pivot in the editor and on disk: the step's fields shown under Step,
    // the pivot under Scatter and Step, Place Order and Pitch always, two labels · Preset JSON's keys there and back, a hidden
    // one refused, the defaults left out · a Spread saved without them — a preset, a prefab and a prefab's instance in a
    // scene — reads the defaults and keeps what was saved
    public sealed class TMPStepPitchEditTests
    {
        const string Dir = "Assets/__TMPStepPitchTests";
        static readonly string[] Fields = { "m_StepMove", "m_StepTurn", "m_StepTurnLimit", "m_Pivot", "m_PlaceOrder", "m_Pitch" };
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

        static TMPCharacterSpreadItem Fan(float ratio) => new TMPCharacterSpreadItem
        {
            m_Pattern = TMPSpreadPattern.Step, m_AlternateRatio = ratio, m_StepMove = new Vector2(0.3f, 0.2f), m_StepTurn = 12f, m_StepTurnLimit = 5f,
            m_Pivot = new Vector2(1f, 0f), m_PlaceOrder = TMPCharacterOrder.Backward, m_Pitch = 0.5f, m_Motion = new TweenMotion { m_Params = TweenParams.Default },
        };

        static void Defaults(TMPCharacterSpreadItem s, string what)
        {
            Assert.That(s.m_StepMove, Is.EqualTo(new Vector2(0f, -0.1f)), what + " — Step Move");
            Assert.That((s.m_StepTurn, s.m_StepTurnLimit), Is.EqualTo((10f, 0f)), what + " — Step Turn · Step Turn Limit");
            Assert.That(s.m_Pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)), what + " — Pivot");
            Assert.That((s.m_PlaceOrder, s.m_Pitch), Is.EqualTo((TMPCharacterOrder.Forward, 0f)), what + " — Place Order · Pitch");
        }

        // ---- the step's fields under Step only, the pivot under Scatter and Step, Place Order and Pitch under every pattern ·
        // labels for the limit's 0 and the pitch's 0 · Preset JSON's "Pattern": "Step" and the six keys in and out — the
        // defaults left out — a Scatter's Step Move and an Alternate's Pivot refused, an Alternate's Place Order and Pitch taken

        [Test]
        public void TF92_TheInspectorAndPresetJson()
        {
            var spread = new TMPCharacterSpreadItem();
            Defaults(spread, "a new Spread");
            foreach (TMPSpreadPattern pattern in new[] { TMPSpreadPattern.Scatter, TMPSpreadPattern.Alternate, TMPSpreadPattern.Step })
            {
                spread.m_Pattern = pattern;
                foreach (string field in new[] { "m_StepMove", "m_StepTurn", "m_StepTurnLimit" })
                    Assert.That(ItemRules.Visible(spread, field), Is.EqualTo(pattern == TMPSpreadPattern.Step), $"{pattern} — {field}");
                Assert.That(ItemRules.Visible(spread, "m_Pivot"), Is.EqualTo(pattern != TMPSpreadPattern.Alternate), $"{pattern} — m_Pivot");
                Assert.That(ItemRules.Visible(spread, "m_PlaceOrder"), Is.True, $"{pattern} — m_PlaceOrder");
                Assert.That(ItemRules.Visible(spread, "m_Pitch"), Is.True, $"{pattern} — m_Pitch");
            }
            Assert.That(ItemRules.Label(spread, "m_StepTurnLimit"), Is.EqualTo("Step Turn Limit (0 = none)"));
            Assert.That(ItemRules.Label(spread, "m_Pitch"), Is.EqualTo("Pitch (0 = off)"));
            Assert.That(ItemRules.Label(new TMPCharacterRotationItem(), "m_Pivot"), Is.Null, "another item's pivot keeps its name");

            AssetDatabase.CreateFolder("Assets", "__TMPStepPitchTests");
            const string json = "{\"Format\": 1, \"Items\": [{\"Feedback\": \"TMP/Character Spread/Tween\", \"Pattern\": \"Step\", \"Step Move\": [0, -0.119], \"Step Turn\": 16,"
                + " \"Step Turn Limit\": 32, \"Pivot\": [1, 0], \"Place Order\": \"Backward\", \"Pitch\": 0.735},"
                + " {\"Feedback\": \"TMP/Character Spread/Tween\", \"Pattern\": \"Step\"},"
                + " {\"Feedback\": \"TMP/Character Spread/Tween\", \"Pattern\": \"Alternate\", \"Alternate Down Ratio\": 0, \"Alternate Ratio\": -0.105, \"Place Order\": \"Backward\", \"Pitch\": 0.644}]}";
            FeedbackPresetJsonResult r = FeedbackPresetJson.Import(json, Dir + "/Step.asset");
            Assert.That(r.Succeeded, Is.True, r.ToString());
            string written = FeedbackPresetJson.Export(r.Preset);
            Assert.That(Regex.Matches(written, "\"Pattern\": \"Step\"").Count, Is.EqualTo(2), written);
            foreach (string key in new[] { "Step Move", "Step Turn", "Step Turn Limit", "Pivot" })
                Assert.That(Regex.Matches(written, "\"" + key + "\"").Count, Is.EqualTo(1), $"{key} written for the first only — {written}");
            foreach (string key in new[] { "Place Order", "Pitch" })
                Assert.That(Regex.Matches(written, "\"" + key + "\"").Count, Is.EqualTo(2), $"{key} written for the first and the third — {written}");
            FeedbackPresetJsonResult back = FeedbackPresetJson.Import(written, Dir + "/Back.asset");
            Assert.That(back.Succeeded, Is.True, back.ToString());
            foreach (FeedbackPreset preset in new[] { r.Preset, back.Preset })
            {
                var first = (TMPCharacterSpreadItem)preset.m_Items[0];
                Assert.That(first.m_Pattern, Is.EqualTo(TMPSpreadPattern.Step));
                Assert.That(first.m_StepMove, Is.EqualTo(new Vector2(0f, -0.119f)));
                Assert.That((first.m_StepTurn, first.m_StepTurnLimit, first.m_Pitch), Is.EqualTo((16f, 32f, 0.735f)));
                Assert.That((first.m_Pivot, first.m_PlaceOrder), Is.EqualTo((new Vector2(1f, 0f), TMPCharacterOrder.Backward)));
                var second = (TMPCharacterSpreadItem)preset.m_Items[1];
                Assert.That(second.m_Pattern, Is.EqualTo(TMPSpreadPattern.Step));
                Defaults(second, "left out");
                var third = (TMPCharacterSpreadItem)preset.m_Items[2];
                Assert.That((third.m_Pattern, third.m_PlaceOrder, third.m_Pitch), Is.EqualTo((TMPSpreadPattern.Alternate, TMPCharacterOrder.Backward, 0.644f)));
            }

            foreach ((string pattern, string key, string value) in new[] { ("Scatter", "Step Move", "[0, -0.1]"), ("Alternate", "Pivot", "[1, 0]"), ("Alternate", "Step Turn", "16") })
            {
                string refusedJson = "{\"Format\": 1, \"Items\": [{\"Feedback\": \"TMP/Character Spread/Tween\", \"Pattern\": \"" + pattern + "\", \"" + key + "\": " + value + "}]}";
                FeedbackPresetJsonResult refused = FeedbackPresetJson.Import(refusedJson, Dir + "/Refused.asset");
                Assert.That(refused.Succeeded, Is.False, $"{key} under {pattern} is refused");
                Assert.That(refused.ToString(), Does.Contain(key), refused.ToString());
            }
        }

        // ---- a Spread saved without the six fields — a preset, a prefab and its instance in a scene (Alternate Ratio
        // overridden), written now with other values, those lines taken out of each file and read again: the defaults, the
        // rest as saved

        [Test]
        public void TF91_SavedSpreadsReadTheDefaults()
        {
            AssetDatabase.CreateFolder("Assets", "__TMPStepPitchTests");
            string presetPath = Dir + "/Saved.asset", prefabPath = Dir + "/Saved.prefab", scenePath = Dir + "/Saved.unity";
            var preset = ScriptableObject.CreateInstance<FeedbackPreset>();
            preset.m_Items.Add(Fan(0.3f));
            AssetDatabase.CreateAsset(preset, presetPath);
            var go = new GameObject("saved");
            m_Made.Add(go);
            go.AddComponent<FeedbackPlayer>().m_Items.Add(Fan(0.35f));
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Assert.That(prefab, Is.Not.Null);

            Scene active = SceneManager.GetActiveScene();
            File.WriteAllText(Path.GetFullPath(scenePath), "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n");
            AssetDatabase.ImportAsset(scenePath, ImportAssetOptions.ForceUpdate);
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var so = new SerializedObject(instance.GetComponent<FeedbackPlayer>());
                so.FindProperty("m_Items").GetArrayElementAtIndex(0).FindPropertyRelative("m_AlternateRatio").floatValue = 0.45f;
                so.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(EditorSceneManager.SaveScene(scene), Is.True);
                EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.SaveAssets();

                var line = new Regex("(?m)^[ \\t]*(" + string.Join("|", Fields) + "):[^\\n]*\\n");
                int taken = 0;
                foreach (string path in new[] { presetPath, prefabPath, scenePath })
                {
                    string yaml = File.ReadAllText(Path.GetFullPath(path));
                    int n = line.Matches(yaml).Count;
                    if (path != scenePath)
                        Assert.That(n, Is.EqualTo(Fields.Length), path + " saved each once");
                    taken += n;
                    File.WriteAllText(Path.GetFullPath(path), line.Replace(yaml, ""));
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }
                Assert.That(taken, Is.GreaterThanOrEqualTo(2 * Fields.Length), "the lines taken out");

                var readPreset = (TMPCharacterSpreadItem)AssetDatabase.LoadAssetAtPath<FeedbackPreset>(presetPath).m_Items[0];
                Assert.That((readPreset.m_Pattern, readPreset.m_AlternateRatio), Is.EqualTo((TMPSpreadPattern.Step, 0.3f)), "the preset");
                Defaults(readPreset, "the preset");
                var readPrefab = (TMPCharacterSpreadItem)AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<FeedbackPlayer>().m_Items[0];
                Assert.That(readPrefab.m_AlternateRatio, Is.EqualTo(0.35f), "the prefab");
                Defaults(readPrefab, "the prefab");
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                FeedbackPlayer read = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                    read ??= root.GetComponentInChildren<FeedbackPlayer>(true);
                Assert.That(read, Is.Not.Null);
                var readInstance = (TMPCharacterSpreadItem)read.m_Items[0];
                Assert.That(readInstance.m_AlternateRatio, Is.EqualTo(0.45f), "the instance — its override kept");
                Defaults(readInstance, "the instance");
            }
            finally
            {
                if (active.IsValid())
                    SceneManager.SetActiveScene(active);
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
