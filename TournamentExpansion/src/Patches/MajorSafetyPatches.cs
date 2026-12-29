using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TournamentExpansion.Core;

namespace TournamentExpansion.Patches
{
    [HarmonyPatch]
    public static class MajorSafetyPatches
    {
        private static int GetMajorTemplate()
        {
            return ExtensionRegistry.GetMajorOverrides()?.template ?? 9;
        }

        /// <summary>
        /// Safe, stage-count-agnostic championship goal evaluation for modded Majors
        /// (e.g. 3-Swiss + Playoffs, or Majors with external qualifiers and 3/4/5 stages).
        /// </summary>
        [HarmonyPatch(typeof(MiscFunctions), nameof(MiscFunctions.GetChampionshipGoalDifference))]
        [HarmonyPrefix]
        public static bool GetChampionshipGoalDifference_Prefix(
            Tournament tournament,
            Team team,
            JobSecurity.ChampionshipGoal championshipGoal,
            ref int __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (tournament == null || team == null)
            {
                __result = -1;
                return false;
            }

            var majorCfg = ExtensionRegistry.GetMajorOverrides();
            int majorTemplate = majorCfg?.template ?? 9;
            if (tournament.template != majorTemplate)
            {
                return true;
            }

            int goalNum = championshipGoal switch
            {
                JobSecurity.ChampionshipGoal.qualifier => 1,
                JobSecurity.ChampionshipGoal.openingStage => 2,
                JobSecurity.ChampionshipGoal.mainStage => 3,
                JobSecurity.ChampionshipGoal.playoff => 4,
                _ => 5
            };

            int achieved = -1;
            if (tournament.IsTeamInTournament(team.id))
            {
                var latestStage = tournament.GetLastestStageOfParticipant(team.id);
                if (latestStage != null)
                {
                    int maxStage = tournament.GetNumberOfStages();
                    int playoffIdx = (majorCfg != null && majorCfg.playoffStageIndex > 0)
                        ? majorCfg.playoffStageIndex
                        : maxStage;

                    if (latestStage.stage >= playoffIdx)
                    {
                        var winner = latestStage.GetParticipantAtPosition(1);
                        achieved = (winner != null && winner.teamId == team.id) ? 5 : 4;
                    }
                    else if (playoffIdx <= 2)
                    {
                        achieved = latestStage.stage == 1 ? 2 : 3;
                    }
                    else if (latestStage.stage == playoffIdx - 1)
                    {
                        achieved = 3; // mainStage
                    }
                    else if (latestStage.stage == 1 && tournament.GetStages(1).Any(s => s.openSignup))
                    {
                        achieved = 1; // qualifier
                    }
                    else
                    {
                        achieved = 2; // openingStage
                    }
                }
            }

            __result = achieved - goalNum;
            return false;
        }

        /// <summary>
        /// Support majorOverrides.stickerStageIndices when a modded Major sets stickerMoneyHigh > 0
        /// without per-prize stickerMoneyPercentages on every stage.
        /// </summary>
        [HarmonyPatch(typeof(Tournament), nameof(Tournament.HasStickerMoney))]
        [HarmonyPostfix]
        public static void HasStickerMoney_Postfix(Tournament __instance, ref bool __result)
        {
            if (__result || (Plugin.EnableMod != null && !Plugin.EnableMod.Value) || __instance == null)
            {
                return;
            }
            if (__instance.stickerMoneyHigh <= 0)
            {
                return;
            }
            var majorCfg = ExtensionRegistry.GetMajorOverrides();
            if (__instance.template == majorCfg.template && majorCfg.stickerStageIndices != null && majorCfg.stickerStageIndices.Count > 0)
            {
                var allStages = __instance.GetAllStages();
                if (allStages.Any(s => majorCfg.stickerStageIndices.Contains(s.stage)))
                {
                    __result = true;
                }
            }
        }

