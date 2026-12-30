using System;
using System.Collections.Generic;
using System.Linq;

namespace ARO.NetCore
{
    // ====================================================================================================================================================================================
    // Where a drive begins (owner directive of 2026-12-27: "If it is a truck, the truck should appear in a warehouse. If it is a normal car, maybe it should park in close to one house, one home").
    // Every world has a depot (a hall in a walled yard) and a home (a house with a drive) on a paved plate beside a road. WHERE they stand is data, Resources/Routes/start_places.json, one line per place,
    // chosen once by StartPlaceFinder and kept, so that every player's world is the same and a phone does not have to look for them. The route files are not touched: the two plates are added when the
    // route is prepared (RouteDefinition). A world without a line, or whose road has changed so that a plate no longer fits, starts on the road as before.
    // ====================================================================================================================================================================================

    /// <summary>One line of start_places.json. `corridor` "" = the main road; `s` = the station of the GATE along it; `side` 1 = right of the corridor's direction, -1 = left; `half` = the half width of
    /// the road's formation there, written by the finder so that the game need not build the road to know it.</summary>
    [Serializable] public class StartPlaceSpec { public string route, kind, corridor = ""; public float s, half; public int side = 1; }
    [Serializable] public class StartPlacesFile { public int schemaVersion = 1; public StartPlaceSpec[] places = new StartPlaceSpec[0]; }

    /// <summary>A place where a vehicle can stand at the start.</summary>
    public struct StartSpot { public string Kind; public float X, Y, Z, YawDeg; }

    public static class StartPlaces
    {
        public const string Depot = "depot", Home = "home", DepotId = "start_depot", HomeId = "start_home", Resource = "Routes/start_places";
        /// <summary>The plates, metres: across (along the road) and deep (away from it).</summary>
        public const float DepotW = 60f, DepotD = 60f, HomeW = 28.2f, HomeD = 26.2f;
        /// <summary>The middle of the gate and half its width, across the plate (u, to the right as one looks at the road).</summary>
        public const float DepotGateU = 5f, DepotGateHalf = 6f, HomeGateU = -7.4f, HomeGateHalf = 3.8f;

        // where the vehicles stand on the plate, nose to the road: u across, v towards the road, the point is the middle of the vehicle
        static readonly float[][] DepotSpots = { new[] { 5f, -5.5f }, new[] { -4f, -5.5f }, new[] { -10f, 15f }, new[] { -16f, 15f }, new[] { -22f, 15f }, new[] { -13f, 4f }, new[] { -17.5f, 4f }, new[] { -22f, 4f } };
        static readonly float[][] HomeSpots = { new[] { -7.4f, 2.6f }, new[] { -7.4f, -4.4f } };
        /// <summary>The bays where the bodies of the long trucks wait: the place of the pin, a head backs up to it from the yard.</summary>
        public const int Bays = 4; const float BayU0 = -26.4f, BayPitch = 4.3f, BayPinV = -14.4f;

        /// <summary>A truck that stands in the depot with nobody in it: `Model` and `Body` are vehicle files, u and v the middle of the head on the plate, the angle turns its nose from the road to the right.</summary>
        public struct ParkedTruck { public string Model, Body; public float U, V, YawDeg, R, G, B; }
        /// <summary>The other trucks of the depot (World/YardTrucks.cs draws them): a long one with its container and a head alone along the right wall, noses to the hall, one in the third bay, a small one in the corner. The way out of
        /// every spot, the gate and the room to back up to a body stay free (StartPlaceTests).</summary>
        public static readonly ParkedTruck[] Parked =
        {
            new ParkedTruck { Model = "aro_titan_560", U = 19.0f, V = 11.6f, YawDeg = 180f, R = 0.045f, G = 0.17f, B = 0.12f }, new ParkedTruck { Model = "aro_titan_440", Body = "trailer_box_01", U = 23.3f, V = 10.6f, YawDeg = 180f, R = 0.78f, G = 0.77f, B = 0.73f },
            new ParkedTruck { Model = "truck_medium_01", U = 14f, V = -8f, YawDeg = 0f, R = 0.72f, G = 0.42f, B = 0.06f }, new ParkedTruck { Model = "truck_light_01", U = -24.4f, V = 26.0f, YawDeg = 90f, R = 0.62f, G = 0.62f, B = 0.60f }
        };

