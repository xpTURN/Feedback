using System.Collections.Generic;
using xpTURN.Feedback.Editor;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback
{
    /// <summary>Runs the validator's checks on a preset or a component, in the editor — the findings the Feedback Validator window lists for it.</summary>
    public static class FeedbackValidation
    {
        /// <summary>The findings on <paramref name="target"/> — a Feedback Preset, or a component such as a Feedback Player; none for another object.</summary>
        public static IReadOnlyList<FeedbackFinding> Validate(Object target)
        {
            var findings = new List<FeedbackFinding>();
            if (target == null)
                return findings;
            foreach (RuleResult r in FeedbackValidator.Run(target))
                findings.Add(From(r));
            return findings;
        }

        internal static FeedbackFinding From(RuleResult r)
        {
            string path = "";
            if (r.Item >= 0)
            {
                IReadOnlyList<FeedbackItem> items = r.List != null ? r.List.m_Items
                    : r.Host is FeedbackPreset preset ? preset.m_Items
                    : r.Host is FeedbackPlayer player ? player.Items
                    : r.Host is MotionDriver driver ? new FeedbackItem[] { driver.m_Item }
                    : null;
                if (items != null && r.Item < items.Count && items[r.Item] != null && PresetJsonKeys.Leaf(items[r.Item], out CatalogLeaf leaf))
                    path = PresetJsonKeys.PathOf(leaf);
            }
            var severity = r.Severity == RuleSeverity.Error ? FeedbackFindingSeverity.Error : r.Severity == RuleSeverity.Warning ? FeedbackFindingSeverity.Warning : FeedbackFindingSeverity.Info;
            return new FeedbackFinding(r.Id, severity, r.Item, path, r.List, r.Message);
        }
    }

    /// <summary>How much a finding matters.</summary>
    public enum FeedbackFindingSeverity
    {
        /// <summary>Worth knowing; the feedback plays.</summary>
        Info = 0,
        /// <summary>The feedback may not play as meant.</summary>
        Warning = 1,
        /// <summary>The feedback does not play as it is.</summary>
        Error = 2,
    }

    /// <summary>One finding of the validator: the rule, how much it matters, the item it is on and what it says.</summary>
    public sealed class FeedbackFinding
    {
        internal FeedbackFinding(string ruleId, FeedbackFindingSeverity severity, int item, string feedback, FeedbackPreset variant, string message)
        {
            RuleId = ruleId ?? "";
            Severity = severity;
            Item = item;
            Feedback = feedback ?? "";
            Variant = variant;
            Message = message ?? "";
        }

        /// <summary>The rule's id, such as FB-C04 — the Feedback Validator window and the documentation list the rules by it.</summary>
        public string RuleId { get; }

        /// <summary>How much the finding matters.</summary>
        public FeedbackFindingSeverity Severity { get; }

        /// <summary>The item's place in its list, from 0 — the same as Items[n] in the preset's JSON, and 0 for a Motion Driver's item; -1 when the finding is on no item.</summary>
        public int Item { get; }

        /// <summary>The item's Add menu path, such as Transform/Scale/Punch; empty when the finding is on no item, or the item is not in the Add menu.</summary>
        public string Feedback { get; }

        /// <summary>The Variant whose list holds the item, or null for the player's own list or the preset's.</summary>
        public FeedbackPreset Variant { get; }

        /// <summary>What the finding says.</summary>
        public string Message { get; }

        /// <summary>The finding on one line: the rule, the item and what it says.</summary>
        public override string ToString()
            => Severity.ToString().ToLowerInvariant() + " [" + RuleId + "]" + (Item >= 0 ? " Items[" + Item + "]" + (Feedback.Length > 0 ? " (" + Feedback + ")" : "") : "")
               + (Variant != null ? " (variant " + Variant.name + ")" : "") + ": " + Message;
    }
}
