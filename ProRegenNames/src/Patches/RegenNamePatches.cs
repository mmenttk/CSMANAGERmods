using System;
using System.Collections.Generic;
using HarmonyLib;
using ProRegenNames.Core;

namespace ProRegenNames.Patches
{
    [HarmonyPatch]
    public static class RegenNamePatches
    {
        [ThreadStatic]
        private static Nation _activeRegenNation;

        [ThreadStatic]
        private static bool _explicitNationPassed;

        [ThreadStatic]
        private static System.Random _rng;

        private static System.Random GetRng()
        {
            if (_rng == null)
            {
                _rng = new System.Random(unchecked(Environment.TickCount * 397 ^ System.Threading.Thread.CurrentThread.ManagedThreadId));
            }
            return _rng;
        }

        [HarmonyPatch(typeof(RegenFunctions), nameof(RegenFunctions.CreateRegen))]
        [HarmonyPrefix]
        public static void CreateRegen_Prefix(Nation nationToUse)
        {
            _activeRegenNation = nationToUse;
            _explicitNationPassed = nationToUse != null;
        }

        [HarmonyPatch(typeof(RegenFunctions), nameof(RegenFunctions.CreateRegen))]
        [HarmonyPostfix]
        public static void CreateRegen_Postfix(Player __result, List<string> namesTaken)
        {
            try
            {
                if (Plugin.EnableMod != null && !Plugin.EnableMod.Value) return;
                if (Plugin.UseRegionalFlavor != null && !Plugin.UseRegionalFlavor.Value) return;
                if (_explicitNationPassed || __result == null || __result.nation <= 0) return;

                var pickedNation = DataHandler.FindNationById(__result.nation);
                if (pickedNation == null) return;

                var flavor = ResolveFlavorSafe(pickedNation);
                if (flavor == RegionFlavor.Global) return;

                var taken = BuildTakenSet(namesTaken, __result.id);
                string newName = RegenNameLogic.GenerateUniqueName(taken, flavor, GetRng(), Plugin.BuildOptions());
                if (!string.IsNullOrWhiteSpace(newName))
                {
                    Plugin.LogVerbose($"CreateRegen regional rename: '{__result.name}' -> '{newName}' ({flavor})");
                    __result.name = newName;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"ProRegenNames CreateRegen_Postfix error: {ex}");
            }
        }

        [HarmonyPatch(typeof(RegenFunctions), nameof(RegenFunctions.CreateRegen))]
        [HarmonyFinalizer]
        public static void CreateRegen_Finalizer()
        {
            _activeRegenNation = null;
            _explicitNationPassed = false;
        }

        [HarmonyPatch(typeof(RegenFunctions), nameof(RegenFunctions.GetRegenName))]
        [HarmonyPrefix]
        public static bool GetRegenName_Prefix(List<string> namesTaken, ref string __result)
        {
            try
            {
                if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
                {
                    return true;
                }

                var flavor = ResolveFlavorSafe(_activeRegenNation);
                var taken = BuildTakenSet(namesTaken, excludePlayerId: -1);
                __result = RegenNameLogic.GenerateUniqueName(taken, flavor, GetRng(), Plugin.BuildOptions());
                Plugin.LogVerbose($"Generated regen handle '{__result}' (flavor={flavor}).");
                return false;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"ProRegenNames GetRegenName_Prefix error, falling back to vanilla: {ex}");
                return true;
            }
        }

        private static RegionFlavor ResolveFlavorSafe(Nation nation)
        {
            if (nation == null) return RegionFlavor.Global;
            string nationName = "";
            string regionName = "";
            try
            {
                nationName = nation.GetName() ?? "";
            }
            catch
            {
                nationName = "";
            }
            try
            {
                regionName = nation.region.ToString();
            }
            catch
            {
                regionName = "";
            }
            return RegenNameLogic.ResolveRegionFlavor(nationName, regionName);
        }

        private static HashSet<string> BuildTakenSet(List<string> namesTaken, int excludePlayerId)
        {
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (namesTaken != null)
            {
                foreach (var n in namesTaken)
                {
                    if (!string.IsNullOrWhiteSpace(n)) taken.Add(n);
                }
            }
            if (DataHandler.players?.players != null)
            {
                foreach (var p in DataHandler.players.players)
                {
                    if (p == null || (excludePlayerId > 0 && p.id == excludePlayerId)) continue;
                    if (!string.IsNullOrWhiteSpace(p.name)) taken.Add(p.name);
                }
            }
            if (DataHandler.staffers?.staffers != null)
            {
                foreach (var s in DataHandler.staffers.staffers)
                {
                    if (s == null) continue;
                    if (!string.IsNullOrWhiteSpace(s.name)) taken.Add(s.name);
                }
            }
            return taken;
        }
    }
}
