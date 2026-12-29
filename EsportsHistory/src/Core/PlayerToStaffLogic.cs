using System;

namespace EsportsHistory.Core
{
    public enum StaffRoleKind
    {
        HeadCoach = 0,
        AssistantCoach = 1,
        Analyst = 2,
        PerformanceCoach = 3,
        Scout = 4,
        HeadOfAcademy = 5
    }

    public class PlayerRetirementProfile
    {
        public string Name { get; set; } = "";
        public int Age { get; set; }
        public int Reputation { get; set; }
        public int CareerMaps { get; set; }
        public int MajorsWon { get; set; }
        public int TotalTrophies { get; set; }
        public float HallOfFameScore { get; set; }

        public bool IsPrimaryIgl { get; set; }
        public bool IsSecondaryIgl { get; set; }

        public float Leadership { get; set; } = 10f;
        public float Overview { get; set; } = 10f;
        public float Decisions { get; set; } = 10f;
        public float Composure { get; set; } = 10f;
        public float Teamwork { get; set; } = 10f;
        public float Utility { get; set; } = 10f;
        public float Consistency { get; set; } = 10f;

        public float QuietPassion { get; set; } = 50f;
        public float KindMean { get; set; } = 50f;
        public float ContentAmbition { get; set; } = 50f;
    }

    public class StaffConversionPlan
    {
        public bool ShouldConvert { get; set; }
        public float ConversionChance { get; set; }
        public StaffRoleKind PreferredRole { get; set; }
        public StaffRoleKind SecondaryRole { get; set; }
        public int StaffReputation { get; set; }
        public int TotalStaffPotential { get; set; }
        public int RetirementConsiderationAge { get; set; }

        public int Tactical { get; set; }
        public int Mental { get; set; }
        public int Youngsters { get; set; }
        public int Discipline { get; set; }
        public int Motivation { get; set; }
        public int JudgingAbility { get; set; }
        public int JudgingPotential { get; set; }

        public int[] RoleInterests { get; set; } = new int[6];
    }

    public static class PlayerToStaffLogic
    {
        public static float ComputeConversionChance(
            PlayerRetirementProfile p,
            float chanceMultiplier = 1.0f,
            int minCareerMaps = 15)
        {
            if (p == null || p.Age < 23 || chanceMultiplier <= 0f)
            {
                return 0f;
            }
            if (p.CareerMaps < minCareerMaps && p.TotalTrophies <= 0)
            {
                return 0f;
            }

            float chance = 0.18f;
            if (p.IsPrimaryIgl) chance += 0.38f;
            else if (p.IsSecondaryIgl) chance += 0.16f;

            if (p.Leadership >= 14f) chance += 0.12f;
            if ((p.Overview + p.Decisions) * 0.5f >= 14f) chance += 0.08f;

            if (p.Reputation >= 14) chance += 0.12f;
            else if (p.Reputation >= 10) chance += 0.06f;

            if (p.MajorsWon >= 1) chance += 0.10f;
            if (p.HallOfFameScore >= 105f) chance += 0.10f;

            chance *= chanceMultiplier;
            return ClampFloat(chance, 0f, 0.88f);
        }

        public static StaffRoleKind PickPreferredRole(
            PlayerRetirementProfile p,
            Random rng,
            out StaffRoleKind secondaryRole)
        {
            if (rng == null) rng = new Random();
            if (p == null)
            {
                secondaryRole = StaffRoleKind.AssistantCoach;
                return StaffRoleKind.Scout;
            }

            if (p.IsPrimaryIgl || (p.Leadership >= 14f && p.Overview >= 12f))
            {
                if (p.Reputation < 11 && rng.Next(100) < 25)
                {
                    secondaryRole = StaffRoleKind.HeadCoach;
                    return StaffRoleKind.AssistantCoach;
                }
                secondaryRole = StaffRoleKind.AssistantCoach;
                return StaffRoleKind.HeadCoach;
            }

            float brainAvg = (p.Overview + p.Utility + p.Decisions) / 3f;
            if (brainAvg >= 12.5f)
            {
                if (rng.Next(100) < 60)
                {
                    secondaryRole = StaffRoleKind.AssistantCoach;
                    return StaffRoleKind.Analyst;
                }
                secondaryRole = StaffRoleKind.Analyst;
                return StaffRoleKind.AssistantCoach;
            }

            float peopleAvg = (p.Composure + p.Teamwork) * 0.5f;
            if (peopleAvg >= 13f)
            {
                if (p.Age >= 29 && rng.Next(100) < 50)
                {
                    secondaryRole = StaffRoleKind.PerformanceCoach;
                    return StaffRoleKind.HeadOfAcademy;
                }
                secondaryRole = StaffRoleKind.HeadOfAcademy;
                return StaffRoleKind.PerformanceCoach;
            }

            int roll = rng.Next(100);
            if (roll < 35)
            {
                secondaryRole = StaffRoleKind.Analyst;
                return StaffRoleKind.Scout;
            }
            if (roll < 65)
            {
                secondaryRole = StaffRoleKind.Analyst;
                return StaffRoleKind.AssistantCoach;
            }
            if (roll < 85)
            {
                secondaryRole = StaffRoleKind.Scout;
                return StaffRoleKind.Analyst;
            }

            secondaryRole = StaffRoleKind.PerformanceCoach;
            return StaffRoleKind.HeadOfAcademy;
        }

