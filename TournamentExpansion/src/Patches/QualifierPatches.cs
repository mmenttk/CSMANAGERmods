using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TournamentExpansion.Core;
using TournamentExpansion.Models;

namespace TournamentExpansion.Patches
{
    [HarmonyPatch]
    public static class QualifierPatches
    {
        private static QualifierStageDescriptor ToDescriptor(TournamentStage s)
        {
            if (s == null)
            {
                return null;
            }
            long startKey = s.startDatetime != null
                ? QualifierLogic.ToDayKey(s.startDatetime.year, s.startDatetime.month, s.startDatetime.day)
                : 0;
            return new QualifierStageDescriptor
            {
                StageId = s.id,
                TournamentId = s.parentId,
                Template = s.parentTemplate,
                StageIndex = s.stage,
                Region = (int)s.regionEligibility,
                StartDayKey = startKey,
                Outdated = s.outdated,
                MatchesPopulated = s.matchesPopulated,
                Capacity = s.numberOfParticipants,
                CurrentParticipants = s.participants?.Count ?? 0
            };
        }

        private static List<QualifierStageDescriptor> GetAllStageDescriptors()
        {
            if (DataHandler.tournamentStages?.tournamentStages == null)
            {
                return new List<QualifierStageDescriptor>();
            }
            return DataHandler.tournamentStages.tournamentStages
                .Where(s => s != null)
                .Select(ToDescriptor)
                .ToList();
        }

        [HarmonyPatch(typeof(TournamentPrize), nameof(TournamentPrize.GetNextStageOfProgress))]
        [HarmonyPrefix]
        public static bool GetNextStageOfProgress_Prefix(
            TournamentPrize __instance,
            TournamentStage tournamentStage,
            ref TournamentStage __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null || tournamentStage == null)
            {
                return true;
            }

            var rules = ExtensionRegistry.GetActiveQualifierLinks().ToList();
            if (rules.Count == 0)
            {
                return true;
            }

            var matching = rules
                .Where(r => r.MatchesSource(tournamentStage.parentTemplate, tournamentStage.stage, (int)tournamentStage.regionEligibility)
                    && __instance.position >= r.minPosition
                    && __instance.position <= r.maxPosition)
                .OrderBy(r => r.priority)
                .FirstOrDefault();

            if (matching == null)
            {
                return true;
            }

            var targetDesc = QualifierLogic.ResolveTargetStage(matching, ToDescriptor(tournamentStage), GetAllStageDescriptors());
            if (targetDesc == null)
            {
                return true;
            }

