using System;
using System.Linq;
using HarmonyLib;
using SmartEventScheduler.Core;

namespace SmartEventScheduler.Patches
{
    [HarmonyPatch]
    public static class SmartSchedulerPatches
    {
        [ThreadStatic] private static Tournament _activeTournament;
        [ThreadStatic] private static TournamentStage _activeStage;
        [ThreadStatic] private static int _slotsNeeded;
        [ThreadStatic] private static int _remainingEligible;
        [ThreadStatic] private static Random _rng;

        private static Random GetRng()
        {
            if (_rng == null)
            {
                _rng = new Random(unchecked(Environment.TickCount * 397 ^ System.Threading.Thread.CurrentThread.ManagedThreadId));
            }
            return _rng;
        }

        [HarmonyPatch(typeof(DashboardManager), "InviteTeamsToTournament")]
        [HarmonyPrefix]
        public static void InviteTeamsToTournament_Prefix(TournamentStage tournamentStage)
        {
            if (Plugin.EnableMod == null || !Plugin.EnableMod.Value) return;
            if (Plugin.EnableSmartAiSkipping == null || !Plugin.EnableSmartAiSkipping.Value) return;
            if (tournamentStage == null) return;

            try
            {
                _activeStage = tournamentStage;
                _activeTournament = tournamentStage.GetParentTournament();
                _slotsNeeded = Math.Max(0,
                    tournamentStage.numberOfParticipants -
                    (tournamentStage.participants?.Count ?? 0) -
                    tournamentStage.CountQualifyingSpotsUnfilled());
                _remainingEligible = DataHandler.teams?.teams?.Count ?? 0;
            }
            catch
            {
                _activeTournament = null;
                _activeStage = null;
                _slotsNeeded = 0;
                _remainingEligible = 0;
            }
        }

        [HarmonyPatch(typeof(DashboardManager), "InviteTeamsToTournament")]
        [HarmonyFinalizer]
        public static void InviteTeamsToTournament_Finalizer()
        {
            _activeTournament = null;
            _activeStage = null;
            _slotsNeeded = 0;
            _remainingEligible = 0;
        }

        [HarmonyPatch(typeof(Tournament), nameof(Tournament.IsTeamInTournament))]
        [HarmonyPostfix]
        public static void IsTeamInTournament_SkipFatiguedAi_Postfix(Tournament __instance, int teamId, ref bool __result)
        {
            if (__result || _activeTournament == null || __instance != _activeTournament || teamId <= 0)
            {
                return;
            }
            if (Plugin.EnableMod == null || !Plugin.EnableMod.Value) return;
            if (Plugin.EnableSmartAiSkipping == null || !Plugin.EnableSmartAiSkipping.Value) return;
            if (DataHandler.profile != null && teamId == DataHandler.profile.team)
            {
                return;
            }

            try
            {
                var team = DataHandler.FindTeamById(teamId);
                if (team == null) return;

                var activePlayers = team.GetPlayers(active: true);
                float avgBurnout = 0f;
                if (activePlayers != null && activePlayers.Count > 0)
                {
                    float sum = 0f;
                    foreach (var p in activePlayers)
                    {
                        sum += p?.burnout?.GetTotalBurnout() ?? 0f;
                    }
                    avgBurnout = sum / activePlayers.Count;
                }

                int upcomingCount = 0;
                if (DataHandler.tournaments?.tournaments != null)
                {
                    upcomingCount = DataHandler.tournaments.tournaments.Count(t =>
                        t != null && !t.outdated && t != __instance &&
                        t.participantsSafeCheck(teamId));
                }

                bool hasSticker = false;
                try { hasSticker = __instance.HasStickerMoney(); } catch { }
                bool isMajor = hasSticker || __instance.stickerMoneyHigh > 0 ||
                               (!string.IsNullOrEmpty(__instance.name) && __instance.name.IndexOf("major", StringComparison.OrdinalIgnoreCase) >= 0);

                var ctx = new AiSkipContext
                {
                    TeamId = teamId,
                    WorldRank = team.GetWorldRanking(),
                    AvgRosterBurnout = avgBurnout,
                    UpcomingEventCount = upcomingCount,
                    TournamentReputation = __instance.reputation,
                    IsMajor = isMajor,
                    IsLan = _activeStage != null && _activeStage.venue != TournamentStage.Venue.online,
                    RemainingCandidates = _remainingEligible,
                    SlotsNeeded = _slotsNeeded
                };

                var cfg = new SmartSchedulerSettings
                {
                    MinBurnoutToSkip = Plugin.MinBurnoutToSkip?.Value ?? 35f,
                    MaxUpcomingEvents = Plugin.MaxUpcomingEventsBeforeSkip?.Value ?? 3,
                    Aggressiveness = Plugin.SkipAggressiveness?.Value ?? 1.0f,
                    NeverSkipMajorOrTopTier = Plugin.NeverSkipMajorOrTier15?.Value ?? true
                };

                if (SmartSchedulerLogic.ShouldAiSkipEvent(ctx, cfg, GetRng()))
                {
                    _remainingEligible--;
                    __result = true;
                    Plugin.LogVerbose($"[Scheduler] {team.name} skipped '{__instance.name}' (burnout={avgBurnout:F1}, upcoming={upcomingCount}, rep={__instance.reputation}).");
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"SmartEventScheduler error: {ex}");
            }
        }

        private static bool participantsSafeCheck(this Tournament t, int teamId)
        {
            if (t == _activeTournament) return false;
            try
            {
                var stages = t.GetAllStages();
                if (stages == null) return false;
                foreach (var s in stages)
                {
                    if (s?.participants != null && s.participants.Any(p => p != null && p.teamId == teamId))
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // ignore
            }
            return false;
        }
    }
}
