using System.Collections.Generic;
using System.Linq;

namespace ARO.NetCore
{
    /// <summary>A quick race against real players: join an open convoy that waits for the same race, or open one that others can find. It uses convoys as they are (activity "race"); nothing here talks to the server.</summary>
    public static class QuickRace
    {
        /// <summary>One lane of the race ground for each player.</summary>
        public const int Players = 4;
        public struct Open { public string Id, Activity, Place, Race, Phase; public int Members, Capacity; public bool Joinable, Password; }

        /// <summary>The convoy to join: waiting in the lobby for this race (any race if none waits for this one), no password, a free lane, the fullest first so that a race begins sooner. Null: open one.</summary>
        public static string Pick(IEnumerable<Open> open, string race, string place)
        {
            var fit = (open ?? new Open[0]).Where(o => o.Activity == RoomPlan.Race && o.Place == place && o.Phase == "lobby" && o.Joinable && !o.Password && o.Members > 0 && o.Members < System.Math.Min(o.Capacity, Players) && RaceEvents.All.Any(e => e.Id == o.Race)).ToList();
            return fit.OrderBy(o => o.Race == race ? 0 : 1).ThenByDescending(o => o.Members).Select(o => o.Id).FirstOrDefault();
        }
        /// <summary>The name of a new one, 32 letters at most, as the server allows: others see it in the list.</summary>
        public static string Name(RaceEvent e, string player) { string s = e.Name + (string.IsNullOrWhiteSpace(player) ? "" : " with " + player.Trim()); return s.Length <= 32 ? s : s.Substring(0, 32).TrimEnd(); }
    }
}
