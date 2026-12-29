using System;

namespace EconomyRebalancer.Core
{
    public enum FacilityCategory
    {
        Practice,
        Branding,
        Academy
    }

    public class EconomySettings
    {
        public float BrandingCostMultiplier { get; set; } = 0.60f;
        public float AcademyCostMultiplier { get; set; } = 0.65f;
        public float PracticeFacilityCostMultiplier { get; set; } = 0.85f;
        public bool SoftenTopTierCurve { get; set; } = true;
        public bool ScaleUpgradeCosts { get; set; } = true;
    }

    public class SalaryRebalanceInput
    {
        public int PracticalSkillTotal { get; set; } = 140;
        public int PotentialTotal { get; set; } = 160;
        public int Age { get; set; } = 23;
        public float AveragePeakAge { get; set; } = 24f;
        public int Reputation { get; set; } = 10;
        public int LoyalMercenary { get; set; } = 10;
        public int MonthsBenchedOrFree { get; set; }
        public int TeamFinancialStrength { get; set; } = 10;
        public bool HasTeam { get; set; } = true;
        public bool IsSemiPro { get; set; }
        public int ExistingYearlySalary { get; set; }
        public bool HasZeroSalaryValidContract { get; set; }
    }

    public class SalaryRebalanceSettings
    {
        public float PlayerSalaryMultiplier { get; set; } = 1.0f;
        public float StaffSalaryMultiplier { get; set; } = 0.75f;
        public int MaxPlayerYearlySalary { get; set; } = 750000;
        public float ExistingOverpayRetention { get; set; } = 0.20f;
    }

    public static class EconomyLogic
    {
        public static int ComputeRebalancedPlayerSalary(SalaryRebalanceInput p, SalaryRebalanceSettings cfg)
        {
            if (p == null)
            {
                return 2000;
            }
            if (cfg == null)
            {
                cfg = new SalaryRebalanceSettings();
            }

            float s = Clamp((p.PracticalSkillTotal - 80f) / 200f, 0f, 1f);
            float pot = Clamp((p.PotentialTotal - 80f) / 200f, 0f, 1f);
            float skillCurve = (float)Math.Pow(s, 2.35);
            float potCurve = (float)Math.Pow(pot, 2.20);

            float blend = skillCurve * 0.78f + potCurve * 0.22f;
            float baseVal = Lerp(12000f, 560000f, blend);

            float repMult = Lerp(0.75f, 1.25f, Clamp(p.Reputation, 1, 20) / 20f);
            float mercMult = Lerp(0.82f, 1.22f, Clamp(p.LoyalMercenary, 1, 20) / 20f);
            float finMult = p.HasTeam ? Lerp(0.75f, 1.20f, Clamp(p.TeamFinancialStrength, 1, 20) / 20f) : 1.0f;
            float proMult = p.IsSemiPro ? 0.40f : 1.0f;

            float benchMult = Lerp(1.0f, 0.60f, Clamp(p.MonthsBenchedOrFree, 0, 24) / 24f);
            if (p.MonthsBenchedOrFree == 0 && p.HasZeroSalaryValidContract)
            {
                benchMult = 0.80f;
            }

            float ageDelta = Clamp(Math.Abs(p.Age - p.AveragePeakAge), 0f, 8f);
            float ageMult = Lerp(1.0f, 0.78f, ageDelta / 8f);

            float userMult = Clamp(cfg.PlayerSalaryMultiplier, 0.25f, 3.0f);
            float fairTarget = baseVal * repMult * mercMult * finMult * proMult * benchMult * ageMult * userMult;

            float result = fairTarget;
            if (p.ExistingYearlySalary > fairTarget)
            {
                float retention = Clamp(cfg.ExistingOverpayRetention, 0f, 0.50f);
                result = fairTarget + (p.ExistingYearlySalary - fairTarget) * retention;
                float capAboveFair = fairTarget * 1.25f;
                if (result > capAboveFair)
                {
                    result = capAboveFair;
                }
            }
            else if (p.ExistingYearlySalary > 0 && p.ExistingYearlySalary < fairTarget)
            {
                float loyaltyDiscount = Lerp(0.05f, 0.22f, (Clamp(p.LoyalMercenary, 1, 20) - 1f) / 19f);
                result = fairTarget - (fairTarget - p.ExistingYearlySalary) * loyaltyDiscount;
            }

            int maxCap = Math.Max(50000, cfg.MaxPlayerYearlySalary);
            result = Clamp(result, 2000f, maxCap);

            int step = result >= 10000f ? 1000 : 500;
            int rounded = (int)Math.Round(result / step) * step;
            return Math.Max(2000, Math.Min(maxCap, rounded));
        }

        public static int ScaleStaffSalary(int vanillaSalary, float staffMultiplier)
        {
            if (vanillaSalary <= 0)
            {
                return 1000;
            }
            float mult = Clamp(staffMultiplier, 0.25f, 2.0f);
            float scaled = Clamp(vanillaSalary * mult, 1000f, 350000f);
            int step = scaled >= 10000f ? 1000 : 500;
            int rounded = (int)Math.Round(scaled / step) * step;
            return Math.Max(1000, Math.Min(350000, rounded));
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        public static int ScaleFacilityCost(int vanillaCost, FacilityCategory category, int level, EconomySettings cfg)
        {
            if (vanillaCost <= 0 || cfg == null)
            {
                return Math.Max(0, vanillaCost);
            }

            float mult;
            switch (category)
            {
                case FacilityCategory.Branding:
                    mult = cfg.BrandingCostMultiplier;
                    break;
                case FacilityCategory.Academy:
                    mult = cfg.AcademyCostMultiplier;
                    break;
                default:
                    mult = cfg.PracticeFacilityCostMultiplier;
                    break;
            }

            mult = Clamp(mult, 0.10f, 3.00f);

            if (cfg.SoftenTopTierCurve)
            {
                if (category == FacilityCategory.Branding && level >= 6)
                {
                    float curveRelief = Math.Max(0.80f, 1.0f - (level - 5) * 0.045f);
                    mult *= curveRelief;
                }
                else if (category == FacilityCategory.Academy && level >= 3)
                {
                    float curveRelief = Math.Max(0.85f, 1.0f - (level - 2) * 0.06f);
                    mult *= curveRelief;
                }
            }

            float scaled = vanillaCost * mult;
            int step = scaled >= 1000f ? 500 : 100;
            int rounded = (int)Math.Round(scaled / step) * step;
            return Math.Max(0, rounded);
        }
    }
}
