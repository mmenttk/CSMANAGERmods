using System.Collections.Generic;
using HarmonyLib;
using MatchEngineFixesAndBalance.Core;
using UnityEngine;

namespace MatchEngineFixesAndBalance.Patches
{
    /// <summary>
    /// Fixes the 3 vanilla 2D utility engine bugs (for both player and AI teams):
    /// 1. Inverted smoke/molly hoarding score (1 - num/10 -> num/10)
    /// 2. Offensive utility unspotted Catch-22 penalty blocking pre-flashes, pre-mollies, and default HEs
    /// 3. 0/0 NaN flash & 0/0.1 HE spotted-enemy targeting bugs
    /// </summary>
    [HarmonyPatch]
    public static class TwoDUtilityPatches
    {
        private static bool IsActive =>
            (Plugin.EnableMod == null || Plugin.EnableMod.Value) &&
            (Plugin.Fix2DUtilityUsage == null || Plugin.Fix2DUtilityUsage.Value);

        [HarmonyPatch(typeof(MatchEngineTeam), nameof(MatchEngineTeam.UpdateUtilityTimingScores))]
        [HarmonyPostfix]
        public static void UpdateUtilityTimingScores_FixHoarding_Postfix(MatchEngineTeam __instance)
        {
            ApplyProtectUtilityLeftFix(__instance);
        }

        [HarmonyPatch(typeof(MatchEngineTeam), "AddProtectiveUtilityDecisions")]
        [HarmonyPostfix]
        public static void AddProtectiveUtilityDecisions_FixHoarding_Postfix(MatchEngineTeam __instance)
        {
            ApplyProtectUtilityLeftFix(__instance);
        }

        private static void ApplyProtectUtilityLeftFix(MatchEngineTeam team)
        {
            if (!IsActive || team?.utilityDecisions == null)
            {
                return;
            }

            var alive = MatchEngineUtil.GetPlayersAlive(team.isAttacking);
            if (alive == null)
            {
                return;
            }

            float remaining = 0f;
            for (int i = 0; i < alive.Count; i++)
            {
                var p = alive[i];
                if (p == null) continue;
                if (p.hasSmoke) remaining += 1f;
                if (p.hasIncendiary) remaining += 1f;
            }

            float fixedScore = MatchBalanceLogic.Compute2DUtilityLeftTimingScore(remaining);
            for (int i = 0; i < team.utilityDecisions.Count; i++)
            {
                var d = team.utilityDecisions[i];
                if (d != null && d.intention == MatchEngineUtilityDecision.Intention.protect)
                {
                    d.timingScoreFromUtilityLeft = fixedScore;
                }
            }
        }

        [HarmonyPatch(typeof(MatchEnginePlayer), nameof(MatchEnginePlayer.GetUtilityThrowScore))]
        [HarmonyPostfix]
        public static void GetUtilityThrowScore_FixCatch22_Postfix(
            MatchEnginePlayer __instance,
            MatchEngineUtilityDecision utilityDecision,
            ref float __result)
        {
            if (!IsActive || __instance == null || utilityDecision == null)
            {
                return;
            }

            bool isOffensive =
                utilityDecision.intention == MatchEngineUtilityDecision.Intention.attackFlush ||
                utilityDecision.intention == MatchEngineUtilityDecision.Intention.attackHit ||
                utilityDecision.intention == MatchEngineUtilityDecision.Intention.attackFlash;

            if (!isOffensive)
            {
                return;
            }

            __result = MatchBalanceLogic.Compute2DOffensiveUtilityThrowScore(
                __result,
                utilityDecision.GetTimingScore(),
                __instance.utilityTimeBiasForRound,
                utilityDecision.alreadyThrownDivider,
                utilityDecision.throwersAssigned?.Count ?? 0,
                utilityDecision.playbookScore > 0f,
                isOffensive);
        }