        /// <summary>Trucks and big buses start in the depot; cars, vans and small buses (a danfo sleeps at its driver's home) and everything on two wheels at the home.</summary>
        public static string KindFor(string vehicleClass, float massKg) => vehicleClass == "truck" || vehicleClass == "bus" && !(massKg > 0f && massKg < 4500f) ? Depot : Home;

        public static string IdOf(string kind) => kind == Depot ? DepotId : HomeId;

        /// <summary>The plate of a place, ready for RouteSpec.sites.</summary>
        public static SitePlateSpec Plate(StartPlaceSpec p)
        {
            bool depot = p.kind == Depot; float w = depot ? DepotW : HomeW, d = depot ? DepotD : HomeD, gate = depot ? DepotGateU : HomeGateU, half = depot ? DepotGateHalf : HomeGateHalf; int side = p.side < 0 ? -1 : 1;
            // a plate on the right of the road looks at it to the left (-90): its u then runs along the road, on the left side against it
            return new SitePlateSpec
            {
                id = IdOf(p.kind), name = depot ? "Aro depot" : "Home", corridor = p.corridor ?? "", s = p.s, forward = -gate * side, lateral = side * (p.half + d * 0.5f - 0.25f), widthM = w, depthM = d, yawDeg = -90f * side,
                surface = depot ? "concrete" : "paving", slabM = depot ? 5f : 0f, kerb = "none", entrances = new[] { new SiteEntranceSpec { edge = "front", from = gate - half, to = gate + half } },
                marks = depot ? new[]
                {
                    new SiteMarkSpec { kind = "bay_row", x = BayU0 - BayPitch * 0.5f, z = -27.6f, length = 15.4f, width = BayPitch, count = Bays, closed = true },
                    new SiteMarkSpec { kind = "arrow_straight", x = gate, z = 12f }, new SiteMarkSpec { kind = "line", x = gate - half + 0.4f, z = 25.5f, angleDeg = 90f, length = 2f * half - 0.8f, width = 0.3f }
                } : new SiteMarkSpec[0],
                props = depot ? new[] { new SitePropSpec { id = "yard", prop = "aro_depot_yard_a" }, new SitePropSpec { id = "hall", prop = "aro_depot_hall_a", x = 5f, z = -13f },
                        new SitePropSpec { id = "mast_a", prop = "aro_depot_mast_a", x = 23.4f, z = 27f }, new SitePropSpec { id = "mast_b", prop = "aro_depot_mast_a", x = -26.5f, z = 27f }, new SitePropSpec { id = "mast_c", prop = "aro_depot_mast_a", x = 23.4f, z = -16f },
                        // work going on: forklifts, wrapped goods on pallets and drums beside the hall, two trees by the wall
                        new SitePropSpec { id = "fork_a", prop = "aro_forklift_a", x = 21.9f, z = -1.2f, yawDeg = 205f }, new SitePropSpec { id = "fork_b", prop = "aro_forklift_a", x = -11.2f, z = -4.4f },
                        new SitePropSpec { id = "goods_a", prop = "aro_pallet_stack_a", x = 22.2f, z = -5.2f, yawDeg = 90f }, new SitePropSpec { id = "goods_b", prop = "aro_pallet_stack_a", x = 24.4f, z = -5.0f, yawDeg = 90f }, new SitePropSpec { id = "goods_c", prop = "aro_pallet_stack_a", x = 23.0f, z = -8.6f, yawDeg = 180f },
                        new SitePropSpec { id = "goods_d", prop = "aro_pallet_stack_a", x = 15.8f, z = 24.4f, yawDeg = 180f }, new SitePropSpec { id = "goods_e", prop = "aro_pallet_stack_a", x = -27.3f, z = 14.2f, yawDeg = 90f }, new SitePropSpec { id = "goods_f", prop = "aro_pallet_stack_a", x = 15.6f, z = 27.2f },
                        new SitePropSpec { id = "tree_a", prop = "rg_ngn_tree_street_broadleaf_a", x = -27.6f, z = 9.5f, yawDeg = 70f, scale = 0.85f }, new SitePropSpec { id = "tree_b", prop = "rg_ngn_tree_street_broadleaf_a", x = -27.6f, z = 19f, yawDeg = 200f, scale = 0.95f } }
                    : new[] { new SitePropSpec { id = "house", prop = "aro_home_a" }, new SitePropSpec { id = "tree", prop = "rg_ngn_tree_street_broadleaf_a", x = 8.6f, z = 7.4f, yawDeg = 40f, scale = 0.8f } }
            };
        }

