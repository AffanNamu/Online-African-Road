using System;
using System.IO;
using UnityEditor;

namespace ARO.Editor
{
    /// <summary>
    /// The colour pictures of the building models in the web build: the same size and the same DXT blocks in the graphics chip, but stored crunched, which a download needs a good deal less for (the joined game of
    /// 2026-12-27 was 184 MB against a budget of 120). Normal maps stay as they are: crunching them shows in the light on a wall. The second web build for phones uses ASTC, which knows no crunching: Plain() turns
    /// it off before that build. The phone apps have their own rule (PhoneTextures).
    /// </summary>
    public sealed class ContentTextureImporter : AssetPostprocessor
    {
        const int PhoneSize = 1024; const string Folder = "Assets/ThirdParty/", Off = "Temp/ARO_plain_textures";      // a file, not a field (Unity may import in helper processes), in the folder Unity empties when it closes

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder, StringComparison.Ordinal) || assetPath.EndsWith("_Normal.png", StringComparison.Ordinal)) return;
            var t = (TextureImporter)assetImporter; if (t.textureType != TextureImporterType.Default || t.textureCompression == TextureImporterCompression.Uncompressed) return;
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL) t.maxTextureSize = File.Exists(Off) ? PhoneSize : 2048;      // the data file of phones: a building on a phone's screen never shows more than 1024 points of its picture, and the big ones were the larger half of the download
            bool crunch = EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL && !File.Exists(Off);
            t.crunchedCompression = crunch; if (crunch) t.compressionQuality = 70;
        }

        /// <summary>From here on nothing is crunched, and what was is imported again.</summary>
        public static void Plain()
        {
            File.WriteAllText(Off, "ASTC"); int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/ThirdParty" }))
                if (AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) is TextureImporter t && (t.crunchedCompression || t.maxTextureSize > PhoneSize)) { t.crunchedCompression = false; if (t.maxTextureSize > PhoneSize) t.maxTextureSize = PhoneSize; t.SaveAndReimport(); n++; }
            Console.WriteLine($"[ARO] {n} pictures imported again without crunching");
        }
    }
}