        [HarmonyPatch(typeof(MatchEngineTeam), "AddHitUtilityDecisions")]
        [HarmonyPostfix]
        public static void AddHitUtilityDecisions_FixSpottedTarget_Postfix(MatchEngineTeam __instance)
        {
            if (!IsActive || __instance?.utilityDecisions == null)
            {
                return;
            }

            var spotted = __instance.GetEnemiesSpottedAlive();
            var friendlies = MatchEngineUtil.GetPlayersAlive(__instance.isAttacking);
            if (spotted == null || spotted.Count == 0 || friendlies == null)
            {
                return;
            }

            for (int i = 0; i < __instance.utilityDecisions.Count; i++)
            {
                var decision = __instance.utilityDecisions[i];
                if (decision == null ||
                    decision.playbookStep > 0 ||
                    decision.intention != MatchEngineUtilityDecision.Intention.attackHit ||
                    decision.tile?.parentZone == null)
                {
                    continue;
                }

                var zone = decision.tile.parentZone;
                MatchEngineStandardTile targetTile = null;

                for (int s = 0; s < spotted.Count; s++)
                {
                    var sp = spotted[s];
                    if (sp?.player == null || !sp.IsZoneKnown()) continue;
                    if (sp.player.GetCurrentZone(sp) != zone) continue;

                    var candidateTile = sp.player.GetCurrentTile();
                    if (candidateTile == null) continue;

                    bool friendlyTooClose = false;
                    for (int f = 0; f < friendlies.Count; f++)
                    {
                        var fr = friendlies[f];
                        if (fr == null) continue;
                        if (Vector2.Distance((Vector2Int)fr.GetCurrentTilePosition(), (Vector2Int)candidateTile.position) <= 4f)
                        {
                            friendlyTooClose = true;
                            break;
                        }
                    }

                    if (!friendlyTooClose)
                    {
                        targetTile = candidateTile;
                        break;
                    }
                }

                if (targetTile != null &&
                    MatchBalanceLogic.ShouldTargetSpottedEnemyTile(__instance.overviewPowerForRound, UnityEngine.Random.value))
                {
                    decision.tile = targetTile;
                }
            }
        }

        [HarmonyPatch(typeof(MatchEngineTeam), "AddFlashUtilityDecisions")]
        [HarmonyPostfix]
        public static void AddFlashUtilityDecisions_FixNanTarget_Postfix(MatchEngineTeam __instance)
        {
            if (!IsActive || __instance?.utilityDecisions == null || MatchEngineUtil.tileDictionary == null)
            {
                return;
            }

            var spotted = __instance.GetEnemiesSpottedAlive();
            var friendlies = MatchEngineUtil.GetPlayersAlive(__instance.isAttacking);
            if (spotted == null || spotted.Count == 0 || friendlies == null)
            {
                return;
            }

            for (int i = 0; i < __instance.utilityDecisions.Count; i++)
            {
                var decision = __instance.utilityDecisions[i];
                if (decision == null ||
                    decision.playbookStep > 0 ||
                    decision.intention != MatchEngineUtilityDecision.Intention.attackFlash ||
                    decision.tile?.parentZone == null)
                {
                    continue;
                }

                var zone = decision.tile.parentZone;
                MatchEngineStandardTile targetTile = null;

                for (int s = 0; s < spotted.Count; s++)
                {
                    var sp = spotted[s];
                    if (sp?.player == null || !sp.IsZoneKnown() || sp.player.zonesInViewPosition == null) continue;
                    if (!sp.player.zonesInViewPosition.TryGetValue(zone, out Vector3Int viewPos)) continue;

                    Vector2Int key = (Vector2Int)viewPos;
                    if (!MatchEngineUtil.tileDictionary.TryGetValue(key, out var candidateTile) || candidateTile == null)
                    {
                        continue;
                    }

                    // Avoid direct team-flashing friendlies already looking at the tile
                    bool friendlyInLos = false;
                    for (int f = 0; f < friendlies.Count; f++)
                    {
                        var fr = friendlies[f];
                        if (fr?.GetCurrentTile() != null &&
                            fr.GetCurrentTile().IsPositionVisible(candidateTile.position, considerSmokes: false))
                        {
                            friendlyInLos = true;
                            break;
                        }
                    }

                    if (!friendlyInLos)
                    {
                        targetTile = candidateTile;
                        break;
                    }
                }

                if (targetTile != null &&
                    MatchBalanceLogic.ShouldTargetSpottedEnemyTile(__instance.overviewPowerForRound, UnityEngine.Random.value))
                {
                    decision.tile = targetTile;
                }
            }
        }
    }
}
