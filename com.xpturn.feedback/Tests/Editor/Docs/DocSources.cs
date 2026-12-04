using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using xpTURN.Feedback.Editor;

namespace xpTURN.Feedback.Tests.Editor.Docs
{
    // what each region kind is made from — snippet: (compiled test sources) · count: · card: (a sample card's README) ·
    // reference: (the [FeedbackTarget] types — static metadata only) · api: (a public type's members, described by its ///
    // comments) · rules: (the validator's rules) · motions: (the motions — their evaluators and the targets taking them) ·
    // samples: (the sample catalogs, the cards' READMEs and the samples' assemblies) · presets: (the package's presets and
    // their items) · params: (a motion's saved parameters) · eases: (the ease types) · json-keys: (a preset JSON's keys —
    // common: every item's, by the base that has them · feedbacks: each feedback's own). A kind not in the table throws; every
    // kind in the table is used by some document. A table's hand-written last cell is kept by the row's first cell
    internal static class DocSources
    {
        internal static readonly Dictionary<string, Func<string, string, string>> Kinds = new Dictionary<string, Func<string, string, string>>
        {
            { "snippet", (arg, body) => Snippet(arg) },
            { "count", (arg, body) => Count(arg) },
            { "card", (arg, body) => Card(arg) },
            { "reference", (arg, body) => Reference(arg, body) },
            { "api", (arg, body) => Api(arg) },
            { "rules", (arg, body) => Rules(body) },
            { "motions", (arg, body) => Motions(body) },
            { "samples", (arg, body) => Samples(body) },
            { "presets", (arg, body) => Presets(body) },
            { "params", (arg, body) => Params(arg, body) },
            { "eases", (arg, body) => Eases(body) },
            { "json-keys", (arg, body) => JsonKeys(arg) },
        };

        internal static string Produce(string key, string body)
        {
            int colon = key.IndexOf(':');
            string kind = colon < 0 ? key : key.Substring(0, colon);
            string arg = colon < 0 ? "" : key.Substring(colon + 1);
            return Kinds.TryGetValue(kind, out Func<string, string, string> make) ? make(arg, body) : throw new InvalidOperationException("unknown region kind '" + kind + "' (" + key + ")");
        }

        // ---- snippets: // doc: <name> … // end in any .cs under Tests/
        static readonly Regex SnippetRegion = new Regex(@"^[ \t]*// doc: (?<name>\S+)[ \t]*\n(?<code>.*?)^[ \t]*// end[ \t]*$", RegexOptions.Singleline | RegexOptions.Multiline);

