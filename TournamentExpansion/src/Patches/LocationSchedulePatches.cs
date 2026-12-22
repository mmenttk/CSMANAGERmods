using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TournamentExpansion.Core;

namespace TournamentExpansion.Patches
{
    [HarmonyPatch]
    public static class LocationSchedulePatches
    {
        /// <summary>
        /// Before dates finalize, apply any Spring/Fall fixed nation + city pin from TournamentLocationRule
        /// to every non-online stage of this tournament instance.
        /// </summary>
        [HarmonyPatch(typeof(Tournament), nameof(Tournament.GenerateAndSetDates))]
        [HarmonyPrefix]
        public static void GenerateAndSetDates_ApplyLocationPin_Prefix(
            Tournament __instance,
            bool spring,
            List<TournamentStage> tournamentStages)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            if (__instance == null || tournamentStages == null || tournamentStages.Count == 0)
            {
                return;
            }

            var rule = ExtensionRegistry.GetLocationRule(__instance.template);
            var pin = TournamentHarnessLogic.ResolveSeasonPin(rule, spring);
            if (pin == null)
            {
                return;
            }

            if (pin.nationId > 0)
            {
                var nation = DataHandler.FindNationById(pin.nationId);
                int clampedCity = nation != null
                    ? Math.Clamp(pin.cityIndex, 0, Math.Max(0, nation.maxIndexOfCities))
                    : Math.Max(0, pin.cityIndex);

                foreach (var st in tournamentStages)
                {
                    if (st != null && st.venue != TournamentStage.Venue.online)
                    {
                        st.location = pin.nationId;
                        st.cityIndex = clampedCity;
                    }
                }
                Plugin.LogVerbose($"[LocationPin] Applied nation={pin.nationId} cityIdx={clampedCity} ({(spring ? "Spring" : "Fall")}) to '{__instance.name}' (tpl={__instance.template}).");
            }
        }

        /// <summary>
        /// After GenerateAndSetDates:
        /// 1. Record customCityName override for this runtime tournament instance.
        /// 2. Schedule any stages > 4 (vanilla's GenerateAndSetDates loop stops at stage <= 4!).
        /// </summary>
        [HarmonyPatch(typeof(Tournament), nameof(Tournament.GenerateAndSetDates))]
        [HarmonyPostfix]
        public static void GenerateAndSetDates_LocationAndExtraStages_Postfix(
            Tournament __instance,
            bool spring,
            List<TournamentStage> tournamentStages,
            int tournamentIdToUse,
            int tournamentStageIdToUse)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            if (__instance == null || tournamentStages == null || tournamentStages.Count == 0)
            {
                return;
            }

            // 1. Store custom city override (e.g. "Katowice" / "Cologne")
            var rule = ExtensionRegistry.GetLocationRule(__instance.template);
            var pin = TournamentHarnessLogic.ResolveSeasonPin(rule, spring);
            if (pin != null && !string.IsNullOrWhiteSpace(pin.customCityName) && __instance.id > 0)
            {
                ExtensionRegistry.State.tournamentCityOverrides ??= new Dictionary<int, string>();
                ExtensionRegistry.State.tournamentCityOverrides[__instance.id] = pin.customCityName.Trim();
            }

            // 2. Schedule stages 5..maxStage (vanilla stops at stage == 4)
            int maxStage = tournamentStages.Max(s => s?.stage ?? 0);
            if (maxStage <= 4)
            {
                return;
            }

            int nextStageId = tournamentStages.Max(s => s?.id ?? 0) + 1;
            if (nextStageId <= tournamentStageIdToUse)
            {
                nextStageId = tournamentStageIdToUse + tournamentStages.Count;
            }

            Datetime prevEnd = tournamentStages
                .Where(s => s != null && s.stage <= 4 && s.endDatetime != null)
                .Select(s => s.endDatetime)
                .OrderByDescending(d => d.year * 10000L + d.month * 100L + d.day)
                .FirstOrDefault() ?? __instance.GetStartDatetime()?.Clone();

            Datetime anchorStart = __instance.GetStartDatetime()?.Clone() ?? prevEnd;
            int safety = 0;