        /// <summary>Puts the places of the route into its data (before RouteModel.Build). Returns how many were added; the data is unchanged when there is none.</summary>
        public static int AddTo(RouteSpec spec, StartPlacesFile file)
        {
            if (spec == null || file == null || file.places == null) return 0; var mine = file.places.Where(p => p != null && p.route == spec.routeId && (p.kind == Depot || p.kind == Home)).ToList(); if (mine.Count == 0) return 0;
            var l = (spec.sites ?? new SitePlateSpec[0]).ToList(); int n = 0;
            foreach (var p in mine) if (p.half > 0f && l.All(x => x.id != IdOf(p.kind))) { l.Add(Plate(p)); n++; }
            if (n > 0) spec.sites = l.ToArray(); return n;
        }

        /// <summary>Takes them out again (the road has changed and a plate no longer fits: better no yard than no road).</summary>
        public static void RemoveFrom(RouteSpec spec) { if (spec?.sites != null) spec.sites = spec.sites.Where(s => s.id != DepotId && s.id != HomeId).ToArray(); }

        /// <summary>The spots of a world for one kind, best first, in world coordinates; empty when the world has none.</summary>
        public static List<StartSpot> Spots(RouteModel m, string kind)
        {
            var res = new List<StartSpot>(); var plate = PlateOf(m, kind); if (plate == null) return res;
            foreach (var q in kind == Depot ? DepotSpots : HomeSpots) { var w = plate.ToWorld(q[0], q[1]); res.Add(new StartSpot { Kind = kind, X = w.X, Y = w.Y, Z = w.Z, YawDeg = plate.HeadingDeg }); }
            return res;
        }

        public static SitePlate PlateOf(RouteModel m, string kind) { if (m != null) foreach (var p in m.Sites) if (p.Id == IdOf(kind)) return p; return null; }

        /// <summary>The bay `i` for a waiting body: Found is false when the world has no depot or no such bay.</summary>
        public static TrailerSpots.Spot Bay(RouteModel m, int i)
        {
            var plate = PlateOf(m, Depot); if (plate == null || i < 0 || i >= Bays) return default(TrailerSpots.Spot); var w = plate.ToWorld(BayU0 + BayPitch * i, BayPinV);
            return new TrailerSpots.Spot { X = w.X, Y = w.Y, Z = w.Z, YawDeg = plate.HeadingDeg, Found = true };
        }

        /// <summary>The way out: from a spot straight to the gate, across it, and into the nearest lane that goes the way traffic drives. Points on the ground, for tests and for a driver that has to find its way.</summary>
        public static List<V3> WayOut(RouteModel m, string kind, int spot)
        {
            var res = new List<V3>(); var plate = PlateOf(m, kind); if (plate == null) return res; var q = (kind == Depot ? DepotSpots : HomeSpots)[spot]; float gate = kind == Depot ? DepotGateU : HomeGateU, half = plate.HalfD;
            void To(float u, float v) { var w = plate.ToWorld(u, v); w.Y = m.GroundHeight(w.X, w.Z, plate.BaseY); res.Add(w); }
            float v0 = q[1], v1 = half - 10f; for (float v = v0; v < v1; v += 1f) { float t = (v - v0) / Math.Max(1f, v1 - v0); To(q[0] + (gate - q[0]) * Mathx.SmoothStep(t), v); }
            for (float v = Math.Max(v0, v1); v <= half + 12f; v += 0.5f) To(gate, v);
            return res;
        }
    }
}
