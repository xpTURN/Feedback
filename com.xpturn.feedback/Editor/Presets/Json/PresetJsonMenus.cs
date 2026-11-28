using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Editor
{
    // the Project window's JSON → preset (beside each chosen .json, named as it) and a preset's ⋮ menu → JSON (beside the
    // preset; a preset outside Assets/ — a package's — to a new file in Assets/). Each message is a line in the Console
    internal static class PresetJsonMenus
    {
        internal const string ImportMenu = "Assets/xpTURN/Feedback Preset from JSON";
        internal const string ExportMenu = "CONTEXT/FeedbackPreset/Export as JSON";
        internal const string ImportHead = "Feedback Preset from JSON: ";
        internal const string ExportHead = "Export as JSON: ";

        [MenuItem(ImportMenu, true)]
        static bool CanImport() => Chosen().Count > 0;

        [MenuItem(ImportMenu, false, 2000)]
        static void ImportMenuItem()
        {
            foreach (string path in Chosen())
                ImportFile(path);
        }

        [MenuItem(ExportMenu)]
        static void ExportMenuItem(MenuCommand command)
        {
            string path = ExportFile(command.context as FeedbackPreset);
            if (path != null)
                EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(path));
        }

        // the chosen .json files of the Project window
        internal static List<string> Chosen()
        {
            var paths = new List<string>();
            foreach (string guid in Selection.assetGUIDs)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && File.Exists(path))
                    paths.Add(path);
            }
            return paths;
        }

        internal static FeedbackPresetJsonResult ImportFile(string jsonPath)
        {
            string asset = jsonPath.Substring(0, jsonPath.Length - ".json".Length) + ".asset";
            FeedbackPresetJsonResult result = FeedbackPresetJson.Import(File.ReadAllText(jsonPath), asset);
            Object context = result.Succeeded ? result.Preset : AssetDatabase.LoadMainAssetAtPath(jsonPath);
            if (result.Succeeded)
                Debug.Log(ImportHead + jsonPath + " → " + asset + " — " + result.Preset.m_Items.Count + " items", context);
            else
                Debug.LogWarning(ImportHead + jsonPath + " — not written: " + result.Errors.Count + (result.Errors.Count == 1 ? " error" : " errors"), context);
            foreach (string e in result.Errors)
                Debug.LogWarning(ImportHead + jsonPath + " — error " + e, context);
            foreach (string w in result.Warnings)
                Debug.LogWarning(ImportHead + jsonPath + " — warning " + w, context);
            foreach (FeedbackFinding f in result.Findings)
            {
                if (f.Severity == FeedbackFindingSeverity.Info)
                    Debug.Log(ImportHead + asset + " — " + f, context);
                else
                    Debug.LogWarning(ImportHead + asset + " — " + f, context);
            }
            if (result.Succeeded)
                EditorGUIUtility.PingObject(result.Preset);
            return result;
        }

        // the JSON beside the preset, or a new file in Assets/ for a preset outside it — its path, or null when it could not
        // be written (the reason in the Console)
        internal static string ExportFile(FeedbackPreset preset)
        {
            string assetPath = AssetDatabase.GetAssetPath(preset);
            if (preset == null || string.IsNullOrEmpty(assetPath))
            {
                Debug.LogWarning(ExportHead + "not a Feedback Preset asset", preset);
                return null;
            }
            string json;
            try
            {
                json = FeedbackPresetJson.Export(preset);
            }
            catch (InvalidOperationException e)
            {
                Debug.LogWarning(ExportHead + e.Message, preset);
                return null;
            }
            string path = assetPath.StartsWith("Assets/", StringComparison.Ordinal)
                ? assetPath.Substring(0, assetPath.Length - Path.GetExtension(assetPath).Length) + ".json"
                : AssetDatabase.GenerateUniqueAssetPath("Assets/" + preset.name + ".json");
            try
            {
                File.WriteAllText(path, json);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning(ExportHead + path + " — " + e.Message, preset);
                return null;
            }
            AssetDatabase.ImportAsset(path);
            Debug.Log(ExportHead + assetPath + " → " + path, AssetDatabase.LoadMainAssetAtPath(path));
            return path;
        }
    }
}
