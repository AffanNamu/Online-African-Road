using System.Collections.Generic;

namespace ARO.NetCore
{
    /// <summary>
    /// Which vehicle file a vehicle of the traffic wears and in which paint. Chosen from the agent's number, so the same agent always looks the same. In town (a street network) most taxis are kekes; on
    /// the long roads between towns, where a keke does not go, they are yellow saloons.
    /// </summary>
    public static class TrafficFleet
    {
        public readonly struct Look { public readonly string Model; public readonly float R, G, B; public readonly bool OwnPaint; public Look(string m, float r, float g, float b) { Model = m; R = r; G = g; B = b; OwnPaint = false; } public Look(string m) { Model = m; R = G = B = 1f; OwnPaint = true; } }

        // Everyday paints: silver, white, black, grey, dark red, blue, green, gold
        static readonly float[,] Paints = { { .62f, .63f, .65f }, { .86f, .86f, .84f }, { .05f, .05f, .06f }, { .27f, .28f, .30f }, { .38f, .03f, .03f }, { .06f, .13f, .32f }, { .07f, .20f, .13f }, { .55f, .46f, .30f } };
        static readonly float[,] TruckPaints = { { .60f, .07f, .05f }, { .10f, .24f, .48f }, { .84f, .84f, .82f }, { .78f, .47f, .05f }, { .12f, .32f, .19f } };

        static readonly float[,] SmallPaints = { { .06f, .06f, .07f }, { .55f, .05f, .05f }, { .05f, .22f, .48f }, { .80f, .80f, .78f }, { .04f, .32f, .26f } };

        /// <summary>Every model the traffic can wear (loaded one by one when a drive starts).</summary>
        public static readonly IReadOnlyList<string> Models = new[] { "car_saloon_01", "car_hatch_01", "van_family_01", "suv_family_01", "pickup_01", "car_lux_01", "keke_01", "okada_01", "ebike_01", "van_danfo_01", "suv_sahel_01", "truck_light_01", "truck_medium_01", "bus_city_01" };

        static readonly (int upTo, string model)[] Cars = { (36, "car_saloon_01"), (56, "car_hatch_01"), (69, "van_family_01"), (81, "suv_family_01"), (90, "pickup_01"), (95, "suv_sahel_01"), (100, "car_lux_01") };

        /// <summary>Length and body width (without the mirrors) of a model, metres: what the traffic keeps its distance by. Change it with the model.</summary>
        public static (float length, float width) Size(string model)
        {
            switch (model)
            {
                case "okada_01": return (1.9f, 0.75f); case "ebike_01": return (1.62f, 0.62f); case "keke_01": return (2.95f, 1.35f); case "car_hatch_01": return (4.05f, 1.75f); case "car_lux_01": return (5.2f, 1.9f); case "van_danfo_01": return (4.8f, 1.8f);
                case "van_family_01": return (5.05f, 1.9f); case "suv_family_01": return (4.8f, 1.85f); case "suv_sahel_01": return (5.2f, 1.95f); case "pickup_01": return (5.4f, 1.9f);
                case "truck_light_01": return (6.9f, 2.3f); case "truck_medium_01": return (8.3f, 2.5f); case "bus_city_01": return (12f, 2.55f); default: return (4.85f, 1.8f);
            }
        }

        static int Mix(int id) { unchecked { uint x = (uint)id * 2654435761u; x ^= x >> 15; x *= 2246822519u; x ^= x >> 13; return (int)(x & 0x7fffffff); } }

        public static Look For(TrafficKind kind, int id, bool town, bool small = false)
        {
            int h = Mix(id), p = h / 101 % 8, t = h / 101 % 5;
            switch (kind)
            {
                case TrafficKind.Motorcycle when small: { int c = h / 101 % 5; return new Look("ebike_01", SmallPaints[c, 0], SmallPaints[c, 1], SmallPaints[c, 2]); }
                case TrafficKind.Motorcycle: return new Look("okada_01", p % 3 == 0 ? .05f : p % 3 == 1 ? .50f : .05f, p % 3 == 2 ? .12f : .03f, p % 3 == 0 ? .05f : p % 3 == 1 ? .03f : .35f);
                case TrafficKind.Minibus: return h % 100 < 82 ? new Look("van_danfo_01") : new Look("van_danfo_01", Paints[1, 0], Paints[1, 1], Paints[1, 2]);
                case TrafficKind.Taxi: return town && h % 100 < 75 ? new Look("keke_01") : new Look("car_saloon_01", .90f, .60f, .03f);
                case TrafficKind.Truck: return h % 100 < 45 ? new Look("truck_medium_01", TruckPaints[t, 0], TruckPaints[t, 1], TruckPaints[t, 2]) : h % 100 < 75 ? new Look("truck_light_01", TruckPaints[t, 0], TruckPaints[t, 1], TruckPaints[t, 2]) : new Look("bus_city_01");
                default:        // what one meets on a Nigerian street: mostly saloons and small cars, then family vans, crossovers and pickups, here and there an off-roader or a big saloon
                    string car = "car_saloon_01"; int q = h % 100; foreach (var (upTo, id2) in Cars) if (q < upTo) { car = id2; break; }
                    if (car == "car_lux_01") p = p % 3 == 0 ? 2 : p % 3 == 1 ? 0 : 3; return new Look(car, Paints[p, 0], Paints[p, 1], Paints[p, 2]);
            }
        }
    }
}
