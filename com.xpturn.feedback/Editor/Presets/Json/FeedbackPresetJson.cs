using System.Collections.Generic;
using System.Text;
using xpTURN.Feedback.Editor;

namespace xpTURN.Feedback
{
    /// <summary>Makes a Feedback Preset from JSON and writes a preset as JSON, in the editor: each item is its Add menu path and the fields that differ from the Add menu's new item.</summary>
    public static class FeedbackPresetJson
    {
        /// <summary>Builds the items <paramref name="json"/> names and writes them to the preset at <paramref name="assetPath"/> — a new asset, or an existing preset's list and alias replaced in one undo step, its links kept; nothing is written when the result has an error.</summary>
        public static FeedbackPresetJsonResult Import(string json, string assetPath) => PresetJsonImport.Import(json, assetPath);

        /// <summary>The JSON of <paramref name="preset"/> that Import reads back to the same items; throws when the preset has missing item types, an empty slot, a UnityEvent with listeners, a Direct item target or a Direct target with an object.</summary>
        public static string Export(FeedbackPreset preset) => PresetJsonExport.Export(preset);
    }

    /// <summary>What an Import did: the preset written, or the errors that kept it from being written, with the warnings and the validator's findings.</summary>
    public sealed class FeedbackPresetJsonResult
    {
        readonly List<string> m_Errors;
        readonly List<string> m_Warnings;
        readonly List<FeedbackFinding> m_Findings;

        internal FeedbackPresetJsonResult(FeedbackPreset preset, PresetJsonReport report, IReadOnlyList<FeedbackFinding> findings)
        {
            m_Errors = new List<string>(report.Errors);
            m_Warnings = new List<string>(report.Warnings);
            m_Findings = findings != null ? new List<FeedbackFinding>(findings) : new List<FeedbackFinding>();
            Preset = m_Errors.Count == 0 ? preset : null;
        }

        /// <summary>True when the preset was written.</summary>
        public bool Succeeded => Preset != null;

        /// <summary>The preset written, or null when it was not.</summary>
        public FeedbackPreset Preset { get; }

        /// <summary>Each problem that kept the preset from being written, with where it is in the JSON — Items[2].Motion.Fade In and the line and column.</summary>
        public IReadOnlyList<string> Errors => m_Errors;

        /// <summary>What was written but may not play as meant — a feedback whose package is not installed, Infinite on a motion with no use for it.</summary>
        public IReadOnlyList<string> Warnings => m_Warnings;

        /// <summary>The validator's findings on the written preset.</summary>
        public IReadOnlyList<FeedbackFinding> Findings => m_Findings;

        /// <summary>One line for the result, then one line for each error, warning and finding.</summary>
        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append(Succeeded ? "Feedback Preset written: " + UnityEditor.AssetDatabase.GetAssetPath(Preset) + " — " + Preset.m_Items.Count + " items" : "Feedback Preset not written — " + m_Errors.Count + (m_Errors.Count == 1 ? " error" : " errors"));
            foreach (string e in m_Errors)
                sb.Append("\nerror ").Append(e);
            foreach (string w in m_Warnings)
                sb.Append("\nwarning ").Append(w);
            foreach (FeedbackFinding f in m_Findings)
                sb.Append('\n').Append(f.ToString());
            return sb.ToString();
        }
    }
}
