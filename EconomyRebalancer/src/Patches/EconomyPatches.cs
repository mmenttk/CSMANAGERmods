using EconomyRebalancer.Core;
using HarmonyLib;

namespace EconomyRebalancer.Patches
{
    [HarmonyPatch]
    public static class EconomyPatches
    {
        private static EconomySettings BuildSettings() => new EconomySettings
        {
            BrandingCostMultiplier = Plugin.BrandingCostMultiplier?.Value ?? 0.60f,
            AcademyCostMultiplier = Plugin.AcademyCostMultiplier?.Value ?? 0.65f,
            PracticeFacilityCostMultiplier = Plugin.PracticeFacilityCostMultiplier?.Value ?? 0.85f,
            SoftenTopTierCurve = Plugin.SoftenTopTierCurve?.Value ?? true,
            ScaleUpgradeCosts = Plugin.ScaleUpgradeCosts?.Value ?? true
        };

        private static FacilityCategory MapCategory(Team.FacilityType type)
        {
            if (type == Team.FacilityType.branding) return FacilityCategory.Branding;
            if (type == Team.FacilityType.academy) return FacilityCategory.Academy;
            return FacilityCategory.Practice;
        }

        [HarmonyPatch(typeof(Team), nameof(Team.GetFacilityMaintenance))]
        [HarmonyPostfix]
        public static void GetFacilityMaintenance_Postfix(Team __instance, Team.FacilityType facilityType, bool increase, bool decrease, ref int __result)
        {
            if (Plugin.EnableMod == null || !Plugin.EnableMod.Value) return;
            if (Plugin.EnableEconomyRebalancer == null || !Plugin.EnableEconomyRebalancer.Value) return;
            if (__instance == null || __result <= 0) return;

            int level = __instance.GetFacilityLevel(facilityType, increase, decrease);
            __result = EconomyLogic.ScaleFacilityCost(__result, MapCategory(facilityType), level, BuildSettings());
        }

        private static SalaryRebalanceSettings BuildSalarySettings() => new SalaryRebalanceSettings
        {
            PlayerSalaryMultiplier = Plugin.PlayerSalaryMultiplier?.Value ?? 1.0f,
            StaffSalaryMultiplier = Plugin.StaffSalaryMultiplier?.Value ?? 0.75f,
            MaxPlayerYearlySalary = Plugin.MaxPlayerYearlySalary?.Value ?? 750000,
            ExistingOverpayRetention = Plugin.ExistingOverpayRetention?.Value ?? 0.20f
        };

        [HarmonyPatch(typeof(RegenFunctions), nameof(RegenFunctions.CalculatePlayerTargetSalary))]
        [HarmonyPrefix]
        public static bool CalculatePlayerTargetSalary_Prefix(
            Player player,
            PlayerContract existingContract,
            Team team,
            ref int __result)
        {
            if (Plugin.EnableMod == null || !Plugin.EnableMod.Value) return true;
            if (Plugin.EnableSalaryRebalancer == null || !Plugin.EnableSalaryRebalancer.Value) return true;
            if (player == null) return true;

            bool hasZeroValid = false;
            try
            {
                var cur = player.GetPlayerContract();
                hasZeroValid = cur != null && cur.IsValid() && cur.GetYearlySalary() == 0;
            }
            catch
            {
                hasZeroValid = false;
            }

            var input = new SalaryRebalanceInput
            {
                PracticalSkillTotal = player.GetAllPracticalSkillTotal(),
                PotentialTotal = player.GetTotalPotential(Person.PotentialType.player),
                Age = player.age,
                AveragePeakAge = player.GetAveragePeakAge(),
                Reputation = player.reputation,
                LoyalMercenary = player.personality != null ? player.personality.loyalMercenary : 10,
                MonthsBenchedOrFree = player.monthsBenchedOrWithoutContract,
                HasTeam = team != null,
                TeamFinancialStrength = team != null ? team.financialStrength : 10,
                IsSemiPro = team != null && team.professionalStatus == Team.ProfessionalStatus.semiPro,
                ExistingYearlySalary = existingContract != null ? existingContract.GetYearlySalary() : 0,
                HasZeroSalaryValidContract = hasZeroValid
            };

            __result = EconomyLogic.ComputeRebalancedPlayerSalary(input, BuildSalarySettings());
            return false;
        }

        [HarmonyPatch(typeof(RegenFunctions), nameof(RegenFunctions.CalculateStaffTargetSalary))]
        [HarmonyPostfix]
        public static void CalculateStaffTargetSalary_Postfix(ref int __result)
        {
            if (Plugin.EnableMod == null || !Plugin.EnableMod.Value) return;
            if (Plugin.EnableSalaryRebalancer == null || !Plugin.EnableSalaryRebalancer.Value) return;
            if (__result <= 0) return;

            __result = EconomyLogic.ScaleStaffSalary(__result, Plugin.StaffSalaryMultiplier?.Value ?? 0.75f);
        }

        [HarmonyPatch(typeof(Team), nameof(Team.GetFacilityUpgradeCost))]
        [HarmonyPostfix]
        public static void GetFacilityUpgradeCost_Postfix(Team __instance, Team.FacilityType facilityType, ref int __result)
        {
            if (Plugin.EnableMod == null || !Plugin.EnableMod.Value) return;
            if (Plugin.EnableEconomyRebalancer == null || !Plugin.EnableEconomyRebalancer.Value) return;
            if (Plugin.ScaleUpgradeCosts == null || !Plugin.ScaleUpgradeCosts.Value) return;
            if (__instance == null || __result <= 0) return;

            int level = __instance.GetFacilityLevel(facilityType, increase: true, decrease: false);
            __result = EconomyLogic.ScaleFacilityCost(__result, MapCategory(facilityType), level, BuildSettings());
        }
    }
}
