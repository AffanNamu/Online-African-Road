using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARO.Editor
{
    /// <summary>
    /// The phone apps (docs/PHONE_APPS.md): the same game as the web page, built for Android and for the iPhone and iPad by .github/workflows/phones.yml.
    /// Everything a phone needs is set here in code, because ProjectSettings holds almost nothing: name, app ID, number, icon, opening picture, landscape, processor, graphics.
    /// Arguments (all optional): -aroAppId, -aroAppName, -aroVersion, -aroNumber (a whole number that only goes up), -aroBundle 1 (also the .aab Google Play takes),
    /// -aroTestDevice 1 (also a second app for a pretend phone on the build machine, which takes the pictures), and the -androidKeystore... arguments GameCI passes on.
    /// </summary>
    public static class PhoneBuild
    {
        /// <summary>Only for test apps. The owner chooses the real ID before the first store upload: a store never lets it change afterwards.</summary>
        const string TestAppId = "com.africanroadsonline.test";
        const string Out = "Builds/Phones", Icons = "Assets/_Project/Generated/AppIcon";
        /// <summary>The address by which the build machine opens a test page in the pretend phone's app, as ?smoke= does in a browser. The app a player gets does not have it.</summary>
        public const string TestScheme = "aro-test";
        /// <summary>True only while the pretend phone's app is being built (read by PhoneTestManifest).</summary>
        public static bool ForTestDevice { get; private set; }

        public static void BuildAndroid()
        {
            if (!Begin(NamedBuildTarget.Android)) return;
            Directory.CreateDirectory(Out);
            Android(AndroidArchitecture.ARM64);
            EditorUserBuildSettings.buildAppBundle = false; bool ok = BuildScript.Player(BuildTarget.Android, Out + "/african-roads-online.apk", BuildOptions.None);
            if (ok && On("-aroBundle")) { EditorUserBuildSettings.buildAppBundle = true; ok = BuildScript.Player(BuildTarget.Android, Out + "/african-roads-online.aab", BuildOptions.None); EditorUserBuildSettings.buildAppBundle = false; }
            if (ok && On("-aroTestDevice"))
            {   // the pretend phone runs on the build machine's own kind of processor
                ForTestDevice = true; Android(AndroidArchitecture.X86_64); ok = BuildScript.Player(BuildTarget.Android, Out + "/pretend-phone.apk", BuildOptions.None); ForTestDevice = false;
            }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Two Xcode projects at most: Builds/Phones/ios for a real iPhone, and Builds/Phones/ios-simulator for the pretend one. A Mac turns them into apps.</summary>
        public static void BuildIos()
        {
            if (!Begin(NamedBuildTarget.iOS)) return;
            Directory.CreateDirectory(Out);
            Ios(iOSSdkVersion.DeviceSDK); bool ok = BuildScript.Player(BuildTarget.iOS, Out + "/ios", BuildOptions.None);
            if (ok && On("-aroTestDevice")) { ForTestDevice = true; Ios(iOSSdkVersion.SimulatorSDK); ok = BuildScript.Player(BuildTarget.iOS, Out + "/ios-simulator", BuildOptions.None); ForTestDevice = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool On(string arg) => BuildScript.Arg(arg) == "1";
        static string Or(string arg, string otherwise) { var v = BuildScript.Arg(arg); return string.IsNullOrWhiteSpace(v) || v.StartsWith("-") ? otherwise : v; }
        static int Number => int.TryParse(Or("-aroNumber", "1"), out int n) && n > 0 ? n : 1;

        /// <summary>The real content's prefabs, the scene, and what both phones share.</summary>
        static bool Begin(NamedBuildTarget phone)
        {
            foreach (var n in BlenderImport.KanoReviewBuilder.BuildProductionPrefabs()) Console.WriteLine("[Content] " + n);
            Console.WriteLine("[Content] realistic people " + (File.Exists("Assets/ThirdParty/ARO/Resources/People/people.bytes") ? "staged" : "NOT staged: the code-built figures ship"));
            if (!BuildScript.Prepare()) return false;

            string id = Or("-aroAppId", TestAppId);
            PlayerSettings.companyName = "African Roads Online"; PlayerSettings.productName = Or("-aroAppName", "African Roads Online").Replace('_', ' ');
            PlayerSettings.bundleVersion = Or("-aroVersion", "0.1." + Number);
            PlayerSettings.SetApplicationIdentifier(phone, id);
            PlayerSettings.SetScriptingBackend(phone, ScriptingImplementation.IL2CPP);          // both stores take only this kind; it is also the fast one
            PlayerSettings.SetIl2CppCodeGeneration(phone, Il2CppCodeGeneration.OptimizeSpeed);
            PlayerSettings.SetManagedStrippingLevel(phone, ManagedStrippingLevel.Low);
            PlayerSettings.stripEngineCode = true;

            // the game lies on its side, and turns with the phone from one side to the other
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.statusBarHidden = true;
            PlayerSettings.accelerometerFrequency = 60;      // steering by tilting

            Look(phone);
            AssetDatabase.SaveAssets();
            Console.WriteLine($"[Phone] {phone.TargetName}: {PlayerSettings.productName} {PlayerSettings.bundleVersion} number {Number}, app ID {id}{(id == TestAppId ? " (a TEST ID)" : "")}");
            return true;
        }

        static void Android(AndroidArchitecture processor)
        {
            PlayerSettings.Android.targetArchitectures = processor;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;          // Android 8 and newer
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;       // what Google Play asks of every new app since 31 August 2026
            PlayerSettings.Android.bundleVersionCode = Number;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.Android.startInFullscreen = true; PlayerSettings.Android.renderOutsideSafeArea = true;      // the picture reaches behind the camera hole; the buttons keep clear of it (TouchLayout)
            PlayerSettings.Android.optimizedFramePacing = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
// OpenGL ES 3 only, for now: every Android 8 phone has it, and it is the way the pretend phone can prove. Vulkan may be faster on newer phones; it joins once a real phone has shown it draws the same.
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

            // the key: the owner's own when it is in GitHub's secrets, otherwise the workflow's test key. Never one from this repository.
            string store = Or("-androidKeystoreName", null);
            PlayerSettings.Android.useCustomKeystore = store != null;
            if (store == null) { Console.WriteLine("[Phone] no key was given: signed with this machine's own debug key"); return; }
            PlayerSettings.Android.keystoreName = Path.GetFullPath(store); PlayerSettings.Android.keystorePass = BuildScript.Arg("-androidKeystorePass");
            PlayerSettings.Android.keyaliasName = BuildScript.Arg("-androidKeyaliasName"); PlayerSettings.Android.keyaliasPass = BuildScript.Arg("-androidKeyaliasPass");
        }

        static void Ios(iOSSdkVersion kind)
        {
            PlayerSettings.iOS.sdkVersion = kind;
            PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;      // GitHub's Macs have Apple's own processors
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.buildNumber = Number.ToString();
            PlayerSettings.iOS.appleEnableAutomaticSigning = false;                 // the workflow signs, with the owner's secrets
            PlayerSettings.iOS.requiresFullScreen = true;
            PlayerSettings.iOS.hideHomeButton = false; PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;      // a thumb at the edge steers; it does not leave the game at once
            PlayerSettings.iOS.iOSUrlSchemes = ForTestDevice ? new[] { TestScheme } : new string[0];
        }

        /// <summary>Icon and opening picture: the gold mark on near-black, the pictures drawn by tools/phones/make_icons.py. Without them the build goes on with Unity's own.</summary>
        static void Look(NamedBuildTarget phone)
        {
            PlayerSettings.SplashScreen.show = true; PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color32(10, 12, 17, 255);
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Static; PlayerSettings.SplashScreen.overlayOpacity = 0f;
            Texture2D whole = Picture("icon.png", false), back = Picture("icon_back.png", false), front = Picture("icon_front.png", false);
            if (whole == null || back == null || front == null) { Console.WriteLine("[Phone] no icon pictures (tools/phones/make_icons.py was not run): Unity's own icon is used"); return; }
            int set = 0;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(phone))
            {
                var icons = PlayerSettings.GetPlatformIcons(phone, kind);
                foreach (var i in icons) { if (i.maxLayerCount >= 2) i.SetTextures(back, front); else i.SetTexture(whole); set++; }      // Android 8 and newer cuts its own shape out of two layers
                PlayerSettings.SetPlatformIcons(phone, kind, icons);
            }
            Picture("splash.png", true); var mark = AssetDatabase.LoadAssetAtPath<Sprite>(Icons + "/splash.png");
            if (mark != null) PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2f, mark) };
            Console.WriteLine($"[Phone] {set} icon places filled, opening picture {(mark != null ? "ready" : "MISSING")}");
        }

        static Texture2D Picture(string file, bool sprite)
        {
            string path = Icons + "/" + file; if (!File.Exists(path)) return null;
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter t)
            {
                t.textureType = sprite ? TextureImporterType.Sprite : TextureImporterType.Default; if (sprite) t.spriteImportMode = SpriteImportMode.Single;
                t.mipmapEnabled = false; t.npotScale = TextureImporterNPOTScale.None; t.textureCompression = TextureImporterCompression.Uncompressed; t.maxTextureSize = 1024; t.alphaIsTransparency = true;
                t.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }

    /// <summary>
    /// Pictures on phones: ASTC with 6 x 6 blocks (3.6 bits a point) for every compressed picture of the models and the game, in place of Unity's own choice of 8 bits. A phone draws straight from this form, so the app
    /// is smaller AND the pictures take less than half the memory. A picture whose importer asked for no compression (icons, flags) or chose its own phone form (the world map) keeps it. The web build is untouched.
    /// </summary>
    public sealed class PhoneTextures : AssetPostprocessor
    {
        public override int GetPostprocessOrder() => 1000;      // after the importers that know a picture better
        void OnPreprocessTexture()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android && EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS) return;
            if (!assetPath.StartsWith("Assets/", StringComparison.Ordinal)) return;
            var t = (TextureImporter)assetImporter; if (t.textureCompression == TextureImporterCompression.Uncompressed) return;
            foreach (var name in new[] { "Android", "iPhone" })
            {
                var s = t.GetPlatformTextureSettings(name); if (s.overridden) continue;
                s.name = name; s.overridden = true; s.maxTextureSize = t.maxTextureSize; s.format = TextureImporterFormat.ASTC_6x6; s.compressionQuality = 50; t.SetPlatformTextureSettings(s);
            }
        }
    }

#if UNITY_ANDROID
    /// <summary>Gives the pretend phone's app, and only that one, the address by which the build machine opens a test page.</summary>
    public sealed class PhoneTestManifest : UnityEditor.Android.IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if (!PhoneBuild.ForTestDevice) return;
            string file = Path.Combine(path, "src/main/AndroidManifest.xml"), text = File.ReadAllText(file);
            const string end = "</intent-filter>"; int at = text.IndexOf(end, StringComparison.Ordinal);
            if (at < 0) throw new BuildFailedException("the app's manifest has no intent-filter to stand beside");
            File.WriteAllText(file, text.Insert(at + end.Length, "<intent-filter><action android:name=\"android.intent.action.VIEW\"/><category android:name=\"android.intent.category.DEFAULT\"/>" +
                "<category android:name=\"android.intent.category.BROWSABLE\"/><data android:scheme=\"" + PhoneBuild.TestScheme + "\"/></intent-filter>"));
            Console.WriteLine("[Phone] test address added to the pretend phone's app");
        }
    }
#endif
}
