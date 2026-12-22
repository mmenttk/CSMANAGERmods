using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TournamentExpansion.Core;

namespace TournamentExpansion.Patches
{
    [HarmonyPatch]
    public static class NamingPatches
    {
        /// <summary>
        /// Restores the original unformatted base template name when cloning a new season
        /// (preventing "Season 23 Season 24") and copies tournamentStageNames so seasons don't alias.
        /// </summary>
        [HarmonyPatch(typeof(Tournament), nameof(Tournament.CloneTemplate))]
        [HarmonyPostfix]
        public static void CloneTemplate_Postfix(Tournament __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            if (__result == null)
            {
                return;
            }
            if (ExtensionRegistry.State?.baseTemplateNames != null &&
                ExtensionRegistry.State.baseTemplateNames.TryGetValue(__result.template, out string baseName) &&
                !string.IsNullOrEmpty(baseName))
            {
                __result.name = baseName;
            }
            if (__result.tournamentStageNames != null)
            {
                __result.tournamentStageNames = new List<string>(__result.tournamentStageNames);
            }
        }

        /// <summary>
        /// Bakes the formatted edition name into tournament.name right after dates & stages are assigned.
        /// Runs at Priority.Low so LocationSchedulePatches records any customCityName override first,
        /// and reads year/season/city/country directly from the passed tournamentStages list (which
        /// vanilla has NOT added to DataHandler.tournamentStages yet when cloning Year 2+ events).
        /// </summary>
        [HarmonyPatch(typeof(Tournament), nameof(Tournament.GenerateAndSetDates))]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Low)]
        public static void GenerateAndSetDates_ApplyNaming_Postfix(
            Tournament __instance,
            bool spring,
            List<TournamentStage> tournamentStages)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            if (__instance == null || ExtensionRegistry.IsCreatingNewGame)
            {
                // During CreateNewGame, DashboardManager.Start (or our Postfix) formats all tournaments
                // in exact chronological order once all initial tournaments exist.
                return;
            }
            ApplyTournamentNaming(__instance, tournamentStages, spring);
        }

        /// <summary>
        /// Retroactively applies naming rules in chronological order to any unformatted tournaments
        /// in both newly created saves and existing saves, AND auto-repairs any Year 2+ tournaments
        /// that were previously baked with a stale year or missing city.
        /// </summary>
        [HarmonyPatch(typeof(DashboardManager), "Start")]
        [HarmonyPostfix]
        public static void DashboardManager_Start_ApplyNaming_Postfix()
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            try
            {
                ExtensionRegistry.EnsureDatabaseConfigLoadedForActiveSave();
                if (DataHandler.tournaments?.tournaments == null)
                {
                    return;
                }

                var unformatted = DataHandler.tournaments.tournaments
                    .Where(t => t != null && t.id > 0 && !ExtensionRegistry.State.formattedTournamentIds.Contains(t.id))
                    .Where(t => ExtensionRegistry.GetNamingRule(t.template) != null)
                    .OrderBy(t =>
                    {
                        var dt = SafeGetStartDatetime(t);
                        return dt != null ? (dt.year * 10000L + dt.month * 100L + dt.day) : long.MaxValue;
                    })
                    .ThenBy(t => t.id)
                    .ToList();

                foreach (var t in unformatted)
                {
                    ApplyTournamentNaming(t);
                }

                if (unformatted.Count > 0)
                {
                    Plugin.Log?.LogInfo($"[Naming] Applied edition naming rules to {unformatted.Count} tournament(s).");
                }

                // Auto-repair already-formatted, non-outdated tournaments baked with stale year or missing city
                int repairedCount = 0;
                var allTournaments = DataHandler.tournaments.tournaments;
                var alreadyFormatted = allTournaments
                    .Where(t => t != null && t.id > 0 && !t.outdated && ExtensionRegistry.State.formattedTournamentIds.Contains(t.id))
                    .Where(t => ExtensionRegistry.GetNamingRule(t.template) != null)
                    .ToList();

                foreach (var t in alreadyFormatted)
                {
                    var rule = ExtensionRegistry.GetNamingRule(t.template);
                    if (rule == null)
                    {
                        continue;
                    }

                    List<TournamentStage> stages = null;
                    try { stages = t.GetAllStages(); } catch { }
                    var startDt = GetStartDatetimeFromStages(stages) ?? SafeGetStartDatetime(t);
                    if (startDt == null)
                    {
                        continue;
                    }

                    bool isSpring = startDt.month <= 6;
                    var (city, _) = ResolveCityAndCountry(t, stages, explicitStagesProvided: false);
                    string activePattern = (isSpring && !string.IsNullOrWhiteSpace(rule.springPattern))
                        ? rule.springPattern
                        : ((!isSpring && !string.IsNullOrWhiteSpace(rule.fallPattern))
                            ? rule.fallPattern
                            : rule.pattern);

                    bool wrongYear = !string.IsNullOrEmpty(activePattern)
                        && activePattern.Contains("{year}")
                        && !string.IsNullOrEmpty(t.name)
                        && !t.name.Contains(startDt.year.ToString())
                        && t.name.Contains((startDt.year - 1).ToString());

                    bool missingCity = !string.IsNullOrEmpty(activePattern)
                        && activePattern.Contains("{city}")
                        && !string.IsNullOrEmpty(city)
                        && (string.IsNullOrEmpty(t.name) || t.name.IndexOf(city, StringComparison.OrdinalIgnoreCase) < 0);

                    if (wrongYear || missingCity)
                    {
                        var sameTplSorted = allTournaments
                            .Where(x => x != null && x.template == t.template)
                            .OrderBy(x =>
                            {
                                var dt = SafeGetStartDatetime(x);
                                return dt != null ? (dt.year * 10000L + dt.month * 100L + dt.day) : long.MaxValue;
                            })
                            .ThenBy(x => x.id)
                            .ToList();
                        int idx = sameTplSorted.FindIndex(x => x.id == t.id);
                        int inferredEdition = rule.editionStart + (idx >= 0 ? idx : 0);

                        ApplyTournamentNaming(t, stages, isSpring, forceReformat: true, explicitEdition: inferredEdition);
                        repairedCount++;
                    }
                }

                if (repairedCount > 0)
                {
                    Plugin.Log?.LogInfo($"[Naming] Repaired {repairedCount} tournament name(s) with stale year/missing city.");
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[Naming] Failed applying retroactive tournament names: {ex}");
            }
        }

        internal static void ApplyTournamentNaming(
            Tournament tournament,
            List<TournamentStage> explicitStages = null,
            bool? explicitSpring = null,
            bool forceReformat = false,
            int? explicitEdition = null)
        {
            if (tournament == null || tournament.id <= 0 || ExtensionRegistry.State == null)
            {
                return;
            }

            var rule = ExtensionRegistry.GetNamingRule(tournament.template);
            if (rule == null)
            {
                return;
            }

            var state = ExtensionRegistry.State;
            state.baseTemplateNames ??= new Dictionary<int, string>();
            state.editionCounters ??= new Dictionary<int, int>();
            state.formattedTournamentIds ??= new List<int>();

            if (!forceReformat && state.formattedTournamentIds.Contains(tournament.id))
            {
                return;
            }

            if (!state.baseTemplateNames.TryGetValue(tournament.template, out string fallbackBase))
            {
                fallbackBase = tournament.name ?? "";
                state.baseTemplateNames[tournament.template] = fallbackBase;
            }

            int edition;
            if (explicitEdition.HasValue)
            {
                edition = explicitEdition.Value;
            }
            else if (!state.editionCounters.TryGetValue(tournament.template, out int nextEdition))
            {
                edition = rule.editionStart;
                state.editionCounters[tournament.template] = edition + 1;
            }
            else
            {
                edition = nextEdition;
                state.editionCounters[tournament.template] = edition + 1;
            }

            bool hasExplicitStages = explicitStages != null && explicitStages.Count > 0;
            List<TournamentStage> stages = hasExplicitStages ? explicitStages : null;
            if (stages == null)
            {
                try { stages = tournament.GetAllStages(); } catch { }
            }

            var (city, country) = ResolveCityAndCountry(tournament, stages, hasExplicitStages);

            var startDt = GetStartDatetimeFromStages(stages) ?? SafeGetStartDatetime(tournament);
            int year = startDt != null ? startDt.year : (DataHandler.datetime != null ? DataHandler.datetime.year : 2026);
            bool isSpring = explicitSpring ?? (startDt != null ? startDt.month <= 6 : true);

            string formatted = TournamentNameFormatter.FormatTournamentName(
                rule, fallbackBase, city, country, year, isSpring, edition);

            if (!string.IsNullOrWhiteSpace(formatted))
            {
                Plugin.LogVerbose($"[Naming] Tournament {tournament.id} (tpl={tournament.template}, ed={edition}): '{tournament.name}' -> '{formatted}'.");
                tournament.name = formatted;
            }

            if (!state.formattedTournamentIds.Contains(tournament.id))
            {
                state.formattedTournamentIds.Add(tournament.id);
            }
        }

        private static (string city, string country) ResolveCityAndCountry(
            Tournament tournament,
            List<TournamentStage> stages,
            bool explicitStagesProvided)
        {
            string city = "";
            string country = "";
            try
            {
                var locStage = stages?
                    .Where(s => s != null && s.location > 0)
                    .OrderByDescending(s => s.stage)
                    .FirstOrDefault();

                if (locStage != null)
                {
                    var nation = DataHandler.FindNationById(locStage.location);
                    if (nation != null)
                    {
                        city = nation.GetCityName(locStage.cityIndex) ?? "";
                        country = nation.GetName() ?? "";
                    }
                }
                else if (!explicitStagesProvided && tournament != null)
                {
                    var (locId, cityIdx) = tournament.GetLocationAndCityIndex();
                    var nation = DataHandler.FindNationById(locId);
                    if (nation != null)
                    {
                        city = nation.GetCityName(cityIdx) ?? "";
                        country = nation.GetName() ?? "";
                    }
                }

                if (tournament != null &&
                    ExtensionRegistry.State?.tournamentCityOverrides != null &&
                    ExtensionRegistry.State.tournamentCityOverrides.TryGetValue(tournament.id, out string customCity) &&
                    !string.IsNullOrWhiteSpace(customCity))
                {
                    city = customCity.Trim();
                }
            }
            catch (Exception ex)
            {
                Plugin.LogVerbose($"[Naming] Could not resolve location for tournament {tournament?.id}: {ex.Message}");
            }
            return (city, country);
        }

        private static Datetime GetStartDatetimeFromStages(List<TournamentStage> stages)
        {
            if (stages == null || stages.Count == 0)
            {
                return null;
            }
            return stages
                .Where(s => s != null && s.startDatetime != null)
                .OrderBy(s => s.stage)
                .Select(s => s.startDatetime)
                .FirstOrDefault();
        }

        private static Datetime SafeGetStartDatetime(Tournament t)
        {
            try
            {
                var stages = t.GetAllStages();
                if (stages == null || stages.Count == 0)
                {
                    return null;
                }
                return t.GetStartDatetime();
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Deduplicates city name in Tournament.GetName(includingCity) when tournament.name
        /// already includes the city (e.g. "Copenhagen Major 2026" won't become "Copenhagen Major 2026 Copenhagen").
        /// </summary>
        [HarmonyPatch(typeof(Tournament), nameof(Tournament.GetName))]
        [HarmonyPrefix]
        public static bool GetName_DeduplicateCity_Prefix(Tournament __instance, Tournament.NameType nameType, ref string __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null || nameType != Tournament.NameType.includingCity)
            {
                return true;
            }

            string city = "";
            try
            {
                city = __instance.GetCityPartOfName();
            }
            catch
            {
                return true;
            }

            if (!TournamentNameFormatter.ShouldAppendCity(__instance.name, city))
            {
                __result = __instance.name;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Supports StageExtensionConfig.customName AND free-text TournamentStage.name values
        /// without going through Unity Localization (avoiding "No translation found" errors).
        /// </summary>
        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.GetName))]
        [HarmonyPrefix]
        public static bool Stage_GetName_Prefix(TournamentStage __instance, ref string __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null)
            {
                return true;
            }

            var cfg = ExtensionRegistry.GetStageConfig(__instance);
            if (!string.IsNullOrWhiteSpace(cfg?.customName))
            {
                __result = cfg.customName;
                return false;
            }

            if (!string.IsNullOrWhiteSpace(__instance.name) &&
                !TournamentNameFormatter.IsKnownStageLocalizationKey(__instance.name))
            {
                __result = __instance.name;
                return false;
            }

            return true;
        }

        /// <summary>
        /// Mirrors customName / free-text stage names in Tournament.GetStageNameAtIndex
        /// (used in match bars, banners, and emails).
        /// </summary>
        [HarmonyPatch(typeof(Tournament), nameof(Tournament.GetStageNameAtIndex))]
        [HarmonyPrefix]
        public static bool Tournament_GetStageNameAtIndex_Prefix(Tournament __instance, int index, ref string __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null)
            {
                return true;
            }
            if (index < 0)
            {
                __result = "";
                return false;
            }

            var stageAtIndex = __instance.GetAllStages()?.FirstOrDefault(s => s != null && s.stage == index + 1);
            if (stageAtIndex != null)
            {
                var cfg = ExtensionRegistry.GetStageConfig(stageAtIndex);
                if (!string.IsNullOrWhiteSpace(cfg?.customName))
                {
                    __result = cfg.customName;
                    return false;
                }
            }

            if (__instance.tournamentStageNames != null && index < __instance.tournamentStageNames.Count)
            {
                string raw = __instance.tournamentStageNames[index];
                if (!string.IsNullOrWhiteSpace(raw) && !TournamentNameFormatter.IsKnownStageLocalizationKey(raw))
                {
                    __result = raw;
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Supports customRoundNames per stage AND smarter Round-1 labels for non-power-of-2
        /// single-elimination brackets (e.g. "ROUND OF 12" instead of "ROUND OF 16").
        /// </summary>
        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.GetNameOfRound))]
        [HarmonyPrefix]
        public static bool Stage_GetNameOfRound_Prefix(
            TournamentStage __instance,
            int round,
            int capitalizedType,
            ref string __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null)
            {
                return true;
            }

            var cfg = ExtensionRegistry.GetStageConfig(__instance);
            if (cfg?.customRoundNames != null &&
                cfg.customRoundNames.TryGetValue(round, out string customLabel) &&
                !string.IsNullOrWhiteSpace(customLabel))
            {
                __result = ApplyCapitalization(customLabel, capitalizedType);
                return false;
            }

            if (__instance.formatType == TournamentStage.Format.singleBracket && __instance.groups > 0)
            {
                int nPerGroup = __instance.numberOfParticipants / __instance.groups;
                string smart = TournamentNameFormatter.GetSmartSingleBracketRoundName(
                    round, __instance.CountRounds(), nPerGroup);
                if (!string.IsNullOrEmpty(smart))
                {
                    __result = ApplyCapitalization(smart, capitalizedType);
                    return false;
                }
            }

            return true;
        }

        private static string ApplyCapitalization(string text, int capitalizedType)
        {
            if (capitalizedType == 1)
            {
                return text.ToUpper();
            }
            if (capitalizedType == 2)
            {
                return text.ToLower();
            }
            return MiscFunctions.CapitalizeWords(text);
        }

        /// <summary>
        /// Vanilla Email.GetTopicString() looks up FindTournamentByTemplate(email.tournamentTemplate)
        /// for tournamentOver, tournamentOverFinancesAndPoints, and tournamentOverPerformances, which
        /// grabs the first edition of that template (e.g. "IEM Cologne 2026" on a Katowice email).
        /// Replace that wrong edition name with the exact tournament referenced by email.tournamentId.
        /// </summary>
        [HarmonyPatch(typeof(Email), nameof(Email.GetTopicString))]
        [HarmonyPostfix]
        public static void Email_GetTopicString_FixEditionName_Postfix(Email __instance, ref string __result)
        {
            if ((Plugin.EnableMod != null && !Plugin.EnableMod.Value) ||
                __instance == null ||
                string.IsNullOrEmpty(__result))
            {
                return;
            }

            if (__instance.type != EmailFunctions.EmailType.tournamentOver &&
                __instance.type != EmailFunctions.EmailType.tournamentOverFinancesAndPoints &&
                __instance.type != EmailFunctions.EmailType.tournamentOverPerformances)
            {
                return;
            }

            int targetId = __instance.tournamentId;
            if (targetId <= 0 && __instance.tournamentOverFinancialData != null)
            {
                targetId = __instance.tournamentOverFinancialData.tournamentId;
            }
            if (targetId <= 0 && __instance.tournamentOverPerformanceData != null)
            {
                targetId = __instance.tournamentOverPerformanceData.tournamentId;
            }
            if (targetId <= 0)
            {
                return;
            }

            Tournament actual = DataHandler.FindTournamentById(targetId);
            Tournament byTemplate = DataHandler.FindTournamentByTemplate(__instance.tournamentTemplate);
            if (actual == null || byTemplate == null || actual.id == byTemplate.id)
            {
                return;
            }

            string wrongName = byTemplate.GetName(Tournament.NameType.excludingCity);
            string actualName = actual.GetName(Tournament.NameType.excludingCity);
            if (!string.IsNullOrEmpty(wrongName) &&
                !string.IsNullOrEmpty(actualName) &&
                !string.Equals(wrongName, actualName, StringComparison.Ordinal))
            {
                __result = __result.Replace(wrongName, actualName);
            }
        }
    }
}
