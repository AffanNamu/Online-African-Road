using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    /// <summary>
    /// The car meet (docs/MULTIPLAYER.md, "The car meet"): every evening, for an hour, drivers gather in the warehouse yard of one city, another one each day. Real players are spread over many cities and many hours; one place and
    /// one hour bring them together. Every game works it out from the date alone, so no server is asked and nothing is stored. Times are UTC inside; the player reads their own clock.
    /// </summary>
    public static class CarMeet
    {
        /// <summary>20:00 in West Africa.</summary>
        public const int StartHourUtc = 19; public const int Minutes = 60, SoonMinutes = 30;
        /// <summary>The cities in turn. Each has a yard, and roads join them all, so a meet can be driven to.</summary>
        public static readonly string[] Cities = { "ng-abuja-central", "ng-kano-city", "ng-lagos-victoria", "ng-jos-city", "ng-portharcourt-city", "ng-kaduna-city", "ng-yola-city" };

        public struct Meet
        {
            public string Route; public DateTime StartUtc; public DateTime EndUtc => StartUtc.AddMinutes(Minutes);
            public bool On(DateTime utc) => utc >= StartUtc && utc < EndUtc;
            /// <summary>It is on, or begins within half an hour: time to go there.</summary>
            public bool Near(DateTime utc) => utc >= StartUtc.AddMinutes(-SoonMinutes) && utc < EndUtc;
        }

        /// <summary>The meet that is on, or the next one.</summary>
        public static Meet Next(DateTime utc)
        {
            var start = new DateTime(utc.Year, utc.Month, utc.Day, StartHourUtc, 0, 0, DateTimeKind.Utc); if (utc >= start.AddMinutes(Minutes)) start = start.AddDays(1);
            int day = (int)(start.Date - new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays; return new Meet { Route = Cities[((day % Cities.Length) + Cities.Length) % Cities.Length], StartUtc = start };
        }

        /// <summary>"Now, until 21:00", "Today at 20:00", "Tomorrow at 20:00" on the clock of the player's device (`offset` = its distance from UTC).</summary>
        public static string When(Meet m, DateTime utc, TimeSpan offset)
        {
            DateTime a = m.StartUtc + offset, e = m.EndUtc + offset, now = utc + offset; var c = System.Globalization.CultureInfo.InvariantCulture;
            return m.On(utc) ? "Now, until " + e.ToString("HH:mm", c) : (a.Date == now.Date ? "Today" : a.Date == now.Date.AddDays(1) ? "Tomorrow" : a.ToString("dddd", c)) + " at " + a.ToString("HH:mm", c);
        }

        /// <summary>Where the cars gather: the open middle of the yard. False in a world without one.</summary>
        public static bool PlaceIn(RouteModel m, out float x, out float y, out float z)
        {
            x = y = z = 0f; var p = StartPlaces.PlateOf(m, StartPlaces.Depot); if (p == null) return false; var w = p.ToWorld(2f, 10f); x = w.X; y = w.Y; z = w.Z; return true;
        }
    }
}