        [HarmonyPatch(typeof(Tournament), nameof(Tournament.GetAllPrizesWithStickerMoney))]
        [HarmonyPostfix]
        public static void GetAllPrizesWithStickerMoney_Postfix(
            Tournament __instance,
            ref Dictionary<TournamentStage, List<TournamentPrize>> __result)
        {
            if ((Plugin.EnableMod != null && !Plugin.EnableMod.Value) || __instance == null)
            {
                return;
            }
            if (__result != null && __result.Count > 0)
            {
                return;
            }
            if (__instance.stickerMoneyHigh <= 0)
            {
                return;
            }

            var majorCfg = ExtensionRegistry.GetMajorOverrides();
            if (__instance.template != majorCfg.template || majorCfg.stickerStageIndices == null || majorCfg.stickerStageIndices.Count == 0)
            {
                return;
            }

            var targetStages = __instance.GetAllStages()
                .Where(s => majorCfg.stickerStageIndices.Contains(s.stage) && s.prizes != null && s.prizes.Count > 0)
                .OrderBy(s => s.stage)
                .ToList();

            if (targetStages.Count == 0)
            {
                return;
            }

            var dict = new Dictionary<TournamentStage, List<TournamentPrize>>();
            // Count eligible prize entries (exclude pure progression prizes unless stage is playoff)
            var eligiblePairs = new List<(TournamentStage stage, TournamentPrize prize)>();
            foreach (var stage in targetStages)
            {
                var stagePrizes = stage.prizes
                    .Where(p => p.progressType != TournamentPrize.ProgressType.nextStage || stage.stage == targetStages.Last().stage)
                    .OrderBy(p => p.position)
                    .ToList();
                if (stagePrizes.Count == 0)
                {
                    stagePrizes = stage.prizes.OrderBy(p => p.position).ToList();
                }
                foreach (var p in stagePrizes)
                {
                    eligiblePairs.Add((stage, p));
                }
            }

            if (eligiblePairs.Count == 0)
            {
                return;
            }

            float pct = 100f / eligiblePairs.Count;
            foreach (var pair in eligiblePairs)
            {
                if (pair.prize.stickerMoneyPercentages <= 0f)
                {
                    pair.prize.stickerMoneyPercentages = pct;
                }
                if (!dict.ContainsKey(pair.stage))
                {
                    dict[pair.stage] = new List<TournamentPrize>();
                }
                dict[pair.stage].Add(pair.prize);
            }

            __result = dict;
        }

        /// <summary>
        /// Prevent ArgumentOutOfRangeException when a Major has stickerMoneyHigh > 0
        /// but no stages currently have stickerMoneyPercentages > 0.
        /// </summary>
        [HarmonyPatch(typeof(Tournament), nameof(Tournament.GetStickerMoneyGeneratedSoFar))]
        [HarmonyPrefix]
        public static bool GetStickerMoneyGeneratedSoFar_Prefix(Tournament __instance, ref int __result)
        {
            if ((Plugin.EnableMod != null && !Plugin.EnableMod.Value) || __instance == null)
            {
                return true;
            }
            if (__instance.outdated)
            {
                __result = __instance.stickerMoneyGranted;
                return false;
            }

            var stagesWithSticker = __instance.GetAllStages()
                .Where(x => x.prizes != null && x.prizes.Any(y => y.stickerMoneyPercentages > 0f))
                .OrderBy(x => x.stage)
                .ToList();

            if (stagesWithSticker.Count == 0)
            {
                // Check majorOverrides.stickerStageIndices fallback
                var majorCfg = ExtensionRegistry.GetMajorOverrides();
                if (__instance.template == majorCfg.template && majorCfg.stickerStageIndices != null && majorCfg.stickerStageIndices.Count > 0)
                {
                    stagesWithSticker = __instance.GetAllStages()
                        .Where(x => majorCfg.stickerStageIndices.Contains(x.stage) && x.startDatetime != null)
                        .OrderBy(x => x.stage)
                        .ToList();
                }
            }

            if (stagesWithSticker.Count == 0 || stagesWithSticker[0].startDatetime == null || DataHandler.datetime == null)
            {
                __result = 0;
                return false;
            }

            Datetime start = stagesWithSticker[0].startDatetime.Clone();
            if (DataHandler.datetime.IsDayLesserThanOrEqualTo(start))
            {
                __result = 0;
                return false;
            }

            int totalDays = __instance.GetEndDatetime().FindDaysBetween(start);
            int daysLeft = __instance.GetEndDatetime().FindDaysBetween(DataHandler.datetime);
            if (totalDays <= 0)
            {
                totalDays = 1;
            }
            float progress = Math.Clamp(1f - (float)daysLeft / totalDays, 0f, 1f);
            __result = (int)Math.Round((double)__instance.stickerMoneyGranted * progress);
            return false;
        }

