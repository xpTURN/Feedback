# Preset JSON

A Feedback Preset can be written as JSON and built from it in the editor. Each item is its Add menu path and the
fields that differ from the item the Add menu makes, so a short text describes a whole preset — for a script that makes
presets, or for a coding assistant asked for a new effect. The preset it builds is an ordinary preset asset: you tune it
in the inspector, preview it and link players to it as you would any other.

```json
{
  "Format": 1,
  "Alias": "spark",
  "Items": [
    {
      "Feedback": "Transform/Scale/Punch",
      "Timing": { "Duration": 0.25 },
      "Motion": { "Amplitude": [0.3, 0.3, 0.3], "Vibrato": 6 }
    },
    {
      "Feedback": "Renderer/Material Color/Flash",
      "Motion": { "Target": "#FFE08A", "Release": 0.5 }
    },
    {
      "Feedback": "Camera/Shake/Shake",
      "Timing": { "Delay": 0.05 }
    },
    {
      "Feedback": "Time/Hit Stop",
      "Freeze Duration": 0.06
    }
  ]
}
```

## From JSON to a preset

Select one or more `.json` files in the Project window and choose **Assets > xpTURN > Feedback Preset from JSON**. Each
file becomes a preset beside it with the file's name: `Spark.json` makes `Spark.asset`. When that preset is there
already, its list and its **Alias** are replaced in one undo step, and the players that link it or hold it in their
Variants keep it. A preset in Play mode reaches its players at their next **Rebuild**, as an edit in the inspector does.

Nothing is written when anything in the file is wrong. The Console then lists every problem, each with where it is —
`Items[2].Motion.Fade In (line 7, column 12)` — and what was expected. A preset that is written can still come with
warnings and the validator's findings, listed the same way.

