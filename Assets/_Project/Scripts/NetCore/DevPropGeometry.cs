using System;

namespace ARO.NetCore
{
    /// <summary>Material slots of a prop mesh. The Unity layer maps each slot to a material (dev palette, or the production prefab's own materials).</summary>
    public static class PropSub
    {
        public const int Wall = 0, Roof = 1, Foliage = 2, Trunk = 3, Metal = 4, SignPanel = 5, Accent = 6, Glass = 7,
            Lamp = 8,       // the lit face of a street luminaire: emissive, follows the lamp factor
            Glow = 9,       // lit windows, shop fronts, stall bulbs, porch lanterns: emissive, softer than a street lamp
            Beacon = 10,    // a red aviation light on a mast: emissive, blinks
            Count = 11;
        public static bool IsEmissive(int sub) => sub >= Lamp;
    }

    /// <summary>
    /// DEVELOPMENT PLACEHOLDER geometry for catalog props, generated from the catalog entry (real-world dimensions and LOD levels), so the
    /// scatter, batching, LOD and culling systems can be validated with believable silhouettes and counts. Everything here is replaced, prop by
    /// prop, by production models at Resources/Props/{id} with no change to the systems that consume it. Never ship this as final art.
    /// </summary>
    public static class DevPropGeometry
    {
        /// <summary>Builds the mesh for prop `def` at LOD `lod` (0 = most detailed; clamped to the catalog's level count). Base sits at y = 0, centred on x = z = 0, front faces +z.</summary>
        public static MeshBuffers Build(PropDef def, int lod)
        {
            int levels = def.lodTriangles != null ? def.lodTriangles.Length : 1;
            lod = Math.Max(0, Math.Min(levels - 1, lod));
            int detail = lod == 0 ? 2 : lod == 1 ? 1 : 0;
            var mb = new MeshBuffers(PropSub.Count);
            float h = def.heightM, w = def.widthM, d = def.depthM;
            switch (def.id)
            {
                case "palm_tree": Palm(mb, h, w, detail); break;
                case "tropical_tree": Tree(mb, h, w, detail); break;
                case "bush": Bush(mb, h, w, detail); break;
                case "concrete_house": House(mb, w, d, h, detail); break;
                case "apartment_block": Block(mb, w, d, h, detail); break;
                case "shop_row": ShopRow(mb, w, d, h, detail); break;
                case "kiosk": Kiosk(mb, w, d, h, detail); break;
                case "market_stall": Stall(mb, w, d, h, detail); break;
                case "lagos_street_traders_a": case "lagos_street_traders_b": if (detail > 0) Stall(mb, w, d, h, detail, false); else Box(mb, PropSub.Wall, 0, h - 0.4f, 0, w, 0.4f, d); break;
                case "lagos_danfo_rank_a":
                    for (int i = -1; i <= 1; i++) { float x = i * w * 0.347f; Box(mb, PropSub.Accent, x, 0.3f, 0, w * 0.295f, 1.65f, d * 0.85f); if (detail > 0) Box(mb, PropSub.Glass, x, 1.15f, 0, w * 0.25f, 0.5f, d * 0.87f); if (detail > 1) foreach (int s in new[] { -1, 1 }) Box(mb, PropSub.Trunk, x + s * w * 0.092f, 0, 0, 0.62f, 0.62f, d * 0.86f); }
                    break;
                case "lagos_keke_row_a": for (int i = -1; i <= 1; i++) { Box(mb, PropSub.Accent, i * w * 0.35f, 0, 0, w * 0.3f, detail > 0 ? h - 0.45f : h, d); if (detail > 0) Box(mb, PropSub.Roof, i * w * 0.35f - 0.2f, h - 0.45f, 0, w * 0.23f, 0.45f, d * 0.95f); if (detail > 1) Box(mb, PropSub.Trunk, i * w * 0.35f + 1f, 0, 0, 0.5f, 0.5f, d * 0.98f); } break;
                case "lagos_kiosks_a": for (int i = -1; i <= 1; i++) { Box(mb, i == 0 ? PropSub.Accent : PropSub.Wall, i * w * 0.33f, 0, -d * 0.1f, w * 0.3f, h - 0.1f, d * 0.65f); if (detail > 0) Box(mb, PropSub.Roof, i * w * 0.33f, h - 0.1f, -d * 0.1f, w * 0.32f, 0.1f, d * 0.8f); if (detail > 1) Box(mb, PropSub.Trunk, i * w * 0.33f, 0.95f, d * 0.27f, w * 0.24f, 0.06f, 0.4f); } break;
                case "abuja_taxi_rank_a":
                    for (int i = -1; i <= 1; i++) { float x = i * w * 0.35f; Box(mb, PropSub.Foliage, x, 0.3f, 0, w * 0.29f, 0.65f, d * 0.88f); if (detail > 0) Box(mb, PropSub.Glass, x, 0.95f, 0, w * 0.16f, 0.5f, d * 0.8f); if (detail > 1) foreach (int s in new[] { -1, 1 }) Box(mb, PropSub.Trunk, x + s * w * 0.09f, 0, 0, 0.6f, 0.6f, d * 0.9f); }
                    break;
                case "abuja_hedge_beds_a": Box(mb, PropSub.Foliage, 0, 0.1f, 0, w * 0.96f, h - 0.1f, d * 0.7f); if (detail > 0) Box(mb, PropSub.Wall, 0, 0, 0, w, 0.16f, d); if (detail > 1) foreach (int s in new[] { -1, 1 }) Box(mb, PropSub.Accent, s * w * 0.28f, h * 0.55f, 0, w * 0.12f, h * 0.45f, d * 0.82f); break;
                case "lokoja_canoes_a": for (int i = -1; i <= 1; i++) { Box(mb, PropSub.Trunk, 0, 2.6f, i * d * 0.39f, w * 0.72f, 0.5f, 1.1f); if (detail > 0) Box(mb, PropSub.Accent, 0, 2.95f, i * d * 0.39f, w * 0.62f, 0.12f, 1.2f); if (detail > 1) Box(mb, PropSub.Trunk, i * w * 0.46f, 0, i * 1.3f, 0.12f, h, 0.12f); } break;
                case "lagos_palm_coconut_a": case "lagos_palm_coconut_b": Palm(mb, h, w, detail); break;
                case "warehouse": Warehouse(mb, w, d, h, detail); break;
                case "fuel_station": FuelStation(mb, w, d, h, detail); break;
                case "bus_stop": BusStop(mb, w, d, h, detail); break;
                case "utility_pole": Pole(mb, h, 0.2f, detail); Box(mb, PropSub.Trunk, 0, h - 0.7f, 0, 2.2f, 0.12f, 0.12f); break;
                case "lagos_power_pole_a": Box(mb, PropSub.Trunk, 0, 0, 0, 0.25f, h, 0.25f); if (detail > 0) Box(mb, PropSub.Trunk, 0, h - 0.55f, 0, w, 0.12f, 0.12f); if (detail > 1) Box(mb, PropSub.Trunk, 0, h - 1.35f, 0, w, 0.12f, 0.12f); break;
                case "street_light": StreetLight(mb, h, w, detail); break;
                case "street_light_village": VillageLight(mb, h, w, detail); break;
                case "highway_light": HighwayLight(mb, h, w, detail); break;
                case "junction_mast": JunctionMast(mb, h, detail); break;
                case "road_sign": Sign(mb, w, h, d, detail); break;
                case "billboard": Billboard(mb, w, h, d, detail); break;
                case "telecom_mast": Mast(mb, h, w, detail); break;
                default:
                    if (def.category == "buildings" && def.HasBoxes) Site(mb, def, detail);      // a place a vehicle drives into (a fuel station): its collision boxes, a canopy over the columns, the forecourt
                    else if (def.category == "buildings") CityBuilding(mb, w, d, h, detail);       // any other building id (the Kano city buildings): a plain volume of its footprint until its production prefab is staged
                    else if (def.id.StartsWith("aro_car_")) ParkedCars(mb, w, d, h, detail);        // parked cars (family K, 2026-11-16) until their prefab is staged
                    else if (def.category == "lights" && def.light != null && def.light.heads != null && def.light.heads.Length > 0) KitLight(mb, def, detail);   // the kit's street lights until their prefab is staged
                    else if (def.tags != null && Array.IndexOf(def.tags, "bus_stop") >= 0) KitShelter(mb, def, detail);     // the kit's bus shelter (2026-11-16) until its prefab is staged: an open shelter, not a solid box
                    else if (def.category == "vegetation" && lod < 2) Tree(mb, h, w, detail);       // any other tree id (the environment kit's street trees, 2026-11-16): the generic tree until its prefab is staged
                    else if (def.category == "vegetation") Box(mb, PropSub.Foliage, 0, h * 0.45f, 0, w * 0.7f, h * 0.5f, w * 0.7f);   // and a crown box far away
                    else
                    {   // any other piece (boats, railway cars, road works: 2026-12-26): its body, an upper part and a band until its prefab is staged
                        Box(mb, PropSub.Wall, 0, 0, 0, w, detail > 0 ? h * 0.7f : h, d); if (detail > 0) Box(mb, PropSub.Accent, 0, h * 0.7f, 0, w * 0.8f, h * 0.3f, d * 0.8f); if (detail > 1) Box(mb, PropSub.Metal, 0, h * 0.3f, 0, w * 1.0f + 0.02f, h * 0.1f, d * 1.0f + 0.02f);
                    }
                    break;
            }
            return mb;
        }

