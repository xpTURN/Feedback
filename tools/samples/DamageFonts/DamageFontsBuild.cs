using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

// tools/samples/damage_fonts.py --assets: each skin's atlas PNG in Assets/DamageFonts and its glyph table (JSON in
// DAMAGE_FONTS_GLYPHS) become a static TMP font asset beside it — the PNG as its atlas (not a sub-asset), a
// TextMeshPro/Sprite material (RGBA × vertex color) as its one sub-asset, render mode RASTER (a COLOR mode turns the vertex
// color white). An asset already there is rebuilt in place. The lines of DamageFontsBuild.txt end with OK when every skin
// was built and reads back whole
public static class DamageFontsBuild
{
    const string Folder = "Assets/DamageFonts";
    const string Result = "DamageFontsBuild.txt";

    [Serializable] class Face { public float pointSize, lineHeight, ascentLine, capLine, meanLine, baseline, descentLine; }
    [Serializable] class GlyphRow { public int unicode, index, x, y, w, h; public float bearingX, bearingY, advance; }
    [Serializable] class Table { public string name; public int atlasWidth, atlasHeight, padding; public Face face; public GlyphRow[] glyphs; }

    public static void Run()
    {
        var lines = new StringBuilder();
        bool ok = true;
        try
        {
            string glyphs = Environment.GetEnvironmentVariable("DAMAGE_FONTS_GLYPHS");
            string[] skins = (Environment.GetEnvironmentVariable("DAMAGE_FONTS_SKINS") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (skins.Length == 0 || string.IsNullOrEmpty(glyphs))
                throw new InvalidOperationException("DAMAGE_FONTS_GLYPHS and DAMAGE_FONTS_SKINS are not set");
            foreach (string skin in skins)
            {
                var table = JsonUtility.FromJson<Table>(File.ReadAllText(Path.Combine(glyphs, skin + ".json")));
                string problem = Build(skin, table);
                lines.AppendLine(problem == null ? $"built {skin}: {table.glyphs.Length} glyphs, atlas {table.atlasWidth}x{table.atlasHeight}" : $"failed {skin}: {problem}");
                ok &= problem == null;
            }
            AssetDatabase.SaveAssets();
        }
        catch (Exception e)
        {
            lines.AppendLine("failed: " + e);
            ok = false;
        }
        if (ok)
            lines.AppendLine("OK");
        File.WriteAllText(Result, lines.ToString());
        EditorApplication.Exit(ok ? 0 : 1);
    }

    static string Build(string skin, Table table)
    {
        string png = Folder + "/" + skin + ".png";
        var importer = AssetImporter.GetAtPath(png) as TextureImporter;
        if (importer == null)
            return "no atlas " + png;
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = true;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = skin == "Pixel" ? FilterMode.Point : FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 2048;
        importer.isReadable = false;
        importer.SaveAndReimport();
        var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
        if (atlas == null || atlas.width != table.atlasWidth || atlas.height != table.atlasHeight)
            return "the atlas is not " + table.atlasWidth + "x" + table.atlasHeight;

        string path = Folder + "/" + skin + ".asset";
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (font == null)
        {
            font = ScriptableObject.CreateInstance<TMP_FontAsset>();
            font.name = skin;
            AssetDatabase.CreateAsset(font, path);
        }
        var face = new FaceInfo
        {
            familyName = skin,
            styleName = "Regular",
            pointSize = (int)table.face.pointSize,
            scale = 1f,
            lineHeight = table.face.lineHeight,
            ascentLine = table.face.ascentLine,
            capLine = table.face.capLine,
            meanLine = table.face.meanLine,
            baseline = table.face.baseline,
            descentLine = table.face.descentLine,
            underlineOffset = table.face.descentLine * 0.5f,
            underlineThickness = table.face.capLine * 0.06f,
            strikethroughOffset = table.face.meanLine * 0.5f,
            strikethroughThickness = table.face.capLine * 0.06f,
            superscriptOffset = table.face.capLine * 0.5f,
            superscriptSize = 0.5f,
            subscriptOffset = table.face.descentLine * 0.5f,
            subscriptSize = 0.5f,
            tabWidth = table.face.capLine,
        };
        font.faceInfo = face;
        font.glyphTable.Clear();
        font.characterTable.Clear();
        foreach (GlyphRow row in table.glyphs)
        {
            var glyph = new Glyph((uint)row.index, new GlyphMetrics(row.w, row.h, row.bearingX, row.bearingY, row.advance),
                new GlyphRect(row.x, row.y, row.w, row.h), 1f, 0);
            font.glyphTable.Add(glyph);
            font.characterTable.Add(new TMP_Character((uint)row.unicode, font, glyph));
        }

        Material material = font.material;
        var shader = Shader.Find("TextMeshPro/Sprite");
        if (shader == null)
            return "no TextMeshPro/Sprite shader (TMP Essential Resources)";
        if (material == null || AssetDatabase.GetAssetPath(material) != path)
        {
            material = new Material(shader);
            AssetDatabase.AddObjectToAsset(material, font);
        }
        material.shader = shader;
        material.name = skin + " Material";
        material.SetTexture("_MainTex", atlas);
        font.material = material;
        font.atlasTextures = new[] { atlas };
        font.atlasPopulationMode = AtlasPopulationMode.Static;

        var so = new SerializedObject(font);
        so.FindProperty("m_AtlasWidth").intValue = table.atlasWidth;
        so.FindProperty("m_AtlasHeight").intValue = table.atlasHeight;
        so.FindProperty("m_AtlasPadding").intValue = table.padding;
        so.FindProperty("m_AtlasRenderMode").intValue = (int)GlyphRenderMode.RASTER;
        so.FindProperty("m_Version").stringValue = "1.1.0";
        so.ApplyModifiedPropertiesWithoutUndo();
        font.ReadFontAssetDefinition();
        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssets();

        var missing = new List<char>();
        foreach (GlyphRow row in table.glyphs)
            if (!font.characterLookupTable.TryGetValue((uint)row.unicode, out TMP_Character c) || c.glyph == null || c.glyph.index != (uint)row.index)
                missing.Add((char)row.unicode);
        return missing.Count == 0 ? null : "characters that do not read back: " + new string(missing.ToArray());
    }
}
