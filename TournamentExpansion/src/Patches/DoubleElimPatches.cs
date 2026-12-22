using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TournamentExpansion.Core;
using TournamentExpansion.Formats;
using TournamentExpansion.Models;
using UnityEngine;
using UnityEngine.UIElements;

namespace TournamentExpansion.Patches
{
    [HarmonyPatch]
    public static class DoubleElimPatches
    {
        internal static StageExtensionConfig ResolveEffectiveDoubleElimConfig(TournamentStage stage)
        {
            if (stage == null)
            {
                return null;
            }
            var cfg = ExtensionRegistry.GetStageConfig(stage);
            int groups = Math.Max(1, stage.groups);
            int nPerGroup = stage.numberOfParticipants / groups;
            int nextStageSpots = stage.prizes?.Count(p => p.progressType == TournamentPrize.ProgressType.nextStage) ?? 0;

            if (cfg == null && stage.formatType == TournamentStage.Format.doubleBracket && nextStageSpots > 0)
            {
                return new StageExtensionConfig
                {
                    parentTemplate = stage.parentTemplate,
                    stage = stage.stage,
                    regionEligibility = (int)stage.regionEligibility,
                    mode = StageModes.GslDoubleElim,
                    playGrandFinal = false,
                    advanceCountPerGroup = Math.Max(1, nextStageSpots / groups),
                    seededByes = true
                };
            }

            if (cfg != null && DoubleElimBuilder.IsGslMode(cfg) && nextStageSpots > 0)
            {
                int inferredAdv = Math.Max(1, nextStageSpots / groups);
                if (cfg.advanceCountPerGroup <= 0 || (nPerGroup <= 4 && cfg.advanceCountPerGroup != inferredAdv))
                {
                    var cloned = cfg.Clone();
                    cloned.advanceCountPerGroup = inferredAdv;
                    return cloned;
                }
            }

            return cfg;
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.GenerateDoubleBracketMatches))]
        [HarmonyPrefix]
        public static bool GenerateDoubleBracketMatches_Prefix(
            TournamentStage __instance,
            int startingMatchId,
            int group,
            ref List<Match> __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null || __instance.groups <= 0)
            {
                return true;
            }

            int nPerGroup = __instance.numberOfParticipants / __instance.groups;
            var cfg = ResolveEffectiveDoubleElimConfig(__instance);
            var plan = DoubleElimBuilder.BuildPlan(nPerGroup, cfg);

            bool isBo5Final = __instance.GetParentTournament() != null
                && __instance.GetParentTournament().bestOfFiveGrandFinals
                && __instance.stage == __instance.GetParentTournament().GetNumberOfStages();

            var matches = new List<Match>(plan.Matches.Count);
            var indexToMatch = new Dictionary<int, Match>(plan.Matches.Count);
            int nextId = startingMatchId;

            foreach (var node in plan.Matches)
            {
                var dt = FormatByePatches.SafeGetDatetimeForRound(__instance, node.ScheduleRound);
                var m = new Match
                {
                    id = nextId++,
                    tournamentId = __instance.id,
                    round = node.ScheduleRound,
                    groupId = group,
                    lowerBracket = node.LowerBracket,
                    numberOfMaps = (node.IsGrandFinal && isBo5Final) ? 5 : __instance.mapsPerMatch,
                    picksOngoing = false,
                    datetime = dt,
                    mapPicks = new List<MapPick>(),
                    matchMaps = new List<BaseMatchMap>()
                };
                m.SetTournamentStage(__instance);
                matches.Add(m);
                indexToMatch[node.Index] = m;
            }

            foreach (var node in plan.Matches)
            {
                var m = indexToMatch[node.Index];
                int winnerNextId = node.WinnerNextMatchIndex >= 0 ? indexToMatch[node.WinnerNextMatchIndex].id : 0;
                int loserNextId = node.LoserNextMatchIndex >= 0 ? indexToMatch[node.LoserNextMatchIndex].id : 0;

                // Keep vanilla MatchLink pointing to winner link for best-effort compatibility;
                // our BracketGraphStore (MatchRoute) drives BOTH winner and loser routing accurately.
                if (winnerNextId > 0)
                {
                    m.matchLink = new MatchLink(winnerNextId, true);
                }

                ExtensionRegistry.SetMatchRoute(m.id, new MatchRoute
                {
                    stageId = __instance.id,
                    groupId = group,
                    winnerMatchId = winnerNextId,
                    winnerSlot = node.WinnerNextSlot,
                    loserMatchId = loserNextId,
                    loserSlot = node.LoserNextSlot,
                    seedSlot1 = node.InitialSeed1,
                    seedSlot2 = node.InitialSeed2,
                    isGrandFinal = node.IsGrandFinal,
                    isGslDecider = node.IsGslDecider,
                    bracketRound = node.BracketRound,
                    bracketTag = node.BracketTag
                });
            }

            Plugin.LogVerbose(
                $"Generated double-elim stage {__instance.id} group {group}: " +
                $"n={nPerGroup}, gsl={plan.IsGslMode}, gf={plan.PlayGrandFinal}, matches={matches.Count}, rounds={plan.ScheduleRounds}.");

            __result = matches;
            return false;
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.PopulateMatches))]
        [HarmonyPrefix]
        public static bool PopulateMatches_DoubleElim_Prefix(TournamentStage __instance, List<Match> tournamentMatches, bool sendMail)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null || __instance.matchesPopulated || __instance.formatType != TournamentStage.Format.doubleBracket)
            {
                return true;
            }

            if (tournamentMatches == null)
            {
                tournamentMatches = __instance.GetAllMatches();
            }

            var cfg = ResolveEffectiveDoubleElimConfig(__instance);
            for (int group = 1; group <= __instance.groups; group++)
            {
                int currentGroup = group;
                var groupParticipants = __instance.participants
                    .FindAll(x => x.group == currentGroup)
                    .OrderBy(x => x.seed)
                    .ToList();

                if (groupParticipants.Count < 2)
                {
                    continue;
                }

                var groupMatches = tournamentMatches
                    .FindAll(x => x.groupId == currentGroup)
                    .OrderBy(x => x.round)
                    .ThenBy(x => x.lowerBracket ? 1 : 0)
                    .ThenBy(x => x.id)
                    .ToList();

                bool usedRoutes = false;
                foreach (var m in groupMatches)
                {
                    var route = ExtensionRegistry.GetMatchRoute(m.id);
                    if (route != null && (route.seedSlot1 > 0 || route.seedSlot2 > 0))
                    {
                        usedRoutes = true;
                        if (route.seedSlot1 > 0 && route.seedSlot1 <= groupParticipants.Count)
                        {
                            m.team1Id = groupParticipants[route.seedSlot1 - 1].teamId;
                        }
                        if (route.seedSlot2 > 0 && route.seedSlot2 <= groupParticipants.Count)
                        {
                            m.team2Id = groupParticipants[route.seedSlot2 - 1].teamId;
                        }
                    }
                }

                if (!usedRoutes)
                {
                    var plan = DoubleElimBuilder.BuildPlan(groupParticipants.Count, cfg);
                    for (int i = 0; i < plan.Matches.Count && i < groupMatches.Count; i++)
                    {
                        var node = plan.Matches[i];
                        if (node.InitialSeed1 > 0 && node.InitialSeed1 <= groupParticipants.Count)
                        {
                            groupMatches[i].team1Id = groupParticipants[node.InitialSeed1 - 1].teamId;
                        }
                        if (node.InitialSeed2 > 0 && node.InitialSeed2 <= groupParticipants.Count)
                        {
                            groupMatches[i].team2Id = groupParticipants[node.InitialSeed2 - 1].teamId;
                        }
                    }
                }
            }

            __instance.matchesPopulated = true;
            FormatByePatches.SendInitialMatchEmail(__instance, tournamentMatches, sendMail);
            return false;
        }

        /// <summary>
        /// Executes multi-edge MatchRoute propagation (both winner AND loser edges) idempotently
        /// after CheckForMatchLinksToHandle runs.
        /// </summary>
        [HarmonyPatch(typeof(DashboardManager), "CheckForMatchLinksToHandle")]
        [HarmonyPostfix]
        public static void CheckForMatchLinksToHandle_Postfix()
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            if (ExtensionRegistry.State?.matchRoutes == null || ExtensionRegistry.State.matchRoutes.Count == 0)
            {
                return;
            }

            var matchesPlayed = DataHandler.FindMatchesByDate(DataHandler.datetime, includeHour: false);
            foreach (var match in matchesPlayed)
            {
                ApplyMatchRouteIfReady(match);
            }

            // Defensive sweep: if any finished match in an active mod-routed stage still has an unfilled target slot, apply it.
            if (DataHandler.matches?.matches != null)
            {
                foreach (var kv in ExtensionRegistry.State.matchRoutes)
                {
                    var route = kv.Value;
                    if (route == null || (route.winnerMatchId == 0 && route.loserMatchId == 0))
                    {
                        continue;
                    }
                    var match = DataHandler.FindMatchById(kv.Key);
                    if (match != null && match.IsFinished())
                    {
                        ApplyMatchRouteIfReady(match);
                    }
                }
            }
        }

        internal static void ApplyMatchRouteIfReady(Match sourceMatch)
        {
            if (sourceMatch == null || !sourceMatch.IsFinished())
            {
                return;
            }
            var route = ExtensionRegistry.GetMatchRoute(sourceMatch.id);
            if (route == null)
            {
                return;
            }

            int winnerId = sourceMatch.GetWinner();
            if (winnerId == 0)
            {
                return;
            }
            int loserId = sourceMatch.team1Id == winnerId ? sourceMatch.team2Id : sourceMatch.team1Id;

            if (route.winnerMatchId > 0)
            {
                AssignTeamToMatchSlot(route.winnerMatchId, route.winnerSlot, winnerId);
            }
            if (route.loserMatchId > 0 && loserId > 0)
            {
                AssignTeamToMatchSlot(route.loserMatchId, route.loserSlot, loserId);
            }
        }

        private static void AssignTeamToMatchSlot(int targetMatchId, int preferredSlot, int teamId)
        {
            var target = DataHandler.FindMatchById(targetMatchId);
            if (target == null || teamId <= 0)
            {
                return;
            }
            // Idempotent: never duplicate the same team into both slots
            if (target.team1Id == teamId || target.team2Id == teamId)
            {
                return;
            }

            if (preferredSlot == 1 && target.team1Id == 0)
            {
                target.team1Id = teamId;
            }
            else if (preferredSlot == 2 && target.team2Id == 0)
            {
                target.team2Id = teamId;
            }
            else if (target.team1Id == 0)
            {
                target.team1Id = teamId;
            }
            else if (target.team2Id == 0)
            {
                target.team2Id = teamId;
            }
        }

        /// <summary>
        /// Track wins/losses/RD/KD on double-elimination participants BEFORE vanilla's CompleteMatch
        /// calls match.PrepareForSave() (which strips/nulls transient BaseMatchMap player/team data).
        /// </summary>
        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.CompleteMatch))]
        [HarmonyPrefix]
        public static void CompleteMatch_Prefix(TournamentStage __instance, Match match)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            if (__instance == null || match == null || __instance.formatType != TournamentStage.Format.doubleBracket || match.processingCompleted)
            {
                return;
            }

            try
            {
                var p1 = __instance.participants.Find(x => x.teamId == match.team1Id);
                var p2 = __instance.participants.Find(x => x.teamId == match.team2Id);
                if (p1 != null && p2 != null)
                {
                    int winnerId = match.GetWinner();
                    if (winnerId == p1.teamId)
                    {
                        p1.wins++;
                        p2.losses++;
                    }
                    else if (winnerId == p2.teamId)
                    {
                        p1.losses++;
                        p2.wins++;
                    }

                    if (match.matchMaps != null)
                    {
                        int rd1 = 0, rd2 = 0, kd1 = 0, kd2 = 0;
                        foreach (var mm in match.matchMaps)
                        {
                            if (mm != null && mm.IsFinished(match))
                            {
                                rd1 += mm.GetRoundsWonByTeam(match.team1Id) - mm.GetRoundsWonByTeam(match.team2Id);
                                rd2 += mm.GetRoundsWonByTeam(match.team2Id) - mm.GetRoundsWonByTeam(match.team1Id);
                                if (mm.team1 != null && mm.team2 != null)
                                {
                                    try
                                    {
                                        kd1 += mm.GetKdByTeam(match.team1Id);
                                        kd2 += mm.GetKdByTeam(match.team2Id);
                                    }
                                    catch (Exception kdEx)
                                    {
                                        Plugin.Log?.LogWarning($"[CompleteMatch] Skipped K/D calc for match {match.id}: {kdEx.Message}");
                                    }
                                }
                            }
                        }
                        p1.roundDifference += rd1;
                        p1.killDifference += kd1;
                        p2.roundDifference += rd2;
                        p2.killDifference += kd2;
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[CompleteMatch_Prefix] Error updating double-elim stats for match {match?.id}: {ex}");
            }
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.CompleteMatch))]
        [HarmonyPostfix]
        public static void CompleteMatch_Postfix(TournamentStage __instance, Match match)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            if (__instance == null || match == null || __instance.formatType != TournamentStage.Format.doubleBracket)
            {
                return;
            }

            try
            {
                // Immediately push winner/loser into linked matches now that processingCompleted = true
                ApplyMatchRouteIfReady(match);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[CompleteMatch_Postfix] Error routing double-elim match {match?.id}: {ex}");
            }
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.GetFormatName))]
        [HarmonyPrefix]
        public static bool GetFormatName_Prefix(TournamentStage __instance, ref string __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null || __instance.formatType != TournamentStage.Format.doubleBracket)
            {
                return true;
            }

            var cfg = ResolveEffectiveDoubleElimConfig(__instance);
            __result = DoubleElimBuilder.IsGslMode(cfg) ? "GSL Groups" : "Double Elimination";
            return false;
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.GetNameOfRound))]
        [HarmonyPrefix]
        public static bool GetNameOfRound_Prefix(TournamentStage __instance, int round, int capitalizedType, ref string __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null || __instance.formatType != TournamentStage.Format.doubleBracket)
            {
                return true;
            }

            var cfg = ResolveEffectiveDoubleElimConfig(__instance);
            int nPerGroup = __instance.numberOfParticipants / Math.Max(1, __instance.groups);
            string label = DoubleElimBuilder.GetRoundLabel(round, DoubleElimBuilder.IsGslMode(cfg), __instance.CountRounds(), nPerGroup);
            if (capitalizedType == 1)
            {
                __result = label.ToUpper();
            }
            else if (capitalizedType == 2)
            {
                __result = label.ToLower();
            }
            else
            {
                __result = MiscFunctions.CapitalizeWords(label);
            }
            return false;
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.GetPositionOfTeam))]
        [HarmonyPrefix]
        public static bool GetPositionOfTeam_DoubleElim_Prefix(TournamentStage __instance, int teamId, bool allowTemporaryPosition, bool limitToGroup, ref int __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null || __instance.formatType != TournamentStage.Format.doubleBracket)
            {
                return true;
            }

            var participant = __instance.participants.Find(x => x.teamId == teamId);
            if (participant == null)
            {
                __result = 0;
                return false;
            }

            var cfg = ResolveEffectiveDoubleElimConfig(__instance);
            var groupMatches = DataHandler.matches.matches
                .FindAll(x => x.tournamentId == __instance.id && x.groupId == participant.group)
                .Select(ToRichSimpleResult)
                .ToList();

            int groupTeamCount = __instance.participants.Count(x => x.group == participant.group);
            if (groupTeamCount <= 0)
            {
                groupTeamCount = __instance.numberOfParticipants / Math.Max(1, __instance.groups);
            }

            int groupPos = DoubleElimBuilder.ComputeGroupPosition(teamId, groupTeamCount, groupMatches, cfg);
            if (groupPos <= 0)
            {
                __result = 0;
                return false;
            }

            __result = limitToGroup
                ? groupPos
                : groupPos * __instance.groups - __instance.groups + participant.group;
            return false;
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.GetMinimumGuaranteedPositionOfTeam))]
        [HarmonyPrefix]
        public static bool GetMinimumGuaranteedPositionOfTeam_DoubleElim_Prefix(TournamentStage __instance, int teamId, ref int __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null || __instance.formatType != TournamentStage.Format.doubleBracket)
            {
                return true;
            }

            var participant = __instance.participants.Find(x => x.teamId == teamId);
            if (participant == null)
            {
                __result = __instance.numberOfParticipants;
                return false;
            }

            var cfg = ResolveEffectiveDoubleElimConfig(__instance);
            var groupMatches = DataHandler.matches.matches
                .FindAll(x => x.tournamentId == __instance.id && x.groupId == participant.group)
                .Select(ToRichSimpleResult)
                .ToList();

            int groupTeamCount = __instance.participants.Count(x => x.group == participant.group);
            if (groupTeamCount <= 0)
            {
                groupTeamCount = __instance.numberOfParticipants / Math.Max(1, __instance.groups);
            }

            int groupPos = DoubleElimBuilder.ComputeGroupMinGuaranteedPosition(teamId, groupTeamCount, groupMatches, cfg);
            int totalPos = groupPos * __instance.groups - __instance.groups + participant.group;
            __result = totalPos > 0 ? totalPos : __instance.numberOfParticipants;
            return false;
        }

        /// <summary>
        /// Safe, enhanced matches list rendering for double-elim (UB/LB/GF labels) and empty-round safety.
        /// </summary>
        [HarmonyPatch(typeof(DashboardManager), "FillTournamentMatches")]
        [HarmonyPrefix]
        public static bool FillTournamentMatches_Prefix(DashboardManager __instance, VisualElement root, TournamentStage tournamentStage, int onlyRound)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (tournamentStage == null)
            {
                return true;
            }

            // Only intercept doubleBracket or stages where a round might have 0 matches
            int totalRounds = tournamentStage.CountRounds();
            var allMatches = tournamentStage.GetAllMatches();
            bool hasEmptyRound = false;
            for (int r = 1; r <= totalRounds; r++)
            {
                if (onlyRound != 0 && onlyRound != r) continue;
                if (!allMatches.Any(m => m.round == r))
                {
                    hasEmptyRound = true;
                    break;
                }
            }

            var cfgForRound = ExtensionRegistry.GetStageConfig(tournamentStage);
            bool hasCustomRoundNames = cfgForRound?.customRoundNames != null && cfgForRound.customRoundNames.Count > 0;
            bool isSingleByes = FormatByePatches.ShouldUseBracketByes(tournamentStage);

            if (tournamentStage.formatType != TournamentStage.Format.doubleBracket && !isSingleByes && !hasCustomRoundNames && !hasEmptyRound)
            {
                return true;
            }

            VisualElement container = root.Q<VisualElement>("TournamentPageMatches");
            container.Clear();

            var showOrg = AccessTools.Method(typeof(DashboardManager), "ShowOrganisation");
            var showMatch = AccessTools.Method(typeof(DashboardManager), "ShowMatchResult");

            for (int round = 1; round <= totalRounds; round++)
            {
                if (onlyRound != 0 && onlyRound != round)
                {
                    continue;
                }
                int currentRound = round;
                var roundMatches = allMatches
                    .Where(x => x.round == currentRound)
                    .OrderBy(x => x.groupId)
                    .ThenBy(x => x.lowerBracket ? 1 : 0)
                    .ThenBy(x => x.id)
                    .ToList();

                if (roundMatches.Count == 0)
                {
                    continue;
                }

                VisualElement subParent = Resources.Load<VisualTreeAsset>("UxmlPartials/tournament_page_matches_subparent").CloneTree();
                container.Add(subParent);
                subParent.Q<Label>("SubParentRoundDate").text = roundMatches[0].datetime.GetDateName(abbreviated: true).ToUpper();
                subParent.Q<Label>("SubParentRoundTitleRound").text = tournamentStage.GetNameOfRound(round, 1);

                var matchContainer = subParent.Q<VisualElement>("SubParentContainer");
                foreach (var match in roundMatches)
                {
                    VisualElement matchVe = Resources.Load<VisualTreeAsset>("UxmlPartials/match").CloneTree();
                    matchContainer.Add(matchVe);
                    UIFunctions.FillMatchResult(matchVe, match, includeWorldRanking: true);
                    matchVe.AddToClassList("match-tournament-page");
                    matchVe.AddToClassList("pt-adjacent");
                    matchVe.AddToClassList("pb-adjacent");
                    matchVe.AddToClassList("border-standard");
                    matchVe.AddToClassList("bottom");
                    matchVe.AddToClassList("dark");

                    if (tournamentStage.formatType == TournamentStage.Format.doubleBracket)
                    {
                        var route = ExtensionRegistry.GetMatchRoute(match.id);
                        string tag = route?.isGrandFinal == true ? " [GF]" : (match.lowerBracket ? " [LB]" : " [UB]");
                        var extraLabel = new Label(tag) { pickingMode = PickingMode.Ignore };
                        extraLabel.style.fontSize = 10;
                        extraLabel.style.color = match.lowerBracket ? new Color(0.95f, 0.55f, 0.45f) : new Color(0.55f, 0.85f, 1f);
                        extraLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
                        extraLabel.style.marginLeft = 4;
                        matchVe.Q<VisualElement>("BaseMatchResultContainer")?.Add(extraLabel);
                    }

                    BindMatchCallbacks(__instance, matchVe, match, showOrg, showMatch);
                }
            }

            return false;
        }

        /// <summary>
        /// Renders native UI Toolkit bracket columns for Double Elimination / GSL groups
        /// AND cleanly hides unused slots in single-elimination brackets with byes.
        /// </summary>
        [HarmonyPatch(typeof(DashboardManager), "FillTournamentStandings")]
        [HarmonyPrefix]
        public static bool FillTournamentStandings_Prefix(DashboardManager __instance, VisualElement root, TournamentStage tournamentStage, int maxRounds)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (tournamentStage == null)
            {
                return true;
            }

            bool isDoubleElim = tournamentStage.formatType == TournamentStage.Format.doubleBracket;
            bool isSingleByes = FormatByePatches.ShouldUseBracketByes(tournamentStage);
            if (!isDoubleElim && !isSingleByes)
            {
                return true;
            }

            VisualElement standingsRoot = root.Q<VisualElement>("TournamentPageStandings");
            standingsRoot.Clear();

            var showOrg = AccessTools.Method(typeof(DashboardManager), "ShowOrganisation");
            var showMatch = AccessTools.Method(typeof(DashboardManager), "ShowMatchResult");
            var bracketAsset = Resources.Load<VisualTreeAsset>("UxmlPartials/single_bracket_group");
            var allMatches = tournamentStage.GetAllMatches();
            var cfg = ResolveEffectiveDoubleElimConfig(tournamentStage);
            bool isGsl = DoubleElimBuilder.IsGslMode(cfg);
            int effectiveMaxRounds = maxRounds > 0 ? maxRounds : tournamentStage.CountRounds();

            for (int group = 1; group <= tournamentStage.groups; group++)
            {
                int currentGroup = group;
                var groupMatches = allMatches.Where(m => m.groupId == currentGroup).ToList();

                if (isSingleByes)
                {
                    RenderBracketSection(__instance, standingsRoot, bracketAsset, tournamentStage, currentGroup,
                        groupMatches,
                        tournamentStage.groups > 1 ? GetGroupTitle(currentGroup) : null,
                        r => tournamentStage.GetNameOfRound(r, 1),
                        showOrg, showMatch, effectiveMaxRounds, group > 1);
                }
                else
                {
                    // Group header
                    if (tournamentStage.groups > 1)
                    {
                        var header = new Label(GetGroupTitle(currentGroup));
                        header.style.fontSize = 16;
                        header.style.unityFontStyleAndWeight = FontStyle.Bold;
                        header.style.color = Color.white;
                        header.style.marginTop = group > 1 ? 20 : 4;
                        header.style.marginBottom = 6;
                        standingsRoot.Add(header);
                    }

                    // Partition matches into Upper Bracket (+ optional GF) and Lower Bracket
                    var ubMatches = groupMatches
                        .Where(m => !m.lowerBracket)
                        .ToList();
                    var lbMatches = groupMatches
                        .Where(m => m.lowerBracket)
                        .ToList();

                    string ubTitle = isGsl ? "UPPER BRACKET" : "UPPER BRACKET & GRAND FINAL";
                    RenderBracketSection(__instance, standingsRoot, bracketAsset, tournamentStage, currentGroup,
                        ubMatches, ubTitle,
                        r => GetBracketSectionRoundLabel(ubMatches, r, false, isGsl),
                        showOrg, showMatch, effectiveMaxRounds, addTopMargin: false);

                    if (lbMatches.Count > 0)
                    {
                        bool hasDecider = lbMatches.Any(m => ExtensionRegistry.GetMatchRoute(m.id)?.isGslDecider == true);
                        string lbTitle = (isGsl && hasDecider) ? "LOWER / DECIDER BRACKET" : "LOWER BRACKET";
                        RenderBracketSection(__instance, standingsRoot, bracketAsset, tournamentStage, currentGroup,
                            lbMatches, lbTitle,
                            r => GetBracketSectionRoundLabel(lbMatches, r, true, isGsl),
                            showOrg, showMatch, effectiveMaxRounds, addTopMargin: true);
                    }
                }
            }

            return false;
        }

        private static string GetGroupTitle(int group)
        {
            return $"GROUP {group}";
        }

        private static string GetBracketSectionRoundLabel(List<Match> sectionMatches, int displayRoundIdx, bool isLower, bool isGsl)
        {
            var distinctRounds = sectionMatches.Select(m => m.round).Distinct().OrderBy(r => r).ToList();
            if (displayRoundIdx < 1 || displayRoundIdx > distinctRounds.Count)
            {
                return $"ROUND {displayRoundIdx}";
            }
            int actualRound = distinctRounds[displayRoundIdx - 1];
            var sample = sectionMatches.FirstOrDefault(m => m.round == actualRound);
            var route = sample != null ? ExtensionRegistry.GetMatchRoute(sample.id) : null;
            if (route?.isGrandFinal == true)
            {
                return "GRAND FINAL";
            }
            if (route?.isGslDecider == true)
            {
                return "DECIDER";
            }
            if (isGsl && route?.bracketTag == "GSL_OPEN")
            {
                return "OPENING";
            }
            if (isGsl && route?.bracketTag == "GSL_WIN")
            {
                return "WINNERS";
            }
            if (isGsl && route?.bracketTag == "GSL_ELIM")
            {
                return "ELIMINATION";
            }
            return isLower ? $"LB ROUND {displayRoundIdx}" : $"UB ROUND {displayRoundIdx}";
        }

        private static void RenderBracketSection(
            DashboardManager instance,
            VisualElement parent,
            VisualTreeAsset bracketAsset,
            TournamentStage stage,
            int group,
            List<Match> sectionMatches,
            string title,
            Func<int, string> roundTitleFn,
            System.Reflection.MethodInfo showOrg,
            System.Reflection.MethodInfo showMatch,
            int maxRounds,
            bool addTopMargin)
        {
            if (sectionMatches == null || sectionMatches.Count == 0 || bracketAsset == null)
            {
                return;
            }

            var ve = bracketAsset.CloneTree();
            parent.Add(ve);
            if (addTopMargin)
            {
                ve.AddToClassList("mt-outside");
            }

            var groupLabel = ve.Q<Label>("TournamentGroupName");
            if (groupLabel != null)
            {
                if (!string.IsNullOrEmpty(title))
                {
                    groupLabel.text = title;
                    groupLabel.RemoveFromClassList("hidden");
                }
                else
                {
                    groupLabel.AddToClassList("hidden");
                }
            }

            var distinctRounds = sectionMatches.Select(m => m.round).Distinct().OrderBy(r => r).ToList();
            int roundCount = Math.Min(5, distinctRounds.Count);

            var columns = ve.Query<VisualElement>("SingleBracketGroupColumn").ToList();
            int colsToRemove = Math.Max(0, columns.Count - roundCount);
            for (int i = 0; i < colsToRemove; i++)
            {
                columns[i].RemoveFromHierarchy();
            }
            columns = ve.Query<VisualElement>("SingleBracketGroupColumn").ToList();

            // If we have more than 5 rounds (rare: large DE LB), append overflow rounds as simple vertical columns
            for (int colIdx = 0; colIdx < distinctRounds.Count; colIdx++)
            {
                int actualRound = distinctRounds[colIdx];
                var roundMatches = sectionMatches
                    .Where(m => m.round == actualRound)
                    .OrderBy(m => m.id)
                    .ToList();

                if (colIdx < columns.Count)
                {
                    VisualElement col = columns[colIdx];
                    var roundNameLabel = col.Q<Label>("SingleBracketColumnRoundName");
                    if (roundNameLabel != null)
                    {
                        roundNameLabel.text = roundTitleFn(colIdx + 1);
                    }

                    var slots = col.Query<VisualElement>(null, "single-bracket-match").ToList();
                    for (int j = 0; j < slots.Count; j++)
                    {
                        if (j < roundMatches.Count)
                        {
                            slots[j].style.display = DisplayStyle.Flex;
                            Match match = roundMatches[j];
                            bool includeResult = actualRound <= maxRounds + 1;
                            UIFunctions.FillMatchResult(slots[j], match, includeWorldRanking: false, 0, includeResult);
                            BindMatchCallbacks(instance, slots[j], match, showOrg, showMatch);
                        }
                        else
                        {
                            slots[j].style.display = DisplayStyle.None;
                        }
                    }
                }
                else
                {
                    // Simple fallback column for >5 LB rounds
                    var extraCol = new VisualElement();
                    extraCol.style.flexDirection = FlexDirection.Column;
                    extraCol.style.marginLeft = 12;
                    var extraTitle = new Label(roundTitleFn(colIdx + 1));
                    extraTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                    extraTitle.style.color = Color.white;
                    extraCol.Add(extraTitle);
                    foreach (var match in roundMatches)
                    {
                        var mv = Resources.Load<VisualTreeAsset>("UxmlPartials/match").CloneTree();
                        UIFunctions.FillMatchResult(mv, match, includeWorldRanking: false, 0, actualRound <= maxRounds + 1);
                        BindMatchCallbacks(instance, mv, match, showOrg, showMatch);
                        extraCol.Add(mv);
                    }
                    ve.Add(extraCol);
                }
            }
        }

        private static void BindMatchCallbacks(
            DashboardManager instance,
            VisualElement matchVe,
            Match match,
            System.Reflection.MethodInfo showOrg,
            System.Reflection.MethodInfo showMatch)
        {
            foreach (VisualElement nameContainer in matchVe.Query<VisualElement>(null, "base-match-name-container").ToList())
            {
                if (nameContainer.userData != null && (int)nameContainer.userData != 0)
                {
                    int teamId = (int)nameContainer.userData;
                    nameContainer.RegisterCallback<MouseUpEvent>(_ =>
                    {
                        InvokeSafe(showOrg, instance, teamId);
                    });
                }
            }

            var resContainer = matchVe.Q<VisualElement>("BaseMatchResultContainer");
            if (resContainer != null)
            {
                int matchId = match.id;
                resContainer.RegisterCallback<MouseUpEvent>(_ =>
                {
                    InvokeSafe(showMatch, instance, matchId, false);
                });
            }
        }

        private static void InvokeSafe(System.Reflection.MethodInfo method, object target, params object[] args)
        {
            if (method == null || target == null)
            {
                return;
            }
            try
            {
                var parms = method.GetParameters();
                object[] finalArgs = new object[parms.Length];
                for (int i = 0; i < parms.Length; i++)
                {
                    if (args != null && i < args.Length)
                    {
                        finalArgs[i] = args[i];
                    }
                    else if (parms[i].HasDefaultValue)
                    {
                        finalArgs[i] = parms[i].DefaultValue;
                    }
                    else
                    {
                        finalArgs[i] = parms[i].ParameterType.IsValueType
                            ? Activator.CreateInstance(parms[i].ParameterType)
                            : null;
                    }
                }
                method.Invoke(target, finalArgs);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[UI Callback] Failed invoking {method.Name}: {ex}");
            }
        }

        internal static SimpleMatchResult ToRichSimpleResult(Match m)
        {
            bool finished = m.IsFinished();
            var route = ExtensionRegistry.GetMatchRoute(m.id);
            return new SimpleMatchResult
            {
                MatchId = m.id,
                Round = m.round,
                IndexInRound = m.id,
                Team1Id = m.team1Id,
                Team2Id = m.team2Id,
                WinnerId = finished ? m.GetWinner() : 0,
                IsFinished = finished,
                LowerBracket = m.lowerBracket,
                IsGrandFinal = route?.isGrandFinal ?? false
            };
        }
    }
}
