using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ARO.Editor
{
    /// <summary>
    /// The colour pictures of the building models in the web build: the same size and the same DXT blocks in the graphics chip, but stored crunched, which a download needs a good deal less for (the joined game of
    /// 2026-12-27 was 184 MB against a budget of 120). Normal maps are not crunched (that shows in the light on a wall) but
    /// taken at half their size: they were the largest pictures of the build, on the page and in a phone's memory, and hold only the soft relief of plaster and stone. The second web build for phones uses ETC2, the form of every phone's graphics
    /// chip that can be crunched too (ASTC cannot: 2026-12-30, 135 MB of pictures): ForPhones() imports them again for it, smaller, normal maps crunched as well. The phone apps have their own rule (PhoneTextures).
    /// </summary>
    public sealed class ContentTextureImporter : AssetPostprocessor
    {
        const int PhoneSize = 1024; const string Folder = "Assets/ThirdParty/", Menu = "Assets/_Project/Resources/UI/", Mark = "Temp/ARO_phone_textures";      // a file, not a field (Unity may import in helper processes), in the folder Unity empties when it closes

        void OnPreprocessTexture()
        {
            var t = (TextureImporter)assetImporter;
            if (Phones && assetPath.StartsWith(Menu, StringComparison.Ordinal) && assetPath.EndsWith(".jpg", StringComparison.Ordinal))
            {   // the large pictures of the menus: said for this platform by name, because the general setting was not taken for them (run 52860569228: 341 KB each, not crunched)
                t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "WebGL", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ETC_RGB4Crunched, textureCompression = TextureImporterCompression.Compressed, crunchedCompression = true, compressionQuality = 80 });
                return;
            }
            if (!assetPath.StartsWith(Folder, StringComparison.Ordinal)) return;
            if (assetPath.EndsWith("_Normal.png", StringComparison.Ordinal)) { int side = PngSide(assetPath); if (side >= 512) t.maxTextureSize = side / 2; if (Phones) { t.textureCompression = TextureImporterCompression.Compressed; t.crunchedCompression = true; t.compressionQuality = 80; } return; }
            if (t.textureType != TextureImporterType.Default || t.textureCompression == TextureImporterCompression.Uncompressed) return;
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL) t.maxTextureSize = Phones ? PhoneSize : 2048;      // the data file of phones: a building on a phone's screen never shows more than 1024 points of its picture, and the big ones were the larger half of the download
            bool crunch = EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL;
            t.crunchedCompression = crunch; if (crunch) t.compressionQuality = 70;
            if (Phones && Opaque(assetPath)) t.alphaSource = TextureImporterAlphaSource.None;      // half the memory (and less to download) for a picture nothing shows through
        }

        /// <summary>The shapes of the buildings for phones: stored with fewer digits (Low, well under a centimetre on a house), a good part of the download.</summary>
        void OnPreprocessModel() { if (Phones && assetPath.StartsWith(Folder, StringComparison.Ordinal)) ((ModelImporter)assetImporter).meshCompression = ModelImporterMeshCompression.Low; }

        /// <summary>The longer side of a PNG file, from its header (0 when it is none).</summary>
        static int PngSide(string path)
        {
            var b = new byte[24]; using (var f = File.OpenRead(path)) if (f.Read(b, 0, 24) < 24 || b[1] != 'P' || b[2] != 'N' || b[3] != 'G') return 0;
            int At(int i) => b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3]; return Math.Max(At(16), At(20));
        }

        /// <summary>A PNG that has the fourth channel but uses it nowhere (every point is solid). ETC2 keeps such a picture at twice the size of one without that channel.</summary>
        static bool Opaque(string path)
        {
            if (!path.EndsWith(".png", StringComparison.Ordinal)) return false; var t = new Texture2D(2, 2);
            try { if (!t.LoadImage(File.ReadAllBytes(path))) return false; foreach (var c in t.GetPixels32()) if (c.a < 255) return false; return true; }
            finally { UnityEngine.Object.DestroyImmediate(t); }
        }

        /// <summary>True from ForPhones() on, until the editor closes.</summary>
        internal static bool Phones => File.Exists(Mark);

        /// <summary>The pictures again for the data file of phones (ETC2, crunched, at most 1024 points).</summary>
        public static void ForPhones()
        {
            File.WriteAllText(Mark, "ETC2"); EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.ETC2; int n = 0;
            AssetDatabase.StartAssetEditing();
            try { foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/ThirdParty", "Assets/_Project/Resources/WorldMap", "Assets/_Project/Resources/UI" })) { AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate); n++; } }
            finally { AssetDatabase.StopAssetEditing(); }
            int shapes = 0; AssetDatabase.StartAssetEditing();
            try { foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/ThirdParty" })) { AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate); shapes++; } }
            finally { AssetDatabase.StopAssetEditing(); }
            Console.WriteLine($"[ARO] {shapes} models and {n} pictures imported again for phones");
        }
    }
}
