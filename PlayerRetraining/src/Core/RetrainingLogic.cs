using System;
using System.Collections.Generic;

namespace PlayerRetraining.Core
{
    public enum RetrainingTargetType
    {
        Igl = 0,
        Sniper = 1,
        MapPosition = 2
    }

    public class RetrainingAssignment
    {
        public int PlayerId { get; set; }
        public string PlayerName { get; set; } = "";
        public RetrainingTargetType TargetType { get; set; }
        public int PositionTypeIndex { get; set; }
        public float Progress { get; set; }
        public int WeeksElapsed { get; set; }
        public string TargetLabel { get; set; } = "";
    }

    public class RetrainingSaveState
    {
        public int Version { get; set; } = 1;
        public string SaveName { get; set; } = "";
        public List<RetrainingAssignment> ActiveAssignments { get; set; } = new List<RetrainingAssignment>();
    }

    public class RetrainingTickResult
    {
        public float DeltaProgress { get; set; }
        public float NewProgress { get; set; }
        public bool Completed { get; set; }
        public float BurnoutDelta { get; set; }
    }

    public static class RetrainingLogic
    {
        private static readonly string[] PositionLabels =
        {
            "Entry",
            "Lurker",
            "Closer",
            "Midrounder",
            "Roamer (T)",
            "Anchor",
            "Rotator",
            "Mid",
            "Roamer (CT)"
        };

        public static string GetPositionLabel(int posIndex)
        {
            if (posIndex >= 0 && posIndex < PositionLabels.Length)
            {
                return PositionLabels[posIndex];
            }
            return $"Position #{posIndex}";
        }

        public static string GetTargetLabel(RetrainingTargetType targetType, int posIndex = 0)
        {
            switch (targetType)
            {
                case RetrainingTargetType.Igl: return "IGL";
                case RetrainingTargetType.Sniper: return "Sniper";
                case RetrainingTargetType.MapPosition: return GetPositionLabel(posIndex);
                default: return "Unknown";
            }
        }

        public static RetrainingTickResult AdvanceWeeklyTick(
            RetrainingAssignment a,
            int playerAge,
            float decisions,
            float teamwork,
            float speedMultiplier = 1.0f,
            float baseBurnoutCost = 0.015f)
        {
            var res = new RetrainingTickResult();
            if (a == null)
            {
                return res;
            }

            float ageMult;
            if (playerAge <= 21) ageMult = 1.20f;
            else if (playerAge <= 26) ageMult = 1.00f;
            else if (playerAge <= 29) ageMult = 0.85f;
            else ageMult = 0.72f;

            float aptitudeMult = 0.90f + ((Clamp(decisions, 1f, 20f) + Clamp(teamwork, 1f, 20f)) / 40f) * 0.25f;
            float speedMult = Clamp(speedMultiplier, 0.2f, 5.0f);

            float delta = 5.5f * ageMult * aptitudeMult * speedMult;
            a.WeeksElapsed++;
            a.Progress = Math.Min(100f, a.Progress + delta);

            res.DeltaProgress = (float)Math.Round(delta, 2);
            res.NewProgress = (float)Math.Round(a.Progress, 1);
            res.Completed = a.Progress >= 100f;
            res.BurnoutDelta = Math.Max(0f, baseBurnoutCost);
            return res;
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}
