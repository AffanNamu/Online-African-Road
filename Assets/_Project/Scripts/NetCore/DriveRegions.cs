using System;
using System.Collections.Generic;
using System.Linq;

namespace ARO.NetCore
{
    /// <summary>One world the player can drive in: a route of the game (Resources/Routes/{RouteId}.route.json) and what can be done there.</summary>
    public sealed class DriveRegion
    {
        public string RouteId, Name, CityId, Note;
        /// <summary>Server jobs, bus routes and convoys exist for this world (their locations are in it). Kano has none until the server's Kano data (P3).</summary>
        public bool Jobs, Bus, Convoy;
        /// <summary>A race ground (RaceTracks): reached from the race button, not listed with the city's drives.</summary>
        public bool Race;
    }

    /// <summary>
    /// The player's choice of where to drive (owner decision of 2026-11-14: "add Kano to the player's route selection"). The shipped Lagos to Ibadan road keeps everything; the two Kano city routes are
    /// free drive (refuelling at their stations included) until the server has Kano locations, jobs and a bus route (P3 of docs/FUNCTIONAL_PLACES_PROPOSAL.md). Pure: the game stores the id on the
    /// device and loads that route at start.
    /// </summary>
    public static class DriveRegions
    {
        public const string Shipped = "ng-lagos-ibadan";
        public static readonly IReadOnlyList<DriveRegion> All = new[]
        {
            new DriveRegion { RouteId = Shipped, Name = "Lagos – Ibadan", CityId = "lagos", Jobs = true, Bus = true, Convoy = true, Note = "The production corridor: jobs, bus routes, convoys and free drive." },
            new DriveRegion { RouteId = "ng-lagos-island", Name = "Lagos Island", CityId = "lagos", Note = "Over the Third Mainland Bridge onto the elevated Ring Road, down to the Marina under the towers, and the streets of Lagos Island. Free drive." },
            new DriveRegion { RouteId = "ng-lagos-victoria", Name = "Victoria Island and Lekki", CityId = "lagos", Note = "From Lekki Phase 1 over the Link Bridge into Ikoyi, across Falomo Bridge and through Victoria Island to Ahmadu Bello Way. Free drive." },
            new DriveRegion { RouteId = "ng-lagos-apapa", Name = "Apapa and the port", CityId = "lagos", Note = "Over Eko Bridge beside the city railway, down Wharf Road through the port gate, along the quays under the cranes and the ships, and back by Creek Road with its broken stretches. Free drive." },
            new DriveRegion { RouteId = "ng-abuja-central", Name = "Abuja", CityId = "abuja", Note = "In through the City Gate, down Constitution Avenue past the National Mosque and the ministries to the National Assembly under Aso Rock, and back through the city by Independence Avenue. Free drive." },
            new DriveRegion { RouteId = "ng-kaduna-city", Name = "Kaduna", CityId = "kaduna", Note = "Down from Kawo past the Sultan Bello Mosque and Lugard Hall, along Ahmadu Bello Way through the market town and over the River Kaduna beside the old railway bridge. Free drive." },
            new DriveRegion { RouteId = "ng-lokoja-city", Name = "Lokoja", CityId = "lokoja", Note = "Under the hills on the Abuja road, along the river at the foot of Mount Patti, through the old town and down Ganaja Road to where the Niger and the Benue meet. Free drive." },
            new DriveRegion { RouteId = "ng-yola-city", Name = "Yola", CityId = "yola", Note = "Over the long Benue bridge into Jimeta, past the market and the airport, down through Karewa and round the old town of the Lamido. Two roads lead away: by Jos or by Jalingo. Free drive." },
            new DriveRegion { RouteId = "ng-mubi-city", Name = "Mubi", CityId = "mubi", Note = "Up from Yola past the cattle market, along the market street through the old town, over the Yedzaram to the university quarter and out towards Michika under the Mandara mountains. Free drive." },
            new DriveRegion { RouteId = "ng-jalingo-city", Name = "Jalingo", CityId = "jalingo", Note = "In from Wukari past the government quarter, over the Lamurde, through the new town past the stadium and out to Numan and Yola, with the old town between the two rivers. Free drive." },
            new DriveRegion { RouteId = "ng-jos-city", Name = "Jos", CityId = "jos", Note = "Up the Bukuru expressway between the granite hills, past the villa quarter to Terminus and the market streets, by the hospital hill and the university and out on the Bauchi road. Free drive." },
            new DriveRegion { RouteId = "ng-portharcourt-city", Name = "Port Harcourt", CityId = "port-harcourt", Note = "Down Aba Road from Rumuokwurusi past Garrison and the park to the port on the Bonny River, through the gate, along the quay under the cranes and the ships and out on the river road, with the old township and the creeks beside it. Two roads lead away: by Enugu to Lokoja and Abuja, or by Benin City to Lagos. Free drive." },
            new DriveRegion { RouteId = "ng-kano-city", Name = "Kano City", CityId = "kano", Note = "The city on the master plan: the A2 from Zaria through the gateway onto the ring road, the middle ring, the road along the old city wall, the radial arterials and the modern residential estate, with shops, homes, mosques and fuel stations along every road (77 km of streets). The old city inside the wall is not built yet. Free drive; no jobs or bus routes here yet." },
            new DriveRegion { RouteId = "ng-kano-city-e1", Name = "Kano city streets", CityId = "kano", Note = "Arterial, collector and estate streets with their districts, mosques and twelve fuel stations. Free drive." },
            new DriveRegion { RouteId = "ng-kano-city-f1", Name = "Kano flyover interchange", CityId = "kano", Note = "The expressway on a flyover over a roundabout, with the city around it. Free drive." },
            new DriveRegion { RouteId = "ng-kano-raceway", Name = "Kano Raceway", CityId = "kano", Race = true, Note = "The race ground outside the city: four lanes, two kilometres, stands at the start and the finish. Races only." },
        };

        /// <summary>The region for a stored id; the shipped road for anything unknown, empty or tampered with.</summary>
        public static DriveRegion Get(string routeId) => All.FirstOrDefault(r => r.RouteId == routeId) ?? All[0];
        public static bool Known(string routeId) => All.Any(r => r.RouteId == routeId);
        public static IEnumerable<DriveRegion> InCity(string cityId) => All.Where(r => r.CityId == cityId && !r.Race);

        /// <summary>Why a server job, bus route or convoy cannot start in this region; null when it can.</summary>
        public static string Blocked(DriveRegion r, string what)
        {
            bool ok = what == "job" ? r.Jobs : what == "bus" ? r.Bus : what == "convoy" ? r.Convoy : true;
            if (ok) return null;
            string thing = what == "job" ? "Jobs" : what == "bus" ? "Bus routes" : "Convoys";
            return $"{thing} in {r.Name} come with the server's data for it. Switch to {All[0].Name} on the world map to take one.";
        }
    }
}
