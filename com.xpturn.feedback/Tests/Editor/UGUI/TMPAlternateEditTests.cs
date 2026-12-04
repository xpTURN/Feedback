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
    // a Spread's Alternate Down Ratio in the editor and on disk: shown under Alternate with what below 0 means · Preset JSON's
    // key there and back, refused under Scatter, left out at its default · a Spread saved without it — a preset, a prefab and
    // a prefab's instance in a scene — reads −1 and keeps what was saved
    public sealed class TMPAlternateEditTests
    {
        const string Dir = "Assets/__TMPAlternateTests";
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

        static TMPCharacterSpreadItem Alternate(float ratio, float down) => new TMPCharacterSpreadItem
        {
            m_Pattern = TMPSpreadPattern.Alternate, m_AlternateRatio = ratio, m_AlternateDownRatio = down, m_Motion = new TweenMotion { m_Params = TweenParams.Default },
        };

        // ---- shown under Alternate only, labelled with what below 0 means · Preset JSON's "Alternate Down Ratio" in and out,
        // refused under Scatter (a hidden field) · a default Spread's JSON without it

        [Test]
        public void TF73_TheInspectorAndPresetJson()
        {
            var spread = new TMPCharacterSpreadItem();
            Assert.That(spread.m_AlternateDownRatio, Is.EqualTo(-1f), "a new Spread — Alternate Ratio's");
            Assert.That(ItemRules.Visible(spread, "m_AlternateDownRatio"), Is.False, "Scatter — hidden");
            spread.m_Pattern = TMPSpreadPattern.Alternate;
            Assert.That(ItemRules.Visible(spread, "m_AlternateDownRatio"), Is.True, "Alternate — shown");
            Assert.That(ItemRules.Label(spread, "m_AlternateDownRatio"), Is.EqualTo("Alternate Down Ratio (below 0 = Alternate Ratio)"));

            AssetDatabase.CreateFolder("Assets", "__TMPAlternateTests");
            const string scatter = "{\"Format\": 1, \"Items\": [{\"Feedback\": \"TMP/Character Spread/Tween\", \"Pattern\": \"Scatter\", \"Alternate Down Ratio\": 1}]}";
            FeedbackPresetJsonResult refused = FeedbackPresetJson.Import(scatter, Dir + "/Refused.asset");
            Assert.That(refused.Succeeded, Is.False, "Alternate Down Ratio under Scatter is refused");
            Assert.That(refused.ToString(), Does.Contain("Alternate Down Ratio"), refused.ToString());

            const string json = "{\"Format\": 1, \"Items\": [{\"Feedback\": \"TMP/Character Spread/Tween\", \"Pattern\": \"Alternate\", \"Alternate Ratio\": 0.4, \"Alternate Down Ratio\": 1},"
                + " {\"Feedback\": \"TMP/Character Spread/Tween\", \"Pattern\": \"Alternate\"}]}";
            FeedbackPresetJsonResult r = FeedbackPresetJson.Import(json, Dir + "/Down.asset");
            Assert.That(r.Succeeded, Is.True, r.ToString());
            string written = FeedbackPresetJson.Export(r.Preset);
            Assert.That(Regex.Matches(written, "\"Alternate Down Ratio\"").Count, Is.EqualTo(1), "written for the first only — " + written);
            FeedbackPresetJsonResult back = FeedbackPresetJson.Import(written, Dir + "/Back.asset");
            Assert.That(back.Succeeded, Is.True, back.ToString());
            foreach (FeedbackPreset preset in new[] { r.Preset, back.Preset })
            {
                var first = (TMPCharacterSpreadItem)preset.m_Items[0];
                var second = (TMPCharacterSpreadItem)preset.m_Items[1];
                Assert.That((first.m_AlternateRatio, first.m_AlternateDownRatio), Is.EqualTo((0.4f, 1f)));
                Assert.That(second.m_AlternateDownRatio, Is.EqualTo(-1f), "left out — the default");
            }
        }

        // ---- a Spread saved without the field — a preset, a prefab and its instance in a scene (Alternate Ratio overridden),
        // written now with another down ratio, that line taken out of each file and read again: −1, the rest as saved

        [Test]
        public void TF72_SavedSpreadsReadTheDefault()
        {
            AssetDatabase.CreateFolder("Assets", "__TMPAlternateTests");
            string presetPath = Dir + "/Saved.asset", prefabPath = Dir + "/Saved.prefab", scenePath = Dir + "/Saved.unity";
            var preset = ScriptableObject.CreateInstance<FeedbackPreset>();
            preset.m_Items.Add(Alternate(0.3f, 0.7f));
            AssetDatabase.CreateAsset(preset, presetPath);
            var go = new GameObject("saved");
            m_Made.Add(go);
            go.AddComponent<FeedbackPlayer>().m_Items.Add(Alternate(0.35f, 0.7f));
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

                var line = new Regex("(?m)^[ \\t]*m_AlternateDownRatio:[^\\n]*\\n");
                int taken = 0;
                foreach (string path in new[] { presetPath, prefabPath, scenePath })
                {
                    string yaml = File.ReadAllText(Path.GetFullPath(path));
                    int n = line.Matches(yaml).Count;
                    if (path != scenePath)
                        Assert.That(n, Is.EqualTo(1), path + " saved it once");
                    taken += n;
                    File.WriteAllText(Path.GetFullPath(path), line.Replace(yaml, ""));
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }
                Assert.That(taken, Is.GreaterThanOrEqualTo(2), "the lines taken out");

                var readPreset = (TMPCharacterSpreadItem)AssetDatabase.LoadAssetAtPath<FeedbackPreset>(presetPath).m_Items[0];
                Assert.That((readPreset.m_AlternateRatio, readPreset.m_AlternateDownRatio), Is.EqualTo((0.3f, -1f)), "the preset");
                var readPrefab = (TMPCharacterSpreadItem)AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<FeedbackPlayer>().m_Items[0];
                Assert.That((readPrefab.m_AlternateRatio, readPrefab.m_AlternateDownRatio), Is.EqualTo((0.35f, -1f)), "the prefab");
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                FeedbackPlayer read = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                    read ??= root.GetComponentInChildren<FeedbackPlayer>(true);
                Assert.That(read, Is.Not.Null);
                var readInstance = (TMPCharacterSpreadItem)read.m_Items[0];
                Assert.That((readInstance.m_AlternateRatio, readInstance.m_AlternateDownRatio), Is.EqualTo((0.45f, -1f)), "the instance — its override kept");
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
