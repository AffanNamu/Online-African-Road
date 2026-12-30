using System;

namespace ARO.Backend
{
    // JsonUtility DTOs matching PostgREST responses. Arrays are wrapped by SupabaseClient.

    [Serializable] public class SessionDto { public string access_token, refresh_token; public int expires_in; public UserDto user; }
    [Serializable] public class UserDto { public string id, email; }

    [Serializable] public class ProfileDto
    {
        public string id, display_name; public int level, jobs_completed; public long experience; public double distance_km;
    }
    [Serializable] public class WalletDto { public string player_id; public long balance; }

    [Serializable] public class LocationDto { public string slug, name, city; public double world_x, world_z; }
    [Serializable] public class JobDto
    {
        public string id, code, cargo_type, required_category, status, expires_at;
        public int cargo_weight_kg, difficulty, xp_reward, max_participants;
        public double distance_km; public long reward;
        public LocationDto origin, destination;   // embedded via PostgREST select / filled from the job board reply
        // from the server's job board (list_available_jobs): the server's own estimate and whether THIS player can take the job right now
        public int est_minutes, min_level, slots_taken; public bool eligible = true; public string blocked_reason;
        // cargo details and this player's estimate, all from the server (the Jobs screen shows them; the client computes none of it)
        public string cargo_category, cargo_description, cargo_image; public bool fragile, special_handling, has_vehicle; public double est_fuel_l; public long est_fuel_cost, est_profit;
    }
    [Serializable] public class VehicleDefDto
    {
        public string id, category, name, stats; // stats is parsed separately (jsonb)
        public int cargo_capacity_kg, passenger_capacity; public double fuel_capacity_l, max_speed_kmh; public long price;
    }
    [Serializable] public class OwnedVehicleDto
    {
        public string id, definition_id, name, status; public double fuel_l, damage_pct, odometer_km; public bool selected;
        [NonSerialized] public ARO.NetCore.VehicleWear wear;
    }
    [Serializable] public class AssignmentDto { public string id, job_id, vehicle_id, status; }

    [Serializable] public class TelemetryResult { public bool accepted; public string reason; public double verified_km; }
    [Serializable] public class CompleteJobResult { public long reward, bonus, xp, balance; public int level; }
    // ---- bus system (supabase migration 5)
    [Serializable] public class BusStopDto { public int seq, demand, alight_pct; public LocationDto location; }
    [Serializable] public class BusRouteDto
    {
        public string id, code, name; public int fare, xp_reward;
        public CityRef city = new CityRef();             // the city the route runs in (embedded)
        public BusStopDto[] stops = new BusStopDto[0];   // embedded bus_route_stops, sorted by seq client-side
    }
    [Serializable] public class CityRef { public string name; }
    /// <summary>serve_stop reply. Mid-route replies carry boarded/aboard/next_seq; the final reply carries completed=true plus totals.</summary>
    [Serializable] public class ServeStopResult
    {
        public bool completed; public int alighted, boarded, aboard, next_seq, passengers_carried, xp, level;
        public long fare, revenue, balance;
    }

    [Serializable] public class ListWrapper<T> { public T[] items; }
}
