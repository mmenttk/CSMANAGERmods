using System.Collections.Generic;
using GodModeObserver.Core;

namespace GodModeObserver
{
    public static class ObserverRuntimeState
    {
        public static bool IsTurboSimActive { get; private set; }
        public static SimTargetKind ActiveTargetKind { get; private set; }
        public static int TargetYear { get; private set; }
        public static int TargetMonth { get; private set; }
        public static int TargetDay { get; private set; }
        public static int TargetMatchId { get; private set; }
        public static string TargetLabel { get; private set; } = "";
        public static string LastPauseBanner { get; set; }
        public static int PausedMatchId { get; set; }
        public static int AcknowledgedDayKey { get; set; }

        public static readonly HashSet<int> FollowedTeamIds = new HashSet<int>();

        public static int PendingSpectateMatchId { get; set; }
        public static int ActiveSpectateMatchId { get; set; }
        public static int LastAiTimeoutTeamId { get; set; }

        public static void StartTurboSim(
            SimTargetKind kind,
            int tgtY,
            int tgtM,
            int tgtD,
            string label,
            int targetMatchId = 0,
            int currentDayKey = 0)
        {
            IsTurboSimActive = true;
            ActiveTargetKind = kind;
            TargetYear = tgtY;
            TargetMonth = tgtM;
            TargetDay = tgtD;
            TargetMatchId = targetMatchId;
            TargetLabel = label ?? kind.ToString();
            LastPauseBanner = null;
            PausedMatchId = 0;
            // Acknowledge current day so resuming after a day's pause doesn't immediately re-stop on the same day
            AcknowledgedDayKey = currentDayKey;
        }

        public static void StopTurboSim(string reason = null, int pausedMatchId = 0)
        {
            IsTurboSimActive = false;
            ActiveTargetKind = SimTargetKind.None;
            TargetYear = 0;
            TargetMonth = 0;
            TargetDay = 0;
            TargetMatchId = 0;
            TargetLabel = "";
            if (!string.IsNullOrEmpty(reason))
            {
                LastPauseBanner = reason;
            }
            PausedMatchId = pausedMatchId;
        }

        public static void ClearPauseBanner()
        {
            LastPauseBanner = null;
            PausedMatchId = 0;
        }
    }
}