            for (int stageNum = 5; stageNum <= maxStage; stageNum++)
            {
                int currentStage = stageNum;
                var stageList = tournamentStages.FindAll(x => x != null && x.stage == currentStage);
                if (stageList.Count == 0)
                {
                    continue;
                }

                Datetime latestEndThisStage = prevEnd;
                foreach (var st in stageList)
                {
                    st.parentId = __instance.id;
                    st.SetParentTournament(__instance);
                    if (st.id <= 0)
                    {
                        st.id = nextStageId++;
                    }

                    Datetime start = prevEnd != null ? prevEnd.GetFutureDatetime(1) : DataHandler.datetime.Clone();
                    start.hour = st.matchSessionSlot == 1 ? 10 : (st.matchSessionSlot == 2 ? 13 : 16);

                    int firstDow = (st.daysOfWeekPlayed != null && st.daysOfWeekPlayed.Count > 0) ? st.daysOfWeekPlayed[0] : 1;
                    while (start.GetDayOfWeek() != firstDow && safety++ < 200)
                    {
                        start = start.GetFutureDatetime(1);
                    }
                    st.startDatetime = start;

                    int rounds = st.CountRounds();
                    int dowCount = (st.daysOfWeekPlayed != null && st.daysOfWeekPlayed.Count > 0) ? st.daysOfWeekPlayed.Count : 1;
                    int rem = rounds;
                    int daysOffset = 0;
                    while (rem > dowCount && safety++ < 200)
                    {
                        rem -= dowCount;
                        daysOffset += 7;
                    }
                    if (rem > 0 && st.daysOfWeekPlayed != null && st.daysOfWeekPlayed.Count > 0)
                    {
                        int idx = (rem + dowCount) % dowCount;
                        if (idx == 0) idx = dowCount;
                        int lastDow = st.daysOfWeekPlayed[idx - 1];
                        int startDow = st.startDatetime.GetDayOfWeek();
                        if (startDow == 0) startDow = 7;
                        daysOffset += lastDow - startDow;
                    }
                    st.endDatetime = start.GetFutureDatetime(Math.Max(0, daysOffset));
                    st.invitationDate = anchorStart != null ? anchorStart.GetPastDatetime(5 + currentStage) : start.GetPastDatetime(5 + currentStage);

                    if (latestEndThisStage == null || latestEndThisStage.IsDatetimeLesserThan(st.endDatetime))
                    {
                        latestEndThisStage = st.endDatetime.Clone();
                    }
                }
                prevEnd = latestEndThisStage;
            }
            Plugin.LogVerbose($"[ExtraStages] Scheduled stages 5..{maxStage} for '{__instance.name}' (id={__instance.id}).");
        }

        [HarmonyPatch(typeof(Tournament), nameof(Tournament.GetCityPartOfName))]
        [HarmonyPrefix]
        public static bool GetCityPartOfName_Prefix(Tournament __instance, ref string __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null)
            {
                return true;
            }
            if (ExtensionRegistry.State?.tournamentCityOverrides != null &&
                ExtensionRegistry.State.tournamentCityOverrides.TryGetValue(__instance.id, out string customCity) &&
                !string.IsNullOrWhiteSpace(customCity))
            {
                __result = customCity;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.GetVenueString))]
        [HarmonyPrefix]
        public static bool GetVenueString_Prefix(TournamentStage __instance, bool includeNation, ref string __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null || __instance.venue == TournamentStage.Venue.online)
            {
                return true;
            }
            if (ExtensionRegistry.State?.tournamentCityOverrides != null &&
                ExtensionRegistry.State.tournamentCityOverrides.TryGetValue(__instance.parentId, out string customCity) &&
                !string.IsNullOrWhiteSpace(customCity))
            {
                string text = NameFunctions.GetVenueName(__instance.venue) + ", " + customCity;
                if (includeNation)
                {
                    text += ", " + DataHandler.GetLocalizedEntry("NATION_" + __instance.location + "_NAME");
                }
                __result = text;
                return false;
            }
            return true;
        }

        /// <summary>
        /// During CreateNewGame (right before FileHandler.SaveGame writes the new save),
        /// prune any tournament edition whose season is excluded by annualSchedule ("springOnly" / "fallOnly").
        /// </summary>
        [HarmonyPatch(typeof(FileHandler), nameof(FileHandler.SaveGame))]
        [HarmonyPrefix]
        public static void SaveGame_PruneAnnualSchedule_Prefix(GameData gameData)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            if (!ExtensionRegistry.IsCreatingNewGame || gameData?.tournaments?.tournaments == null)
            {
                return;
            }

            var locRules = ExtensionRegistry.DatabaseConfig?.locationRules;
            if (locRules == null || locRules.Count == 0)
            {
                return;
            }

            var stageList = gameData.tournamentStages?.tournamentStages;
            var matchList = gameData.matches?.matches;
            var removedTournamentIds = new HashSet<int>();
            var removedTemplateById = new Dictionary<int, int>();
            var removedStageIds = new HashSet<int>();

            foreach (var t in gameData.tournaments.tournaments)
            {
                if (t == null) continue;
                var rule = locRules.FirstOrDefault(r => r != null && r.template == t.template);
                if (rule == null || rule.annualSchedule == TournamentHarnessLogic.ScheduleBoth)
                {
                    continue;
                }

                var tStages = stageList?.Where(s => s != null && s.parentId == t.id && s.startDatetime != null).ToList();
                if (tStages == null || tStages.Count == 0)
                {
                    continue;
                }
                var firstStart = tStages.OrderBy(s => s.stage).First().startDatetime;
                bool isSpring = firstStart.month <= 6;

                if (!TournamentHarnessLogic.ShouldKeepSeasonInstance(rule, isSpring))
                {
                    removedTournamentIds.Add(t.id);
                    removedTemplateById[t.id] = t.template;
                    foreach (var s in tStages)
                    {
                        removedStageIds.Add(s.id);
                    }
                }
            }

            if (removedTournamentIds.Count > 0)
            {
                gameData.tournaments.tournaments.RemoveAll(t => t != null && removedTournamentIds.Contains(t.id));
                stageList?.RemoveAll(s => s != null && (removedTournamentIds.Contains(s.parentId) || removedStageIds.Contains(s.id)));
                matchList?.RemoveAll(m => m != null && removedStageIds.Contains(m.tournamentId));
                int retargetedSponsors = RetargetDanglingSponsors(gameData, removedTournamentIds, removedTemplateById, stageList);
                Plugin.Log?.LogInfo($"[AnnualSchedule] Removed {removedTournamentIds.Count} off-season tournament instance(s) on new game (retargeted {retargetedSponsors} sponsor(s)).");
            }
        }

        private static int RetargetDanglingSponsors(
            GameData gameData,
            HashSet<int> removedTournamentIds,
            Dictionary<int, int> removedTemplateById,
            List<TournamentStage> stageList)
        {
            if (gameData?.teams?.teams == null || gameData.tournaments?.tournaments == null)
            {
                return 0;
            }

            var liveWithStages = new List<Tournament>();
            var latestEndByTournId = new Dictionary<int, Datetime>();
            foreach (var t in gameData.tournaments.tournaments)
            {
                if (t == null || t.outdated)
                {
                    continue;
                }
                var tStages = stageList?.Where(s => s != null && s.parentId == t.id).ToList();
                if (tStages == null || tStages.Count == 0)
                {
                    continue;
                }
                liveWithStages.Add(t);
                var latestEnd = tStages
                    .Where(s => s.endDatetime != null)
                    .OrderByDescending(s => s.endDatetime.year * 10000L + s.endDatetime.month * 100L + s.endDatetime.day)
                    .Select(s => s.endDatetime)
                    .FirstOrDefault();
                if (latestEnd != null)
                {
                    latestEndByTournId[t.id] = latestEnd;
                }
            }

            if (liveWithStages.Count == 0)
            {
                return 0;
            }

            int retargeted = 0;
            foreach (var team in gameData.teams.teams)
            {
                if (team?.sponsors == null || team.sponsors.Count == 0)
                {
                    continue;
                }

                foreach (var sponsor in team.sponsors)
                {
                    if (sponsor == null || !removedTournamentIds.Contains(sponsor.bonusTournamentId))
                    {
                        continue;
                    }

                    var usedIds = new HashSet<int>(
                        team.sponsors
                            .Where(s => s != null && s != sponsor && s.bonusTournamentId > 0)
                            .Select(s => s.bonusTournamentId));

                    int removedTpl = removedTemplateById.TryGetValue(sponsor.bonusTournamentId, out int tplVal) ? tplVal : 0;

                    Tournament replacement = null;
                    if (removedTpl > 0)
                    {
                        replacement = liveWithStages.FirstOrDefault(t => t.template == removedTpl && !usedIds.Contains(t.id));
                    }
                    if (replacement == null && sponsor.potentialBonusTournamentTemplate > 0)
                    {
                        replacement = liveWithStages.FirstOrDefault(t => t.template == sponsor.potentialBonusTournamentTemplate && !usedIds.Contains(t.id));
                    }
                    if (replacement == null)
                    {
                        List<int> repRange = null;
                        try { repRange = sponsor.GetTournamentReputationRange(); } catch { }
                        int targetRep = sponsor.reputation * 2;
                        replacement = liveWithStages
                            .Where(t => !usedIds.Contains(t.id))
                            .OrderBy(t => repRange != null && repRange.Contains(t.reputation) ? 0 : 1)
                            .ThenBy(t => Math.Abs(t.reputation - targetRep))
                            .FirstOrDefault();
                    }
                    if (replacement == null)
                    {
                        replacement = liveWithStages[0];
                    }

                    sponsor.bonusTournamentId = replacement.id;
                    sponsor.potentialBonusTournamentTemplate = replacement.template;
                    if (latestEndByTournId.TryGetValue(replacement.id, out var endDt) && endDt != null)
                    {
                        var newDealEnd = endDt.Clone();
                        newDealEnd.AddMonth();
                        sponsor.dealLength = newDealEnd;
                    }
                    retargeted++;
                }
            }

            return retargeted;
        }

        /// <summary>
        /// Automatically persist tournament_extensions.json whenever the user saves a database in the DB Editor.
        /// </summary>
        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.SaveDatabase))]
        [HarmonyPostfix]
        public static void SaveDatabase_SaveSidecar_Postfix(string databaseName)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            ExtensionRegistry.SaveDatabaseConfig(databaseName, DataHandler.useWorkshopDatabase);
        }
    }
}
