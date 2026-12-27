using System;
using System.IO;
using System.Linq;
using ARO.Backend;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace ARO.Editor
{
    /// <summary>Headless build entry points for CI: -executeMethod ARO.Editor.BuildScript.BuildWebGL</summary>
    public static class BuildScript
    {
        public static void BuildWebGL() => Build(BuildTarget.WebGL, "Builds/WebGL");
        /// <summary>The Kano street review build (private assets present under Assets/ThirdParty/ARO): builds the prefabs and the review prefab, then the WebGL player.</summary>
        public static void BuildKanoReviewWebGL()
        {
            foreach (var n in ARO.Editor.BlenderImport.KanoReviewBuilder.BuildReview()) Console.WriteLine("[KanoReviewBuilder] " + n);
            Build(BuildTarget.WebGL, "Builds/WebGL");
        }

        /// <summary>The playable build with the real content (owner decision of 2026-11-16): the real building models staged by tools/blender/build_content.sh become the production prefabs of the
        /// route props that have one, and the realistic people staged under Resources/People ship with it. Without staged content it builds exactly what BuildWebGL builds.</summary>
        public static void BuildWebGLWithContent()
        {
            foreach (var n in ARO.Editor.BlenderImport.KanoReviewBuilder.BuildProductionPrefabs()) Console.WriteLine("[Content] " + n);
            Console.WriteLine("[Content] realistic people " + (System.IO.File.Exists("Assets/ThirdParty/ARO/Resources/People/people.bytes") ? "staged" : "NOT staged: the code-built figures ship"));
            Build(BuildTarget.WebGL, "Builds/WebGL");
        }

        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/AfricanRoads.exe");

        /// <summary>
        /// CI passes `-supabaseUrl <url> -supabaseAnonKey <anon key>` (GitHub variable/secret) so the player is built already pointing at the
        /// backend, with nothing committed to git. Only the PUBLIC anon key is ever accepted here. Without the args the game runs unconfigured.
        /// </summary>
        static void ApplyBackendConfigFromArgs()
        {
            string url = Arg("-supabaseUrl"), key = Arg("-supabaseAnonKey");
            if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(key)) { Console.WriteLine("[ARO] No backend args: building unconfigured."); return; }
            if (key.Count(c => c == '.') != 2) { Console.Error.WriteLine("[ARO] -supabaseAnonKey is not a JWT; refusing to bake it into the build."); EditorApplication.Exit(3); return; }
            Directory.CreateDirectory("Assets/_Project/Resources");
            const string path = "Assets/_Project/Resources/BackendConfig.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<BackendConfig>(path);
            if (cfg == null) { cfg = UnityEngine.ScriptableObject.CreateInstance<BackendConfig>(); AssetDatabase.CreateAsset(cfg, path); }
            cfg.supabaseUrl = url.TrimEnd('/'); cfg.anonKey = key;
            EditorUtility.SetDirty(cfg); AssetDatabase.SaveAssets();
            Console.WriteLine("[ARO] BackendConfig written for " + cfg.supabaseUrl);
        }

        internal static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        /// <summary>
        /// The same web build a second time with the pictures in ASTC, the only form a phone's graphics chip reads by itself; the DXT of a computer would be unpacked in the phone's memory (four to eight times the size, and Safari closes a page
        /// that takes too much). Only the data file is kept, beside the first one, and the page picks the right one (Unity manual, "Texture compression in Web"). CI asks for it with -phoneTextures.
        /// </summary>
        static bool PhoneData(string[] scenes, string output)
        {
            ContentTextureImporter.Plain();
            string second = output + "Phone", name = Path.GetFileName(output);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = second, target = BuildTarget.WebGL, options = BuildOptions.None, subtarget = (int)WebGLTextureSubtarget.ASTC });
            Console.WriteLine($"Build for phones {report.summary.result}: {report.summary.totalSize / 1048576} MB in {report.summary.totalTime}"); if (report.summary.result != BuildResult.Succeeded) return false;
            string from = Directory.GetFiles(Path.Combine(second, "Build"), "*.data*").First(), ext = Path.GetFileName(from).Substring((name + "Phone").Length), first = name + ext, phone = name + "_Phone" + ext; File.Copy(from, Path.Combine(output, "Build", phone), true); Directory.Delete(second, true);
            string page = Path.Combine(output, "index.html"), html = File.ReadAllText(page), plain = "\"/" + first + "\""; if (!html.Contains(plain)) { Console.Error.WriteLine("[ARO] the page does not name " + plain); return false; }
            html = html.Replace(plain, "(window.aroPhone ? \"/" + phone + "\" : " + plain + ")").Replace("</head>", "    <script>" + PickPhone + "</script>\n  </head>"); File.WriteAllText(page, html); return true;
        }
        const string PickPhone = "window.aroPhone = (() => { if (/[?&]textures=phone/.test(location.search)) return true; try { const c = document.createElement('canvas'), g = c.getContext('webgl2'); if (!g) return false; const has = n => !!g.getExtension(n), phone = has('WEBGL_compressed_texture_astc') && !has('WEBGL_compressed_texture_s3tc'); const l = g.getExtension('WEBGL_lose_context'); if (l) l.loseContext(); return phone; } catch (e) { return false; } })();";

        static void Build(BuildTarget target, string output)
        {
            if (!Prepare()) return;
            // Static hosts (GitHub Pages, S3, itch.io) rarely send Content-Encoding for .gz files; the fallback loader decompresses in JS instead.
            if (target == BuildTarget.WebGL) PlayerSettings.WebGL.decompressionFallback = true;
            // test builds (-functionNames file): the names of the functions in a file of their own (Build/*.symbols.json), so that a stand-still in a browser can be read
            if (target == BuildTarget.WebGL && Arg("-functionNames") == "file") PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.External;
            bool ok = Player(target, output, BuildOptions.None);
            if (target == BuildTarget.WebGL && ok) { WebBrand.Apply(output); if (Environment.GetCommandLineArgs().Contains("-phoneTextures")) ok = PhoneData(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(), output); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Headless CI has no human to click the menu: links the cloud project, generates the scene, materials and URP asset, and writes the backend's public address. False when there is nothing to build (the editor is then closing).</summary>
        internal static bool Prepare()
        {
            ProjectLinker.Apply();
            SceneBuilder.Build();
            ApplyBackendConfigFromArgs();
            if (EditorBuildSettings.scenes.Any(s => s.enabled)) return true;
            Console.Error.WriteLine("Scene generation produced no scenes."); EditorApplication.Exit(2); return false;
        }

        /// <summary>One player from the prepared project. True when it was built.</summary>
        internal static bool Player(BuildTarget target, string output, BuildOptions options)
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(), locationPathName = output, target = target, options = options
            });
            Console.WriteLine($"Build {report.summary.result}: {output} {report.summary.totalSize / 1048576} MB in {report.summary.totalTime}");
            return report.summary.result == BuildResult.Succeeded;
        }
    }
}