        // name → (file, code) · the names found twice
        internal static (Dictionary<string, (string file, string code)> all, List<string> twice) Snippets()
        {
            var all = new Dictionary<string, (string, string)>();
            var twice = new List<string>();
            foreach (string file in Directory.GetFiles(Path.Combine(DocRegions.PackageRoot, "Tests"), "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                foreach (Match m in SnippetRegion.Matches(File.ReadAllText(file).Replace("\r\n", "\n")))
                {
                    string name = m.Groups["name"].Value;
                    if (all.ContainsKey(name))
                        twice.Add($"{name} ({Path.GetFileName(all[name].Item1)} · {Path.GetFileName(file)})");
                    else
                        all[name] = (file, Dedent(m.Groups["code"].Value));
                }
            }
            return (all, twice);
        }

        static string Dedent(string code)
        {
            string[] lines = code.TrimEnd('\n').Split('\n');
            int indent = lines.Where(l => l.Trim().Length > 0).Select(l => l.Length - l.TrimStart(' ').Length).DefaultIfEmpty(0).Min();
            return string.Join("\n", lines.Select(l => l.Length >= indent ? l.Substring(indent) : l.TrimStart(' '))) + "\n";
        }

        static string Snippet(string name)
            => Snippets().all.TryGetValue(name, out var s) ? "```csharp\n" + s.code + "```\n" : throw new InvalidOperationException("no snippet '" + name + "'");

        // ---- counts
        internal static List<Type> FeedbackTypes()
            => TypeCache.GetTypesWithAttribute<FeedbackTargetAttribute>().Where(t => !t.IsAbstract && typeof(FeedbackItem).IsAssignableFrom(t)).ToList();

        static string Count(string name)
        {
            switch (name)
            {
                case "feedbacks": return FeedbackTypes().Count.ToString();
                case "targets": return FeedbackTypes().Count(t => typeof(TargetItem).IsAssignableFrom(t)).ToString();
                case "motions": return Enum.GetValues(typeof(MotionKind)).Length.ToString();
                case "combinations":
                    return FeedbackTypes().Where(t => typeof(TargetItem).IsAssignableFrom(t))
                        .Sum(t => Enum.GetValues(typeof(MotionKind)).Cast<MotionKind>().Count(((TargetItem)Activator.CreateInstance(t)).Traits.Supports)).ToString();
                case "leaves": return FeedbackCatalog.All.Count(l => !l.Custom).ToString();
                case "presets": return AssetDatabase.FindAssets("t:FeedbackPreset", new[] { "Packages/com.xpturn.feedback/Presets" }).Length.ToString();
                case "bundles": return Regex.Matches(File.ReadAllText(Path.Combine(DocRegions.PackageRoot, "package.json")), "\"path\": \"Samples~/").Count.ToString();
                default: throw new InvalidOperationException("no count '" + name + "'");
            }
        }

        // ---- a sample card's README section: card:<path from the package root>#<section>
        static string Card(string arg)
        {
            int hash = arg.IndexOf('#');
            if (hash < 0)
                throw new InvalidOperationException("card region without a section: " + arg);
            string file = Path.Combine(DocRegions.PackageRoot, arg.Substring(0, hash));
            if (!File.Exists(file))
                throw new InvalidOperationException("no card README " + arg.Substring(0, hash));
            Match m = Regex.Match(File.ReadAllText(file).Replace("\r\n", "\n"), "^## " + Regex.Escape(arg.Substring(hash + 1)) + "\n\n(?<s>.*?)\n\n## ", RegexOptions.Singleline | RegexOptions.Multiline);
            return m.Success ? m.Groups["s"].Value + "\n" : throw new InvalidOperationException("no section " + arg);
        }

        // ---- the package's player assemblies (not the tests', not the samples') — CompilationPipeline + Assembly.Load
        internal static IEnumerable<Assembly> RuntimeAssemblies()
            => UnityEditor.Compilation.CompilationPipeline.GetAssemblies(UnityEditor.Compilation.AssembliesType.PlayerWithoutTestAssemblies)
                .Select(a => a.name)
                .Where(n => n.StartsWith("xpTURN.Feedback", StringComparison.Ordinal) && !n.Contains(".Samples"))
                .OrderBy(n => n, StringComparer.Ordinal)
                .Select(Assembly.Load);

        // the package's editor assemblies (not the tests') — the scripting API's editor types
        internal static IEnumerable<Assembly> EditorAssemblies()
            => UnityEditor.Compilation.CompilationPipeline.GetAssemblies(UnityEditor.Compilation.AssembliesType.Editor)
                .Select(a => a.name)
                .Where(n => n.StartsWith("xpTURN.Feedback.Editor", StringComparison.Ordinal))
                .OrderBy(n => n, StringComparer.Ordinal)
                .Select(Assembly.Load);

        // the assemblies whose public types are the scripting API
        internal static IEnumerable<Assembly> ApiAssemblies() => RuntimeAssemblies().Concat(EditorAssemblies());

        // ---- tables whose last cell is written by hand: the cell is kept by the row's first cell — by a link's text when the
        // first cell is a link
        internal static Dictionary<string, string> Descriptions(string body)
        {
            var kept = new Dictionary<string, string>();
            foreach (string line in body.Split('\n'))
            {
                if (!line.StartsWith("| ", StringComparison.Ordinal) || line.StartsWith("|---", StringComparison.Ordinal))
                    continue;
                string[] cells = Cells(line);
                string key = cells.Length > 0 ? LinkText.Replace(cells[0], "${text}") : "";
                if (cells.Length >= 2 && !kept.ContainsKey(key))
                    kept[key] = cells[cells.Length - 1];
            }
            return kept;
        }

        static readonly Regex LinkText = new Regex(@"^\[(?<text>[^\]]*)\]\([^)\s]*\)$");

        internal static string[] Cells(string line)
            => Regex.Split(line.Trim().Trim('|'), @"(?<!\\)\|").Select(c => c.Trim()).ToArray();

        static string Table(string[] header, IEnumerable<string[]> rows)
        {
            var sb = new StringBuilder();
            sb.Append("| ").Append(string.Join(" | ", header)).Append(" |\n|").Append(string.Concat(header.Select(_ => "---|"))).Append('\n');
            foreach (string[] row in rows)
                sb.Append("| ").Append(string.Join(" | ", row)).Append(" |\n");
            return sb.ToString();
        }

        // ---- the feedback reference: reference:<the path's first segment>
        static FeedbackTargetAttribute Attr(Type t) => (FeedbackTargetAttribute)Attribute.GetCustomAttribute(t, typeof(FeedbackTargetAttribute), false);

        internal static List<string> Groups() => FeedbackTypes().Select(t => Attr(t).Path.Split('/')[0]).Distinct().OrderBy(g => g, StringComparer.Ordinal).ToList();

        // the implementing assembly → the name the README's Requirements table gives its package
        internal static readonly Dictionary<string, string> Packages = new Dictionary<string, string>
        {
            { "xpTURN.Feedback.URP", "Universal RP" },
            { "xpTURN.Feedback.UGUI", "uGUI" },
            { "xpTURN.Feedback.Cinemachine", "Cinemachine" },
            { "xpTURN.Feedback.InputSystem", "Input System" },
            { "xpTURN.Feedback.Animation", "Animation module" },
            { "xpTURN.Feedback.Particles", "Particle System module" },
            { "xpTURN.Feedback.Physics", "Physics module" },
            { "xpTURN.Feedback.Physics2D", "Physics 2D module" },
            { "xpTURN.Feedback.Video", "Video module" },
            { "xpTURN.Feedback.Audio", "Audio module" },
            { "xpTURN.Feedback.Timeline", "Timeline" },
        };

        static string Reference(string group, string body)
        {
            Dictionary<string, string> kept = Descriptions(body);
            var rows = new List<string[]>();
            foreach (Type t in FeedbackTypes().Where(t => Attr(t).Path.Split('/')[0] == group).OrderBy(t => Attr(t).Path, StringComparer.Ordinal))
            {
                FeedbackTargetAttribute a = Attr(t);
                bool target = typeof(TargetItem).IsAssignableFrom(t);
                TargetTraits traits = target ? ((TargetItem)Activator.CreateInstance(t)).Traits : null;
                string motions = target ? string.Join(" · ", Enum.GetValues(typeof(MotionKind)).Cast<MotionKind>().Where(traits.Supports)) : "—";
                string category = "—";
                if (typeof(EffectItem).IsAssignableFrom(t))
                {
                    FeedbackCategory c = ((EffectItem)Activator.CreateInstance(t)).DeclaredCategory;
                    category = c == FeedbackCategory.None ? "—" : c.ToString();
                }
                string needs = a.Implementation.Length == 0 ? "—" : Packages.TryGetValue(a.Implementation, out string n) ? n : throw new InvalidOperationException("no package name for " + a.Implementation);
                string key = "`" + a.Path + "`";
                kept.TryGetValue(key, out string description);
                rows.Add(new[] { key, motions, target ? traits.ValueKind.ToString() : "—", category, a.Preview == PreviewGrade.DisplayOnly ? "Display only" : a.Preview.ToString(), needs, description ?? "" });
            }
            if (rows.Count == 0)
                throw new InvalidOperationException("no feedback in group " + group);
            return Table(new[] { "Feedback", "Motions", "Value", "Category", "Preview", "Needs", "Description" }, rows);
        }

        // ---- the validation rules: rules:<anything> — one row per id letter
        static string Rules(string body)
        {
            Dictionary<string, string> kept = Descriptions(body);
            var rows = new List<string[]>();
            foreach (IGrouping<char, FeedbackRule> g in FeedbackValidator.Rules.Where(r => r.GetType().Assembly == typeof(FeedbackRule).Assembly).GroupBy(r => r.Id[3]).OrderBy(g => g.Key))
            {
                List<int> numbers = g.Select(r => int.Parse(r.Id.Substring(4))).OrderBy(n => n).ToList();
                List<int> gaps = Enumerable.Range(numbers[0], numbers[numbers.Count - 1] - numbers[0] + 1).Except(numbers).ToList();
                string key = $"`FB-{g.Key}{numbers[0]:00}`" + (numbers.Count > 1 ? $" – `FB-{g.Key}{numbers[numbers.Count - 1]:00}`" : "") + (gaps.Count > 0 ? " (no " + string.Join(", ", gaps.Select(n => $"{g.Key}{n:00}")) + ")" : "");
                string severity = string.Join(" · ", new[] { RuleSeverity.Error, RuleSeverity.Warning, RuleSeverity.Info }.Select(s => (s, n: g.Count(r => r.Severity == s))).Where(x => x.n > 0).Select(x => x.s + " " + x.n));
                string scope = string.Join(" · ", g.Select(r => r.Scope == RuleScope.Project ? "the project" : "objects").Distinct().OrderBy(x => x, StringComparer.Ordinal));
                kept.TryGetValue(key, out string description);
                rows.Add(new[] { key, severity, scope, description ?? "" });
            }
            return Table(new[] { "Rules", "Severity", "Checks", "Description" }, rows);
        }

        // ---- the motions: motions:<anything> — one row per motion: timed or instant, its writes, the targets taking it. The
        // name links to the motion's section in the motion reference
        internal const string MotionReference = "Motions.md";

        internal static Dictionary<MotionKind, FeedbackMotion> MotionData()
            => typeof(FeedbackMotion).Assembly.GetTypes()
                .Where(t => !t.IsAbstract && typeof(FeedbackMotion).IsAssignableFrom(t))
                .Select(t => (FeedbackMotion)Activator.CreateInstance(t)).ToDictionary(m => m.Kind);

        static string Motions(string body)
        {
            Dictionary<string, string> kept = Descriptions(body);
            Dictionary<MotionKind, FeedbackMotion> data = MotionData();
            List<TargetTraits> targets = FeedbackTypes().Where(t => typeof(TargetItem).IsAssignableFrom(t)).Select(t => ((TargetItem)Activator.CreateInstance(t)).Traits).ToList();
            var rows = new List<string[]>();
            foreach (MotionKind kind in Enum.GetValues(typeof(MotionKind)))
            {
                MotionEvaluator e = data.TryGetValue(kind, out FeedbackMotion m) ? MotionEvaluators.Create(m, 1) : throw new InvalidOperationException("no motion data for " + kind);
                string key = "`" + kind + "`";
                kept.TryGetValue(key, out string description);
                rows.Add(new[] { "[" + key + "](" + MotionReference + "#" + kind.ToString().ToLowerInvariant() + ")", e.IsInstant ? "Instant" : "Timed", Writes(m, e.Write), targets.Count(t => t.Supports(kind)).ToString(), description ?? "" });
            }
            return Table(new[] { "Motion", "Kind", "Writes", "Targets", "Description" }, rows);
        }

        // ---- a motion's parameters: params:<motion> — one row per saved field of its parameters, in the inspector's order:
        // the name the inspector shows, the values the field takes, a new motion's value (a Vector4 is the Add menu's, set
        // per target — but a per-component one's numbers are the motion's)
        static string Params(string arg, string body)
        {
            Dictionary<string, string> kept = Descriptions(body);
            if (!Enum.GetNames(typeof(MotionKind)).Contains(arg))
                throw new InvalidOperationException("no motion '" + arg + "'");
            FeedbackMotion m = MotionData()[(MotionKind)Enum.Parse(typeof(MotionKind), arg)];
            FieldInfo pf = m.GetType().GetField("m_Params", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) ?? throw new InvalidOperationException("no parameters on " + m.GetType().Name);
            object p = pf.GetValue(m);
            var rows = new List<string[]>();
            foreach (FieldInfo f in ParamFields(pf.FieldType))
            {
                string key = ObjectNames.NicifyVariableName(f.Name);
                kept.TryGetValue(key, out string description);
                rows.Add(new[] { key, ParamValues(f), ParamDefault(f, f.GetValue(p)), description ?? "" });
            }
            if (rows.Count == 0)
                throw new InvalidOperationException("no saved parameters on " + pf.FieldType.Name);
            return Table(new[] { "Parameter", "Values", "Default", "Description" }, rows);
        }

        // the saved fields the inspector draws, in their declared order
        internal static List<FieldInfo> ParamFields(Type parameters)
            => parameters.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .Where(f => (f.IsPublic && !f.IsNotSerialized) || f.GetCustomAttribute<SerializeField>() != null)
                .Where(f => f.GetCustomAttribute<HideInInspector>() == null)
                .OrderBy(f => f.MetadataToken).ToList();

        static string Number(float v) => v.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);