        public static StaffConversionPlan BuildConversionPlan(
            PlayerRetirementProfile p,
            Random rng,
            float chanceMultiplier = 1.0f,
            int minCareerMaps = 15)
        {
            if (rng == null) rng = new Random();
            var plan = new StaffConversionPlan();
            if (p == null)
            {
                return plan;
            }

            plan.ConversionChance = ComputeConversionChance(p, chanceMultiplier, minCareerMaps);
            if (plan.ConversionChance <= 0f)
            {
                return plan;
            }

            plan.ShouldConvert = rng.NextDouble() < plan.ConversionChance;
            plan.PreferredRole = PickPreferredRole(p, rng, out var secondary);
            plan.SecondaryRole = secondary;

            float iglBonus = p.IsPrimaryIgl ? 2.0f : (p.IsSecondaryIgl ? 0.8f : 0f);
            float passionScaled = ClampFloat(p.QuietPassion / 5.0f, 1f, 20f);

            plan.Tactical = ClampSkill(
                (0.45f * p.Overview + 0.30f * p.Utility + 0.25f * p.Decisions) * 0.88f + iglBonus + Jitter(rng));
            plan.Mental = ClampSkill(
                (0.50f * p.Composure + 0.30f * p.Teamwork + 0.20f * p.Consistency) * 0.90f + Jitter(rng));
            plan.Discipline = ClampSkill(
                (0.45f * p.Consistency + 0.35f * p.Leadership + 0.20f * p.Decisions) * 0.90f + Jitter(rng));
            plan.Motivation = ClampSkill(
                (0.50f * p.Leadership + 0.30f * p.Teamwork + 0.20f * passionScaled) * 0.90f + Jitter(rng));
            plan.Youngsters = ClampSkill(
                (0.45f * p.Teamwork + 0.35f * p.Composure + 0.20f * p.Leadership) * 0.88f +
                (plan.PreferredRole == StaffRoleKind.HeadOfAcademy ? 1.8f : 0f) + Jitter(rng));
            plan.JudgingAbility = ClampSkill(
                (0.55f * p.Overview + 0.45f * p.Decisions) * 0.90f +
                (plan.PreferredRole == StaffRoleKind.Scout || plan.PreferredRole == StaffRoleKind.Analyst ? 1.5f : 0f) + Jitter(rng));
            plan.JudgingPotential = ClampSkill(
                (0.50f * p.Overview + 0.30f * p.Decisions + 0.20f * p.Teamwork) * 0.88f +
                (plan.PreferredRole == StaffRoleKind.Scout || plan.PreferredRole == StaffRoleKind.HeadOfAcademy ? 1.8f : 0f) + Jitter(rng));

            float avgSkill = (plan.Tactical + plan.Mental + plan.Discipline + plan.Motivation +
                              plan.Youngsters + plan.JudgingAbility + plan.JudgingPotential) / 7f;
            float potMult = 1.12f + (float)rng.NextDouble() * 0.12f;
            plan.TotalStaffPotential = ClampInt((int)Math.Round(avgSkill * 7f * potMult), 45, 120);

            int repBonus = (p.MajorsWon >= 1 ? 1 : 0) + (p.HallOfFameScore >= 105f ? 1 : 0);
            plan.StaffReputation = ClampInt(p.Reputation - 2 + repBonus, 1, 18);

            plan.RetirementConsiderationAge = Math.Max(p.Age + 12, 46) + rng.Next(0, 12);

            plan.RoleInterests = new int[6];
            for (int i = 0; i < 6; i++)
            {
                if (i == (int)plan.PreferredRole)
                {
                    plan.RoleInterests[i] = 20;
                }
                else if (i == (int)plan.SecondaryRole)
                {
                    plan.RoleInterests[i] = 14 + rng.Next(4); // 14..17
                }
                else
                {
                    plan.RoleInterests[i] = 4 + rng.Next(10); // 4..13
                }
            }

            return plan;
        }

        public static string FormatRoleShort(StaffRoleKind role)
        {
            switch (role)
            {
                case StaffRoleKind.HeadCoach: return "HEAD COACH";
                case StaffRoleKind.AssistantCoach: return "ASST COACH";
                case StaffRoleKind.Analyst: return "ANALYST";
                case StaffRoleKind.PerformanceCoach: return "PERF COACH";
                case StaffRoleKind.Scout: return "SCOUT";
                case StaffRoleKind.HeadOfAcademy: return "ACADEMY";
                default: return "STAFF";
            }
        }

        private static int Jitter(Random rng) => rng.Next(-1, 2);

        private static int ClampSkill(float value)
        {
            return ClampInt((int)Math.Round(value), 1, 20);
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static float ClampFloat(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