        internal static void ApplyStickerPoolOverrides(Tournament t)
        {
            if (t == null || t.outdated)
            {
                return;
            }
            if (!t.HasStickerMoney() && t.template != GetMajorTemplate())
            {
                return;
            }

            float mult = Plugin.StickerMoneyMultiplier?.Value ?? 1.0f;
            int lowOv = Plugin.StickerMoneyLowOverride?.Value ?? 0;
            int highOv = Plugin.StickerMoneyHighOverride?.Value ?? 0;

            bool hasOverrideOrMult = (lowOv > 0 || highOv > 0) || (mult > 0f && Math.Abs(mult - 1f) > 0.001f);
            if (!hasOverrideOrMult)
            {
                if (t.stickerMoneyHigh > MajorAndHostPoolLogic.MaxSafeStickerMoney)
                {
                    t.stickerMoneyHigh = MajorAndHostPoolLogic.MaxSafeStickerMoney;
                }
                if (t.stickerMoneyLow > t.stickerMoneyHigh)
                {
                    t.stickerMoneyLow = t.stickerMoneyHigh;
                }
                return;
            }

            var (newLow, newHigh) = MajorAndHostPoolLogic.ResolveStickerPoolRange(
                t.stickerMoneyLow, t.stickerMoneyHigh, mult, lowOv, highOv);

            bool changed = t.stickerMoneyLow != newLow || t.stickerMoneyHigh != newHigh;
            t.stickerMoneyLow = newLow;
            t.stickerMoneyHigh = newHigh;

            if (newHigh > 0 && (t.stickerMoneyGranted < newLow || t.stickerMoneyGranted > newHigh))
            {
                t.stickerMoneyGranted = newLow >= newHigh
                    ? newHigh
                    : UnityEngine.Random.Range(newLow, newHigh + 1);
                changed = true;
            }

            if (changed)
            {
                Plugin.LogVerbose($"[MajorStickers] '{t.name}' (id={t.id}): pool=${newLow:N0}–${newHigh:N0}, granted=${t.stickerMoneyGranted:N0}.");
            }
        }

        [HarmonyPatch(typeof(DashboardManager), "Start")]
        [HarmonyPostfix]
        public static void DashboardManager_Start_ApplyStickerOverrides_Postfix()
        {
            if ((Plugin.EnableMod != null && !Plugin.EnableMod.Value) || DataHandler.tournaments?.tournaments == null)
            {
                return;
            }

            foreach (var t in DataHandler.tournaments.tournaments)
            {
                ApplyStickerPoolOverrides(t);
            }
        }

        /// <summary>
        /// Ensure custom multi-stage Majors with external qualifiers never produce <= 0 overall positions.
        /// </summary>
        [HarmonyPatch(typeof(Tournament), nameof(Tournament.GetTotalPositionOfPositionInStage))]
        [HarmonyPostfix]
        public static void GetTotalPositionOfPositionInStage_Postfix(ref int __result)
        {
            if ((Plugin.EnableMod != null && !Plugin.EnableMod.Value))
            {
                return;
            }
            if (__result < 1)
            {
                __result = 1;
            }
        }

