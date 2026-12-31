using ARO.NetCore;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// Test hooks for CI. "?smoke=drive" skips sign-in and drops a free-drive truck onto the road; "?smoke=worldmap" opens the map with fixture data.
    /// The backend scenarios use the REAL game against a throw-away backend: "?backend=...&anon=...&autologin=email|password" (loopback pages only,
    /// see BackendOverride) and "?fault=..." to inject request failures. None of this is reachable from the UI, and none of it works on a public page.
    /// </summary>
    public static class SmokeMode
    {
        static string Url => Application.absoluteURL;
        public static bool WorldMap => Url != null && Url.Contains("smoke=worldmap");
        public static bool Dashboard => Url != null && Url.Contains("smoke=dashboard");
        public static bool Drive => Url != null && Url.Contains("smoke=drive");
        /// <summary>"?smoke=kanostreet&view=ref|front|side|street1|street2|top": no sign-in, the Kano residential street review scene (only with the private assets in the build; see ARO.World.KanoReviewScene).</summary>
        public static bool KanoStreet => Url != null && Url.Contains("smoke=kanostreet");
        /// <summary>"?smoke=drive&hold=1": once the truck has settled on the road it is frozen there, so screenshots from every camera are taken from the same place.</summary>
        public static bool Hold => Drive && Url.Contains("hold=1");
        /// <summary>"?smoke=drive&hold=1&probe=1": when the truck is frozen, log what is around it (renderers, ground heights) so a visual defect can be traced to a system instead of guessed at.</summary>
        public static bool Probe => Hold && Url.Contains("probe=1");
        /// <summary>"?smoke=drive&start=12000": the truck starts that many metres along the route (night and weather checks in the village, on the expressway, at a junction). -1 when absent.</summary>
        public static float StartMetres => Drive ? LightingHour.QueryNumber(Url, "start", 1f, 60000f) : -1f;
        /// <summary>"?smoke=drive&route=ng-kano-e1-streets": drive a test corridor shipped for engine verification instead of the Lagos to Ibadan road. Only the ids listed here are honoured; the live game never sets this.</summary>
        public static string Travelled;      // test pages: the map the test vehicle drove into through a gate (a page address cannot change)
        public static string TestRoute { get { if (!Drive) return null; if (Travelled != null) return Travelled; var id = LastPlace.Route ?? NightLighting.QueryValue(Url, "route"); return id == "ng-lagos-island" || id == "ng-lagos-victoria" || id == "ng-lagos-apapa" || id == "ng-abuja-central" || id == "ng-kaduna-city" || id == "ng-lokoja-city" || id == "ng-yola-city" || id == "ng-mubi-city" || id == "ng-jos-city" || id == "ng-jalingo-city" || id == "ng-portharcourt-city" || id == "ng-kano-e1-streets" || id == "ng-kano-e5-roundabouts" || id == "ng-kano-e5-f1" || id == "ng-kano-city-e1" || id == "ng-kano-city-f1" || id == "ng-kano-city" || id == "ng-kano-city-p1" ? id : null; } }
        /// <summary>"?smoke=drive&route=ng-kano-city-e1&corridor=j_local&start=120": `start` is then measured along that corridor (a junction stub, a road or a ring) instead of the main road. Letters, digits and underscores only.</summary>
        public static string StartCorridor { get { if (!Drive) return null; var id = NightLighting.QueryValue(Url, "corridor"); return !string.IsNullOrEmpty(id) && System.Text.RegularExpressions.Regex.IsMatch(id, "^[a-z0-9_]{1,40}$") ? id : null; } }
        /// <summary>"?smoke=drive&start=780&facing=back": the vehicle faces back along the corridor (towards decreasing distance), in the lane of that direction: the other direction of a flyover.</summary>
        public static bool StartBack => Drive && NightLighting.QueryValue(Url, "facing") == "back";
        /// <summary>"?smoke=drive&route=ng-kano-e1-streets&site=site_yard": the truck starts on that site plate, just inside its back edge, facing the way the plate faces. Letters, digits and underscores only.</summary>
        public static string StartSite { get { if (!Drive) return null; var id = NightLighting.QueryValue(Url, "site"); return !string.IsNullOrEmpty(id) && System.Text.RegularExpressions.Regex.IsMatch(id, "^[a-z0-9_]{1,40}$") ? id : null; } }
        /// <summary>"?smoke=drive&route=ng-kano-e5-f1&autopilot=upper|upper_south|lower|lower_back|ramp_off|ramp_on|ring:r_highway&vehicle=bus_city_01": the vehicle starts at the beginning of that path and drives it by itself (E5 verification in the real build). Null when absent.</summary>
        public static string Autopilot { get { if (!Drive) return null; var v = NightLighting.QueryValue(Url, "autopilot"); return !string.IsNullOrEmpty(v) && System.Text.RegularExpressions.Regex.IsMatch(v, "^[a-z0-9_:]{1,40}$") ? v : null; } }
        /// <summary>"?smoke=drive&vehicle=truck_light_01|truck_medium_01|bus_city_01": which vehicle the test page drives (default the light truck). Only the ids of the vehicle catalog are honoured (the newer ones, such as car_sport_01, included).</summary>
        public static string VehicleId { get { if (!Drive) return null; var v = NightLighting.QueryValue(Url, "vehicle"); return VehicleCatalog.Find(v) != null ? v : null; } }
        /// <summary>"?smoke=drive&route=ng-kano-raceway&race=street|city|kings&vehicle=car_saloon_01&stage=0..3": a race on the race ground that drives itself and stops for the pictures (RaceReview). Null when absent.</summary>
        public static string RaceEvent { get { if (!Drive) return null; var e = RaceEvents.Find(NightLighting.QueryValue(Url, "race")); return e != null ? e.Id : null; } }
        /// <summary>"&race=menu": the race menu over the race ground.</summary>
        public static bool RaceMenu => Drive && NightLighting.QueryValue(Url, "race") == "menu";
        /// <summary>"&race=photos": the garage's room without any words; the N key brings the next vehicle in (the pictures of the vehicle pages are taken there).</summary>
        public static bool ShopPhotos => Drive && NightLighting.QueryValue(Url, "race") == "photos";
        /// <summary>"&race=shop": the race garage and coin shop, with test coins.</summary>
        public static bool RaceShop => Drive && NightLighting.QueryValue(Url, "race") is "shop" or "photos";
        /// <summary>"&look=blue,dark,mesh,gold": the paint, windows, wheels and wheel colour (VehicleStyles) the player's car races in.</summary>
        public static string RaceLook => Drive ? (NightLighting.QueryValue(Url, "look") ?? "").Replace("%2C", ",").Replace(',', '/') : "";
        public static int RaceStage => Drive ? Mathf.Clamp(Mathf.RoundToInt(LightingHour.QueryNumber(Url, "stage", 0f, 3f)), 0, 3) : 0;
        /// <summary>"&trailer=trailer_box_01:box" beside a head (vehicle=aro_titan_480): it starts with that body on, loaded; "&gap=9" puts the body that many metres behind the plate instead, standing on its legs; "&bend=25" turns it.</summary>
        public static bool Trailer(out TrailerSpec spec, out string load, out float gap, out float bend)
        {
            spec = null; load = null; gap = -1f; bend = 0f; if (!Drive) return false; var v = NightLighting.QueryValue(Url, "trailer"); if (string.IsNullOrEmpty(v)) return false; var p = v.Replace("%3A", ":").Split(':'); spec = TrailerCatalog.Find(p[0]); if (spec == null) return false;
            if (p.Length > 1 && spec.FullOf(p[1]) > 0f) load = p[1]; gap = LightingHour.QueryNumber(Url, "gap", 0f, 60f); bend = Mathf.Max(0f, LightingHour.QueryNumber(Url, "bend", 0f, 80f)); return true;
        }
        /// <summary>"&bodies=1": the four bodies stand beside the road, as in a drive without a job. "&hitch=1": the head connects by itself once it stands right.</summary>
        /// <summary>"?smoke=drive&place=depot|home": the test drive starts at the world's start place, as a real one does; without it test pages start on the road.</summary>
        public static string Place { get { if (!Drive) return null; var v = NightLighting.QueryValue(Url, "place"); return v == StartPlaces.Depot || v == StartPlaces.Home ? v : null; } }
        public static bool Bodies => Drive && Url.Contains("bodies=1");
        /// <summary>"&cargo=Cement Bags": a job with that cargo, 120 m ahead, on this page alone: shows which body it asks for and where that waits.</summary>
        public static string Cargo { get { if (!Drive) return null; var v = NightLighting.QueryValue(Url, "cargo"); return !string.IsNullOrEmpty(v) && System.Text.RegularExpressions.Regex.IsMatch(v, "^[A-Za-z &()]{3,40}$") ? v : null; } }
        /// <summary>"&warehouse=1": a warehouse 160 m up the road with three jobs that exist on this page alone. "&crane=1": a container is set down on the long board behind the head, as a crane does it.</summary>
        public static bool Warehouse => Drive && Url.Contains("warehouse=1");
        /// <summary>"&contracts=1" with &place=depot: the depot offers contracts between cities, made here by the same rules as the server's; nothing is paid.</summary>
        public static bool Contracts => Drive && Url.Contains("contracts=1");
        /// <summary>"&amp;contracts=1&amp;carry=ng-kaduna-city,ng-kano-city" with a &trailer=: a contract between these two cities is already on the truck, in time, so that a test sees the gate and the hand-over without the whole drive.</summary>
        public static bool Carry(out string from, out string to) { from = to = null; if (!Contracts) return false; var p = (NightLighting.QueryValue(Url, "carry") ?? "").Replace("%2C", ",").Split(','); if (p.Length != 2) return false; from = p[0]; to = p[1]; return true; }
        public static bool Crane => Drive && Url.Contains("crane=1");
        public static bool AutoHitch => Drive && Url.Contains("hitch=1");
        /// <summary>"&watch=van_danfo_01,keke_01" beside orbit: the review camera rides beside moving vehicles of these models. Null when absent.</summary>
        public static string Watch { get { if (!Hold) return null; var v = NightLighting.QueryValue(Url, "watch"); return !string.IsNullOrEmpty(v) && System.Text.RegularExpressions.Regex.IsMatch(v, "^[a-z0-9_,]{3,200}$") ? v : null; } }
        /// <summary>"?smoke=drive&hold=1&orbit=35:12:7,145:12:7": the review camera goes round the held vehicle (yaw : height angle : metres; see VehicleReviewCam). Null when absent.</summary>
        public static string Orbit { get { if (!Hold) return null; var v = NightLighting.QueryValue(Url, "orbit"); return !string.IsNullOrEmpty(v) && System.Text.RegularExpressions.Regex.IsMatch(v, "^[-0-9.:,]{5,200}$") ? v : null; } }
        /// <summary>"?smoke=drive&hold=1&cams=x,y,z,yaw,pitch~...": the places CityCam stands at, for pictures of a city (docs/LAGOS_CITY.md).</summary>
        public static string Cams => Hold ? NightLighting.QueryValue(Url, "cams") : null;
        /// <summary>"?smoke=drive&areametres=700": a shorter loading-map distance, so a test reaches the next area sooner. -1 = the game's own.</summary>
        public static float AreaMetres => Drive ? LightingHour.QueryNumber(Url, "areametres", 200f, 5000f) : -1f;
        /// <summary>"?smoke=drive&hold=1&slow=0.12": time runs at that share once the vehicle is held, so that a hand on its way to the gear or a blinking lamp can be photographed. -1 when absent.</summary>
        public static float Slow => Hold ? LightingHour.QueryNumber(Url, "slow", 0.02f, 1f) : -1f;
        /// <summary>"?smoke=drive&trouble=dead|stuck|roll|fuel|crash": a few seconds after the start the vehicle is hurt that way (RoadsideHelp), and "&help=moving|garage" answers the panel by itself. Null when absent.</summary>
        /// <summary>`&wear=oil,brakes,tyres` (per cent) on a driving test page: the vehicle starts that worn. Null on every other page.</summary>
        public static VehicleWear? Wear { get { if (!Drive) return null; var p = (NightLighting.QueryValue(Url, "wear") ?? "").Split(','); if (p.Length != 3) return null; var c = System.Globalization.CultureInfo.InvariantCulture; return double.TryParse(p[0], System.Globalization.NumberStyles.Float, c, out var o) && double.TryParse(p[1], System.Globalization.NumberStyles.Float, c, out var b) && double.TryParse(p[2], System.Globalization.NumberStyles.Float, c, out var t) ? new VehicleWear(o, b, t) : (VehicleWear?)null; } }
        public static string Trouble { get { if (!Drive) return null; var v = NightLighting.QueryValue(Url, "trouble"); return v == "dead" || v == "stuck" || v == "roll" || v == "fuel" || v == "crash" ? v : null; } }
        public static string Help { get { if (!Drive) return null; var v = NightLighting.QueryValue(Url, "help"); return v == "moving" || v == "garage" ? v : null; } }
        /// <summary>"?smoke=drive&adtest=1": advertising fixture. Every board in a loaded chunk shows a generated test image through the real atlas and mesh path, no network (CI proves the rendering path; the data path is the API contract).</summary>
        public static bool AdTest => Drive && Url.Contains("adtest=1");
        /// <summary>"?smoke=drive&weather=clear|cloudy|rain|wet": a named test weather. Null when absent or unknown.</summary>
        public static string Weather => Drive && WeatherLook.TryPreset(NightLighting.QueryValue(Url, "weather"), out var p) ? p.Name : null;
        /// <summary>"?smoke=drive&weather=live": the city's own weather, as in the real game; "dust": the harmattan at its strongest.</summary>
        public static string WeatherWord => Drive ? NightLighting.QueryValue(Url, "weather") : null;
        /// <summary>Any test page.</summary>
        public static bool Active => Url != null && Url.Contains("smoke=");
        /// <summary>"?smoke=drive&highbeam=1" and "&hazard=1": the truck starts with its high beam or hazard lights on (CI renders them without a key press).</summary>
        /// <summary>"?smoke=drive&hour=16.8&hourrate=0.04": the clock runs from that hour at 0.04 game hours per real second once the truck is frozen (a dusk filmed in about a minute). -1 when absent.</summary>
        public static float HourRate => Drive ? LightingHour.QueryNumber(Url, "hourrate", 0.001f, 2f) : -1f;
        public static bool HighBeam => Drive && Url.Contains("highbeam=1");
        public static bool Hazard => Drive && Url.Contains("hazard=1");
        /// <summary>
        /// "?smoke=drive&pump=1": the vehicle starts beside the first pump along the route (no backend: the prompt and the offline notice). With "&autologin=...&pump=1" on a loopback page the signed-in
        /// player's own truck starts there, in free drive, so the browser test refuels for real against the throw-away backend. Test pages only.
        /// </summary>
        public static bool PumpStart => (Drive || E2E) && Url.Contains("pump=1");
        /// <summary>"?smoke=drive&people=1": the crowd at the day's density whatever the hour (test pages; the screenshots then show people at night too).</summary>
        public static bool People => Drive && Url.Contains("people=1");
        /// <summary>Test pages: the camera is parked in front of the people (a close shot, then a group shot) so the review pictures show their faces and dress (PeopleCam).</summary>
        public static bool PeopleCam => People && Url.Contains("peoplecam=1");
        /// <summary>
        /// "?smoke=drive&net=a1b2&name=Musa": the test page looks for other players through the REAL online service, in a street of its own that only pages with the same word find. Loopback pages only: a
        /// public page can neither open a test street nor call itself something. Null when absent.
        /// </summary>
        public static string NetRoom { get { if (!Drive || !BackendOverride.PageIsLoopback(Url)) return null; var v = NightLighting.QueryValue(Url, "net"); return !string.IsNullOrEmpty(v) && System.Text.RegularExpressions.Regex.IsMatch(v, "^[a-z0-9]{2,24}$") ? v : null; } }
        public static string NetName { get { if (NetRoom == null) return null; var v = NightLighting.QueryValue(Url, "name"); return !string.IsNullOrEmpty(v) && System.Text.RegularExpressions.Regex.IsMatch(v, "^[A-Za-z]{2,16}$") ? v : null; } }
        /// <summary>"&goto=hospital:2": a test page drives to the second nearest hospital (a PlaceKind of the map); "&screen=map|places|music|car" opens the car's big screen at that page (docs/CAR_SCREEN.md). Null when absent.</summary>
        public static string GoTo { get { if (!Drive) return null; var v = NightLighting.QueryValue(Url, "goto"); return !string.IsNullOrEmpty(v) && System.Text.RegularExpressions.Regex.IsMatch(v, "^[a-z]{3,12}(:[a-z0-9]{1,12})?$") ? v : null; } }
        public static string ScreenPage { get { if (!Drive) return null; var v = NightLighting.QueryValue(Url, "screen"); return v == "map" || v == "places" || v == "cities" || v == "music" || v == "people" || v == "car" ? v : null; } }
        /// <summary>"&netcam=1": once another player is there the camera looks at THEIR car, then at their driver (review pictures; see OnlineReviewCam).</summary>
        public static bool NetCam => NetRoom != null && Url.Contains("netcam=1");
        /// <summary>Test pages with a room (?raceauto=1): the player takes a car and drives the room's race by themselves.</summary>
        public static bool RoomRaceAuto => E2E && NightLighting.QueryValue(Url, "raceauto") == "1";
        /// <summary>"?smoke=drive&people=1&react=run|push": people are put on the road before the moving car, and the picture stops at every moment of what follows (ReactCam). Null when absent.</summary>
        /// <summary>`&street=danfo|seller|tyres` on a people page: the camera waits for a danfo that stops for passengers, or stands with the player's car where a street seller comes to its window (StreetCam).</summary>
        public static string Street { get { if (!People) return null; var v = NightLighting.QueryValue(Url, "street"); return v == "danfo" || v == "seller" || v == "tyres" ? v : null; } }
        public static string React { get { if (!People) return null; var v = NightLighting.QueryValue(Url, "react"); return v == "run" || v == "push" ? v : null; } }
        /// <summary>The page is a loopback test page that asked for a scripted sign-in on a throw-away backend.</summary>
        public static bool E2E => BackendOverride.PageIsLoopback(Url) && !string.IsNullOrEmpty(BackendOverride.Query(Url, "autologin"));
        /// <summary>The browser tests need the on-screen click positions of the current screen.</summary>
        public static bool LogTargets => WorldMap || Dashboard || E2E;

        /// <summary>"autologin=email|password" on a loopback page.</summary>
        public static bool AutoLogin(out string email, out string password)
        {
            email = password = null;
            if (!BackendOverride.PageIsLoopback(Url)) return false;
            string v = BackendOverride.Query(Url, "autologin"); if (string.IsNullOrEmpty(v)) return false;
            int bar = v.IndexOf('|'); if (bar <= 0) return false;
            email = v.Substring(0, bar); password = v.Substring(bar + 1); return true;
        }
    }
}
