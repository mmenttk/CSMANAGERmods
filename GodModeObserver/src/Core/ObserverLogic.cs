using System;

namespace GodModeObserver.Core
{
    public enum SimTargetKind
    {
        None = 0,
        Days = 1,
        EndOfMonth = 2,
        EndOfSeason = 3,
        NextMajor = 4,
        NextYear = 5,
        SpecificMatch = 6,
        Continuous = 7
    }

    public enum SpectatorPauseKind
    {
        None = 0,
        RoundInProgress = 1,
        AwaitingMapStart = 2,
        Halftime = 3,
        Timeout = 4,
        MapOver = 5,
        MatchOver = 6
    }

    public enum SpectatorScreen
    {
        Intro = 0,
        Overview = 1,
        Speech = 2,
        Tactics = 3,
        Call = 4
    }

    public enum SpectatorLead
    {
        None = 0,
        ToOverview = 1,
        ToMatch = 2,
        ToNewMap = 3,
        ToDashboard = 4
    }

    public sealed class PauseCheckContext
    {
        public int CurrentYear;
        public int CurrentMonth;
        public int CurrentDay;
        public int TargetYear;
        public int TargetMonth;
        public int TargetDay;
        public SimTargetKind TargetKind;
        public bool HasMajorMatchToday;
        public bool HasMajorFinalToday;
        public bool HasBigEventFinalToday;
        public bool HasFollowedTeamMatchToday;
        public bool HasTargetMatchToday;
        public bool PauseOnMajorFinal;
        public bool PauseOnBigEventFinal;
        public bool PauseOnFollowedTeamMatch;
        public bool PauseOnTop20Reveal;
        public string FeaturedMatchLabel = "";
    }

    /// <summary>
    /// Pure, Unity-free logic for God Mode &amp; World Observer:
    /// turbo auto-sim target dates, smart pause triggers, GOTV 2D spectator routing,
    /// and observer email auto-dismissal rules.
    /// </summary>
    public static class ObserverLogic
    {
        public static (int Year, int Month, int Day) ComputeTargetDate(
            int year,
            int month,
            int day,
            SimTargetKind kind,
            int customDays = 7)
        {
            if (year <= 0 || month <= 0 || day <= 0)
            {
                return (0, 0, 0);
            }

            switch (kind)
            {
                case SimTargetKind.Days:
                {
                    var safe = ClampToValidDate(year, month, day);
                    var target = safe.AddDays(Math.Max(1, customDays));
                    return (target.Year, target.Month, target.Day);
                }
                case SimTargetKind.EndOfMonth:
                {
                    if (month >= 12)
                    {
                        return (year + 1, 1, 1);
                    }
                    return (year, month + 1, 1);
                }
                case SimTargetKind.EndOfSeason:
                {
                    return month < 7 ? (year, 7, 1) : (year + 1, 1, 1);
                }
                case SimTargetKind.NextYear:
                {
                    var safe = ClampToValidDate(year, month, day);
                    var target = safe.AddYears(1);
                    return (target.Year, target.Month, target.Day);
                }
                default:
                    return (0, 0, 0);
            }
        }

        private static DateTime ClampToValidDate(int year, int month, int day)
        {
            int safeY = Math.Max(1, Math.Min(9999, year));
            int safeM = Math.Max(1, Math.Min(12, month));
            int maxD = DateTime.DaysInMonth(safeY, safeM);
            int safeD = Math.Max(1, Math.Min(maxD, day));
            return new DateTime(safeY, safeM, safeD);
        }

        public static bool IsDateReached(int curY, int curM, int curD, int tgtY, int tgtM, int tgtD)
        {
            if (tgtY <= 0)
            {
                return false;
            }
            if (curY != tgtY) return curY > tgtY;
            if (curM != tgtM) return curM > tgtM;
            return curD >= tgtD;
        }

        public static string EvaluatePauseReason(PauseCheckContext ctx)
        {
            if (ctx == null)
            {
                return null;
            }

            string matchLabel = string.IsNullOrWhiteSpace(ctx.FeaturedMatchLabel)
                ? "Featured Match"
                : ctx.FeaturedMatchLabel;

            if (ctx.TargetKind == SimTargetKind.SpecificMatch && ctx.HasTargetMatchToday)
            {
                return $"Target match ready: {matchLabel}";
            }

            if (ctx.TargetKind == SimTargetKind.NextMajor && ctx.HasMajorMatchToday)
            {
                return "Major started!";
            }

            if (ctx.PauseOnMajorFinal && ctx.HasMajorFinalToday)
            {
                return $"Major Grand Final: {matchLabel}";
            }

            if (ctx.PauseOnBigEventFinal && ctx.HasBigEventFinalToday)
            {
                return $"Big Event Final: {matchLabel}";
            }

            if (ctx.PauseOnFollowedTeamMatch && ctx.HasFollowedTeamMatchToday)
            {
                return $"Followed team match: {matchLabel}";
            }

            if (ctx.PauseOnTop20Reveal && ctx.CurrentMonth == 12 && ctx.CurrentDay == 30)
            {
                return "HLTV Top 20 Awards Day!";
            }

            if (IsDateReached(ctx.CurrentYear, ctx.CurrentMonth, ctx.CurrentDay, ctx.TargetYear, ctx.TargetMonth, ctx.TargetDay))
            {
                return $"Reached target date ({ctx.TargetYear}-{ctx.TargetMonth:D2}-{ctx.TargetDay:D2})";
            }

            return null;
        }

        public static SpectatorLead ResolveSpectatorNextLead(SpectatorPauseKind pauseKind, SpectatorScreen fromScreen)
        {
            switch (pauseKind)
            {
                case SpectatorPauseKind.MatchOver:
                    return SpectatorLead.ToDashboard;
                case SpectatorPauseKind.MapOver:
                    return SpectatorLead.ToNewMap;
                case SpectatorPauseKind.None:
                case SpectatorPauseKind.RoundInProgress:
                    return SpectatorLead.ToMatch;
                case SpectatorPauseKind.AwaitingMapStart:
                case SpectatorPauseKind.Halftime:
                case SpectatorPauseKind.Timeout:
                    return fromScreen == SpectatorScreen.Intro ? SpectatorLead.ToOverview : SpectatorLead.ToMatch;
                default:
                    return SpectatorLead.ToMatch;
            }
        }

        public static bool ShouldAutoDismissEmailInObserver(
            bool isUnemployed,
            bool isJobOffer,
            bool hasAppliedToSenderTeam)
        {
            if (!isUnemployed)
            {
                return false;
            }
            if (isJobOffer && hasAppliedToSenderTeam)
            {
                return false;
            }
            return true;
        }

        public static int ClampTurboHoursPerFrame(int configured)
        {
            return Math.Max(1, Math.Min(24, configured));
        }
    }
}