        // ------------------------------------------------------------------------------------------------------ vegetation
        static void Palm(MeshBuffers mb, float h, float w, int detail)
        {
            int sides = detail == 2 ? 8 : detail == 1 ? 6 : 4, rings = detail == 2 ? 5 : detail == 1 ? 3 : 1;
            float trunkH = h * 0.78f, r0 = w * 0.05f, r1 = w * 0.028f;
            for (int i = 0; i < rings; i++)
            {
                float y0 = trunkH * i / rings, y1 = trunkH * (i + 1) / rings;
                float lean0 = 0.35f * (y0 / trunkH) * (y0 / trunkH), lean1 = 0.35f * (y1 / trunkH) * (y1 / trunkH);
                Frustum(mb, PropSub.Trunk, lean0, 0f, y0, Lerp(r0, r1, y0 / trunkH), lean1, 0f, y1, Lerp(r0, r1, y1 / trunkH), sides);
            }
            float cx = 0.35f, cy = trunkH;
            int fronds = detail == 2 ? 10 : detail == 1 ? 7 : 4, segs = detail == 2 ? 3 : detail == 1 ? 2 : 1;
            float len = w * 0.55f;
            for (int f = 0; f < fronds; f++)
            {
                float a = f * 2f * (float)Math.PI / fronds + 0.3f * (f % 2);
                float dx = (float)Math.Cos(a), dz = (float)Math.Sin(a);
                for (int s = 0; s < segs; s++)
                {
                    float t0 = s / (float)segs, t1 = (s + 1) / (float)segs;
                    V3 P(float t, float side) => new V3(cx + dx * len * t - dz * side * w * 0.05f * (1f - 0.7f * t), cy + len * 0.35f * (float)Math.Sin(Math.PI * t * 0.8) - len * 0.35f * t * t, dx == 0 && dz == 0 ? 0 : dz * len * t + dx * side * w * 0.05f * (1f - 0.7f * t));
                    var a0 = P(t0, -1f); var b0 = P(t0, 1f); var a1 = P(t1, -1f); var b1 = P(t1, 1f);
                    mb.QuadFacing(PropSub.Foliage, a0, b0, a1, b1, new V3(0, 1, 0), new V2(0, t0), new V2(1, t0), new V2(0, t1), new V2(1, t1));
                    mb.QuadFacing(PropSub.Foliage, a0, b0, a1, b1, new V3(0, -1, 0), new V2(0, t0), new V2(1, t0), new V2(0, t1), new V2(1, t1));
                }
            }
        }

