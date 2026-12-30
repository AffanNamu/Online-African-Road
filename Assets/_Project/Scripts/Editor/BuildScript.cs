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
            _vehiclesBeside = true; Build(BuildTarget.WebGL, "Builds/WebGL");
        }
        static bool _vehiclesBeside;      // a page with the real content: the vehicle files lie beside the game, so a player downloads the ones on the road and not all of them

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
        /// The same web build a second time with the pictures in ETC2, a form that every phone's graphics chip reads by itself; the DXT of a computer would be unpacked in the phone's memory (four to eight times the size, and Safari closes a page
        /// that takes too much). Only the data file is kept, beside the first one, and the page picks the right one (Unity manual, "Texture compression in Web"). CI asks for it with -phoneTextures.
        /// </summary>
        static bool PhoneData(string[] scenes, string output)
        {
            ContentTextureImporter.ForPhones();
            string second = output + "Phone", name = Path.GetFileName(output);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = second, target = BuildTarget.WebGL, options = BuildOptions.None, subtarget = (int)WebGLTextureSubtarget.ETC2 });
            Console.WriteLine($"Build for phones {report.summary.result}: {report.summary.totalSize / 1048576} MB in {report.summary.totalTime}"); if (report.summary.result != BuildResult.Succeeded) return false;
            string from = Directory.GetFiles(Path.Combine(second, "Build"), "*.data*").First(), ext = Path.GetFileName(from).Substring((name + "Phone").Length), first = name + ext, phone = name + "_Phone" + ext; File.Copy(from, Path.Combine(output, "Build", phone), true); Directory.Delete(second, true);
            string page = Path.Combine(output, "index.html"), html = File.ReadAllText(page), plain = "\"/" + first + "\""; if (!html.Contains(plain)) { Console.Error.WriteLine("[ARO] the page does not name " + plain); return false; }
            html = html.Replace(plain, "(window.aroPhone ? \"/" + phone + "\" : " + plain + ")").Replace("</head>", "    <script>" + PickPhone + "</script>\n  </head>"); File.WriteAllText(page, html); return true;
        }
        const string PickPhone = "window.aroPhone = (() => { if (/[?&]textures=phone/.test(location.search)) return true; try { const c = document.createElement('canvas'), g = c.getContext('webgl2'); if (!g) return false; const has = n => !!g.getExtension(n), phone = has('WEBGL_compressed_texture_etc') && !has('WEBGL_compressed_texture_s3tc'); const l = g.getExtension('WEBGL_lose_context'); if (l) l.loseContext(); return phone; } catch (e) { return false; } })();";

        const int PhoneMemoryMb = 320; const string VehiclesIn = "Assets/ThirdParty/ARO/Resources/Vehicles", VehiclesAside = "Library/VehicleFiles";

        /// <summary>The code small instead of quickly built (69 MB of WebAssembly, which a phone compiles and keeps in memory): the setting Unity's manual gives for a finished web game. By name, because the class is only there in an editor with the web module.</summary>
        static void SmallCode()
        {
            PlayerSettings.SetIl2CppCodeGeneration(UnityEditor.Build.NamedBuildTarget.WebGL, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize);
            var p = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEditor.WebGL.UserBuildSettings")).FirstOrDefault(t => t != null)?.GetProperty("codeOptimization"); if (p == null) { Console.WriteLine("[ARO] no code optimization setting in this editor"); return; }
            var was = p.GetValue(null); p.SetValue(null, Enum.Parse(p.PropertyType, "DiskSize")); Console.WriteLine($"[ARO] web code: {was} -> {p.GetValue(null)}");
        }

        /// <summary>Takes the vehicle files (a hundred MB) out of the data file; the page reads the ones it needs from its own folder (Vehicles.VehicleFiles).</summary>
        static void VehiclesOut()
        {
            if (!Directory.Exists(VehiclesIn)) return; Directory.CreateDirectory(VehiclesAside);
            foreach (var f in Directory.GetFiles(VehiclesIn, "*.bytes")) { var to = Path.Combine(VehiclesAside, Path.GetFileName(f)); File.Copy(f, to, true); File.Delete(f); File.Delete(f + ".meta"); } AssetDatabase.Refresh();
        }

        /// <summary>Puts them back into the project and, packed, beside the finished page; the page fetches the traffic and the chosen vehicle while the game itself is still on its way.</summary>
        static void VehiclesBack(string output)
        {
            if (!Directory.Exists(VehiclesAside)) return; long all = 0; var files = Directory.GetFiles(VehiclesAside, "*.bytes"); string to = output == null ? null : Path.Combine(output, "StreamingAssets", "Vehicles"); if (to != null) Directory.CreateDirectory(to);
            foreach (var f in files)
            {
                string name = Path.GetFileName(f); if (to != null) { var b = File.ReadAllBytes(f); using (var o = File.Create(Path.Combine(to, name + ".gz"))) { using (var z = new System.IO.Compression.GZipStream(o, System.IO.Compression.CompressionLevel.Optimal, true)) z.Write(b, 0, b.Length); all += o.Length; } }
                File.Copy(f, Path.Combine(VehiclesIn, name), true); File.Delete(f);
            }
            AssetDatabase.Refresh(); if (output == null || files.Length == 0) return; Console.WriteLine($"Vehicle files beside the game: {files.Length}, {all / 1048576} MB packed");
            string page = Path.Combine(output, "index.html"), traffic = string.Join(",", files.Select(f => Path.GetFileNameWithoutExtension(f)).Where(n => n.EndsWith("_traffic")).Select(n => "'" + n + "'")), bodies = string.Join(",", files.Select(f => Path.GetFileNameWithoutExtension(f)).Where(n => n.StartsWith("trailer_") && !n.EndsWith("_traffic")).Select(n => "'" + n + "'"));
            File.WriteAllText(page, File.ReadAllText(page).Replace("</head>", "    <script>(() => { const all = [" + traffic + "], v = (/[?&]vehicle=([a-z0-9_]+)/.exec(location.search) || [])[1], files = window.aroFiles = {}, t = (/[?&]trailer=([a-z0-9_]+)/.exec(location.search) || [])[1]; if (t) all.unshift(t); else if (/^aro_titan/.test(v || '') && /[?&]bodies=1/.test(location.search)) all.unshift(" + bodies + "); if (v) all.unshift(v); for (const n of all) { const f = n + '.bytes.gz'; fetch('StreamingAssets/Vehicles/' + f).then(r => r.ok ? r.arrayBuffer() : null).then(b => { if (b && window.aroFiles) files[f] = new Uint8Array(b); }).catch(() => { }); } setTimeout(() => { window.aroFiles = null; }, 240000); })();</script>\n  </head>"));
        }

        static void Build(BuildTarget target, string output)
        {
            if (!Prepare()) return;
            // Static hosts (GitHub Pages, S3, itch.io) rarely send Content-Encoding for .gz files; the fallback loader decompresses in JS instead.
            if (target == BuildTarget.WebGL) PlayerSettings.WebGL.decompressionFallback = true;
            // test builds (-functionNames file): the names of the functions in a file of their own (Build/*.symbols.json), so that a stand-still in a browser can be read
            if (target == BuildTarget.WebGL && Arg("-functionNames") == "file") PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.External;
            if (target == BuildTarget.WebGL) SmallCode();      // every web build: players pay for their data, and what the checks drive is what players get
            bool phones = target == BuildTarget.WebGL && Environment.GetCommandLineArgs().Contains("-phoneTextures");
            if (phones)
            {   // docs/TOUCH_CONTROLS.md, "The memory of a phone": the game's memory has its size from the start (Safari copies the whole of it whenever it grows, in the middle of a drive), and grows in small steps after that
                PlayerSettings.WebGL.initialMemorySize = PhoneMemoryMb; PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Linear; PlayerSettings.WebGL.linearMemoryGrowthStep = 32; PlayerSettings.WebGL.dataCaching = false;
            }
            bool beside = target == BuildTarget.WebGL && (phones || _vehiclesBeside); if (beside) VehiclesOut();
            bool ok = Player(target, output, BuildOptions.None);
            if (target == BuildTarget.WebGL && ok) { WebBrand.Apply(output); if (phones) ok = PhoneData(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(), output); }
            if (beside) VehiclesBack(ok ? output : null);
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