        /// <summary>
        /// Sync tournament.tournamentStageNames for modded Majors and any custom stage count
        /// so CheckForFinishedTournaments does not end a tournament early or crash.
        /// </summary>
        [HarmonyPatch(typeof(Tournament), nameof(Tournament.GenerateAndSetDates))]
        [HarmonyPostfix]
        public static void GenerateAndSetDates_SyncStageNames_Postfix(Tournament __instance, List<TournamentStage> tournamentStages)
        {
            if ((Plugin.EnableMod != null && !Plugin.EnableMod.Value) || __instance == null || tournamentStages == null || tournamentStages.Count == 0)
            {
                return;
            }
            SyncTournamentStageNames(__instance, tournamentStages);
            ApplyStickerPoolOverrides(__instance);
        }

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.SaveDatabase))]
        [HarmonyPrefix]
        public static void SaveDatabase_SyncStageNames_Prefix()
        {
            if ((Plugin.EnableMod != null && !Plugin.EnableMod.Value) || DataHandler.tournaments?.tournaments == null || DataHandler.tournamentStages?.tournamentStages == null)
            {
                return;
            }

            int majorTemplate = GetMajorTemplate();
            foreach (var t in DataHandler.tournaments.tournaments)
            {
                if (t == null)
                {
                    continue;
                }
                if (t.template == majorTemplate || t.template >= 50)
                {
                    var stages = DataHandler.tournamentStages.tournamentStages
                        .Where(s => s != null && s.parentTemplate == t.template)
                        .ToList();
                    if (stages.Count > 0)
                    {
                        SyncTournamentStageNames(t, stages);
                    }
                }
            }
        }

        internal static void SyncTournamentStageNames(Tournament tournament, List<TournamentStage> stages)
        {
            if (tournament == null || stages == null || stages.Count == 0)
            {
                return;
            }

            int maxStage = stages.Max(s => s.stage);
            if (maxStage <= 0)
            {
                return;
            }

            if (tournament.tournamentStageNames == null)
            {
                tournament.tournamentStageNames = new List<string>();
            }

            // Only rebuild if stage count differs from tournamentStageNames.Count
            if (tournament.tournamentStageNames.Count == maxStage)
            {
                return;
            }

            var newNames = new List<string>(maxStage);
            for (int s = 1; s <= maxStage; s++)
            {
                var sample = stages.FirstOrDefault(x => x.stage == s);
                if (sample == null)
                {
                    newNames.Add("STAGE_" + s + "__CONTEXT_TOURNAMENT_STAGE_NAME");
                    continue;
                }

                string key = sample.GetNameKey() ?? "";
                if (key.Contains("QUALIFIER"))
                {
                    newNames.Add("QUALIFIERS__CONTEXT_TOURNAMENT_STAGE_NAME");
                }
                else if (key.Contains("PLAY_IN"))
                {
                    newNames.Add("PLAY_IN__CONTEXT_TOURNAMENT_STAGE_NAME");
                }
                else if (key.Contains("GROUP"))
                {
                    newNames.Add("GROUPS__CONTEXT_TOURNAMENT_STAGE_NAME");
                }
                else if (key.Contains("STAGE_1"))
                {
                    newNames.Add("STAGE_1__CONTEXT_TOURNAMENT_STAGE_NAME");
                }
                else if (key.Contains("STAGE_2"))
                {
                    newNames.Add("STAGE_2__CONTEXT_TOURNAMENT_STAGE_NAME");
                }
                else if (s == maxStage || key.Contains("PLAYOFF"))
                {
                    newNames.Add("PLAYOFFS__CONTEXT_TOURNAMENT_STAGE_NAME");
                }
                else
                {
                    newNames.Add(string.IsNullOrEmpty(key) ? "GROUPS__CONTEXT_TOURNAMENT_STAGE_NAME" : key);
                }
            }

            tournament.tournamentStageNames = newNames;
            Plugin.LogVerbose($"Synced tournamentStageNames for '{tournament.name}' (template={tournament.template}): {maxStage} stages.");
        }
    }
}
