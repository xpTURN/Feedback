# Writing a preset as JSON

A preset no other preset gives — a hit with its own pop and color, a pickup with a hop — is written as JSON and built by
the editor into a preset asset. `Documentation~/PresetJson.md` is the format: read it first, with
`Documentation~/Feedbacks.md` for the feedbacks' paths and `Documentation~/Motions.md` for each motion's parameters.

## The steps

1. Choose the items: each is a feedback's Add menu path with its motion, such as `Transform/Scale/Punch`, and only the
   fields that differ from the Add menu's new item. A camera shake already targets the main camera; a target item
   already targets the player's own object.
2. Write the JSON to a new file under `Assets/` named as the preset should be: `Assets/Feedback/Spark Hit.json` becomes
   `Assets/Feedback/Spark Hit.asset`. Do not overwrite a file you did not write without asking.
3. Have the editor build it:
   - When you can run C# in the person's editor — an editor tool connected to it — call
     `FeedbackPresetJson.Import(json, "Assets/Feedback/Spark Hit.asset")` and read the result's `ToString()`.
   - Otherwise ask the person to select the `.json` in the Project window and choose
     **Assets > xpTURN > Feedback Preset from JSON**, then to paste the Console's lines that start with
     `Feedback Preset from JSON:`.
4. When it is refused, nothing is written. Each error names its place — `Items[1].Motion.Fade In (line 9, column 17)` —
   and what was expected, and the nearest key when a key is wrong. Fix them all and build again.
5. A preset that is written can come with warnings — a feedback whose package is not installed — and the validator's
   findings. Say what each means for the effect, from the documentation.
6. Link the preset: a new player that links it ([Writing files](authoring-files.md)), with the GUID from the `guid:` line
   of the new preset's `.meta` file; or the person drops the preset on an object in the Hierarchy.
7. The person previews the player and tunes the values in the inspector.

## Changing a preset

Ask the person for its JSON — **Export as JSON** in the menu beside the preset's inspector title writes it beside the
preset, or, for one of the package's presets, to a new file in `Assets/`. Change that file and build it to the same
preset: its list and alias are replaced in one undo step, and the players that link it keep it. To start from one of the
package's presets, build to a new path in `Assets/` — the package's own presets are not written.

## What JSON does not hold

Objects of a scene and a UnityEvent's listeners: the person sets those in the inspector. An item's own `Target` is
never `Direct` in a preset: it names the object by its mode — `Self`, `Child` with a `Path`, `Parent`, `MainCamera`, an
`Anchor` or a `Channel`.

## An example

```json
{
  "Format": 1,
  "Items": [
    {
      "Feedback": "Transform/Scale/Punch",
      "Timing": { "Duration": 0.3 },
      "Motion": { "Amplitude": [0.25, 0.25, 0.25] }
    },
    {
      "Feedback": "Transform/Position/Punch",
      "Target": { "Mode": "Child", "Path": "Body" },
      "Motion": { "Amplitude": [0, 0.2, 0] }
    },
    {
      "Feedback": "Renderer/Material Color/Flash",
      "Motion": { "Target": "#7FD6FF", "Hold": 0.1 }
    }
  ]
}
```