        static string ParamValues(FieldInfo f)
        {
            Type t = f.FieldType;
            if (ItemRules.PerComponent(f.Name))
                return (f.GetCustomAttribute<MinAttribute>() is MinAttribute least ? "≥ " + Number(least.min) : "a number") + " per component";
            if (f.GetCustomAttribute<UnityEngine.RangeAttribute>() is UnityEngine.RangeAttribute range)
                return Number(range.min) + " – " + Number(range.max);
            if (f.GetCustomAttribute<MinAttribute>() is MinAttribute min)
                return "≥ " + Number(min.min);
            if (t.IsEnum)
                return string.Join(" · ", Enum.GetNames(t).Select(ObjectNames.NicifyVariableName));
            if (t == typeof(Vector4))
                return "the target's value";
            if (t == typeof(Ease))
                return "an ease";
            if (t == typeof(AnimationCurve))
                return "a curve";
            if (t == typeof(Gradient))
                return "a gradient";
            if (t == typeof(bool))
                return "on · off";
            throw new InvalidOperationException("no values for " + f.DeclaringType.Name + "." + f.Name + " (" + t.Name + ") — give it a Range or a Min");
        }

        static string ParamDefault(FieldInfo f, object v)
        {
            switch (v)
            {
                case Vector4 each when ItemRules.PerComponent(f.Name):
                    if (each.x == each.y && each.y == each.z && each.z == each.w)
                        return Number(each.x) + " each";
                    throw new InvalidOperationException("no words for the default of " + f.DeclaringType.Name + "." + f.Name);
                case Vector4 _:
                    return "per target";
                case bool b:
                    return b ? "on" : "off";
                case Enum e:
                    return ObjectNames.NicifyVariableName(e.ToString());
                case Ease ease:
                    return ease.m_Type.ToString();
                case AnimationCurve c:
                    return string.Join(" → ", c.keys.Select(k => Number(k.value)));
                case Gradient g:
                    if (g.colorKeys.All(k => k.color == Color.white) && g.alphaKeys.All(k => k.alpha == 1f))
                        return "white";
                    throw new InvalidOperationException("no words for the default gradient of " + f.DeclaringType.Name + "." + f.Name);
                case float x:
                    return Number(x);
                case int i:
                    return i.ToString(System.Globalization.CultureInfo.InvariantCulture);
                default:
                    throw new InvalidOperationException("no default for " + f.DeclaringType.Name + "." + f.Name);
            }
        }