        static void Tree(MeshBuffers mb, float h, float w, int detail)
        {
            int sides = detail == 2 ? 8 : 5; float trunkH = h * 0.4f;
            Frustum(mb, PropSub.Trunk, 0, 0, 0, w * 0.045f, 0, 0, trunkH, w * 0.03f, sides);
            int lon = detail == 2 ? 10 : detail == 1 ? 7 : 5, lat = detail == 2 ? 6 : detail == 1 ? 4 : 3;
            Ellipsoid(mb, PropSub.Foliage, 0, h * 0.62f, 0, w * 0.5f, h * 0.3f, w * 0.5f, lon, lat);
            if (detail >= 1) { Ellipsoid(mb, PropSub.Foliage, w * 0.22f, h * 0.5f, w * 0.1f, w * 0.3f, h * 0.2f, w * 0.3f, lon, lat); }
            if (detail == 2) Ellipsoid(mb, PropSub.Foliage, -w * 0.2f, h * 0.55f, -w * 0.12f, w * 0.28f, h * 0.2f, w * 0.28f, lon, lat);
        }

        static void Bush(MeshBuffers mb, float h, float w, int detail)
        {
            int lon = detail == 2 ? 8 : 5, lat = detail == 2 ? 5 : 3;
            Ellipsoid(mb, PropSub.Foliage, 0, h * 0.5f, 0, w * 0.5f, h * 0.5f, w * 0.5f, lon, lat);
            if (detail == 2) Ellipsoid(mb, PropSub.Foliage, w * 0.25f, h * 0.35f, w * 0.1f, w * 0.3f, h * 0.35f, w * 0.3f, lon, lat);
        }

        // ------------------------------------------------------------------------------------------------------ buildings
        static void House(MeshBuffers mb, float w, float d, float h, int detail)
        {
            float wallH = h * 0.7f;
            Box(mb, PropSub.Wall, 0, 0, 0, w, wallH, d);
            Hip(mb, PropSub.Roof, 0, wallH, 0, w * 1.08f, h - wallH, d * 1.08f);
            if (detail >= 1)
            {
                Slab(mb, PropSub.Accent, -w * 0.25f, 0.0f, d * 0.5f + 0.01f, w * 0.18f, wallH * 0.65f);          // door
                Slab(mb, PropSub.Glow, w * 0.2f, wallH * 0.35f, d * 0.5f + 0.01f, w * 0.2f, wallH * 0.3f);         // window, lit at night
                Box(mb, PropSub.Glow, -w * 0.05f, wallH * 0.6f, d * 0.5f + 0.1f, 0.2f, 0.28f, 0.2f);              // porch lantern beside the door
            }
            if (detail == 2) Slab(mb, PropSub.Glass, w * 0.5f + 0.01f, wallH * 0.35f, 0f, 0f, 0f, d * 0.2f, wallH * 0.3f, true);
        }

        /// <summary>A plain building of its real footprint: lod 2 (detail 0) one box; detail 1 adds a roof slab (24 triangles); detail 2 adds a door and a grid of non-emissive windows on the front. No lamp geometry: a prop with no light spec must have none.</summary>
        /// <summary>
        /// A drive-in site until its production prefab is staged (P1 refuel at a pump): what is solid is drawn where it is solid (the catalogue's collision boxes: shop, columns, islands, walls),
        /// with a roof slab over the canopy columns (tall thin boxes) and a painted forecourt, so the open forecourt reads as open and the pumps as islands. Rule: drawn = collision.
        /// </summary>
        static void Site(MeshBuffers mb, PropDef def, int detail)
        {
            float w = def.widthM, d = def.depthM; bool start = def.tags != null && Array.IndexOf(def.tags, "start_place") >= 0;      // the depot and the home a drive starts from: they stand on a paved plate of their own and have no canopy
            if (detail >= 1 && !start) Box(mb, PropSub.Wall, 0, 0.0f, 0, w - 0.2f, 0.03f, d - 0.2f);                                       // the forecourt: a paint-thin concrete slab (the terrain under a lot is level)
            float cx0 = float.MaxValue, cz0 = float.MaxValue, cx1 = float.MinValue, cz1 = float.MinValue, top = 0f;
            foreach (var b in def.boxes)
            {
                float bw = b.x1 - b.x0, bh = b.y1 - b.y0, bd = b.z1 - b.z0;
                bool column = !start && bw < 1.2f && bd < 1.2f && b.y1 > 4.0f;
                int sub = column ? PropSub.Metal : bh < 2.6f && (bw < 2f || bd < 2f) ? PropSub.Accent : PropSub.Wall;    // columns, islands and wall runs, buildings
                if (column) { cx0 = Math.Min(cx0, b.x0); cz0 = Math.Min(cz0, b.z0); cx1 = Math.Max(cx1, b.x1); cz1 = Math.Max(cz1, b.z1); top = Math.Max(top, b.y1); }
                if (detail == 0 && (column || bh <= 3f)) continue;                                                              // far away: the buildings, the totem and the canopy only
                Box(mb, sub, (b.x0 + b.x1) * 0.5f, b.y0, (b.z0 + b.z1) * 0.5f, bw, bh, bd);
                if (detail >= (start ? 2 : 1) && sub == PropSub.Wall && bw >= 2f && bd >= (start ? 2f : 3f) && (start || bw >= 3f)) Box(mb, PropSub.Roof, (b.x0 + b.x1) * 0.5f, b.y1, (b.z0 + b.z1) * 0.5f, bw + 0.3f, 0.25f, bd + 0.3f);   // a roof on the shop and the generator house, so they stand out from the paving
            }
            if (start && detail == 2 && def.HasLight) foreach (var k in def.light.heads) Box(mb, PropSub.Glow, k.x, k.y, k.z, 0.4f, 0.08f, 0.4f);
            if (detail == 2 && def.HasSockets)
                foreach (var k in def.sockets)
                    if (k != null && ServicePoints.IsFuel(k.kind))
                    {   // the pump's display and nozzle face, on the island side the vehicle stands at
                        float r = k.yawDeg * (float)Math.PI / 180f;
                        Box(mb, PropSub.SignPanel, k.x + (float)Math.Sin(r) * 0.32f, 1.0f, k.z + (float)Math.Cos(r) * 0.32f, 0.12f, 0.9f, 0.7f);
                    }
            if (top > 0f)
            {
                const float overX = 3.5f, overZ = 5f;                                                                               // the islands reach about 4.5 m either side of the column line
                Box(mb, PropSub.Roof, (cx0 + cx1) * 0.5f, top, (cz0 + cz1) * 0.5f, cx1 - cx0 + 2f * overX, 0.9f, cz1 - cz0 + 2f * overZ);   // the canopy
                if (detail == 2 && def.HasLight) FlatDown(mb, PropSub.Glow, (cx0 + cx1) * 0.5f, top - 0.01f, (cz0 + cz1) * 0.5f, cx1 - cx0 + overX, cz1 - cz0 + overZ);   // its lit soffit
            }
        }

