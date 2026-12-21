using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TournamentExpansion.Core;
using TournamentExpansion.Formats;
using TournamentExpansion.Models;
using UnityEngine;

namespace TournamentExpansion.Patches
{
    [HarmonyPatch]
    public static class FormatByePatches
    {
        internal static bool ShouldUseLeagueByes(TournamentStage stage)
        {
            if (stage == null || stage.formatType != TournamentStage.Format.league || stage.groups <= 0)
            {
                return false;
            }
            int perGroup = stage.numberOfParticipants / stage.groups;
            var cfg = ExtensionRegistry.GetStageConfig(stage);
            return (perGroup % 2 != 0) || (cfg != null && cfg.mode == StageModes.LeagueWithByes);
        }

        internal static bool ShouldUseBracketByes(TournamentStage stage)
        {
            if (stage == null || stage.formatType != TournamentStage.Format.singleBracket || stage.groups <= 0)
            {
                return false;
            }
            int perGroup = stage.numberOfParticipants / stage.groups;
            var cfg = ExtensionRegistry.GetStageConfig(stage);
            return !BracketByeBuilder.IsPowerOfTwo(perGroup) || (cfg != null && cfg.mode == StageModes.SingleElimWithByes);
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.CountRounds))]
        [HarmonyPrefix]
        public static bool CountRounds_Prefix(TournamentStage __instance, ref int __result)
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
            if (nPerGroup <= 1)
            {
                __result = 0;
                return false;
            }

            if (__instance.formatType == TournamentStage.Format.league)
            {
                __result = LeagueByeBuilder.CountRounds(nPerGroup);
                return false;
            }
            if (__instance.formatType == TournamentStage.Format.singleBracket)
            {
                __result = BracketByeBuilder.CountRounds(nPerGroup);
                return false;
            }
            if (__instance.formatType == TournamentStage.Format.doubleBracket)
            {
                var cfg = DoubleElimPatches.ResolveEffectiveDoubleElimConfig(__instance);
                __result = DoubleElimBuilder.CountRounds(nPerGroup, cfg);
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.GenerateMatches))]
        [HarmonyPrefix]
        public static bool GenerateMatches_Prefix(TournamentStage __instance, int startingMatchId, ref List<Match> __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null || __instance.groups <= 0)
            {
                return true;
            }

            bool isLeagueByes = ShouldUseLeagueByes(__instance);
            bool isBracketByes = ShouldUseBracketByes(__instance);
            bool isDoubleElim = __instance.formatType == TournamentStage.Format.doubleBracket;

            if (!isLeagueByes && !isBracketByes && !isDoubleElim)
            {
                return true;
            }

            ExtensionRegistry.ClearStageRoutes(__instance.id);
            var allMatches = new List<Match>();
            int nextMatchId = startingMatchId;
            bool isBo5Final = __instance.GetParentTournament() != null
                && __instance.GetParentTournament().bestOfFiveGrandFinals
                && __instance.stage == __instance.GetParentTournament().GetNumberOfStages();

            int nPerGroup = __instance.numberOfParticipants / __instance.groups;

            for (int group = 1; group <= __instance.groups; group++)
            {
                if (isLeagueByes)
                {
                    var schedule = LeagueByeBuilder.BuildSchedule(nPerGroup);
                    foreach (var slot in schedule.Matches)
                    {
                        var dt = SafeGetDatetimeForRound(__instance, slot.Round);
                        var m = new Match
                        {
                            id = nextMatchId++,
                            tournamentId = __instance.id,
                            round = slot.Round,
                            groupId = group,
                            numberOfMaps = __instance.mapsPerMatch,
                            picksOngoing = false,
                            datetime = dt,
                            mapPicks = new List<MapPick>(),
                            matchMaps = new List<BaseMatchMap>()
                        };
                        m.SetTournamentStage(__instance);
                        allMatches.Add(m);

                        ExtensionRegistry.SetMatchRoute(m.id, new MatchRoute
                        {
                            stageId = __instance.id,
                            groupId = group,
                            bracketRound = slot.Round,
                            seedSlot1 = slot.Seed1,
                            seedSlot2 = slot.Seed2,
                            bracketTag = "LEAGUE"
                        });
                    }
                    Plugin.LogVerbose($"Generated odd/bye league stage {__instance.id} group {group}: {schedule.Matches.Count} matches, {schedule.Rounds} rounds.");
                }
                else if (isBracketByes)
                {
                    var plan = BracketByeBuilder.BuildPlan(nPerGroup);
                    var indexToMatch = new Dictionary<int, Match>(plan.Matches.Count);

                    foreach (var node in plan.Matches)
                    {
                        var dt = SafeGetDatetimeForRound(__instance, node.Round);
                        var m = new Match
                        {
                            id = nextMatchId++,
                            tournamentId = __instance.id,
                            round = node.Round,
                            groupId = group,
                            numberOfMaps = (node.IsGrandFinal && isBo5Final) ? 5 : __instance.mapsPerMatch,
                            picksOngoing = false,
                            datetime = dt,
                            mapPicks = new List<MapPick>(),
                            matchMaps = new List<BaseMatchMap>()
                        };
                        m.SetTournamentStage(__instance);
                        allMatches.Add(m);
                        indexToMatch[node.Index] = m;
                    }

                    foreach (var node in plan.Matches)
                    {
                        var m = indexToMatch[node.Index];
                        int winnerNextId = node.WinnerNextMatchIndex >= 0 ? indexToMatch[node.WinnerNextMatchIndex].id : 0;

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
                            seedSlot1 = node.InitialSeed1,
                            seedSlot2 = node.InitialSeed2,
                            isGrandFinal = node.IsGrandFinal,
                            bracketRound = node.Round,
                            bracketTag = node.IsGrandFinal ? "GF" : "SE"
                        });
                    }
                    Plugin.LogVerbose($"Generated bye single-elim stage {__instance.id} group {group}: n={nPerGroup}, byes={plan.ByeCount}, matches={plan.Matches.Count}, rounds={plan.Rounds}.");
                }
                else if (isDoubleElim)
                {
                    var groupMatches = __instance.GenerateDoubleBracketMatches(nextMatchId, group);
                    allMatches.AddRange(groupMatches);
                    // FIX vanilla bug where nextMatchId was NOT incremented across groups!
                    nextMatchId += groupMatches.Count;
                }
            }

            __result = allMatches;
            return false;
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.PopulateMatches))]
        [HarmonyPrefix]
        public static bool PopulateMatches_Prefix(TournamentStage __instance, List<Match> tournamentMatches, bool sendMail)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null || __instance.matchesPopulated)
            {
                return true;
            }

            bool isLeagueByes = ShouldUseLeagueByes(__instance);
            bool isBracketByes = ShouldUseBracketByes(__instance);
            if (!isLeagueByes && !isBracketByes)
            {
                return true;
            }

            if (tournamentMatches == null)
            {
                tournamentMatches = __instance.GetAllMatches();
            }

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
                    .ThenBy(x => x.id)
                    .ToList();

                if (isLeagueByes)
                {
                    var schedule = LeagueByeBuilder.BuildSchedule(groupParticipants.Count);
                    var byRound = groupMatches.GroupBy(m => m.round).ToDictionary(g => g.Key, g => g.ToList());
                    var slotsByRound = schedule.Matches.GroupBy(s => s.Round).ToDictionary(g => g.Key, g => g.OrderBy(s => s.MatchIndex).ToList());

                    foreach (var kv in slotsByRound)
                    {
                        if (!byRound.TryGetValue(kv.Key, out var roundMatches))
                        {
                            continue;
                        }
                        for (int i = 0; i < kv.Value.Count && i < roundMatches.Count; i++)
                        {
                            var slot = kv.Value[i];
                            roundMatches[i].team1Id = groupParticipants[slot.Seed1 - 1].teamId;
                            roundMatches[i].team2Id = groupParticipants[slot.Seed2 - 1].teamId;
                        }
                    }
                }
                else if (isBracketByes)
                {
                    // Place teams into every match slot that has an initial seed (both R1 AND bye slots in R2!)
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

                    // Fallback if routes weren't saved (e.g. legacy DB match list)
                    if (!usedRoutes)
                    {
                        var plan = BracketByeBuilder.BuildPlan(groupParticipants.Count);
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
            }

            __instance.matchesPopulated = true;
            SendInitialMatchEmail(__instance, tournamentMatches, sendMail);
            return false;
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.GetPositionOfTeam))]
        [HarmonyPrefix]
        public static bool GetPositionOfTeam_Prefix(TournamentStage __instance, int teamId, bool allowTemporaryPosition, bool limitToGroup, ref int __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (!ShouldUseBracketByes(__instance))
            {
                return true;
            }

            var participant = __instance.participants.Find(x => x.teamId == teamId);
            if (participant == null)
            {
                __result = 0;
                return false;
            }

            var groupMatches = DataHandler.matches.matches
                .FindAll(x => x.tournamentId == __instance.id && x.groupId == participant.group)
                .Select(ToSimpleResult)
                .ToList();

            int groupTeamCount = __instance.participants.Count(x => x.group == participant.group);
            if (groupTeamCount <= 0)
            {
                groupTeamCount = __instance.numberOfParticipants / Math.Max(1, __instance.groups);
            }

            int groupPos = BracketByeBuilder.ComputeGroupPosition(teamId, groupTeamCount, groupMatches, __instance.CountRounds());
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
        public static bool GetMinimumGuaranteedPositionOfTeam_Prefix(TournamentStage __instance, int teamId, ref int __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (!ShouldUseBracketByes(__instance))
            {
                return true;
            }

            var participant = __instance.participants.Find(x => x.teamId == teamId);
            if (participant == null)
            {
                __result = __instance.numberOfParticipants;
                return false;
            }

            var groupMatches = DataHandler.matches.matches
                .FindAll(x => x.tournamentId == __instance.id && x.groupId == participant.group)
                .Select(ToSimpleResult)
                .ToList();

            int groupTeamCount = __instance.participants.Count(x => x.group == participant.group);
            if (groupTeamCount <= 0)
            {
                groupTeamCount = __instance.numberOfParticipants / Math.Max(1, __instance.groups);
            }

            int groupPos = BracketByeBuilder.ComputeGroupMinGuaranteedPosition(teamId, groupTeamCount, groupMatches, __instance.CountRounds());
            int totalPos = groupPos * __instance.groups - __instance.groups + participant.group;
            __result = totalPos > 0 ? totalPos : __instance.numberOfParticipants;
            return false;
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.GetRoundOfPosition))]
        [HarmonyPrefix]
        public static bool GetRoundOfPosition_Prefix(TournamentStage __instance, int position, ref int __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (!ShouldUseBracketByes(__instance))
            {
                return true;
            }

            var matches = __instance.GetAllMatches().Select(ToSimpleResult).ToList();
            __result = BracketByeBuilder.ComputeRoundOfPosition(position, __instance.numberOfParticipants, matches, __instance.CountRounds());
            return false;
        }

        internal static Datetime SafeGetDatetimeForRound(TournamentStage stage, int round)
        {
            try
            {
                if (stage.daysOfWeekPlayed != null && stage.daysOfWeekPlayed.Count > 0 && stage.startDatetime != null)
                {
                    if (stage.daysOfWeekPlayed[0] == stage.startDatetime.GetDayOfWeek())
                    {
                        return stage.GetDatetimeForRound(round);
                    }
                }
            }
            catch
            {
                // Fall through to safe day offset
            }

            Datetime baseDt = stage.startDatetime != null ? stage.startDatetime.GetFutureDatetime(Math.Max(0, round - 1)) : DataHandler.datetime.Clone();
            baseDt.hour = stage.matchSessionSlot == 1 ? 10 : (stage.matchSessionSlot == 2 ? 13 : 16);
            return baseDt;
        }

        internal static void SendInitialMatchEmail(TournamentStage stage, List<Match> tournamentMatches, bool sendMail)
        {
            if (!sendMail || stage.GetParentTournament() == null || stage.GetParentTournament().template <= 3 || DataHandler.profile.team == 0)
            {
                return;
            }
            if (!stage.IsTeamInTournamentStage(DataHandler.profile.team))
            {
                return;
            }

            Team profileTeam = DataHandler.FindTeamById(DataHandler.profile.team);
            if (profileTeam == null)
            {
                return;
            }

            // Pick the profile team's earliest scheduled match (handles Round-1 byes!)
            Match firstMatch = tournamentMatches
                .Where(x => x.ContainsTeam(profileTeam.id))
                .OrderBy(x => x.round)
                .ThenBy(x => x.id)
                .FirstOrDefault();

            if (firstMatch != null && firstMatch.team1Id > 0 && firstMatch.team2Id > 0)
            {
                int opponentId = firstMatch.GetOpponentIdOf(profileTeam.id);
                if (opponentId <= 0)
                {
                    return;
                }
                EmailFunctions.PopulateAndSendMail(new Email
                {
                    type = EmailFunctions.EmailType.tournamentStageMatchupsSet,
                    senderName = stage.GetParentTournament().name,
                    senderAddress = stage.GetParentTournament().name,
                    senderDomainNumber = stage.GetParentTournament().template,
                    senderLogoType = Email.LogoType.tournament,
                    mustRespond = false,
                    tournamentId = stage.parentId,
                    tournamentStageId = stage.id,
                    matchId = firstMatch.id,
                    teamId = opponentId
                });
            }
        }

        internal static SimpleMatchResult ToSimpleResult(Match m)
        {
            bool finished = m.IsFinished();
            return new SimpleMatchResult
            {
                MatchId = m.id,
                Round = m.round,
                IndexInRound = m.id,
                Team1Id = m.team1Id,
                Team2Id = m.team2Id,
                WinnerId = finished ? m.GetWinner() : 0,
                IsFinished = finished,
                LowerBracket = m.lowerBracket
            };
        }

        /// <summary>
        /// Fixes vanilla TournamentStage.SeedParticipants ignoring previous-stage placements
        /// when parentTemplate &lt;= 5 (e.g. BLAST Premier = 5, European Pro League = 4).
        /// </summary>
        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.SeedParticipants))]
        [HarmonyPrefix]
        public static bool SeedParticipants_Prefix(TournamentStage __instance)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__instance == null || __instance.participants == null || __instance.stage <= 1)
            {
                return true;
            }

            Tournament parent = __instance.GetParentTournament();
            var prevStages = parent?.GetStages(__instance.stage - 1);

            __instance.participants.Sort((tp1, tp2) =>
            {
                int cmp = tp1.method.CompareTo(tp2.method);
                if (cmp != 0)
                {
                    return cmp;
                }

                if (tp1.method == TournamentParticipant.Method.tournament && prevStages != null && prevStages.Count > 0)
                {
                    TournamentStage s1 = prevStages.Count == 1
                        ? prevStages[0]
                        : prevStages.Find(x => x != null && x.IsTeamInTournamentStage(tp1.teamId));
                    TournamentStage s2 = prevStages.Count == 1
                        ? prevStages[0]
                        : prevStages.Find(x => x != null && x.IsTeamInTournamentStage(tp2.teamId));

                    if (s1 != null && s2 != null)
                    {
                        int pos1 = s1.GetPositionOfTeam(tp1.teamId, allowTemporaryPosition: false, limitToGroup: false);
                        int pos2 = s2.GetPositionOfTeam(tp2.teamId, allowTemporaryPosition: false, limitToGroup: false);
                        if (pos1 > 0 && pos2 > 0)
                        {
                            cmp = pos1.CompareTo(pos2);
                            if (cmp != 0)
                            {
                                return cmp;
                            }
                        }
                    }
                }

                Team t1 = DataHandler.FindTeamById(tp1.teamId);
                Team t2 = DataHandler.FindTeamById(tp2.teamId);
                int pts1 = t1 != null ? t1.GetTotalRankingPoints().totalPoints : 0;
                int pts2 = t2 != null ? t2.GetTotalRankingPoints().totalPoints : 0;
                return pts2.CompareTo(pts1);
            });

            for (int i = 0; i < __instance.participants.Count; i++)
            {
                __instance.participants[i].seed = i + 1;
            }

            Plugin.LogVerbose($"SeedParticipants_Prefix seeded stage {__instance.id} (template {__instance.parentTemplate}, stage {__instance.stage}) using previous-stage placements.");
            return false;
        }
    }
}