        // ---- the eases: eases:<anything> — one row per family (its In · Out · In Out types, by the In type's name) and one
        // per other type, in value order: the names the ease field shows and the parameters a new ease of the type takes
        static string Eases(string body)
        {
            Dictionary<string, string> kept = Descriptions(body);
            List<EaseType> all = Enum.GetValues(typeof(EaseType)).Cast<EaseType>().OrderBy(t => (int)t).ToList();
            var rows = new List<string[]>();
            for (int i = 0; i < all.Count; i++)
            {
                string name = all[i].ToString();
                string family = name.EndsWith("In", StringComparison.Ordinal) ? name.Substring(0, name.Length - 2) : null;
                bool three = family != null && i + 2 < all.Count && all[i + 1].ToString() == family + "Out" && all[i + 2].ToString() == family + "InOut";
                string key = three ? family : name;
                string types = three ? "`" + name + "` · `" + family + "Out` · `" + family + "InOut`" : "`" + name + "`";
                kept.TryGetValue(key, out string description);
                rows.Add(new[] { key, types, EaseParameters(all[i]), description ?? "" });
                if (three)
                    i += 2;
            }
            return Table(new[] { "Ease", "Types", "Parameters", "Description" }, rows);
        }

        // the ease field's names for P1 · P2 (EaseField) with a new ease's values
        static string EaseParameters(EaseType type)
        {
            if (type == EaseType.Custom)
                return "Curve";
            if (type == EaseType.Steps)
                return "Steps " + Number(Ease.Of(type).m_P1);
            if (!EaseField.Parametric(type))
                return "—";
            Ease e = Ease.Of(type);
            return type >= EaseType.ElasticIn && type <= EaseType.ElasticInOut ? "Amplitude " + Number(e.m_P1) + " · Period " + Number(e.m_P2) : "Overshoot " + Number(e.m_P1);
        }