        static void CityBuilding(MeshBuffers mb, float w, float d, float h, int detail)
        {
            Box(mb, PropSub.Wall, 0, 0, 0, w, h, d);
            if (detail == 0) return;
            Box(mb, PropSub.Roof, 0, h, 0, w * 1.02f, 0.4f, d * 1.02f);
            if (detail == 1) return;
            int floors = Math.Max(1, Math.Min(8, (int)(h / 3.4f))), cols = Math.Max(2, Math.Min(10, (int)(w / 4f)));
            Slab(mb, PropSub.Accent, -w * 0.12f, 0f, d * 0.5f + 0.01f, w * 0.24f, Math.Min(h * 0.4f, 3.2f));
            for (int f = 0; f < floors; f++)
                for (int c = 0; c < cols; c++)
                {
                    if (f == 0 && Math.Abs(-w * 0.5f + (c + 0.5f) * w / cols) < w * 0.14f) continue;                      // not over the door
                    Slab(mb, PropSub.Glass, -w * 0.5f + (c + 0.5f) * w / cols - 0.6f, 1.2f + f * Math.Max(1.5f, (h - 2.4f) / floors), d * 0.5f + 0.01f, 1.2f, 1.3f);
                }
        }

        static void Block(MeshBuffers mb, float w, float d, float h, int detail)
        {
            Box(mb, PropSub.Wall, 0, 0, 0, w, h, d);
            Box(mb, PropSub.Roof, 0, h, 0, w * 1.02f, 0.35f, d * 1.02f);
            if (detail == 0) return;
            int floors = Math.Max(2, (int)(h / 3.2f)), cols = Math.Max(2, (int)(w / 3f));
            if (detail == 1) { floors = Math.Min(floors, 3); }
            for (int f = 0; f < floors; f++)
                for (int c = 0; c < cols; c++)
                    Slab(mb, WindowLit(f, c) ? PropSub.Glow : PropSub.Glass, -w * 0.5f + (c + 0.5f) * w / cols - 0.6f, 1.2f + f * (h - 2.4f) / floors, d * 0.5f + 0.01f, 1.2f, 1.3f);
        }

        /// <summary>Which windows of an apartment block are lit at night: a fixed, scattered share (about 40%), the same for every block, so the placeholder reads as occupied rather than as a lit wall.</summary>
        public static bool WindowLit(int floor, int column) => (floor * 7 + column * 3) % 5 < 2;

        /// <summary>Which shop fronts of a shop row are open and lit (two of every three).</summary>
        public static bool ShopLit(int shop) => shop % 3 != 2;

        static void ShopRow(MeshBuffers mb, float w, float d, float h, int detail)
        {
            Box(mb, PropSub.Wall, 0, 0, 0, w, h, d);
            Box(mb, PropSub.Roof, 0, h, 0, w * 1.02f, 0.25f, d * 1.02f);
            // awning: a sloped slab over the shop fronts
            Wedge(mb, PropSub.Accent, 0, h * 0.62f, d * 0.5f, w * 0.98f, 1.4f, 0.5f);
            if (detail == 0) return;
            int shops = Math.Max(2, (int)(w / 4.5f));
            for (int s = 0; s < shops; s++)
            {
                float cx = -w * 0.5f + (s + 0.5f) * w / shops;
                Slab(mb, ShopLit(s) ? PropSub.Glow : PropSub.Glass, cx - 0.9f, 0.1f, d * 0.5f + 0.01f, 1.8f, h * 0.5f);
                if (detail == 2) Slab(mb, PropSub.SignPanel, cx - 1.1f, h * 0.7f, d * 0.5f + 0.02f, 2.2f, h * 0.2f);
            }
        }

        static void Kiosk(MeshBuffers mb, float w, float d, float h, int detail)
        {
            Box(mb, PropSub.Accent, 0, 0, 0, w, h * 0.85f, d);
            Box(mb, PropSub.Roof, 0, h * 0.85f, 0, w * 1.15f, h * 0.15f, d * 1.15f);
            Box(mb, PropSub.Glow, 0, h * 0.85f - 0.2f, d * 0.5f + 0.1f, 0.2f, 0.14f, 0.2f);                       // the bulb over the counter
            if (detail == 2) Slab(mb, PropSub.Glow, -w * 0.3f, h * 0.35f, d * 0.5f + 0.01f, w * 0.6f, h * 0.3f);
        }