            var targetStage = DataHandler.FindTournamentStageById(targetDesc.StageId);
            if (targetStage != null)
            {
                __result = targetStage;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.GetQualifyingStages))]
        [HarmonyPostfix]
        public static void GetQualifyingStages_Postfix(TournamentStage __instance, ref List<TournamentStage> __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            var rules = ExtensionRegistry.GetActiveQualifierLinks().ToList();
            if (__instance == null || rules.Count == 0 || DataHandler.tournamentStages?.tournamentStages == null)
            {
                return;
            }

            var allDescs = GetAllStageDescriptors();
            var targetDesc = ToDescriptor(__instance);
            if (__result == null)
            {
                __result = new List<TournamentStage>();
            }

            foreach (var rule in rules)
            {
                if (!rule.MatchesTarget(targetDesc.Template, targetDesc.StageIndex, targetDesc.Region))
                {
                    continue;
                }
                foreach (var srcDesc in allDescs)
                {
                    if (!rule.MatchesSource(srcDesc.Template, srcDesc.StageIndex, srcDesc.Region))
                    {
                        continue;
                    }
                    var resolved = QualifierLogic.ResolveTargetStage(rule, srcDesc, allDescs);
                    if (resolved != null && resolved.StageId == targetDesc.StageId)
                    {
                        var srcStage = DataHandler.FindTournamentStageById(srcDesc.StageId);
                        if (srcStage != null && !__result.Contains(srcStage))
                        {
                            // Do NOT add an external source stage that already has an internal next stage (stage + 1),
                            // otherwise ShowTournamentPage dumps its unrelated internal nextStage prizes into list7
                            // and can make direct-invite count (num15) negative.
                            bool hasInternalNextStage = allDescs.Any(d =>
                                d.TournamentId == srcDesc.TournamentId && d.StageIndex == srcDesc.StageIndex + 1);
                            if (!hasInternalNextStage)
                            {
                                __result.Add(srcStage);
                            }
                        }
                    }
                }
            }
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.CountQualifyingSpots))]
        [HarmonyPostfix]
        public static void CountQualifyingSpots_Postfix(TournamentStage __instance, ref int __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            var rules = ExtensionRegistry.GetActiveQualifierLinks().ToList();
            if (__instance == null || rules.Count == 0)
            {
                return;
            }

            int extra = QualifierLogic.CountTotalExternalSpots(ToDescriptor(__instance), rules, GetAllStageDescriptors());
            __result = Math.Min(__instance.numberOfParticipants, __result + extra);
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.CountQualifyingSpotsUnfilled))]
        [HarmonyPostfix]
        public static void CountQualifyingSpotsUnfilled_Postfix(TournamentStage __instance, ref int __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            var rules = ExtensionRegistry.GetActiveQualifierLinks().ToList();
            if (__instance == null || rules.Count == 0)
            {
                return;
            }

            var fallbackSet = new HashSet<int>(ExtensionRegistry.State?.fallbackTriggeredStageIds ?? new List<int>());
            if (fallbackSet.Contains(__instance.id))
            {
                __result = 0;
                return;
            }

            var processedSet = new HashSet<int>(ExtensionRegistry.State?.processedQualifierSourceStageIds ?? new List<int>());
            int extra = QualifierLogic.CountUnfilledExternalSpots(
                ToDescriptor(__instance),
                rules,
                GetAllStageDescriptors(),
                fallbackSet,
                ExtensionRegistry.State?.filledQualifierSlots,
                processedSet);

            int openCap = Math.Max(0, __instance.numberOfParticipants - __instance.participants.Count);
            __result = Math.Min(openCap, __result + extra);
        }

        /// <summary>
        /// Prevent vanilla AddParticipantsWithPrizeLinkToNext from adding duplicate teams to a target tournament
        /// if a team has already qualified for another stage of that tournament via our qualifier rules.
        /// </summary>
        [HarmonyPatch(typeof(DashboardManager), nameof(DashboardManager.AddParticipantsWithPrizeLinkToNext))]
        [HarmonyPrefix]
        public static bool AddParticipantsWithPrizeLinkToNext_Prefix(
            TournamentStage tournamentStageToCheck,
            TournamentPrize tournamentPrize,
            ref bool __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            var rules = ExtensionRegistry.GetActiveQualifierLinks().ToList();
            if (rules.Count == 0 || tournamentStageToCheck == null || tournamentPrize == null)
            {
                return true;
            }

            // If this stage + position is explicitly governed by an external QualifierLinkRule,
            // let our priority-ordered Postfix on CheckForFinishedTournaments handle it cleanly without double-adding!
            bool governed = rules.Any(r =>
                r.MatchesSource(tournamentStageToCheck.parentTemplate, tournamentStageToCheck.stage, (int)tournamentStageToCheck.regionEligibility)
                && tournamentPrize.position >= r.minPosition
                && tournamentPrize.position <= r.maxPosition);

            if (governed)
            {
                __result = false;
                return false;
            }

            // Also guard vanilla progression against null participant (e.g. odd/custom prize positions)
            var participant = tournamentStageToCheck.GetParticipantAtPosition(tournamentPrize.position);
            if (participant == null)
            {
                __result = false;
                return false;
            }

            return true;
        }

        /// <summary>
        /// After CheckForFinishedTournaments runs:
        /// 1. Advance teams via all external QualifierLinkRules for any newly finished stages.
        /// 2. Check for imminent underfilled stages whose qualifiers finished short or timed out,
        ///    and trigger world-ranking fallback invites so no tournament ever deadlocks.
        /// </summary>
        [HarmonyPatch(typeof(DashboardManager), "CheckForFinishedTournaments")]
        [HarmonyPostfix]
        public static void CheckForFinishedTournaments_Postfix(DashboardManager __instance)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            var rules = ExtensionRegistry.GetActiveQualifierLinks().ToList();
            if (rules.Count == 0 || DataHandler.tournamentStages?.tournamentStages == null)
            {
                return;
            }

            var allDescs = GetAllStageDescriptors();

            // 1. Advance teams from every finished (outdated) stage that matches a rule and hasn't been processed yet
            var processedSources = ExtensionRegistry.State.processedQualifierSourceStageIds;
            var stagesWithReleasedVrsSlots = new HashSet<int>();
            var inviteMethod = AccessTools.Method(typeof(DashboardManager), "InviteTeamsToTournament");
            var matchesPlayed = DataHandler.FindMatchesByDate(DataHandler.datetime, includeHour: false);
            foreach (var srcStage in DataHandler.tournamentStages.tournamentStages.Where(s => s != null && s.outdated))
            {
                if (processedSources.Contains(srcStage.id))
                {
                    continue;
                }
                var matchingRules = rules
                    .Where(r => r.MatchesSource(srcStage.parentTemplate, srcStage.stage, (int)srcStage.regionEligibility))
                    .ToList();
                if (matchingRules.Count == 0)
                {
                    continue;
                }

                var srcDesc = ToDescriptor(srcStage);
                // Cross-year pending guard: only mark source processed once every matching rule resolves to a target stage.
                // If Dec 2026 Fall Major finishes before Jan 2027 spawns 2027 World Finals, keep it pending until then!
                bool allRulesResolved = matchingRules.All(r => QualifierLogic.ResolveTargetStage(r, srcDesc, allDescs) != null);

                int maxSourcePos = Math.Max(srcStage.participants?.Count ?? 0, srcStage.numberOfParticipants);
                var plans = QualifierLogic.BuildAdvancementPlans(
                    srcDesc,
                    rules,
                    allDescs,
                    pos =>
                    {
                        var p = srcStage.GetParticipantAtPosition(pos);
                        return p != null ? p.teamId : 0;
                    },
                    (targetTournamentId, teamId) =>
                    {
                        var t = DataHandler.FindTournamentById(targetTournamentId);
                        return t != null && t.IsTeamInTournament(teamId);
                    },
                    maxSourcePos);

                foreach (var plan in plans)
                {
                    var targetStage = DataHandler.FindTournamentStageById(plan.TargetStage.StageId);
                    if (targetStage == null)
                    {
                        continue;
                    }

                    string ledgerKey = QualifierLogic.MakeLedgerKey(srcStage.parentId, srcStage.id, targetStage.parentId, targetStage.id);
                    if (!ExtensionRegistry.State.filledQualifierSlots.TryGetValue(ledgerKey, out var existingList))
                    {
                        existingList = new List<int>();
                    }
                    else if (existingList.Count >= plan.Rule.SpotCount)
                    {
                        continue;
                    }

                    bool updatedLedger = false;
                    var targetTournament = targetStage.GetParentTournament();
                    foreach (int teamId in plan.TeamIdsToAdd)
                    {
                        var team = DataHandler.FindTeamById(teamId);
                        if (team == null)
                        {
                            continue;
                        }
                        if (targetTournament != null && targetTournament.IsTeamInTournament(teamId))
                        {
                            continue;
                        }

                        targetStage.AddTeamAsParticipant(team, TournamentParticipant.Method.tournament, srcStage.id);
                        existingList.Add(teamId);
                        updatedLedger = true;
                        Plugin.Log?.LogInfo(
                            $"[Qualifier] Advanced {team.name} from '{srcStage.GetParentTournament()?.name}' Stage {srcStage.stage} " +
                            $"-> '{targetTournament?.name}' Stage {targetStage.stage} (pos {plan.Rule.minPosition}-{plan.Rule.maxPosition}).");
                    }

                    // Record released VRS slots with negative teamId sentinels (or 0) so filledQualifierSlots reflects
                    // that those qualifier spots are permanently settled and released for World Ranking invites.
                    if (plan.ReleasedToVrsCount > 0)
                    {
                        int dupIdx = 0;
                        int slotsToRecord = Math.Min(plan.ReleasedToVrsCount, Math.Max(0, plan.Rule.SpotCount - existingList.Count));
                        for (int r = 0; r < slotsToRecord; r++)
                        {
                            int sentinel = dupIdx < plan.SkippedDuplicateTeamIds.Count
                                ? -Math.Abs(plan.SkippedDuplicateTeamIds[dupIdx++])
                                : 0;
                            existingList.Add(sentinel);
                        }
                        updatedLedger = true;
                        stagesWithReleasedVrsSlots.Add(targetStage.id);
                        Plugin.Log?.LogInfo(
                            $"[Qualifier -> VRS] Released {plan.ReleasedToVrsCount} duplicate/unfilled spot(s) from " +
                            $"'{srcStage.GetParentTournament()?.name}' Stage {srcStage.stage} -> VRS invite for " +
                            $"'{targetTournament?.name}' Stage {targetStage.stage}.");
                    }

                    if (updatedLedger || plan.SkippedDuplicateTeamIds.Count > 0)
                    {
                        ExtensionRegistry.State.filledQualifierSlots[ledgerKey] = existingList;
                    }

                    if (targetStage.participants.Count == targetStage.numberOfParticipants && !targetStage.matchesPopulated)
                    {
                        targetStage.CheckIfCanFinishSetup();
                        if (DataHandler.profileTeam != null && targetStage.IsTeamInTournamentStage(DataHandler.profileTeam.id))
                        {
                            var lastMatch = matchesPlayed.Find(x => x.tournamentId == srcStage.id && x.ContainsTeam(DataHandler.profile.team));
                            var nextMatch = targetStage.GetAllMatches()
                                .Where(x => x.ContainsTeam(DataHandler.profileTeam.id))
                                .OrderBy(x => x.round)
                                .FirstOrDefault();
                            if (lastMatch != null && nextMatch != null)
                            {
                                MiscFunctions.SendTournamentProgressEmail(targetStage, lastMatch, nextMatch);
                            }
                        }
                    }
                }

                // Mark source stage processed only when every matching rule resolved to an upcoming target stage
                if (allRulesResolved && !processedSources.Contains(srcStage.id))
                {
                    processedSources.Add(srcStage.id);
                }
            }

            // 1b. Immediate VRS Invite trigger: if a duplicate winner released a slot and we're past invitationDate,
            //     invite the next VRS team (including the player's team if eligible) right away.
            foreach (int stageId in stagesWithReleasedVrsSlots)
            {
                var targetStage = DataHandler.FindTournamentStageById(stageId);
                if (targetStage != null && !targetStage.outdated && !targetStage.matchesPopulated &&
                    targetStage.participants.Count < targetStage.numberOfParticipants &&
                    targetStage.invitationDate != null && DataHandler.datetime != null &&
                    DataHandler.datetime.IsDatetimeGreaterThanOrEqualTo(targetStage.invitationDate))
                {
                    Plugin.Log?.LogInfo(
                        $"[Qualifier -> VRS] Triggering immediate VRS invite for '{targetStage.GetParentTournament()?.name}' " +
                        $"Stage {targetStage.stage} ({targetStage.participants.Count}/{targetStage.numberOfParticipants}).");
                    inviteMethod?.Invoke(__instance, new object[] { targetStage, false });
                    if (targetStage.participants.Count == targetStage.numberOfParticipants && !targetStage.matchesPopulated)
                    {
                        targetStage.CheckIfCanFinishSetup();
                    }
                }
            }

            // 2. Underfill fallback: if any target stage starts tomorrow and is still missing teams, release reserved spots & invite by rank
            foreach (var targetStage in DataHandler.tournamentStages.tournamentStages.Where(s => s != null && !s.outdated && !s.matchesPopulated))
            {
                if (targetStage.participants.Count >= targetStage.numberOfParticipants)
                {
                    continue;
                }
                bool isExternalTarget = rules.Any(r => r.MatchesTarget(targetStage.parentTemplate, targetStage.stage, (int)targetStage.regionEligibility));
                if (!isExternalTarget || targetStage.startDatetime == null || DataHandler.datetime == null)
                {
                    continue;
                }

                var fallbackThreshold = targetStage.startDatetime.GetPastDatetime(1);
                if (DataHandler.datetime.IsDatetimeGreaterThanOrEqualTo(fallbackThreshold))
                {
                    if (!ExtensionRegistry.State.fallbackTriggeredStageIds.Contains(targetStage.id))
                    {
                        ExtensionRegistry.State.fallbackTriggeredStageIds.Add(targetStage.id);
                        Plugin.Log?.LogWarning(
                            $"[Qualifier Fallback] Releasing unfilled external qualifier spots for " +
                            $"'{targetStage.GetParentTournament()?.name}' Stage {targetStage.stage} " +
                            $"({targetStage.participants.Count}/{targetStage.numberOfParticipants}).");
                        inviteMethod?.Invoke(__instance, new object[] { targetStage, true });
                        targetStage.CheckIfCanFinishSetup();
                    }
                }
            }
        }
    }
}
