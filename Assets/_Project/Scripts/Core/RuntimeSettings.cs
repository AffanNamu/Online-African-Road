namespace ARO.Core
{
    /// <summary>
    /// The player's settings as the running game reads them. SettingsStore (Game) fills these from the saved settings at start-up and again whenever the
    /// player saves; the camera, audio, input, HUD, world and renderer read them. They sit in Core so assemblies that cannot see the settings model
    /// (vehicles, world) can still honour a setting. <see cref="Version"/> changes on every update so a component can poll it cheaply.
    /// </summary>
    public static class RuntimeSettings
    {
        public static float CameraShake = 1f, EngineVolume = 1f, TrafficVolume = 1f, MusicVolume = 0.6f, SteeringGain = 1f, FixedHour = -1f;
        /// <summary>The hour from the page address (?hour=noon, ?hour=17.6), for reproducible lighting screenshots; -1 when there is none. It beats the player's Time of Day setting.</summary>
        public static float TestHour = -1f;
        /// <summary>Test hook (smoke pages only, ?hourrate=): game hours that pass per real second after the truck has been frozen, starting from ?hour=. CI uses it to film a whole dusk or dawn in one run. -1 = off.</summary>
        public static float TestHourRate = -1f, TestHourRateT0 = -1f;
        /// <summary>Test hook (only on ?smoke= pages): a sky atmosphere thickness from ?atm=, so CI can render dawn and sunset at several thicknesses and the value is chosen from real frames. -1 when none.</summary>
        public static float TestAtmosphere = -1f;
        /// <summary>Test hook (only on ?smoke= pages): ?sky=gradient draws the custom gradient sky (ARO/SkyGradient) instead of the procedural one, so CI can render both and the choice is made from frames. False by default.</summary>
        public static bool TestSkyGradient;
        /// <summary>Test hook (only on ?smoke= pages): ?sky=procedural keeps Unity's procedural sky instead of the game's cloud sky (ARO/SkyClouds), so CI can render both and compare.</summary>
        public static bool TestSkyProcedural;
        /// <summary>Test hooks for the gradient sky study (smoke pages only): ?skyglow= scales the sun glow, ?skymid= moves the mid-colour stop, ?skyexp= bends the height curve. -1 = the model's own value.</summary>
        public static float TestSkyGlow = -1f, TestSkyMid = -1f, TestSkyExp = -1f;
        public static bool ShowPlayerNames = true, ShowMinimap = true, Shadows = true, PostProcessing = true, SpeedMph;
        public static string QualityPreference = "auto", TrafficChoice = "medium";
        /// <summary>Test hook (smoke pages only, ?style=hurried): a driving style in place of the route's own, so that CI can look at every style on any map. Null when none.</summary>
        public static string TestDrivingStyle;
        /// <summary>Test hook (smoke pages only, ?ebikes=1): the rule of Yola's city, only small electric motorcycles, on any map.</summary>
        public static bool TestSmallMotorcycles;
        public static int Version;

        /// <summary>What the renderer is actually using (written by the rendering rig, shown by the Settings page).</summary>
        public static string TierName = "", AntiAliasing = "", ViewDistance = "", TierSummary = "";
    }
}
