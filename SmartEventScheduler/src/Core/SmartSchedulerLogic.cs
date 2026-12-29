using System;

namespace SmartEventScheduler.Core
{
    public class AiSkipContext
    {
        public int TeamId { get; set; }
        public int WorldRank { get; set; }
        public float AvgRosterBurnout { get; set; }
        public int UpcomingEventCount { get; set; }
        public int TournamentReputation { get; set; }
        public bool IsMajor { get; set; }
        public bool IsLan { get; set; }
        public int RemainingCandidates { get; set; }
        public int SlotsNeeded { get; set; }
    }

    public class SmartSchedulerSettings
    {
        public float MinBurnoutToSkip { get; set; } = 35.0f;
        public int MaxUpcomingEvents { get; set; } = 3;
        public float Aggressiveness { get; set; } = 1.0f;
        public bool NeverSkipMajorOrTopTier { get; set; } = true;
    }

    public static class SmartSchedulerLogic
    {
        public static float ComputeSkipProbability(AiSkipContext ctx, SmartSchedulerSettings cfg)
        {
            if (ctx == null || cfg == null) return 0f;
            if (cfg.Aggressiveness <= 0f) return 0f;
            if (ctx.IsMajor) return 0f;
            if (cfg.NeverSkipMajorOrTopTier && ctx.TournamentReputation >= 15) return 0f;

            // Hard floor: never let brackets underfill
            if (ctx.RemainingCandidates <= ctx.SlotsNeeded + 4) return 0f;

            if (ctx.AvgRosterBurnout < cfg.MinBurnoutToSkip && ctx.UpcomingEventCount < cfg.MaxUpcomingEvents)
            {
                return 0f;
            }

            float burnoutPressure = Math.Max(0f, (ctx.AvgRosterBurnout - cfg.MinBurnoutToSkip) / 55f) * 0.55f;
            float congestionPressure = Math.Max(0f, ctx.UpcomingEventCount - cfg.MaxUpcomingEvents + 1) * 0.14f;
            float raw = burnoutPressure + congestionPressure;

            float prestigeMult;
            if (ctx.TournamentReputation >= 14) prestigeMult = 0.45f;
            else if (ctx.TournamentReputation == 13) prestigeMult = 0.75f;
            else prestigeMult = 1.15f;

            float prob = raw * prestigeMult * cfg.Aggressiveness;
            if (prob < 0f) return 0f;
            if (prob > 0.85f) return 0.85f;
            return prob;
        }

        public static bool ShouldAiSkipEvent(AiSkipContext ctx, SmartSchedulerSettings cfg, Random rng)
        {
            if (rng == null) rng = new Random();
            float prob = ComputeSkipProbability(ctx, cfg);
            if (prob <= 0f) return false;
            return rng.NextDouble() < prob;
        }
    }
}
