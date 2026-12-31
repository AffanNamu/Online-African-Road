using System.Collections.Generic;
using ARO.Backend;
using ARO.Multiplayer;
using ARO.Vehicles;
using ARO.World;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>Single entry point placed in the Bootstrap scene. Wires services, world, driving and UI.</summary>
    public class GameBootstrap : MonoBehaviour
    {
        public RouteDefinition route;
        public VehicleDefinition[] vehicleDefinitions;
        public Material roadGood, roadWorn, roadDamaged, ground, truckBody, truckWheel, marker;
        public Material[] buildingMats;

        void Start()
        {
            Application.targetFrameRate = 60;
            var cfg = Resources.Load<BackendConfig>("BackendConfig");
            if (cfg == null) { cfg = ScriptableObject.CreateInstance<BackendConfig>(); Debug.LogWarning("[Boot] No Resources/BackendConfig asset - running unconfigured."); }
            if (ARO.NetCore.BackendOverride.TryParse(Application.absoluteURL, out string overrideUrl, out string overrideKey))
            {   // CI only: the page is on loopback and points at a throw-away backend. Never honoured on a public page (see BackendOverride).
                cfg = Instantiate(cfg); cfg.supabaseUrl = overrideUrl; cfg.anonKey = overrideKey; Debug.Log("[Boot] backend overridden by a loopback test page: " + overrideUrl);
            }
            Debug.Log($"[Boot] African Roads Online starting, backend {(cfg.IsConfigured ? "configured" : "NOT configured")}.");
            var worldModel = WorldMapScreen.Model();   // the server's route/city state decides what is open; until it answers the model fails closed (the offline map preview is the only exception)
            if (worldModel != null) worldModel.RequireServerState = !SmokeMode.WorldMap;
            var svc = new GameServices(cfg);

            // Route data first (the streamer, traffic and the vehicle spawn all depend on it), then the rendering foundation.
            var testRoute = SmokeMode.TestRoute;     // smoke pages only: an engine test corridor (Resources/Routes) instead of Lagos to Ibadan
            DriveRegionStore.SetCurrent(null);       // static: a world reload must not keep the previous world's region
            if (testRoute != null) { var ta = Resources.Load<TextAsset>("Routes/" + testRoute + ".route"); if (ta != null) { route.Use(ta); Debug.Log("[Smoke] driving the test corridor " + testRoute); } else Debug.LogWarning("[Smoke] no route data for " + testRoute); }
            else if (!SmokeMode.Drive && !SmokeMode.WorldMap && !SmokeMode.KanoStreet)
            {   // the player's choice of where to drive (Lagos to Ibadan or Kano city); test pages ignore it. The data is always given explicitly: the route asset outlives a world reload.
                var choice = DriveRegionStore.Stored(); var ta = Resources.Load<TextAsset>("Routes/" + choice.RouteId + ".route");
                if (ta == null && choice.RouteId != ARO.NetCore.DriveRegions.Shipped) { Debug.LogWarning("[Route] no route data for the stored choice " + choice.RouteId + "; driving the shipped road"); choice = ARO.NetCore.DriveRegions.Get(null); ta = Resources.Load<TextAsset>("Routes/" + choice.RouteId + ".route"); }
                if (ta != null) { route.Use(ta); DriveRegionStore.SetCurrent(choice); if (choice.RouteId != ARO.NetCore.DriveRegions.Shipped) Debug.Log("[Route] the player chose " + choice.Name + " (" + choice.RouteId + ")"); }
            }
            bool haveModel = route.Prepare();
            Light sun = null;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) { sun = l; break; }
            var rig = new GameObject("RenderingRig").AddComponent<RenderingRig>(); rig.Init(Camera.main, sun);
            var tier = rig.Tier;
            var worldMats = haveModel ? WorldMaterials.Create(roadGood, route.Model.Spec.terrain != null ? route.Model.Spec.terrain.materialByZone : null) : null;
            if (worldMats != null) StartCoroutine(ScannedTextures.Load(worldMats, tier.Name == "low"));     // real scanned road surfaces, streamed after start-up (CC0, fetched by CI)

            var streamer = new GameObject("ChunkStreamer").AddComponent<ChunkStreamer>();
            streamer.route = route; streamer.roadGood = roadGood; streamer.roadWorn = roadWorn; streamer.roadDamaged = roadDamaged;
            streamer.groundMat = ground; streamer.buildingMats = buildingMats; streamer.materials = worldMats; streamer.tier = tier;
            // RB-15 (owner approval 2026-11-16): the real buildings are drawn with GPU instancing; ?instancing=0 on a test page draws them as prefab instances for comparison
            PropInstancer.Enabled = !(Application.absoluteURL != null && Application.absoluteURL.Contains("smoke=") && Application.absoluteURL.Contains("instancing=0"));
            streamer.instancer = new GameObject("PropInstancer").AddComponent<PropInstancer>(); streamer.instancer.tier = tier;
            Debug.Log("[Instancing] " + (PropInstancer.Enabled ? "on: real buildings are drawn with GPU instancing" : "off (?instancing=0): real buildings are prefab instances"));

            var defs = new Dictionary<string, VehicleDefinition>();
            foreach (var d in vehicleDefinitions) defs[d.id] = d;
            foreach (var spec in ARO.NetCore.VehicleCatalog.All) if (!spec.Existing && !defs.ContainsKey(spec.Id)) defs[spec.Id] = VehicleDefinition.FromSpec(spec);      // the newer vehicles: figures from the catalog, look from their vehicle file

            var drive = new GameObject("DrivingSession").AddComponent<DrivingSession>();
            drive.Init(svc, route, defs, truckBody, truckWheel, marker, streamer);
            // Networked puppets are built from the same definitions/materials as the local vehicle.
            NetVisualContext.Definitions = defs; NetVisualContext.BodyMaterial = truckBody; NetVisualContext.WheelMaterial = truckWheel;
            NetVisualContext.LocalVehicle = () => drive.Vehicle;
            NetVisualContext.LocalName = () => svc.Profile != null ? svc.Profile.display_name : SmokeMode.NetName ?? "Driver";
            NetVisualContext.LocalId = () => svc.Profile != null ? svc.Profile.id : RoadPeople.TestId;
            NetVisualContext.LocalLook = () => ARO.NetCore.DriverLook.For(svc.Profile != null ? svc.Profile.id : SmokeMode.NetName);
            NetVisualContext.InConvoy = () => !svc.Session.IsStreet; NetVisualContext.Say = m => drive.Say(m, 6f, ARO.NetCore.Severity.Warning);
            NetVisualContext.LocalTrailer = () => TrailerYard.Current != null ? TrailerYard.Current.On : null; NetVisualContext.LocalTrailerNet = () => TrailerYard.Current != null ? (TrailerYard.Current.NetBody, TrailerYard.Current.NetBend) : ((byte)0, (sbyte)0);
            drive.VehicleSpawned += v => DriverDresser.Dress(v.gameObject, NetVisualContext.LocalLook());      // the player's own arms wear what the others see
            new GameObject("StreetOnline").AddComponent<StreetOnline>().Init(svc, drive);      // real players on the same road (docs/MULTIPLAYER.md)
            if (haveModel) new GameObject("AdService").AddComponent<AdService>().Init(svc, route, streamer, SmokeMode.AdTest);      // advertising is optional: off without a backend, silent when the service is down
            var hud = new GameObject("Hud").AddComponent<Hud>(); hud.Init(drive, svc);
            var bus = new GameObject("BusSession").AddComponent<BusSession>(); bus.Init(svc, drive); hud.Bus = bus;
            var pump = new GameObject("PumpStop").AddComponent<PumpStop>(); pump.Init(drive, svc, truckWheel); hud.Pump = pump;     // P1: refuel at a pump (the hose takes the tyre rubber's material)
            var help = new GameObject("RoadsideHelp").AddComponent<RoadsideHelp>(); help.Init(drive);      // a broken, stuck or empty vehicle: the call for help, the recovery truck, the garage
            var flow = new GameObject("GameFlow").AddComponent<GameFlow>(); flow.Init(svc, drive, hud, bus);

            var yard = new GameObject("YardTrucks").AddComponent<YardTrucks>();      // the other trucks of the depot
            if (haveModel)
            {   // open water and the far skyline (a route that has them), and the loading map between the areas of a city. On a test page the loading map is off for Kano (its tests are older than it) unless with ?area=1.
                AreaLoader loader = null; WaterSheet.Create(route, worldMats); FarHills.Create(route, worldMats, tier.Name == "low" ? 0.35f : tier.Name == "medium" ? 0.65f : 1f); if (PropInstancer.Enabled) streamer.instancer.SetSkyline(ARO.NetCore.Railway.WithRails(route.Model.Spec), streamer.chunkSize, tier.Name == "low" ? 8 : tier.Name == "medium" ? 16 : 40);
                if (PropInstancer.Enabled) streamer.instancer.SetFleets(route.Model.Spec.fleets, tier.Name == "low" ? 0.6f : tier.Name == "medium" ? 0.8f : 1f);     // ships, boats and trains
                bool test = SmokeMode.Drive && SmokeMode.Place == null && route.Model.Water == null && !ARO.NetCore.HillGeometry.Any(route.Model.Spec) && !Application.absoluteURL.Contains("area=1");
                if (!test && !(SmokeMode.Drive && Application.absoluteURL.Contains("area=0"))) loader = AreaLoader.Create(drive, streamer, route, () => svc.Session.State == ARO.NetCore.SessionState.InSession, ARO.NetCore.DriveRegions.Get(route.Model.Spec.routeId).Name);
                FountainWater.Create(route, tier.Name == "low" ? 110 : tier.Name == "medium" ? 200 : 320, tier.Name == "low" ? 90f : 150f);     // the running water of the roundabouts
                if (loader != null) loader.Also = () => drive.Vehicle == null || yard.ReadyAt(drive.Vehicle.transform.position);
                RoadEndWalls.Build(route); var gates = GateKeeper.Create(drive, route); if (gates != null) { gates.Blocked = flow.CannotTravel; gates.Go = flow.TravelTo; }           // the roads on to the next maps
                if (GateKeeper.TravelCover.Up) { if (loader != null) loader.Ready += GateKeeper.TravelCover.Hide; else drive.VehicleSpawned += v => GateKeeper.TravelCover.Hide(); }
                if (CityCam.TryParse(SmokeMode.Cams, out var camAt, out var camLook)) { var cc = new GameObject("CityCam").AddComponent<CityCam>(); cc.Drive = drive; cc.Loader = loader; cc.At = camAt; cc.Look = camLook; }
            }

            // Ambient traffic (pooled, quality-scaled); follows the player's vehicle once spawned.
            var traffic = new GameObject("Traffic").AddComponent<TrafficManager>();
            traffic.route = route; traffic.bodyTemplate = truckBody; traffic.tier = tier;
            if (Application.absoluteURL != null && Application.absoluteURL.Contains("smoke=")) { var ms = System.Text.RegularExpressions.Regex.Match(Application.absoluteURL, "[?&]style=([a-z]+)"); if (ms.Success) ARO.Core.RuntimeSettings.TestDrivingStyle = ms.Groups[1].Value; ARO.Core.RuntimeSettings.TestSmallMotorcycles = Application.absoluteURL.Contains("ebikes=1"); }
            yard.Init(haveModel ? route.Model : null, traffic);
            new GameObject("TrailerYard").AddComponent<TrailerYard>().Init(drive, traffic);      // the bodies of the long trucks: silent unless the player drives a head
            var desk = new GameObject("ContractDesk").AddComponent<ContractDesk>(); desk.Init(drive, svc, route);      // loads for other cities, from the depot of every map (docs/CONTRACTS.md)
            new GameObject("WarehouseStop").AddComponent<WarehouseStop>().Init(drive, svc, flow.AcceptHere);      // a head alone may take a job at any warehouse it stops at
            var voices = new GameObject("TrafficVoices").AddComponent<TrafficVoices>(); voices.Init(traffic);      // horns, hands and words of the computer drivers
            var stands = new GameObject("RoadsideStands").AddComponent<StandRenderer>(); stands.Init(streamer, traffic); pump.Tyres = stands.gameObject.AddComponent<TyreStop>(); pump.Tyres.Init(drive, svc, stands);      // the tyre menders beside the streets
            if (streamer.instancer != null) new GameObject("ParkedCars").AddComponent<ParkedCars>().Init(streamer.instancer, traffic);      // the rows of parked cars near the player: the same models, nobody inside
            drive.VehicleSpawned += v => { traffic.player = v.transform; if (SmokeMode.Drive && (SmokeMode.StartMetres > 0f || SmokeMode.StartSite != null) || drive.StartSlot > 0) traffic.ClearAgents(); };   // a test truck placed part way along the route must not land on a car spawned for a player at s = 0

            // Atmosphere: live West Africa Time sky + weather that wets the roads and reduces grip.
            ARO.Core.RuntimeSettings.TestHour = ARO.NetCore.LightingHour.FromUrl(Application.absoluteURL);   // ?hour=dawn|noon|sunset|night|6.5|18:30 (tests and reviews); otherwise the setting, then the real clock
            ARO.Core.RuntimeSettings.TestAtmosphere = Application.absoluteURL != null && Application.absoluteURL.Contains("smoke=") ? ARO.NetCore.LightingHour.QueryNumber(Application.absoluteURL, "atm", 0.3f, 3f) : -1f;   // sky study (CI only)
            ARO.Core.RuntimeSettings.TestSkyProcedural = Application.absoluteURL != null && Application.absoluteURL.Contains("smoke=") && Application.absoluteURL.Contains("sky=procedural");   // the old sky, for comparison (CI only)
            ARO.Core.RuntimeSettings.TestSkyGradient = Application.absoluteURL != null && Application.absoluteURL.Contains("smoke=") && Application.absoluteURL.Contains("sky=gradient");   // gradient sky study (CI only)
            { bool sm = Application.absoluteURL != null && Application.absoluteURL.Contains("smoke="); string u = Application.absoluteURL;
              ARO.Core.RuntimeSettings.TestSkyGlow = sm ? ARO.NetCore.LightingHour.QueryNumber(u, "skyglow", 0f, 3f) : -1f; ARO.Core.RuntimeSettings.TestSkyMid = sm ? ARO.NetCore.LightingHour.QueryNumber(u, "skymid", 0.03f, 0.6f) : -1f; ARO.Core.RuntimeSettings.TestSkyExp = sm ? ARO.NetCore.LightingHour.QueryNumber(u, "skyexp", 0.3f, 2f) : -1f; }
            ARO.Core.RuntimeSettings.TestHourRate = SmokeMode.HourRate;
            var tod = new GameObject("TimeOfDay").AddComponent<TimeOfDay>(); tod.sun = sun; tod.SetSkyQuality(tier.Name == "low"); if (haveModel && route.Model.Water != null) { tod.Haze = true; rig.SeeTo(6000f); } else if (haveModel && ARO.NetCore.HillGeometry.Any(route.Model.Spec)) { tod.Haze = true; tod.HazeShare = 0.45f; rig.SeeTo(9000f); }
            var weather = new GameObject("Weather").AddComponent<WeatherSystem>();
            weather.timeOfDay = tod; weather.roadMaterials = haveModel ? worldMats.WeatherSet : new[] { roadGood, roadWorn, roadDamaged };
            rig.timeOfDay = tod; rig.weather = weather;
            if (SmokeMode.Weather != null && ARO.NetCore.WeatherLook.TryPreset(SmokeMode.Weather, out var testWeather)) { weather.ApplyTestState(testWeather); Debug.Log($"[Weather] test weather '{testWeather.Name}': rain={testWeather.Rain:0.00} wetness={testWeather.Wetness:0.00} cloud={testWeather.Cloud:0.00}"); }
            weather.light = tier.Name == "low"; string weatherWord = SmokeMode.WeatherWord;
            if (haveModel && (!SmokeMode.Active || weatherWord == "live")) weather.city = route.Model.Spec.routeId; else if (weatherWord == "dust") tod.dust = 0.9f;      // each city's own weather, by the calendar and the clock (CityWeather)
            StreetLightSystem lamps = null;
            if (haveModel && worldMats != null) { lamps = new GameObject("StreetLights").AddComponent<StreetLightSystem>(); lamps.Init(tod, weather, route, worldMats, tier, null); streamer.lamps = lamps; }   // the night: lamps, glow, puddles, real lights (docs/NIGHT_LIGHTING_PLAN.md)
            CrowdRenderer crowd = null;
            if (haveModel && worldMats != null)
            {   // P2: the people you can see (deterministic crowd of the loaded chunks; the bus fills up with the server's numbers)
                crowd = new GameObject("Crowd").AddComponent<CrowdRenderer>(); crowd.streamer = streamer; crowd.timeOfDay = tod; crowd.tier = tier;
                crowd.Init(worldMats.Prop[ARO.NetCore.PropSub.Wall]); if (SmokeMode.People) crowd.DensityOverride = 1f;
                LoadRealPeople(crowd);
                if (SmokeMode.PeopleCam) { var pc = crowd.gameObject.AddComponent<PeopleCam>(); pc.crowd = crowd; pc.drive = drive; }      // test pages: the camera frames the people for the review pictures
                if (SmokeMode.React != null) { var rc = crowd.gameObject.AddComponent<ReactCam>(); rc.crowd = crowd; rc.drive = drive; }
                if (SmokeMode.Street != null) { var sc = crowd.gameObject.AddComponent<StreetCam>(); sc.crowd = crowd; sc.drive = drive; sc.traffic = traffic; }
                if (traffic != null) traffic.PassengerStop += crowd.Danfo; crowd.Spoke += voices.SayAt;      // danfos stop, and people get out and in; street sellers call out what they have
                bus.StopServed += v => { if (crowd != null && drive.Vehicle != null) { var vp = drive.Vehicle.transform.position; crowd.BusStop(drive.Vehicle.transform, 5.0f, v.boarded, v.alighted, route.GroundY(vp.x, vp.z)); } };
            }
            var race = new GameObject("RaceSession").AddComponent<RaceSession>(); race.Init(svc, drive, hud, bus, defs, truckBody, truckWheel, crowd, tier.Name == "low"); race.Room = race.gameObject.AddComponent<RoomRace>(); race.Room.Init(svc); race.Help = help; flow.Race = race;      // races on the race ground (docs/RACES.md); needs the crowd for its spectators
            CarScreen screen = null;
            if (haveModel) { var nav = CarNav.Create(drive, hud, route); screen = CarScreen.Create(drive, hud, nav, CarMusic.Create(drive), tier.Name); if (screen != null) screen.Hour = () => tod.hour; var people = new GameObject("RoadPeople").AddComponent<RoadPeople>(); people.Init(svc, drive, route, nav); people.OpenConvoys = flow.OpenConvoysFromRoad; if (screen != null) hud.OpenPeople = () => { if (!screen.Big.IsOpen) screen.Big.Open("people"); }; }      // the screen in the car: the live map, the way, the music (docs/CAR_SCREEN.md)
            new GameObject("TouchControls").AddComponent<TouchControls>().Init(drive, hud, screen, flow.ToggleMenu);      // phones and tablets: shows itself when the screen is touched (docs/TOUCH_CONTROLS.md)
            var probe = new GameObject("PerfProbe").AddComponent<PerfProbe>(); probe.streamer = streamer; probe.tier = tier;
            drive.VehicleSpawned += v => { weather.vehicle = v.transform; v.SetLights(tod.IsNight || tod.LampsAreOn); if (lamps != null) lamps.SetTarget(v.transform); if (SmokeMode.HighBeam) { v.SetLights(true); v.SetHighBeam(true); } if (SmokeMode.Hazard) v.SetHazard(true); };
            tod.LampsChanged += on => { if (drive.Vehicle != null) drive.Vehicle.SetLights(on); };      // headlights follow the same lamp factor as the street lights (on from the middle of dusk, off in the morning); L still toggles by hand

            // Menu backdrop camera position: above the start of the route.
            var n0 = route.nodes[0].position; if (route.Model != null) { var first = ARO.NetCore.StartPlaces.Spots(route.Model, ARO.NetCore.StartPlaces.Depot); if (first.Count > 0) n0 = new Vector3(first[0].X, first[0].Y, first[0].Z); }      // the ground where most drives begin is built first
            streamer.target = new GameObject("MenuFocus").transform; streamer.target.position = n0;
            Camera.main.transform.position = n0 + new Vector3(-20, 12, -30); Camera.main.transform.LookAt(n0 + Vector3.up * 3);
        }

        /// <summary>The realistic people (docs/PEOPLE_AND_CROWDS.md): staged under a Resources/People folder by the review build (built from the code and the CC0 MakeHuman base; this public
        /// repository holds no binaries). Absent or unreadable: the code-built figures stay, and the log says why.</summary>
        static void LoadRealPeople(CrowdRenderer crowd)
        {
            var bytes = Resources.Load<TextAsset>("People/people"); var atlas = Resources.Load<Texture2D>("People/people_atlas");
            if (bytes == null || atlas == null) { Debug.Log("[Crowd] no real people staged: the code-built figures are drawn"); return; }
            try { crowd.UseReal(ARO.NetCore.PeopleAsset.Parse(bytes.bytes), atlas); Resources.UnloadAsset(bytes); }
            catch (System.FormatException e) { Debug.LogWarning($"[Crowd] the real people file was refused ({e.Message}): the code-built figures are drawn"); }
        }
    }
}
