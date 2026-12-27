using System.Collections.Generic;
using System.Linq;

namespace ARO.NetCore
{
    /// <summary>
    /// What the players of a room do together, as the server reports it (migration 20261224000001): drive, one job for everybody, or a race. A server without that migration reports no activity: the room
    /// then drives the server's route, as convoys always did. Pure: the lobby page and the game flow ask here so that they can never disagree.
    /// </summary>
    public static class RoomPlan
    {
        public const string Drive = "drive", Job = "job", Race = "race";

        /// <summary>The server knows plans at all (else the leader only chooses a route).</summary>
        public static bool Supported(string activity) => activity == Drive || activity == Job || activity == Race;

        /// <summary>Everything that has to be chosen is chosen.</summary>
        public static bool Complete(string activity, string place, string jobId, string raceCode, bool hasRoute)
        {
            if (!Supported(activity) || string.IsNullOrEmpty(place)) return hasRoute;
            return activity == Job ? !string.IsNullOrEmpty(jobId) : activity == Race ? !string.IsNullOrEmpty(raceCode) : true;
        }

        /// <summary>The world everybody has to be in. Null: this game does not have that place (an older version of the game than the leader's).</summary>
        public static DriveRegion World(string activity, string place)
        {
            if (!Supported(activity) || string.IsNullOrEmpty(place)) return DriveRegions.Get(null);
            return DriveRegions.Known(place) ? DriveRegions.Get(place) : null;
        }

        /// <summary>Where a room may go for an activity.</summary>
        public static IEnumerable<DriveRegion> Places(string activity) => DriveRegions.All.Where(r => activity == Race ? r.Race : !r.Race && (activity != Job || r.Jobs));

        public static string Missing(string activity) => activity == Job ? "Choose a job to start." : activity == Race ? "Choose a race to start." : "Choose where to drive.";

        /// <summary>The place in the row for a member (0 = the leader, then in the order they joined), so that nobody starts inside another car.</summary>
        public static int Slot(IReadOnlyList<(string id, bool leader)> members, string me)
        {
            if (members == null) return 0; int n = 1;
            foreach (var m in members) { if (m.leader) { if (m.id == me) return 0; continue; } if (m.id == me) return n; n++; }
            return n;
        }
        /// <summary>How many places from the back of the row a member starts: the leader in front, so that nobody has to drive through the friends ahead (cars hit each other). Whoever is not in the list yet comes last.</summary>
        public static int FromBack(int members, int slot) => System.Math.Max(0, members - 1 - slot);
        /// <summary>Room for a long truck with its trailer.</summary>
        public const float SlotGapM = 22f;
    }
}
