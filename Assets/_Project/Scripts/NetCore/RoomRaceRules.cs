namespace ARO.NetCore
{
    /// <summary>When a race of a room starts. The host decides once for everybody; each player's game counts down to the same moment of the shared clock.</summary>
    public static class RoomRaceRules
    {
        /// <summary>Seconds from the decision to the signal: long enough for the slowest connection to hear of it before the countdown.</summary>
        public const float LeadS = 7f;
        /// <summary>How long the first on the grid wait for the rest.</summary>
        public const float WaitForAllS = 60f, WaitForAnyoneS = 90f;

        /// <param name="members">players the room has</param>
        /// <param name="onGrid">players whose car stands on the grid</param>
        /// <param name="waited">seconds since the first of them stood there</param>
        public static bool Start(int members, int onGrid, double waited) => onGrid > 0 && (onGrid >= members || onGrid >= 2 && waited >= WaitForAllS || waited >= WaitForAnyoneS);

        /// <summary>The time on the race clock (negative before the signal); null while no start is set. A start that was over before this player stood on the grid is somebody else's race.</summary>
        public static float? Clock(double now, double startAt, double readyAt) => startAt > 0 && startAt > readyAt ? (float)(now - startAt) : (float?)null;
    }
}
