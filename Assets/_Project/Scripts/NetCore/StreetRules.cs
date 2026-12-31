using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ARO.NetCore
{
    /// <summary>
    /// Which players meet on the road (docs/MULTIPLAYER.md). Everyone who drives the same world of the same game version is looking for the same street; a street holds a few players, the next ones open another.
    /// Pure rules: the engine side (SessionService, StreetOnline) asks and does.
    /// </summary>
    public static class StreetRules
    {
        /// <summary>Raise it whenever what players send each other changes: two game versions that do not understand each other then never meet.</summary>
        public const int Protocol = 5;
        /// <summary>Players on one street. One player's browser passes every car on to all the others, so the number is what a phone connection can upload, not what the road can hold.</summary>
        public const int PlayersPerStreet = 8;
        public const int TicksPerSecond = 15;
        /// <summary>Where the relay stands. There is none in Africa; the sea cables from Lagos land in Europe, so the Netherlands is the near one. Naming it also spares the browser a search it cannot make (it needs UDP).</summary>
        public const string Region = "europe-west4";

        /// <summary>The name players with the same route look for. `room` separates test pages from each other and from real players.</summary>
        public static string Key(string routeId, string room = null)
        {
            if (string.IsNullOrEmpty(routeId) || !Regex.IsMatch(routeId, "^[a-z0-9-]{3,60}$")) return null;
            return $"p{Protocol}:{routeId}" + (string.IsNullOrEmpty(room) ? "" : ":test-" + room);
        }

        /// <summary>How many players drive in each world, from the names (keys) of the open streets. Streets of another game version, of test pages (or of another test) and whatever else has a name do not count.</summary>
        public static Dictionary<string, int> Where(IEnumerable<(string name, int players)> streets, string room = null)
        {
            var d = new Dictionary<string, int>(); string head = $"p{Protocol}:", tail = string.IsNullOrEmpty(room) ? "" : ":test-" + room; if (streets == null) return d;
            foreach (var (name, players) in streets)
            {
                if (name == null || players < 1 || !name.StartsWith(head, StringComparison.Ordinal) || !name.EndsWith(tail, StringComparison.Ordinal) || name.Length <= head.Length + tail.Length) continue; string id = name.Substring(head.Length, name.Length - head.Length - tail.Length); if (Key(id) == null) continue;
                d.TryGetValue(id, out int n); d[id] = n + Math.Min(players, PlayersPerStreet);
            }
            return d;
        }

        /// <summary>Should this player be on a street now? They drive, they are signed in, and no convoy (which has a session of its own) has first call.</summary>
        public static bool Wanted(bool switchedOn, bool hasVehicle, bool signedIn, bool inConvoy) => switchedOn && hasVehicle && signedIn && !inConvoy;

        /// <summary>
        /// Bytes per second a player's connection carries on a street of n players when everyone moves: what the hosting player uploads and what every other player downloads.
        /// `bytes` is one car's update on the wire. The plan's figures (docs/MULTIPLAYER.md) come from here.
        /// </summary>
        public static (float hostUp, float guestDown) Load(int players, int ticks = TicksPerSecond, float bytes = 60f)
        {
            if (players < 2) return (0f, 0f); float car = ticks * bytes;
            return ((players - 1) * (players - 1) * car, (players - 1) * car);
        }
    }

    /// <summary>
    /// Is the line to the street dead? The session record says "joined" before the line itself is up, and shaking hands takes a slow device many frames, so a new line gets half a minute; one that worked and
    /// went silent gets eight seconds.
    /// </summary>
    public sealed class StreetLine
    {
        public const double Opening = 30.0, Silent = 8.0;
        double _since = -1; bool _worked;
        public void Reset() { _since = -1; _worked = false; }
        /// <summary>True when it is time to give this street up.</summary>
        public bool Dead(bool alive, double now)
        {
            if (alive) { _worked = true; _since = -1; return false; }
            if (_since < 0) { _since = now; return false; }
            return now - _since > (_worked ? Silent : Opening);
        }
    }

    /// <summary>When to look for a street again after a failure: 5, 10, 20 ... at most 120 seconds, and at once after a street that worked has ended.</summary>
    public sealed class StreetRetry
    {
        int _fails; double _next;
        public bool Due(double now) => now >= _next;
        public void Failed(double now) { _next = now + Math.Min(120.0, 5.0 * Math.Pow(2, Math.Min(_fails, 5))); _fails++; }
        public void Joined() { _fails = 0; _next = 0; }
        public void Ended(double now) { _fails = 0; _next = now + 2.0; }
    }

    /// <summary>The wheels of another player's car: they turn as far as the car has moved and steer as the player steers (nothing is simulated for a car that somebody else drives).</summary>
    public sealed class RemoteWheels
    {
        public float RollDeg { get; private set; }
        public float SteerDeg { get; private set; }
        /// <param name="moved">metres along the car's own direction since the last call, negative backwards</param>
        /// <param name="radius">of the wheel, metres</param>
        /// <param name="steer">-1..1 as sent</param>
        public void Step(float moved, float radius, float steer, float maxSteerDeg, float dt)
        {
            if (!float.IsNaN(moved) && Math.Abs(moved) < 20f && radius > 0.05f) RollDeg = (RollDeg + moved / radius * 57.29578f) % 360f;       // a jump (joining, a reset to the road) turns nothing
            float to = Math.Max(-1f, Math.Min(1f, float.IsNaN(steer) ? 0f : steer)) * maxSteerDeg; SteerDeg += (to - SteerDeg) * (1f - (float)Math.Exp(-10f * Math.Max(0f, dt)));
        }
    }
}