        static void Stall(MeshBuffers mb, float w, float d, float h, int detail, bool bulbs = true)
        {
            float pr = 0.04f;
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) Box(mb, PropSub.Metal, sx * (w * 0.5f - pr), 0, sz * (d * 0.5f - pr), pr * 2f, h, pr * 2f);
            Wedge(mb, PropSub.Accent, 0, h, 0, w * 1.1f, 0.5f, d * 1.1f);
            if (bulbs) foreach (int sx in new[] { -1, 1 }) Box(mb, PropSub.Glow, sx * w * 0.35f, h - 0.3f, d * 0.5f - 0.1f, 0.14f, 0.16f, 0.14f);     // two bulbs under the awning
            if (detail == 2) Box(mb, PropSub.Wall, 0, 0.7f, 0, w * 0.9f, 0.1f, d * 0.6f);
        }

        static void Warehouse(MeshBuffers mb, float w, float d, float h, int detail)
        {
            float wallH = h * 0.8f;
            Box(mb, PropSub.Wall, 0, 0, 0, w, wallH, d);
            Gable(mb, PropSub.Roof, 0, wallH, 0, w * 1.04f, h - wallH, d * 1.04f);
            foreach (int sx in new[] { -1, 1 }) Head(mb, sx * w * 0.35f, wallH - 0.9f, d * 0.5f + 0.35f, 0.5f, 0.2f, 0.5f);     // two security lights on the front wall
            if (detail < 2) return;
            int doors = Math.Max(2, (int)(w / 9f));
            for (int i = 0; i < doors; i++) Slab(mb, PropSub.Accent, -w * 0.5f + (i + 0.5f) * w / doors - 1.8f, 0f, d * 0.5f + 0.01f, 3.6f, 4.2f);
        }

