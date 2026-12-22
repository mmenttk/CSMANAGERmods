using System;
using HarmonyLib;
using MR15Mode.Core;

namespace MR15Mode.Patches
{
    [HarmonyPatch]
    internal static class Mr15Patches
    {
        private static int RoundsPerHalf => Plugin.RoundsPerHalf?.Value ?? 15;
        private static int OtRoundsPerHalf => Plugin.OvertimeRoundsPerHalf?.Value ?? 3;
        private static int OtStartMoney => Plugin.OvertimeStartMoney?.Value ?? 10000;
        private static bool ClassicLossBonus => Plugin.ClassicLossBonusStart?.Value ?? false;

        [HarmonyPrefix]
        [HarmonyPatch(typeof(BaseMatchRound), nameof(BaseMatchRound.IsFirstRoundOfHalf))]
        private static bool IsFirstRoundOfHalf_Prefix(BaseMatchRound __instance, ref bool __result)
        {
            if (!Plugin.IsActive || __instance == null)
            {
                return true;
            }

            __result = MrFormatLogic.IsFirstRoundOfHalf(__instance.number, RoundsPerHalf, OtRoundsPerHalf);
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(BaseMatchRound), nameof(BaseMatchRound.IsLastRoundofHalf))]
        private static bool IsLastRoundofHalf_Prefix(BaseMatchRound __instance, ref bool __result)
        {
            if (!Plugin.IsActive || __instance == null)
            {
                return true;
            }

            __result = MrFormatLogic.IsLastRoundOfHalf(__instance.number, RoundsPerHalf, OtRoundsPerHalf);
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(BaseMatchRound), nameof(BaseMatchRound.GetHalfNumber))]
        private static bool GetHalfNumber_Prefix(BaseMatchRound __instance, ref int __result)
        {
            if (!Plugin.IsActive || __instance == null)
            {
                return true;
            }

            __result = MrFormatLogic.GetHalfNumber(__instance.number, RoundsPerHalf, OtRoundsPerHalf);
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(BaseMatchMap), nameof(BaseMatchMap.GetWinner))]
        private static bool GetWinner_Prefix(
            BaseMatchMap __instance,
            Match match,
            int team1RoundsToAdd,
            int team2RoundsToAdd,
            ref int __result)
        {
            if (!Plugin.IsActive || __instance == null || match == null)
            {
                return true;
            }

            int rph = RoundsPerHalf;
            int otr = OtRoundsPerHalf;
            int r1 = __instance.GetRoundsWonByTeam(match.team1Id) + team1RoundsToAdd;
            int r2 = __instance.GetRoundsWonByTeam(match.team2Id) + team2RoundsToAdd;

            int winner = MrFormatLogic.DetermineMapWinner(match.team1Id, match.team2Id, r1, r2, rph, otr);
            if (winner == 0 && match.processingCompleted && team1RoundsToAdd == 0 && team2RoundsToAdd == 0 && (rph != 12 || otr != 3))
            {
                // Keep pre-existing completed MR12 maps (e.g. 13-9) recognized as finished mid-save.
                winner = MrFormatLogic.DetermineMapWinner(match.team1Id, match.team2Id, r1, r2, 12, 3);
            }

            if (winner != 0 && team1RoundsToAdd == 0 && team2RoundsToAdd == 0)
            {
                Plugin.LogVerbose($"Map {__instance.mapId} (match {match.id}) finished {r1}-{r2} -> winner {winner}");
            }

            __result = winner;
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(BaseMatchMap), nameof(BaseMatchMap.ResetForHalf))]
        private static bool ResetForHalf_Prefix(BaseMatchMap __instance, BaseMatchRound activeRound)
        {
            if (!Plugin.IsActive || __instance == null || activeRound == null || __instance.team1 == null || __instance.team2 == null)
            {
                return true;
            }

            int reg = MrFormatLogic.GetRegulationRounds(RoundsPerHalf);
            bool isOvertime = activeRound.number > reg;
            int lossBonus = ClassicLossBonus ? 1400 : 1900;
            int startMoney = isOvertime ? OtStartMoney : 800;

            __instance.team1.lossBonus = lossBonus;
            __instance.team2.lossBonus = lossBonus;

            ResetTeamPlayers(__instance.team1, startMoney);
            ResetTeamPlayers(__instance.team2, startMoney);

            Plugin.LogVerbose($"ResetForHalf round {activeRound.number} (OT={isOvertime}, startMoney=${startMoney}, lossBonus=${lossBonus})");
            return false;
        }

        private static void ResetTeamPlayers(BaseMatchTeam team, int startMoney)
        {
            if (team?.players == null)
            {
                return;
            }

            foreach (BaseMatchPlayer player in team.players)
            {
                if (player == null)
                {
                    continue;
                }

                player.money = startMoney;
                player.primaryWeapon = null;
                player.secondaryWeapon = null;
                player.hasArmor = false;
                player.hasHelmet = false;
                player.hasDefuseKit = false;
                player.hasSmoke = false;
                player.hasIncendiary = false;
                player.flashes = 0;
                player.hasFrag = false;
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Match), nameof(Match.GetAttackingTeamIdForMap))]
        private static bool GetAttackingTeamIdForMap_Prefix(
            Match __instance,
            MapPick mapPick,
            int roundNumberToUse,
            ref int __result)
        {
            if (!Plugin.IsActive || __instance == null || mapPick == null || __instance.matchMaps == null)
            {
                return true;
            }

            BaseMatchMap map = __instance.matchMaps.Find(x => x.mapId == mapPick.mapId);
            if (map == null)
            {
                return true;
            }

            int rph = RoundsPerHalf;
            int otr = OtRoundsPerHalf;

            if (__instance.processingCompleted && (rph != 12 || otr != 3))
            {
                int r1 = map.GetRoundsWonByTeam(__instance.team1Id);
                int r2 = map.GetRoundsWonByTeam(__instance.team2Id);
                int maxWon = Math.Max(r1, r2);
                if (maxWon > 0 && maxWon < rph + 1)
                {
                    // Display pre-existing MR12 completed map timelines with round-13 side swap.
                    rph = 12;
                    otr = 3;
                }
            }

            int effectiveRound = roundNumberToUse == 0 ? (map.baseMatchRounds?.Count ?? 0) : roundNumberToUse;
            __result = MrFormatLogic.GetAttackingTeamId(
                __instance.team1Id,
                __instance.team2Id,
                mapPick.choiceBy,
                effectiveRound,
                rph,
                otr);
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(MiscFunctions), "GetScoreWeight")]
        private static bool GetScoreWeight_Prefix(BaseMatchMap matchMap, ref float __result)
        {
            if (!Plugin.IsActive || matchMap == null || matchMap.team1 == null || matchMap.team2 == null)
            {
                return true;
            }

            int r1 = matchMap.GetRoundsWonByTeam(matchMap.team1.id);
            int r2 = matchMap.GetRoundsWonByTeam(matchMap.team2.id);
            __result = MrFormatLogic.ComputeScoreWeight(r1, r2, RoundsPerHalf);
            return false;
        }
    }
}