From an editor script, `FeedbackPresetJson.Import` does the same with JSON text and an asset path and returns what it did;
see [Editor scripting](ScriptingAPI.md#editor-scripting).

## From a preset to JSON

The menu beside a preset's inspector title has **Export as JSON**: it writes the preset's JSON beside it, or, for a
preset in a package such as the package's own, to a new file in `Assets/`. `FeedbackPresetJson.Export` returns the same
text. An export imports back to the same items, so a preset can go out, change and come back.

## The format

The document has three keys: `Format`, which is `1`; `Alias`, the preset's [alias](Concepts.md#variants), which you
can leave out; and `Items`, the list in play order.

Each item has `Feedback`, its Add menu path — a target's path and the motion, such as `Transform/Scale/Punch`, or an
action's or a flow item's path, such as `Time/Hit Stop`. [Feedback reference](Feedbacks.md) lists them all. The other
keys are the item's fields, and a field you leave out keeps the value the Add menu gives a new item: a camera shake
targets the main camera and lasts 0.1 seconds without a word about either. An array is the whole list, and each entry in
it starts as a new entry: an entry of a Random Unity Event's `Entries` written as `{}` has the weight 1 of a new entry.

- **Keys** are the names the documentation uses: `Timing`, `Delay`, `Fade In`. Upper and lower case and spaces do not
  matter — `fadeIn` is `Fade In`, so an object with both is refused. A group is an object of its own: `Timing`,
  `Conditions`, `Random`, `Category` and `Target`.
- **`Motion`** holds the motion's parameters, by the names in its table in [Motion reference](Motions.md). The motion
  itself is the last part of the path.
- **Fields of the item's own** — a material item's `Property Name`, a hit stop's `Freeze Duration` — sit beside
  `Feedback`. [Keys of each feedback](#keys-of-each-feedback) lists them.
- **Only what the inspector shows** is taken: a field the item does not use with its settings is refused, as the
  inspector hides it. The settings are read after the whole item is written, so the order of the keys does not matter:
  `Stop Mode` is taken when `Action` is `Stop`, before or after it.

### Values

| A field of | Is written as |
|---|---|
| a number, a whole number, text | `0.25` · `3` · `"Body/Head"` — a whole number field refuses `1.5` |
| true or false | `true` · `false` |
| a choice | its name: `"Unscaled"`, `"StopEmittingAndClear"` — `"Stop Emitting And Clear"` is the same; a value with no name, as an export writes it, is its number, taken with a warning |
| a target's value — a motion's `Amplitude`, `From`, `To`, `Value`, `Target` | the target's kind: `5` for a number, `[0.3, 0.3, 0.3]` for a position or a scale, `true` for an on or off, a color for a color |
| a color | `[1, 0.5, 0, 1]` · `[1, 0.5, 0]` (opaque) · `"#FF8000"` · `"#FF800080"` |
| an ease | its name, `"QuadOut"`, or `{ "Type": "BackOut", "P1": 2.5 }`; a `Custom` ease has a `"Curve"` |
| a curve | its keys, `[[0, 0], [0.5, 1], [1, 0]]`, a key with tangents as `{ "Time": 0, "Value": 0, "Out Tangent": 2 }` |
| a gradient | `{ "Colors": [[0, "#FFFFFF"], [1, "#FF0000"]], "Alphas": [[0, 1], [1, 0]] }` |
| layers | their names, `["Default", "Enemies"]` |
| an asset | its path in the project, `"Assets/Prefabs/Spark.prefab"` |

A number the field cannot hold, such as a negative length, is refused with the field's range. A number with no JSON
form is a string: `"NaN"`, `"Infinity"`, `"-Infinity"`.

### Targets

`Target` takes a `Mode` and the fields that mode reads:

| Mode | Its fields |
|---|---|
| `Self` · `Parent` · `MainCamera` | — |
| `Child` | `Child Lookup` (`Path`, `Index` or `FirstOfType`) and the `Path` or the `Index` it reads |
| `Anchor` | `Anchor`, the anchor's name on the player |
| `Channel` | `Channel`: `{ "Mode": "Int", "Id": 3 }` or `{ "Mode": "Asset", "Asset": "Assets/…" }` |

An item's own `Target` takes no `Direct` in a preset: `"Mode": "Direct"` is refused there, and a preset with one is not
exported — the validator's FB-A09 fix sets it to `Self`. Another target of an item, such as Set Parent's `New Parent`,
takes an empty `Direct` — for `New Parent` the scene's root — but not its object, so a preset whose Direct target holds
an object is not exported either. A feedback with no target, such as a time scale, takes no `Target`.

### What is refused, and what is only a warning

The file is refused, and nothing is written, for any of these: a key the item does not have — the error names the
nearest one —, a field the inspector does not show for the item's settings, a value of the wrong kind or out of its
range, an asset that is not there or not of the field's type, a UnityEvent's listeners (add them in the inspector), an
item's own `Target` as `Direct`, a `Format` above 1, a preset path outside `Assets/` and the project's embedded or
local packages, a preset path Unity cannot make — a name that starts with a dot, a control character in the path, a
name past 250 bytes (a character outside ASCII counts two to four), or one Unity refuses with its reason in the
Console —, and a preset in this package.

A feedback whose package or module is not installed is written with a warning, as the Add menu adds it, dimmed; so is a
feedback of yours in an assembly builds do not have. `Infinite` on a motion that has no use for it is written with a
warning too: the item never ends.

## Keys every item has

<!-- gen:json-keys:common -->
| Key | Values | Items | In the inspector |
|---|---|---|---|
| `Active` | true · false | all | — |
| `Label` | text | all | — |
| `Timing.Rule` | WithPrevious · AfterPrevious · AfterAll | all | — |
| `Timing.Delay` | a number | all | — |
| `Timing.Duration` | a number | all | — |
| `Timing.Infinite` | true · false | all | — |
| `Timing.Clock` | Player · Scaled · Unscaled | all | — |
| `Timing.Repeat Count` | a whole number | all | Extra Runs |
| `Timing.Repeat Forever` | true · false | all | — |
| `Timing.Repeat Gap` | a number | all | — |
| `Timing.Background` | true · false | all | — |
| `Conditions.Chance` | a number | effects and actions | — |
| `Conditions.Cooldown` | a number | effects and actions | — |
| `Conditions.Max Plays` | a whole number | effects and actions | — |
| `Conditions.Direction` | Always · ForwardOnly · ReverseOnly | effects and actions | — |
| `Conditions.Use Intensity Range` | true · false | effects and actions | — |
| `Conditions.Intensity Range` | [x, y] | effects and actions | — |
| `Play Direction` | FollowPlayer · Forward · Backward · Opposite | effects and actions | — |
| `Random.Randomize Output` | true · false | effects and actions | — |
| `Random.Output Range` | [x, y] | effects and actions | — |
| `Random.Randomize Duration` | true · false | effects and actions | — |
| `Random.Duration Range` | [x, y] | effects and actions | — |
| `Intensity` | Receive · Ignore | effects and actions | — |
| `Category.Override` | true · false | effects and actions | — |
| `Category.Category` | None · Motion · Camera · Flash · PostFX · Time · Particles · UI · Haptics · Audio | effects and actions | — |
| `Target.Mode` | Self · Child · Parent · Anchor · MainCamera · Channel | effects | — |
| `Target.Path` | text | effects | — |
| `Target.Index` | a whole number | effects | — |
| `Target.Child Lookup` | Path · Index · FirstOfType | effects | — |
| `Target.Anchor` | text | effects | — |
| `Target.Channel.Mode` | Int · Asset | effects | — |
| `Target.Channel.Id` | a whole number | effects | — |
| `Target.Channel.Asset` | an asset path (FeedbackChannel) | effects | — |
| `Direct Write` | true · false | effects | — |
<!-- /gen:json-keys:common -->

## Keys of each feedback

The keys an item has besides those above and its motion's parameters. A feedback that is not in the table has none.

<!-- gen:json-keys:feedbacks -->
| Feedback | Key | Values | In the inspector |
|---|---|---|---|
| `Animation/Float Parameter` | `Parameter` | text | — |
| `Animation/Layer Weight` | `Layer` | text | — |
| `Animation/Parameter` | `Parameter` | text | — |
|  | `Kind` | Trigger · Bool · Int · Float | — |
|  | `Bool` | true · false | — |
|  | `Int` | a whole number | — |
|  | `Float` | a number | — |
|  | `Pick` | Value · Random · Increment | — |
|  | `Min` | a number | — |
|  | `Max` | a number | — |
|  | `Step` | a number | — |
| `Animation/Play State` | `State` | text | — |
|  | `Layer` | text | Layer (empty = the first with the state) |
|  | `Transition` | a number | Transition (s · 0 = Play) |
|  | `Offset` | a number | Start (s) |
| `Audio/Mixer Parameter` | `Mixer` | an asset path (AudioMixer) | — |
|  | `Parameter` | text | — |
| `Audio/Mixer Snapshot` | `Snapshot` | an asset path (AudioMixerSnapshot) | — |
|  | `Transition Time` | a number ≥ 0 | — |
|  | `Back To` | an asset path (AudioMixerSnapshot) | — |
| `Audio/Play At Point` | `Resource` | an asset path (AudioResource) | — |
|  | `Output` | an asset path (AudioMixerGroup) | — |
|  | `Volume` | a number, 0 – 1 | — |
|  | `Pitch` | a number, 0.1 – 3 | — |
|  | `Pitch Random` | a number, 0 – 1 | — |
|  | `Spatial Blend` | a number, 0 – 1 | — |
|  | `Min Distance` | a number ≥ 0 | — |
|  | `Max Distance` | a number ≥ 0 | — |
|  | `Offset` | [x, y, z] | — |
|  | `Stop After` | a number ≥ 0 | — |
|  | `Fade Out` | a number ≥ 0 | — |
|  | `Ignore Listener Pause` | true · false | — |
|  | `Pool Size` | a whole number ≥ 1 | — |
| `Audio/Play Clip` | `Clip` | an asset path (AudioClip) | — |
|  | `Volume` | a number, 0 – 1 | — |
| `Audio/Source Control` | `Action` | Play · Stop · Pause · Unpause | — |
| `Camera/Shake` | `Rotation Amplitude` | [x, y, z] | — |
| `Camera/Trauma` | `Amount` | a number, 0 – 1 | — |
| `Cinemachine/Activate Camera` | `To Top` | true · false | — |
|  | `Priority` | a whole number | — |
|  | `Blend` | { Override · Style · Time · Curve } | — |
| `Cinemachine/Impulse` | `Origin` | { Mode · Path · Index · Child Lookup · Anchor · Channel } | — |
|  | `Mode` | Definition · Source | — |
|  | `Source` | an asset path (Component) | — |
|  | `Shape` | Custom · Recoil · Bump · Explosion · Rumble | — |
|  | `Custom Shape` | a curve | — |
|  | `Spread` | Uniform · Dissipating · Propagating | — |
|  | `Duration` | a number | — |
|  | `Channel` | a whole number | — |
|  | `Dissipation Distance` | a number | — |
|  | `Dissipation Rate` | a number | — |
|  | `Propagation Speed` | a number | — |
|  | `Velocity` | [x, y, z] | — |
| `Custom/Float Event` | `Event` | — (listeners are added in the inspector) | — |
|  | `Base` | a number | Base (offset motions) |
|  | `Invoke In Preview` | true · false | Invoke In Preview (listeners set to Editor And Runtime) |
| `Flow/Debug` | `Action` | Log · Warning · Error · Break · Note | — |
|  | `Message` | text | — |
|  | `Development Only` | true · false | Development Builds Only |
| `Flow/Loop End` | `Loop Count` | a whole number | Total Runs (0 = endless) |
|  | `Loop Gap` | a number | — |
| `Flow/Play Player` | `Player` | an asset path (FeedbackPlayer) | — |
|  | `Play` | { Wait · Timeout · Pass Intensity · Pass Direction · Pass Position · Pass Value } | — |
| `Flow/Player Chain` | `Entries` | an array of { Player · Delay · Wait · Active } | — |
|  | `Play` | { Wait · Timeout · Pass Intensity · Pass Direction · Pass Position · Pass Value } | — |
| `Flow/Player Control` | `Players` | an array of an asset path (FeedbackPlayer) | — |
|  | `Action` | Play · PlayBackward · Stop · Pause · Resume · Skip · Restore · Signal | — |
|  | `Stop Mode` | Hold · Revert · Complete | — |
| `Flow/Random Player` | `Entries` | an array of { Player · Weight } | — |
|  | `Play` | { Wait · Timeout · Pass Intensity · Pass Direction · Pass Position · Pass Value } | — |
| `Flow/Random Unity Event` | `Entries` | an array of { Weight · Event } | — |
| `Flow/Signal Broadcast` | `Channel` | { Mode · Id · Asset } | — |
|  | `Value` | a number | Value (× intensity) |
| `Flow/Unity Event` | `Event` | — (listeners are added in the inspector) | — |
| `Flow/Wait For Signal` | `Timeout` | a number | Time Limit (0 = none) |
| `GameObject/Component Enabled` | `Component Type` | text | — |
|  | `Component Index` | a whole number | — |
| `GameObject/Set Layer` | `Layer` | a whole number | — |
| `GameObject/Spawn` | `Prefab` | an asset path (GameObject) | — |
|  | `Pooled` | true · false | Use a Pool |
|  | `Pool Size` | a whole number | — |
|  | `Place` | Target · World | — |
|  | `Offset` | [x, y, z] | — |
|  | `Match Rotation` | true · false | — |
|  | `Parent` | None · Target | — |
|  | `Lifetime` | a number | Lifetime (0 = until a despawn or a revert) |
| `Haptics/Gamepad Rumble` | `Device` | Current · All · Player | — |
|  | `Player` | { Mode · Path · Index · Child Lookup · Anchor · Channel } | — |
| `Particles/Control` | `Action` | Play · Stop · Pause · Clear | — |
|  | `With Children` | true · false | — |
|  | `Stop Mode` | StopEmitting · StopEmittingAndClear | — |
| `Particles/Emit` | `Count` | a whole number | Count (× the play's intensity) |
| `Particles/Spawn` | `Prefab` | an asset path (GameObject) | — |
|  | `Pooled` | true · false | Use a Pool |
|  | `Pool Size` | a whole number | — |
|  | `Place` | Target · World | — |
|  | `Offset` | [x, y, z] | — |
|  | `Match Rotation` | true · false | — |
|  | `Parent` | None · Target | — |
|  | `Stop After` | a number | Stop After (0 = never — a looping system needs it) |
| `Physics 2D/Force` | `Kind` | Force · Torque | — |
|  | `Space` | World · Local | — |
|  | `Mode` | Force · Impulse | — |
|  | `Min` | [x, y] | Min (random per axis × intensity) |
|  | `Max` | [x, y] | Max (random per axis × intensity) |
|  | `Min Torque` | a number | Min Torque (N·m · random × intensity) |
|  | `Max Torque` | a number | Max Torque (N·m · random × intensity) |
| `Physics 2D/Velocity` | `Write` | Set · Add | — |
|  | `Space` | World · Local | — |
|  | `Min` | [x, y] | Min (random per axis × intensity) |
|  | `Max` | [x, y] | Max (random per axis × intensity) |
| `Physics/Explosion` | `Min Force` | a number | Min Force (random × intensity) |
|  | `Max Force` | a number | Max Force (random × intensity) |
|  | `Radius` | a number | — |
|  | `Upwards` | a number | Upwards Modifier |
|  | `Mode` | Force · Acceleration · Impulse · VelocityChange | — |
|  | `Offset` | [x, y, z] | Offset (target's local) |
|  | `Layers` | layer names | — |
|  | `Max Bodies` | a whole number | Max Bodies (query buffer) |
|  | `Triggers` | true · false | Include Triggers |
| `Physics/Force` | `Kind` | Force · Torque | — |
|  | `Space` | World · Local | — |
|  | `Mode` | Force · Acceleration · Impulse · VelocityChange | — |
|  | `Min` | [x, y, z] | Min (random per axis × intensity) |
|  | `Max` | [x, y, z] | Max (random per axis × intensity) |
| `Physics/Velocity` | `Write` | Set · Add | — |
|  | `Space` | World · Local | — |
|  | `Min` | [x, y, z] | Min (random per axis × intensity) |
|  | `Max` | [x, y, z] | Max (random per axis × intensity) |
| `PostFX/Bloom` | `Intensity Target` | { Override · Value } | — |
|  | `Threshold` | { Override · Value } | — |
|  | `Scatter` | { Override · Value } | — |
|  | `Tint` | { Override · Value } | — |
| `PostFX/Channel Mixer` | `Red Out Red In` | { Override · Value } | — |
|  | `Red Out Green In` | { Override · Value } | — |
|  | `Red Out Blue In` | { Override · Value } | — |
|  | `Green Out Red In` | { Override · Value } | — |
|  | `Green Out Green In` | { Override · Value } | — |
|  | `Green Out Blue In` | { Override · Value } | — |
|  | `Blue Out Red In` | { Override · Value } | — |
|  | `Blue Out Green In` | { Override · Value } | — |
|  | `Blue Out Blue In` | { Override · Value } | — |
| `PostFX/Chromatic Aberration` | `Intensity Target` | { Override · Value } | — |
| `PostFX/Color Adjustments` | `Post Exposure` | { Override · Value } | — |
|  | `Contrast` | { Override · Value } | — |
|  | `Color Filter` | { Override · Value } | — |
|  | `Hue Shift` | { Override · Value } | — |
|  | `Saturation` | { Override · Value } | — |
| `PostFX/Depth of Field` | `Override Mode` | true · false | — |
|  | `Mode` | Off · Gaussian · Bokeh | — |
|  | `Gaussian Start` | { Override · Value } | — |
|  | `Gaussian End` | { Override · Value } | — |
|  | `Focus Distance` | { Override · Value } | — |
|  | `Aperture` | { Override · Value } | — |
|  | `Focal Length` | { Override · Value } | — |
| `PostFX/Film Grain` | `Intensity Target` | { Override · Value } | — |
|  | `Response` | { Override · Value } | — |
| `PostFX/Lens Distortion` | `Intensity Target` | { Override · Value } | — |
|  | `Scale` | { Override · Value } | — |
|  | `Center` | { Override · Value } | — |
| `PostFX/Lift Gamma Gain` | `Lift` | { Override · Value } | — |
|  | `Gamma` | { Override · Value } | — |
|  | `Gain` | { Override · Value } | — |
| `PostFX/Motion Blur` | `Intensity Target` | { Override · Value } | — |
|  | `Clamp` | { Override · Value } | — |
| `PostFX/Panini Projection` | `Distance` | { Override · Value } | — |
|  | `Crop To Fit` | { Override · Value } | — |
| `PostFX/Shadows Midtones Highlights` | `Shadows` | { Override · Value } | — |
|  | `Midtones` | { Override · Value } | — |
|  | `Highlights` | { Override · Value } | — |
|  | `Shadows Start` | { Override · Value } | — |
|  | `Shadows End` | { Override · Value } | — |
|  | `Highlights Start` | { Override · Value } | — |
|  | `Highlights End` | { Override · Value } | — |
| `PostFX/Split Toning` | `Shadows` | { Override · Value } | — |
|  | `Highlights` | { Override · Value } | — |
|  | `Balance` | { Override · Value } | — |
| `PostFX/Vignette` | `Intensity Target` | { Override · Value } | — |
|  | `Smoothness` | { Override · Value } | — |
|  | `Color` | { Override · Value } | — |
|  | `Center` | { Override · Value } | — |
|  | `Override Rounded` | true · false | — |
|  | `Rounded` | true · false | — |
| `PostFX/Volume Blend` | `Profile` | an asset path (ScriptableObject) | — |
| `PostFX/White Balance` | `Temperature` | { Override · Value } | — |
|  | `Tint` | { Override · Value } | — |
| `Renderer/Emission` | `Property Name` | text | — |
|  | `Material Index` | a whole number | — |
|  | `Write Mode` | PropertyBlock · Instance | — |
|  | `Multiplier` | a number | — |
| `Renderer/Line Color` | `End` | Start · End | — |
| `Renderer/Material Color` | `Property Name` | text | — |
|  | `Material Index` | a whole number | — |
|  | `Write Mode` | PropertyBlock · Instance | — |
| `Renderer/Material Float` | `Property Name` | text | — |
|  | `Material Index` | a whole number | — |
|  | `Write Mode` | PropertyBlock · Instance | — |
| `Renderer/Material Swap` | `Material` | an asset path (Material) | — |
|  | `Material Index` | a whole number | — |
| `Renderer/Material Vector` | `Property Name` | text | — |
|  | `Material Index` | a whole number | — |
|  | `Write Mode` | PropertyBlock · Instance | — |
| `Renderer/Shader Global Color` | `Property Name` | text | — |
| `Renderer/Shader Global Float` | `Property Name` | text | — |
| `Renderer/Shader Global Vector` | `Property Name` | text | — |
| `Renderer/Skybox Exposure` | `Property Name` | text | — |
| `Renderer/Skybox Rotation` | `Property Name` | text | — |
| `Renderer/Skybox Tint` | `Property Name` | text | — |
| `Renderer/Sprite Flip` | `Axis` | X · Y | — |
| `Renderer/Sprite Sheet` | `Frames` | an array of an asset path (Sprite) | — |
| `Renderer/Sprite Swap` | `Sprite` | an asset path (Sprite) | — |
| `Renderer/Texture Offset` | `Property Name` | text | — |
|  | `Material Index` | a whole number | — |
|  | `Write Mode` | PropertyBlock · Instance | — |
| `Renderer/Texture Scale` | `Property Name` | text | — |
|  | `Material Index` | a whole number | — |
|  | `Write Mode` | PropertyBlock · Instance | — |
| `Screen/Fade` | `Color` | a color | — |
|  | `Shape` | Plain · Wipe · Iris | — |
|  | `From` | Left · Right · Bottom · Top | — |
|  | `Center` | Screen · PlayPosition | — |
| `Screen/Flash` | `Color` | a color | — |
| `Screen/Floating Text` | `Style` | an asset path (ScriptableObject) | — |
|  | `Source` | Text · Intensity | — |
|  | `Text` | text | — |
|  | `Format` | text | — |
|  | `Multiplier` | a number | — |
|  | `Offset` | [x, y, z] | — |
|  | `Follow` | true · false | — |
|  | `Pool Size` | a whole number | — |
| `TMP/Character Alpha` | `Stagger` | a number, 0 – 0.95 | — |
|  | `Order` | Forward · Backward | — |
|  | `Stagger Mode` | Share · Interval | — |
|  | `Interval` | a number ≥ 0 | Interval (s) |
|  | `Characters` | a whole number ≥ 1 | Characters (sets the length) |
|  | `Skip Spaces` | true · false | — |
| `TMP/Character Color` | `Stagger` | a number, 0 – 0.95 | — |
|  | `Order` | Forward · Backward | — |
|  | `Stagger Mode` | Share · Interval | — |
|  | `Interval` | a number ≥ 0 | Interval (s) |
|  | `Characters` | a whole number ≥ 1 | Characters (sets the length) |
|  | `Skip Spaces` | true · false | — |
| `TMP/Character Offset` | `Stagger` | a number, 0 – 0.95 | — |
|  | `Order` | Forward · Backward | — |
|  | `Stagger Mode` | Share · Interval | — |
|  | `Interval` | a number ≥ 0 | Interval (s) |
|  | `Characters` | a whole number ≥ 1 | Characters (sets the length) |
|  | `Skip Spaces` | true · false | — |
| `TMP/Character Rotation` | `Stagger` | a number, 0 – 0.95 | — |
|  | `Order` | Forward · Backward | — |
|  | `Stagger Mode` | Share · Interval | — |
|  | `Interval` | a number ≥ 0 | Interval (s) |
|  | `Characters` | a whole number ≥ 1 | Characters (sets the length) |
|  | `Skip Spaces` | true · false | — |
|  | `Pivot` | [x, y] | — |
| `TMP/Character Scale` | `Stagger` | a number, 0 – 0.95 | — |
|  | `Order` | Forward · Backward | — |
|  | `Stagger Mode` | Share · Interval | — |
|  | `Interval` | a number ≥ 0 | Interval (s) |
|  | `Characters` | a whole number ≥ 1 | Characters (sets the length) |
|  | `Skip Spaces` | true · false | — |
|  | `Pivot` | [x, y] | — |
| `TMP/Character Scale XY` | `Stagger` | a number, 0 – 0.95 | — |
|  | `Order` | Forward · Backward | — |
|  | `Stagger Mode` | Share · Interval | — |
|  | `Interval` | a number ≥ 0 | Interval (s) |
|  | `Characters` | a whole number ≥ 1 | Characters (sets the length) |
|  | `Skip Spaces` | true · false | — |
|  | `Pivot` | [x, y] | — |
| `TMP/Character Spread` | `Stagger` | a number, 0 – 0.95 | — |
|  | `Order` | Forward · Backward | — |
|  | `Stagger Mode` | Share · Interval | — |
|  | `Interval` | a number ≥ 0 | Interval (s) |
|  | `Characters` | a whole number ≥ 1 | Characters (sets the length) |
|  | `Skip Spaces` | true · false | — |
|  | `Pattern` | Scatter · Alternate · Step | — |
|  | `Seed` | a whole number | — |
|  | `Alternate Ratio` | a number | — |
|  | `Alternate Down Ratio` | a number | Alternate Down Ratio (below 0 = Alternate Ratio) |
|  | `Step Move` | [x, y] | — |
|  | `Step Turn` | a number | — |
|  | `Step Turn Limit` | a number ≥ 0 | Step Turn Limit (0 = none) |
|  | `Pivot` | [x, y] | — |
|  | `Place Order` | Forward · Backward | — |
|  | `Pitch` | a number ≥ 0 | Pitch (0 = off) |
| `TMP/Count To` | `From` | a number | — |
|  | `To` | a number | — |
|  | `Format` | text | — |
|  | `To Source` | Field · PlayValue | — |
|  | `Update Interval` | a number ≥ 0 | Update Interval (s · 0 = every frame) |
| `TMP/Reveal` | `Unit` | Character · Word · Line | — |
| `TMP/Set Text` | `Text` | text | — |
| `Time/Hit Stop` | `Freeze Duration` | a number | — |
|  | `Minimum Time Scale` | a number | — |
|  | `Time Scale` | a number | — |
|  | `Overlap` | Skip · Extend | — |
| `Transform/Look At` | `Mode` | Transform · Position · Direction | — |
|  | `Look Target` | { Mode · Path · Index · Child Lookup · Anchor · Channel } | — |
|  | `Position` | [x, y, z] | — |
|  | `Direction` | [x, y, z] | — |
|  | `Up` | Up · Forward · Right | — |
| `Transform/Match Transform` | `Destination` | { Mode · Path · Index · Child Lookup · Anchor · Channel } | — |
|  | `Position` | true · false | — |
|  | `Rotation` | true · false | — |
|  | `Scale` | true · false | — |
|  | `Track` | true · false | — |
| `Transform/Position` | `Space` | World · Local · Anchored | — |
| `Transform/Rotate Around` | `Pivot` | { Mode · Path · Index · Child Lookup · Anchor · Channel } | — |
|  | `Axis` | [x, y, z] | — |
| `Transform/Rotation` | `Space` | World · Local | — |
|  | `Interpolation` | Euler · Shortest | — |
| `Transform/Set Parent` | `New Parent` | { Mode · Path · Index · Child Lookup · Anchor · Channel } | New Parent (none = the scene root) |
|  | `World Position Stays` | true · false | — |
| `Transform/Squash & Stretch` | `Axis` | XtoYZ · XtoY · XtoZ · YtoXZ · YtoX · YtoZ · ZtoXY · ZtoX · ZtoY | — |
| `Transform/Trauma` | `Amount` | a number, 0 – 1 | — |
| `UI/Image Sprite` | `Sprite` | an asset path (Sprite) | — |
| `UI/Image Sprite Sheet` | `Frames` | an array of an asset path (Sprite) | — |
| `UI/Material` | `Material` | an asset path (Material) | — |
| `UI/Text` | `Text` | text | — |
| `Video/Player Control` | `Action` | Play · Pause · Seek | — |
|  | `Time` | a number ≥ 0 | — |
<!-- /gen:json-keys:feedbacks -->