        // the default write, then each other write a value of one of the parameters' enum fields gives: "Offset · Persist (Mode: Move To)"
        static string Writes(FeedbackMotion m, MotionWrite first)
        {
            var writes = new List<string> { first.ToString() };
            FieldInfo pf = m.GetType().GetField("m_Params", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (pf == null)
                return first.ToString();
            foreach (FieldInfo ef in pf.FieldType.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Where(f => f.FieldType.IsEnum))
            {
                foreach (object v in Enum.GetValues(ef.FieldType))
                {
                    object p = pf.GetValue(m);
                    ef.SetValue(p, v);
                    var copy = (FeedbackMotion)Activator.CreateInstance(m.GetType());
                    pf.SetValue(copy, p);
                    MotionWrite w = MotionEvaluators.Create(copy, 1).Write;
                    if (w != first)
                        writes.Add(w + " (" + ObjectNames.NicifyVariableName(ef.Name) + ": " + ObjectNames.NicifyVariableName(v.ToString()) + ")");
                }
            }
            return string.Join(" · ", writes.Distinct());
        }

        // ---- the samples: samples:<anything> — one row per card in the catalogs' order (as the hub lists them): its README's
        // title, its bundle, and the packages its assembly needs beyond the ones every sample needs (named as the reference
        // names them)
        static string Samples(string body)
        {
            Dictionary<string, string> kept = Descriptions(body);
            string samples = Path.Combine(DocRegions.PackageRoot, "Samples~");
            var assetOf = new Dictionary<string, string>();
            foreach (string meta in Directory.GetFiles(samples, "*.asset.meta", SearchOption.AllDirectories))
                assetOf[Regex.Match(File.ReadAllText(meta), @"guid: (?<g>[0-9a-f]{32})").Groups["g"].Value] = meta.Substring(0, meta.Length - 5);
            var named = new Dictionary<string, string>();
            foreach (string a in Directory.GetFiles(Path.Combine(DocRegions.PackageRoot, "Runtime"), "*.asmdef", SearchOption.AllDirectories))
            {
                Asmdef d = JsonUtility.FromJson<Asmdef>(File.ReadAllText(a));
                foreach (VersionDefine v in d.versionDefines ?? new VersionDefine[0])
                    if (Packages.TryGetValue(d.name, out string n))
                        named[v.name] = n;
            }
            var needs = new Dictionary<string, List<string>>();
            foreach (string a in Directory.GetFiles(samples, "*.asmdef", SearchOption.AllDirectories))
            {
                Asmdef d = JsonUtility.FromJson<Asmdef>(File.ReadAllText(a));
                needs[Path.GetDirectoryName(a)] = (d.versionDefines ?? new VersionDefine[0]).Where(v => (d.defineConstraints ?? new string[0]).Contains(v.define)).Select(v => v.name).ToList();
            }
            List<string> common = needs.Values.Aggregate((x, y) => x.Intersect(y).ToList());
            var rows = new List<string[]>();
            var titles = new HashSet<string>();
            foreach (string catalog in Directory.GetFiles(samples, "*Catalog.asset", SearchOption.AllDirectories).OrderBy(c => int.Parse(Regex.Match(File.ReadAllText(c), @"\n  Order: (?<o>-?\d+)").Groups["o"].Value)))
            {
                string text = File.ReadAllText(catalog);
                string bundle = Regex.Match(text, @"\n  Bundle: (?<b>[^\r\n]+)").Groups["b"].Value;
                foreach (Match card in Regex.Matches(text.Substring(text.IndexOf("\n  Cards:", StringComparison.Ordinal)), @"guid: (?<g>[0-9a-f]{32}), type: 2"))
                {
                    string asset = assetOf.TryGetValue(card.Groups["g"].Value, out string f) ? f : throw new InvalidOperationException("a card the catalog " + bundle + " names is not in Samples~");
                    string dir = Path.GetDirectoryName(asset);
                    string readme = Path.Combine(dir, "README.md");
                    string title = File.Exists(readme) ? Regex.Match(File.ReadAllText(readme), @"\A# (?<t>[^\r\n]+)").Groups["t"].Value : throw new InvalidOperationException("no README next to " + asset);
                    if (!titles.Add(title))
                        throw new InvalidOperationException("two samples named " + title);
                    string owner = dir;
                    while (!needs.ContainsKey(owner) && owner.Length > samples.Length)
                        owner = Path.GetDirectoryName(owner);
                    List<string> own = needs.TryGetValue(owner, out List<string> l) ? l.Except(common).ToList() : throw new InvalidOperationException("no assembly above " + asset);
                    string also = own.Count == 0 ? "—" : string.Join(" · ", own.Select(p => named.TryGetValue(p, out string n) ? n : throw new InvalidOperationException("no package name for " + p)));
                    kept.TryGetValue(title, out string description);
                    rows.Add(new[] { title, bundle, also, description ?? "" });
                }
            }
            if (rows.Count == 0)
                throw new InvalidOperationException("no sample card");
            return Table(new[] { "Sample", "Bundle", "Also needs", "Description" }, rows);
        }

        // ---- the presets: presets:<anything> — one row per preset in the package's Presets folder, by name: its GUID (what
        // a scene or a prefab file writes to link it), its items as the Add menu names them (a target other than the object
        // itself in brackets), the components the object must have for the items that target it, and the packages the
        // items need (named as the reference names them)
        static string Presets(string body)
        {
            Dictionary<string, string> kept = Descriptions(body);
            var rows = new List<string[]>();
            IEnumerable<(string guid, FeedbackPreset preset)> presets = AssetDatabase.FindAssets("t:FeedbackPreset", new[] { "Packages/com.xpturn.feedback/Presets" })
                .Select(g => (g, AssetDatabase.LoadAssetAtPath<FeedbackPreset>(AssetDatabase.GUIDToAssetPath(g))))
                .OrderBy(p => p.Item2.name, StringComparer.Ordinal);
            foreach ((string guid, FeedbackPreset preset) in presets)
            {
                // an item whose type this project does not have (its optional package is not installed): the table is
                // kept as written
                if (preset.m_Items.Any(i => i == null))
                    return null;
                var items = new List<string>();
                var needs = new List<string>();
                var packages = new List<string>();
                foreach (FeedbackItem item in preset.m_Items)
                {
                    Type t = item.GetType();
                    FeedbackTargetAttribute a = Attr(t) ?? throw new InvalidOperationException("an item without an Add menu path in the preset " + preset.name);
                    var target = item as TargetItem;
                    int motion = target != null && target.m_Motion != null ? (int)target.m_Motion.Kind : CatalogLeaf.NoMotion;
                    CatalogLeaf leaf = FeedbackCatalog.All.FirstOrDefault(l => l.Type == t && l.Motion == motion);
                    if (leaf.Type == null)
                        throw new InvalidOperationException("no Add menu entry for " + t.Name + " in the preset " + preset.name);
                    bool onObject = target != null && !a.Global && target.m_Target.m_Mode == TargetRefMode.Self;
                    string where = target == null || a.Global || onObject ? "" : " (" + ObjectNames.NicifyVariableName(target.m_Target.m_Mode.ToString()).ToLowerInvariant() + ")";
                    items.Add("`" + leaf.Path + "`" + where);
                    string required = a.Requires != null ? a.Requires.Name : string.IsNullOrEmpty(a.RequiresName) ? null : a.RequiresName.Split(',')[0].Split('.').Last();
                    if (onObject && required != null && a.Requires != typeof(Transform))
                        needs.Add(required);
                    if (a.Implementation.Length > 0)
                        packages.Add(Packages.TryGetValue(a.Implementation, out string n) ? n : throw new InvalidOperationException("no package name for " + a.Implementation));
                }
                kept.TryGetValue(preset.name, out string description);
                rows.Add(new[] { preset.name, "`" + guid + "`", string.Join(" · ", items), Joined(needs), Joined(packages), description ?? "" });
            }
            if (rows.Count == 0)
                throw new InvalidOperationException("no preset");
            return Table(new[] { "Preset", "GUID", "Items", "The object needs", "Packages", "Use for" }, rows);
        }

        static string Joined(List<string> list) => list.Count == 0 ? "—" : string.Join(" · ", list.Distinct());

        // ---- a preset JSON's keys: json-keys:common · json-keys:feedbacks — the importer's names for the fields an item's
        // inspector draws, the values each takes, the inspector's name where it differs
        static readonly Type[] JsonBases = { typeof(FeedbackItem), typeof(EffectItem), typeof(TargetItem), typeof(ActionItem), typeof(FlowItem) };

        static string JsonKeys(string arg)
        {
            switch (arg)
            {
                case "common":
                    return JsonCommon();
                case "feedbacks":
                    return JsonFeedbacks();
            }
            throw new InvalidOperationException("no json-keys:" + arg);
        }

        // a leaf's new item on a holder, its property
        static SerializedProperty JsonItem(Type t, List<UnityEngine.Object> made, out FeedbackItem item)
        {
            CatalogLeaf leaf = FeedbackCatalog.All.First(l => l.Type == t);
            item = ItemFactory.Create(leaf);
            var holder = ScriptableObject.CreateInstance<FeedbackPreset>();
            holder.hideFlags = HideFlags.HideAndDontSave;
            holder.m_Items.Add(item);
            made.Add(holder);
            return new SerializedObject(holder).FindProperty(ItemListEdits.ItemsPath + ".Array.data[0]");
        }

        static string JsonCommon()
        {
            var made = new List<UnityEngine.Object>();
            try
            {
                var rows = new List<string[]>();
                SerializedProperty item = JsonItem(typeof(ScaleItem), made, out FeedbackItem value);
                foreach (SerializedProperty c in PresetJsonKeys.Children(item))
                {
                    System.Reflection.FieldInfo f = PresetJsonKeys.Field(value, c.name);
                    if (c.name == PresetJsonKeys.MotionPath || f == null || !JsonBases.Contains(f.DeclaringType))
                        continue;
                    string items = f.DeclaringType == typeof(FeedbackItem) ? "all" : f.DeclaringType == typeof(EffectItem) ? "effects and actions" : "effects";
                    JsonRows(c, value, c.name, PresetJsonKeys.Key(c.name), items, rows, PresetJsonKeys.Group(c.name) || c.type == PresetJsonKeys.TargetRefType || c.type == "CategoryOverride");
                }
                return Table(new[] { "Key", "Values", "Items", "In the inspector" }, rows);
            }
            finally
            {
                foreach (UnityEngine.Object o in made)
                    UnityEngine.Object.DestroyImmediate(o);
            }
        }

        // a field's row — a group's or a struct's fields one row each when split
        static void JsonRows(SerializedProperty p, FeedbackItem value, string rel, string key, string items, List<string[]> rows, bool split)
        {
            if (!split)
            {
                string label = ItemRules.Label(value, rel);
                rows.Add(new[] { "`" + key + "`", JsonValues(p, value, rel), items, label != null && label != key.Split('.').Last() ? label : "—" });
                return;
            }
            foreach (SerializedProperty c in PresetJsonKeys.Children(p))
            {
                // a target's object is not a preset's
                if (p.type == PresetJsonKeys.TargetRefType && c.name == "m_Object")
                    continue;
                JsonRows(c, value, rel + "." + c.name, key + "." + PresetJsonKeys.Key(c.name), items, rows, c.type == PresetJsonKeys.ChannelRefType);
            }
        }

        static string JsonFeedbacks()
        {
            var made = new List<UnityEngine.Object>();
            try
            {
                var rows = new List<string[]>();
                foreach (Type t in FeedbackTypes().OrderBy(t => Attr(t).Path, StringComparer.Ordinal))
                {
                    SerializedProperty item = JsonItem(t, made, out FeedbackItem value);
                    bool first = true;
                    foreach (SerializedProperty c in PresetJsonKeys.Children(item))
                    {
                        System.Reflection.FieldInfo f = PresetJsonKeys.Field(value, c.name);
                        if (f == null || JsonBases.Contains(f.DeclaringType))
                            continue;
                        string label = ItemRules.Label(value, c.name);
                        string key = PresetJsonKeys.Key(c.name);
                        rows.Add(new[] { first ? "`" + Attr(t).Path + "`" : "", "`" + key + "`", JsonValues(c, value, c.name), label != null && label != key ? label : "—" });
                        first = false;
                    }
                }
                return Table(new[] { "Feedback", "Key", "Values", "In the inspector" }, rows);
            }
            finally
            {
                foreach (UnityEngine.Object o in made)
                    UnityEngine.Object.DestroyImmediate(o);
            }
        }

        // the values a field takes, as the importer reads them
        static string JsonValues(SerializedProperty p, FeedbackItem value, string rel)
        {
            System.Reflection.FieldInfo f = PresetJsonKeys.Field(value, rel);
            switch (p.propertyType)
            {
                case SerializedPropertyType.Boolean:
                    return "true · false";
                case SerializedPropertyType.Integer:
                    return "a whole number" + JsonRange(f);
                case SerializedPropertyType.Float:
                    return "a number" + JsonRange(f);
                case SerializedPropertyType.String:
                    return "text";
                case SerializedPropertyType.Enum:
                    // an item's own target is never Direct in a preset — the import refuses it
                    return string.Join(" · ", Enum.GetNames(f.FieldType).Where(n => rel != "m_Target.m_Mode" || n != nameof(TargetRefMode.Direct)));
                case SerializedPropertyType.Vector2:
                    return "[x, y]";
                case SerializedPropertyType.Vector3:
                    return "[x, y, z]";
                case SerializedPropertyType.Vector4:
                    return "[x, y, z, w]";
                case SerializedPropertyType.Color:
                    return "a color";
                case SerializedPropertyType.AnimationCurve:
                    return "a curve";
                case SerializedPropertyType.Gradient:
                    return "a gradient";
                case SerializedPropertyType.LayerMask:
                    return "layer names";
                case SerializedPropertyType.ObjectReference:
                    return "an asset path (" + PresetJsonValues.AssetType(value, rel, PresetJsonKeys.FieldType(value, rel)).Name + ")";
            }
            if (PresetJsonKeys.UnityEvent(p))
                return "— (listeners are added in the inspector)";
            if (p.type == PresetJsonValues.EaseTypeName)
                return "an ease";
            if (p.isArray)
            {
                if (p.arraySize == 0)
                    p.arraySize = 1;
                return "an array of " + JsonValues(p.GetArrayElementAtIndex(0), value, rel + ".Array.data[0]");
            }
            // a target's object is not a preset's
            return "{ " + string.Join(" · ", PresetJsonKeys.Children(p).Where(c => !(p.type == PresetJsonKeys.TargetRefType && c.name == "m_Object")).Select(c => PresetJsonKeys.Key(c.name))) + " }";
        }

        static string JsonRange(System.Reflection.FieldInfo f)
        {
            if (f?.GetCustomAttribute<UnityEngine.RangeAttribute>() is UnityEngine.RangeAttribute r)
                return ", " + Number(r.min) + " – " + Number(r.max);
            if (f?.GetCustomAttribute<MinAttribute>() is MinAttribute m)
                return " ≥ " + Number(m.min);
            return "";
        }

        [Serializable]
        sealed class Asmdef
        {
            public string name;
            public string[] defineConstraints;
            public VersionDefine[] versionDefines;
        }

        [Serializable]
        sealed class VersionDefine
        {
            public string name;
            public string define;
        }

        // ---- the scripting API: api:<full type name>
        const BindingFlags Declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        const BindingFlags Inherited = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        // protected, or protected internal — what a derived type in another assembly sees
        static bool Family(MethodBase m) => m != null && (m.IsFamily || m.IsFamilyOrAssembly);

        // a generic method's <T, …>
        static string TypeParameters(MethodInfo m) => m.IsGenericMethodDefinition ? "<" + string.Join(", ", m.GetGenericArguments().Select(a => a.Name)) + ">" : "";

        // xpTURN.Feedback and the namespaces below it — not a type another package's source generator adds to every assembly
        internal static bool OwnNamespace(string ns) => ns == "xpTURN.Feedback" || (ns != null && ns.StartsWith("xpTURN.Feedback.", StringComparison.Ordinal));

        internal static List<Type> Exported() => ApiAssemblies().SelectMany(a => a.GetExportedTypes()).Where(t => OwnNamespace(t.Namespace)).ToList();

        // a public member other than a parameterless constructor, in table order: kind, then name, then parameters
        internal static List<(MemberInfo member, string signature)> Members(Type t)
        {
            var list = new List<(int order, MemberInfo m, string sig, int count)>();
            if (t.IsEnum)
                return new List<(MemberInfo, string)>();
            foreach (ConstructorInfo c in t.GetConstructors(BindingFlags.Public | BindingFlags.Instance).Where(c => c.GetParameters().Length > 0))
                list.Add((0, c, DocComments.ShortName(t) + "(" + Params(c.GetParameters()) + ")", c.GetParameters().Length));
            foreach (EventInfo e in t.GetEvents(Declared))
                list.Add((1, e, "event " + Name(e.EventHandlerType) + " " + e.Name, 0));
            foreach (FieldInfo f in t.GetFields(Declared))
                list.Add((2, f, (f.IsLiteral ? "const " : f.IsStatic ? "static " : "") + (f.IsInitOnly ? "readonly " : "") + Name(f.FieldType) + " " + f.Name, 0));
            foreach (PropertyInfo p in t.GetProperties(Declared))
            {
                MethodInfo get = p.GetGetMethod(), set = p.GetSetMethod();
                list.Add((3, p, ((get ?? set).IsStatic ? "static " : "") + Name(p.PropertyType) + " " + p.Name + " { " + (get != null ? "get; " : "") + (set != null ? "set; " : "") + "}", 0));
            }
            foreach (MethodInfo m in t.GetMethods(Declared).Where(m => !m.IsSpecialName || m.Name.StartsWith("op_", StringComparison.Ordinal)))
            {
                bool extension = m.IsDefined(typeof(System.Runtime.CompilerServices.ExtensionAttribute), false);
                string name = m.Name.StartsWith("op_", StringComparison.Ordinal) ? "operator " + Operator(m.Name) : m.Name + TypeParameters(m);
                list.Add((4, m, (m.IsStatic && !extension ? "static " : "") + Name(m.ReturnType) + " " + name + "(" + (extension ? "this " : "") + Params(m.GetParameters()) + ")", m.GetParameters().Length));
            }
            // a class one can derive from: its protected members (the ones a derived type overrides or calls) — a sealed one's
            // are no one's
            if (t.IsClass && !t.IsSealed)
            {
                foreach (ConstructorInfo c in t.GetConstructors(Inherited).Where(c => Family(c) && c.GetParameters().Length > 0))
                    list.Add((0, c, "protected " + DocComments.ShortName(t) + "(" + Params(c.GetParameters()) + ")", c.GetParameters().Length));
                foreach (PropertyInfo p in t.GetProperties(Inherited).Where(p => Family(p.GetGetMethod(true) ?? p.GetSetMethod(true))))
                {
                    MethodInfo get = p.GetGetMethod(true), set = p.GetSetMethod(true);
                    list.Add((3, p, "protected " + Name(p.PropertyType) + " " + p.Name + " { " + (Family(get) ? "get; " : "") + (Family(set) ? "set; " : "") + "}", 0));
                }
                foreach (MethodInfo m in t.GetMethods(Inherited).Where(m => Family(m) && !m.IsSpecialName))
                    list.Add((4, m, "protected " + (m.IsStatic ? "static " : "") + Name(m.ReturnType) + " " + m.Name + TypeParameters(m) + "(" + Params(m.GetParameters()) + ")", m.GetParameters().Length));
            }
            return list.OrderBy(x => x.order).ThenBy(x => x.m is ConstructorInfo ? "" : x.m.Name, StringComparer.Ordinal).ThenBy(x => x.count).ThenBy(x => x.sig, StringComparer.Ordinal)
                .Select(x => (x.m, x.sig)).ToList();
        }

        // the types with members, then the package's enums their signatures name
        internal static List<Type> ApiTypes()
        {
            List<Type> exported = Exported();
            var set = new HashSet<Type>(exported);
            List<Type> api = exported.Where(t => !t.IsEnum && Members(t).Count > 0).ToList();
            var enums = new HashSet<Type>();
            void Add(Type x)
            {
                if (x == null)
                    return;
                if (x.IsByRef || x.IsArray)
                {
                    Add(x.GetElementType());
                    return;
                }
                if (x.IsGenericType)
                {
                    foreach (Type a in x.GetGenericArguments())
                        Add(a);
                }
                if (x.IsEnum && set.Contains(x))
                    enums.Add(x);
            }
            foreach ((MemberInfo m, string _) in api.SelectMany(Members))
            {
                switch (m)
                {
                    case MethodBase mb:
                        foreach (ParameterInfo p in mb.GetParameters())
                            Add(p.ParameterType);
                        if (mb is MethodInfo mi)
                            Add(mi.ReturnType);
                        break;
                    case FieldInfo f: Add(f.FieldType); break;
                    case PropertyInfo p: Add(p.PropertyType); break;
                    case EventInfo e: Add(e.EventHandlerType); break;
                }
            }
            return api.Concat(enums).OrderBy(t => t.FullName, StringComparer.Ordinal).ToList();
        }

        // the types a user adds or creates in the editor and that have no public member: a component on the Add Component
        // menu, a ScriptableObject
        internal static List<Type> UserTypes()
        {
            List<Type> api = ApiTypes();
            return Exported().Where(t => !t.IsAbstract && !api.Contains(t))
                .Where(t => (typeof(Component).IsAssignableFrom(t) && t.GetCustomAttribute<AddComponentMenu>() is AddComponentMenu a && a.componentMenu.Length > 0)
                            || typeof(ScriptableObject).IsAssignableFrom(t))
                .OrderBy(t => t.FullName, StringComparer.Ordinal).ToList();
        }

        static string Api(string fullName)
        {
            Type t = ApiTypes().FirstOrDefault(x => x.FullName == fullName);
            if (t == null)
                return null;
            DocComments.Entry type = DocComments.Of(t).FirstOrDefault(e => e.Kind == "type" && e.Xml != null);
            string head = DocComments.Render(type) + "\n\n";
            if (t.IsEnum)
            {
                IEnumerable<string[]> values = t.GetFields(BindingFlags.Public | BindingFlags.Static).OrderBy(f => f.MetadataToken)
                    .Select(f => new[] { "`" + f.Name + " = " + Convert.ToInt64(f.GetRawConstantValue()) + "`", DocComments.Render(DocComments.Find(t, f, out _)) });
                return head + Table(new[] { "Value", "Description" }, values);
            }
            return head + Table(new[] { "Member", "Description" }, Members(t).Select(m => new[] { "`" + m.signature + "`", DocComments.Render(DocComments.Find(t, m.member, out _)) }));
        }

        static string Operator(string op)
        {
            switch (op)
            {
                case "op_Equality": return "==";
                case "op_Inequality": return "!=";
                case "op_Implicit": return "implicit";
                case "op_Explicit": return "explicit";
                default: return op.Substring(3);
            }
        }

        static string Params(ParameterInfo[] ps)
            => string.Join(", ", ps.Select(p =>
            {
                Type type = p.ParameterType;
                string modifier = "";
                if (type.IsByRef)
                {
                    type = type.GetElementType();
                    modifier = p.IsIn ? "in " : p.IsOut ? "out " : "ref ";
                }
                string value = p.HasDefaultValue ? " = " + (p.DefaultValue == null ? "default" : p.DefaultValue is bool b ? (b ? "true" : "false") : p.DefaultValue is string s ? "\"" + s + "\"" : p.DefaultValue is Enum ? Name(type) + "." + p.DefaultValue : Convert.ToString(p.DefaultValue, System.Globalization.CultureInfo.InvariantCulture)) : "";
                return modifier + Name(type) + " " + p.Name + value;
            }));

        static readonly Dictionary<Type, string> Keywords = new Dictionary<Type, string>
        {
            { typeof(void), "void" }, { typeof(bool), "bool" }, { typeof(int), "int" }, { typeof(uint), "uint" }, { typeof(long), "long" },
            { typeof(float), "float" }, { typeof(double), "double" }, { typeof(string), "string" }, { typeof(object), "object" }, { typeof(byte), "byte" },
        };

        internal static string Name(Type t)
        {
            if (Keywords.TryGetValue(t, out string k))
                return k;
            if (t.IsArray)
                return Name(t.GetElementType()) + "[]";
            if (Nullable.GetUnderlyingType(t) is Type u)
                return Name(u) + "?";
            if (t.IsGenericParameter)
                return t.Name;
            if (t.IsGenericType)
                return DocComments.ShortName(t) + "<" + string.Join(", ", t.GetGenericArguments().Select(Name)) + ">";
            return t.Name;
        }
    }
}