        static void FuelStation(MeshBuffers mb, float w, float d, float h, int detail)
        {
            float canopyY = 5.2f, cw = w * 0.62f, cd = d * 0.55f;
            Box(mb, PropSub.Accent, w * 0.1f, canopyY, d * 0.1f, cw, 0.6f, cd);
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) Box(mb, PropSub.Metal, w * 0.1f + sx * (cw * 0.5f - 0.5f), 0, d * 0.1f + sz * (cd * 0.5f - 0.5f), 0.4f, canopyY, 0.4f);
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) FlatDown(mb, PropSub.Glow, w * 0.1f + sx * cw * 0.25f, canopyY - 0.01f, d * 0.1f + sz * cd * 0.25f, 1.4f, 1.4f);   // canopy downlights
            Box(mb, PropSub.Wall, -w * 0.34f, 0, -d * 0.3f, w * 0.26f, 3.4f, d * 0.4f);
            Box(mb, PropSub.Roof, -w * 0.34f, 3.4f, -d * 0.3f, w * 0.28f, 0.3f, d * 0.42f);
            if (detail == 2)
            {
                Box(mb, PropSub.SignPanel, w * 0.42f, 0, -d * 0.4f, 0.6f, h, 1.2f);                    // price pylon
                Slab(mb, PropSub.Glow, w * 0.42f - 0.25f, h * 0.55f, -d * 0.4f + 0.61f, 0.5f, 1.5f);   // its lit price panel
                foreach (int p in new[] { -1, 1 }) Box(mb, PropSub.Accent, w * 0.1f + p * 2.2f, 0, d * 0.1f, 0.7f, 1.5f, 0.5f);   // pumps
            }
        }

        static void BusStop(MeshBuffers mb, float w, float d, float h, int detail)
        {
            foreach (int sx in new[] { -1, 1 }) Box(mb, PropSub.Metal, sx * (w * 0.5f - 0.1f), 0, 0, 0.12f, h, 0.12f);
            Box(mb, PropSub.Roof, 0, h, 0, w * 1.1f, 0.15f, d);
            FlatDown(mb, PropSub.Glow, 0, h - 0.01f, 0, w * 0.5f, 0.3f);                                   // the shelter light under the roof
            if (detail == 2) { Box(mb, PropSub.Trunk, 0, 0.45f, -d * 0.25f, w * 0.7f, 0.08f, 0.4f); Slab(mb, PropSub.Glass, -w * 0.5f + 0.2f, 0.4f, -d * 0.5f + 0.01f, w - 0.4f, h - 0.7f); }
        }

        /// <summary>
        /// A bus shelter of the transport kit (tagged bus_stop) until its prefab is staged: open at the front (+z, the road), posts and a glass panel at the back, a bench, the roof, and its
        /// light glowing under each head of the catalogue entry. Far away only the roof, the back panel and the glow.
        /// </summary>
        static void KitShelter(MeshBuffers mb, PropDef def, int detail)
        {
            float w = def.widthM, d = def.depthM, h = def.heightM;
            Box(mb, PropSub.Roof, 0, h - 0.12f, 0, w, 0.12f, d);
            Slab(mb, PropSub.Glass, -w * 0.5f + 0.15f, 0.3f, -d * 0.5f + 0.05f, w - 0.3f, h - 0.6f);
            if (detail >= 1) foreach (int sx in new[] { -1, 1 }) Box(mb, PropSub.Metal, sx * (w * 0.5f - 0.12f), 0, -d * 0.5f + 0.12f, 0.1f, h - 0.12f, 0.1f);
            if (detail == 2) Box(mb, PropSub.Trunk, 0, 0.42f, -d * 0.25f, w * 0.75f, 0.06f, 0.4f);           // the bench
            if (def.light != null && def.light.heads != null) foreach (var hd in def.light.heads) FlatDown(mb, PropSub.Glow, hd.x, h - 0.125f, hd.z - 0.2f, Math.Min(1.6f, w * 0.3f), 0.25f);
        }

        static void Pole(MeshBuffers mb, float h, float r, int detail)
        {
            int sides = detail == 2 ? 6 : 4;
            Frustum(mb, PropSub.Trunk, 0, 0, 0, r, 0, 0, h, r * 0.6f, sides);
        }

        // The luminaires. A head is a small housing (Metal) with its lit face (Lamp) looking down; the head positions in prop_catalog.json (light.heads) are the centres of these lit faces.
        static void StreetLight(MeshBuffers mb, float h, float w, int detail)
        {
            Pole(mb, h, 0.12f, detail);
            Box(mb, PropSub.Metal, 0, h - 0.1f, w * 0.25f, 0.1f, 0.1f, w * 0.5f);
            Head(mb, 0, h - 0.34f, w * 0.5f, 0.36f, 0.16f, 0.72f);
        }

        static void VillageLight(MeshBuffers mb, float h, float w, int detail)
        {
            Frustum(mb, PropSub.Trunk, 0, 0, 0, 0.13f, 0, 0, h, 0.08f, detail == 2 ? 6 : 4);
            Box(mb, PropSub.Metal, 0, h - 0.12f, w * 0.25f, 0.07f, 0.07f, w * 0.5f);
            Head(mb, 0, h - 0.3f, w * 0.5f, 0.26f, 0.13f, 0.46f);
        }

        /// <summary>A median luminaire: one pole on the central reservation, an arm over each carriageway (arms along the local x axis; the prop is turned along the road).</summary>
        static void HighwayLight(MeshBuffers mb, float h, float w, int detail)
        {
            Frustum(mb, PropSub.Metal, 0, 0, 0, 0.17f, 0, 0, h, 0.09f, detail == 2 ? 8 : detail == 1 ? 6 : 4);
            float arm = w * 0.5f - 0.35f;
            foreach (int sx in new[] { -1, 1 })
            {
                Box(mb, PropSub.Metal, sx * (arm * 0.5f), h - 0.14f, 0, arm, 0.12f, 0.12f);
                Head(mb, sx * w * 0.5f, h - 0.4f, 0, 0.7f, 0.18f, 0.36f);
            }
        }

        /// <summary>A high mast at a junction: a stout pole and a ring carrying three downward heads.</summary>
        static void JunctionMast(MeshBuffers mb, float h, int detail)
        {
            Frustum(mb, PropSub.Metal, 0, 0, 0, 0.26f, 0, 0, h, 0.14f, detail == 2 ? 8 : detail == 1 ? 6 : 4);
            Box(mb, PropSub.Metal, 0, h - 0.5f, 0, 0.9f, 0.14f, 0.9f);
            for (int k = 0; k < 3; k++)
            {
                float a = (90f + k * 120f) * (float)Math.PI / 180f, x = (float)Math.Cos(a) * 1.6f, z = (float)Math.Sin(a) * 1.6f;
                Box(mb, PropSub.Metal, x * 0.5f, h - 0.5f, z * 0.5f, 0.12f + Math.Abs(x) * 0.5f, 0.1f, 0.12f + Math.Abs(z) * 0.5f);
                Head(mb, x, h - 0.8f, z, 0.6f, 0.2f, 0.6f);
            }
        }

        /// <summary>A luminaire head: a housing (Metal) whose underside is the lit face (Lamp).</summary>
        static void Head(MeshBuffers mb, float cx, float yCentre, float cz, float w, float h, float d)
        {
            Box(mb, PropSub.Metal, cx, yCentre - h * 0.5f + h * 0.2f, cz, w, h * 0.8f, d);
            FlatDown(mb, PropSub.Lamp, cx, yCentre - h * 0.5f + h * 0.2f - 0.004f, cz, w * 0.86f, d * 0.86f);
        }

        /// <summary>A flat quad at height y facing down (the lit face of a downlight, a canopy light, a shelter light).</summary>
        static void FlatDown(MeshBuffers mb, int sub, float cx, float y, float cz, float w, float d)
            => mb.QuadFacing(sub, new V3(cx - w / 2, y, cz - d / 2), new V3(cx + w / 2, y, cz - d / 2), new V3(cx - w / 2, y, cz + d / 2), new V3(cx + w / 2, y, cz + d / 2), new V3(0, -1, 0), new V2(0, 0), new V2(1, 0), new V2(0, 1), new V2(1, 1));

        static void Sign(MeshBuffers mb, float w, float h, float d, int detail)
        {
            Box(mb, PropSub.Metal, -w * 0.38f, 0, 0, 0.1f, h, 0.1f);
            if (detail == 2) Box(mb, PropSub.Metal, w * 0.38f, 0, 0, 0.1f, h, 0.1f);
            float py = h - 1.3f;
            Box(mb, PropSub.SignPanel, 0, py, 0.08f, w, 1.4f, d);
        }

        static void Billboard(MeshBuffers mb, float w, float h, float d, int detail)
        {
            foreach (int sx in new[] { -1, 1 }) Box(mb, PropSub.Metal, sx * w * 0.3f, 0, 0, 0.35f, h - 3.2f, 0.35f);
            Box(mb, PropSub.SignPanel, 0, h - 4.2f, 0, w, 4.2f, d);
            if (detail == 2) Box(mb, PropSub.Metal, 0, h - 4.3f, 0, w * 1.02f, 0.1f, d * 1.5f);
            if (detail == 2)
                foreach (int sx in new[] { -1, 1 })
                {   // two flood lamps on arms over the top edge, looking down at the panel
                    Box(mb, PropSub.Metal, sx * w * 0.25f, h, d * 0.5f + 0.25f, 0.08f, 0.08f, 0.5f);
                    Head(mb, sx * w * 0.25f, h + 0.1f, d * 0.5f + 0.6f, 0.5f, 0.2f, 0.4f);
                }
        }

        static void Mast(MeshBuffers mb, float h, float w, int detail)
        {
            int legs = 3; float r = w * 0.5f;
            for (int l = 0; l < legs; l++)
            {
                float a = l * 2f * (float)Math.PI / legs;
                float x0 = (float)Math.Cos(a) * r, z0 = (float)Math.Sin(a) * r, x1 = x0 * 0.2f, z1 = z0 * 0.2f;
                Frustum(mb, PropSub.Metal, x0, z0, 0, 0.12f, x1, z1, h, 0.06f, detail == 2 ? 4 : 3);
            }
            int platforms = detail == 2 ? 4 : detail == 1 ? 2 : 0;
            for (int p = 1; p <= platforms; p++) Box(mb, PropSub.Accent, 0, h * p / (platforms + 1), 0, r * 1.2f * (1f - 0.7f * p / (platforms + 1f)), 0.25f, r * 1.2f * (1f - 0.7f * p / (platforms + 1f)));
            Box(mb, PropSub.Beacon, 0, h, 0, 0.34f, 0.34f, 0.34f);                                         // red obstruction light at the top
            Box(mb, PropSub.Beacon, r * 0.6f, h * 0.5f, 0, 0.28f, 0.28f, 0.28f);                           // and one half way up, on a leg
        }

        // ------------------------------------------------------------------------------------------------------ primitives
        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        /// <summary>Open-bottom box. (cx, y0, cz) is the centre of the base; faces wind outwards.</summary>
        /// <summary>A street light of the transport kit: a pole, an arm to each lamp head (from the catalogue's light heads) and the lit head itself; one pole far away.</summary>
        static void KitLight(MeshBuffers mb, PropDef def, int detail)
        {
            float h = def.heightM;
            if (detail == 0) { Box(mb, PropSub.Metal, 0, 0, 0, 0.22f, h, 0.22f); return; }
            Box(mb, PropSub.Metal, 0, 0, 0, 0.22f, h * 0.97f, 0.22f);
            if (detail == 2) Box(mb, PropSub.Metal, 0, 0, 0, 0.5f, 0.6f, 0.5f);                 // the base plinth up close
            foreach (var hd in def.light.heads)
            {
                Box(mb, PropSub.Lamp, hd.x, hd.y - 0.2f, hd.z, 0.45f, 0.22f, 0.6f);
                if (detail == 2 && (Math.Abs(hd.x) > 0.3f || Math.Abs(hd.z) > 0.3f)) Box(mb, PropSub.Metal, hd.x * 0.5f, hd.y + 0.02f, hd.z * 0.5f, Math.Max(0.1f, Math.Abs(hd.x)), 0.08f, Math.Max(0.1f, Math.Abs(hd.z)));
            }
        }

        /// <summary>A row of three parked cars lengthwise along x (the set's width): bodies and cabins up close, bodies alone further, one low block far away.</summary>
        static void ParkedCars(MeshBuffers mb, float w, float d, float h, int detail)
        {
            if (detail == 0) { Box(mb, PropSub.Accent, 0, 0f, 0, w, h * 0.6f, d); return; }
            float car = (w - 2.4f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                float cx = -w / 2 + car / 2 + i * (car + 1.2f);
                Box(mb, PropSub.Accent, cx, 0f, 0, car, h * 0.6f, d * 0.92f);                     // the body down to the road (the wheels are not modelled in a placeholder)
                if (detail == 2) Box(mb, PropSub.Glass, cx - car * 0.05f, h * 0.6f, 0, car * 0.5f, h * 0.4f, d * 0.8f);
            }
        }

        public static void Box(MeshBuffers mb, int sub, float cx, float y0, float cz, float w, float h, float d)
            => RoadGeometry.AddBox(mb, sub, new V3(cx, y0, cz), w, h, d, new V3(0, 0, 1), new V3(1, 0, 0));

        /// <summary>A flat quad on the +z (or +x when sideFacing) face, x0..x0+w, y0..y0+h, slightly proud of the wall.</summary>
        static void Slab(MeshBuffers mb, int sub, float x0, float y0, float z, float w, float h) => Slab(mb, sub, x0, y0, z, 0f, 0f, w, h, false);
        static void Slab(MeshBuffers mb, int sub, float x0, float y0, float z, float _a, float _b, float w, float h, bool sideFacing)
        {
            if (!sideFacing)
                mb.QuadFacing(sub, new V3(x0, y0, z), new V3(x0 + w, y0, z), new V3(x0, y0 + h, z), new V3(x0 + w, y0 + h, z), new V3(0, 0, 1), new V2(0, 0), new V2(1, 0), new V2(0, 1), new V2(1, 1));
            else
                mb.QuadFacing(sub, new V3(x0, y0, z - w * 0.5f), new V3(x0, y0, z + w * 0.5f), new V3(x0, y0 + h, z - w * 0.5f), new V3(x0, y0 + h, z + w * 0.5f), new V3(1, 0, 0), new V2(0, 0), new V2(1, 0), new V2(0, 1), new V2(1, 1));
        }

        /// <summary>Hip roof: four sloped faces meeting at a ridge.</summary>
        static void Hip(MeshBuffers mb, int sub, float cx, float y0, float cz, float w, float h, float d)
        {
            var c00 = new V3(cx - w / 2, y0, cz - d / 2); var c10 = new V3(cx + w / 2, y0, cz - d / 2); var c01 = new V3(cx - w / 2, y0, cz + d / 2); var c11 = new V3(cx + w / 2, y0, cz + d / 2);
            var apex = new V3(cx, y0 + h, cz);
            Tri(mb, sub, c00, c10, apex, new V3(0, 0.5f, -1)); Tri(mb, sub, c11, c01, apex, new V3(0, 0.5f, 1));
            Tri(mb, sub, c10, c11, apex, new V3(1, 0.5f, 0)); Tri(mb, sub, c01, c00, apex, new V3(-1, 0.5f, 0));
        }

        /// <summary>Gable roof: two slopes plus two triangular end walls.</summary>
        static void Gable(MeshBuffers mb, int sub, float cx, float y0, float cz, float w, float h, float d)
        {
            float x0 = cx - w / 2, x1 = cx + w / 2, z0 = cz - d / 2, z1 = cz + d / 2, ry = y0 + h;
            mb.QuadFacing(sub, new V3(x0, y0, z0), new V3(x0, y0, z1), new V3(cx, ry, z0), new V3(cx, ry, z1), new V3(-1, 1, 0), new V2(0, 0), new V2(1, 0), new V2(0, 1), new V2(1, 1));
            mb.QuadFacing(sub, new V3(x1, y0, z0), new V3(x1, y0, z1), new V3(cx, ry, z0), new V3(cx, ry, z1), new V3(1, 1, 0), new V2(0, 0), new V2(1, 0), new V2(0, 1), new V2(1, 1));
            Tri(mb, PropSub.Wall, new V3(x0, y0, z0), new V3(x1, y0, z0), new V3(cx, ry, z0), new V3(0, 0, -1));
            Tri(mb, PropSub.Wall, new V3(x0, y0, z1), new V3(x1, y0, z1), new V3(cx, ry, z1), new V3(0, 0, 1));
        }

        /// <summary>A sloped slab (an awning): high edge against the wall at z = back, low edge at z + depth.</summary>
        static void Wedge(MeshBuffers mb, int sub, float cx, float y0, float zWall, float w, float drop, float depth)
        {
            float x0 = cx - w / 2, x1 = cx + w / 2;
            mb.QuadFacing(sub, new V3(x0, y0, zWall), new V3(x1, y0, zWall), new V3(x0, y0 - drop, zWall + depth), new V3(x1, y0 - drop, zWall + depth), new V3(0, 1, 0.5f), new V2(0, 0), new V2(1, 0), new V2(0, 1), new V2(1, 1));
            mb.QuadFacing(sub, new V3(x0, y0, zWall), new V3(x1, y0, zWall), new V3(x0, y0 - drop, zWall + depth), new V3(x1, y0 - drop, zWall + depth), new V3(0, -1, -0.5f), new V2(0, 0), new V2(1, 0), new V2(0, 1), new V2(1, 1));
        }

        static void Tri(MeshBuffers mb, int sub, V3 a, V3 b, V3 c, V3 outward)
        {
            int i = mb.Add(a, new V2(0, 0)), j = mb.Add(b, new V2(1, 0)), k = mb.Add(c, new V2(0.5f, 1));
            var n = MeshBuffers.Cross(b - a, c - a);
            if (MeshBuffers.Dot(n, outward) >= 0f) mb.Tri(sub, i, j, k); else mb.Tri(sub, i, k, j);
        }

        /// <summary>A tapered cylinder segment between two circles (centres (x,z) at heights y0/y1).</summary>
        static void Frustum(MeshBuffers mb, int sub, float x0, float z0, float y0, float r0, float x1, float z1, float y1, float r1, int sides)
        {
            for (int s = 0; s < sides; s++)
            {
                float a0 = s * 2f * (float)Math.PI / sides, a1 = (s + 1) * 2f * (float)Math.PI / sides;
                var p00 = new V3(x0 + (float)Math.Cos(a0) * r0, y0, z0 + (float)Math.Sin(a0) * r0); var p10 = new V3(x0 + (float)Math.Cos(a1) * r0, y0, z0 + (float)Math.Sin(a1) * r0);
                var p01 = new V3(x1 + (float)Math.Cos(a0) * r1, y1, z1 + (float)Math.Sin(a0) * r1); var p11 = new V3(x1 + (float)Math.Cos(a1) * r1, y1, z1 + (float)Math.Sin(a1) * r1);
                float am = (a0 + a1) * 0.5f;
                mb.QuadFacing(sub, p00, p10, p01, p11, new V3((float)Math.Cos(am), 0.05f, (float)Math.Sin(am)), new V2(s / (float)sides, 0), new V2((s + 1) / (float)sides, 0), new V2(s / (float)sides, 1), new V2((s + 1) / (float)sides, 1));
            }
        }

        static void Ellipsoid(MeshBuffers mb, int sub, float cx, float cy, float cz, float rx, float ry, float rz, int lon, int lat)
        {
            V3 P(int i, int j)
            {
                float th = (float)Math.PI * j / lat, ph = 2f * (float)Math.PI * i / lon;
                return new V3(cx + rx * (float)(Math.Sin(th) * Math.Cos(ph)), cy + ry * (float)Math.Cos(th), cz + rz * (float)(Math.Sin(th) * Math.Sin(ph)));
            }
            for (int j = 0; j < lat; j++)
                for (int i = 0; i < lon; i++)
                {
                    var a = P(i, j); var b = P(i + 1, j); var c = P(i, j + 1); var e = P(i + 1, j + 1);
                    var centre = new V3((a.X + b.X + c.X + e.X) / 4f - cx, (a.Y + b.Y + c.Y + e.Y) / 4f - cy, (a.Z + b.Z + c.Z + e.Z) / 4f - cz);
                    if (j == 0) Tri(mb, sub, a, c, e, centre);
                    else if (j == lat - 1) Tri(mb, sub, a, b, c, centre);
                    else mb.QuadFacing(sub, a, b, c, e, centre, new V2(0, 0), new V2(1, 0), new V2(0, 1), new V2(1, 1));
                }
        }
    }

}
