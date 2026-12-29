using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MatchEngineFixesAndBalance.Core;
using UnityEngine;

namespace MatchEngineFixesAndBalance.Patches
{
    /// <summary>
    /// Balances Quick Sim 5-man T executes against CT holds:
    /// - Fast-rotates a CT anchor from mid / opposite site when T commits 3+ players onto a site.
    /// - Fixes post-plant empty-site defuse odds (replacing vanilla's Pow(1f, ...) bug).
    /// - Prevents free bomb plants while defending CTs outnumber attackers on the executed site.
    /// </summary>
    [HarmonyPatch]
    public static class QuickSimBalancePatches
    {
        private static readonly FieldInfo StageField =
            AccessTools.Field(typeof(SimulationManager), "stage");

        private static readonly FieldInfo AttackCommitsField =
            AccessTools.Field(typeof(SimulationManager), "attackCommits");

        private static readonly FieldInfo DefenseCommitsField =
            AccessTools.Field(typeof(SimulationManager), "defenseCommits");

        private static readonly FieldInfo BombPlantedLaneField =
            AccessTools.Field(typeof(SimulationManager), "bombPlantedLane");

        private static readonly FieldInfo PostPlantFightsField =
            AccessTools.Field(typeof(SimulationManager), "postPlantFights");

        private static readonly FieldInfo AttackLaneDistributionField =
            AccessTools.Field(typeof(SimulationManager), "attackLaneDistribution");

        private static readonly FieldInfo DefenseLaneDistributionField =
            AccessTools.Field(typeof(SimulationManager), "defenseLaneDistribution");

        private static readonly FieldInfo LanesOfPlayersField =
            AccessTools.Field(typeof(SimulationManager), "lanesOfPlayers");

        private static readonly FieldInfo TimeUntilNextShotField =
            AccessTools.Field(typeof(SimulationManager), "timeUntilNextShot");

        private const int LateStageValue = 4;
        private const int PostPlantStageValue = 5;

        private static bool IsActive =>
            (Plugin.EnableMod == null || Plugin.EnableMod.Value)
            && (Plugin.BalanceQuickSimSideAdvantage == null || Plugin.BalanceQuickSimSideAdvantage.Value);

        /// <summary>
        /// Clears excessive AWP bolt carryover when entering Fight Round 2 (vanilla only clears timeUntilNextShot on round 1).
        /// Runs once per fight round transition, never inside the 48-tick loop.
        /// </summary>
        [HarmonyPatch(typeof(SimulationManager), "GetPlayersForFightRound")]
        [HarmonyPostfix]
        public static void GetPlayersForFightRound_ResetBoltCarryover_Postfix(int round, List<BaseMatchPlayer> __result)
        {
            if (!IsActive || round < 2 || __result == null)
            {
                return;
            }
            if (!(TimeUntilNextShotField?.GetValue(null) is Dictionary<BaseMatchPlayer, float> shotTimers))
            {
                return;
            }

            foreach (var p in __result)
            {
                if (p != null && shotTimers.TryGetValue(p, out float cd) && cd > 0.35f)
                {
                    shotTimers[p] = MatchBalanceLogic.CapFightRound2ShotCooldown(cd);
                }
            }
        }

        [HarmonyPatch(typeof(SimulationManager), "SetDefenseLaneDistribution")]
        [HarmonyPostfix]
        public static void SetDefenseLaneDistribution_FastRotate_Postfix()
        {
            if (!IsActive || MatchUtil.activeMatchMap == null)
            {
                return;
            }
            if (AttackCommitsField == null || StageField == null || AttackLaneDistributionField == null
                || DefenseLaneDistributionField == null || LanesOfPlayersField == null)
            {
                return;
            }

            bool attackCommits = Convert.ToBoolean(AttackCommitsField.GetValue(null));
            int stageVal = Convert.ToInt32(StageField.GetValue(null));
            if (!attackCommits || stageVal == PostPlantStageValue)
            {
                return;
            }

            var atkDist = AttackLaneDistributionField.GetValue(null) as Dictionary<MatchEngineZone.Lane, List<BaseMatchPlayer>>;
            var defDist = DefenseLaneDistributionField.GetValue(null) as Dictionary<MatchEngineZone.Lane, List<BaseMatchPlayer>>;
            var lanesMap = LanesOfPlayersField.GetValue(null) as Dictionary<BaseMatchPlayer, MatchEngineZone.Lane>;
            if (atkDist == null || defDist == null || lanesMap == null)
            {
                return;
            }

            if (!atkDist.TryGetValue(MatchEngineZone.Lane.a, out var atkA)
                || !atkDist.TryGetValue(MatchEngineZone.Lane.b, out var atkB))
            {
                return;
            }

            MatchEngineZone.Lane targetLane = atkA.Count >= atkB.Count
                ? MatchEngineZone.Lane.a
                : MatchEngineZone.Lane.b;
            int atkOnTarget = targetLane == MatchEngineZone.Lane.a ? atkA.Count : atkB.Count;
            if (atkOnTarget < 3)
            {
                return;
            }

            if (!defDist.TryGetValue(targetLane, out var defTarget) || defTarget.Count >= 2)
            {
                return;
            }

            BaseMatchTeam defendingTeam = MatchUtil.activeMatchMap.team1.isAttacking
                ? MatchUtil.activeMatchMap.team2
                : MatchUtil.activeMatchMap.team1;
            if (defendingTeam == null)
            {
                return;
            }

            float rotateChance = defTarget.Count == 0
                ? 0.70f
                : Mathf.Clamp01(0.35f + 0.25f * defendingTeam.overviewPowerForRound);
            if ((Plugin.EnableIglTacticalImpact == null || Plugin.EnableIglTacticalImpact.Value)
                && defendingTeam.players != null
                && defendingTeam.players.Count > 0
                && defendingTeam.GetEffectiveIgl()?.currentSkills != null
                && defendingTeam.GetActiveGeneralTactic() != null)
            {
                rotateChance = Mathf.Clamp(
                    rotateChance + MatchBalanceLogic.ComputeIglFastRotateBonus(defendingTeam.GetDecisionPower()),
                    0.15f,
                    0.92f);
            }
            if (UnityEngine.Random.value > rotateChance)
            {
                return;
            }

            BaseMatchPlayer rotator = null;
            List<BaseMatchPlayer> sourceList = null;

            if (defDist.TryGetValue(MatchEngineZone.Lane.mid, out var midDef) && midDef.Count > 0)
            {
                rotator = midDef.Find(p => p != null && !p.IsDead());
                if (rotator != null)
                {
                    sourceList = midDef;
                }
            }

            if (rotator == null)
            {
                MatchEngineZone.Lane otherSite = targetLane == MatchEngineZone.Lane.a
                    ? MatchEngineZone.Lane.b
                    : MatchEngineZone.Lane.a;
                if (defDist.TryGetValue(otherSite, out var otherDef) && otherDef.Count >= 2)
                {
                    rotator = otherDef.Find(p => p != null && !p.IsDead());
                    if (rotator != null)
                    {
                        sourceList = otherDef;
                    }
                }
            }

            if (rotator != null && sourceList != null)
            {
                sourceList.Remove(rotator);
                defTarget.Add(rotator);
                lanesMap[rotator] = targetLane;
            }
        }

        [HarmonyPatch(typeof(SimulationManager), "CheckForRoundOverAndPostPlantInitiation")]
        [HarmonyPrefix]
        public static bool CheckForRoundOverAndPostPlantInitiation_Prefix()
        {
            if (!IsActive || MatchUtil.activeMatchMap == null)
            {
                return true;
            }
            if (StageField == null || AttackCommitsField == null || AttackLaneDistributionField == null
                || DefenseLaneDistributionField == null)
            {
                return true;
            }

            var activeRound = MatchUtil.activeMatchMap.GetActiveBaseMatchRound();
            var atkTeam = MatchUtil.activeMatchMap.team1.isAttacking
                ? MatchUtil.activeMatchMap.team1
                : MatchUtil.activeMatchMap.team2;
            var defTeam = !MatchUtil.activeMatchMap.team1.isAttacking
                ? MatchUtil.activeMatchMap.team1
                : MatchUtil.activeMatchMap.team2;
            if (activeRound == null || atkTeam == null || defTeam == null)
            {
                return true;
            }

            var atkAlive = atkTeam.GetPlayersAlive();
            var defAlive = defTeam.GetPlayersAlive();
            int stageVal = Convert.ToInt32(StageField.GetValue(null));

            // Case A0: Post-plant where CTs elected to SAVE (!defenseCommits) and >=1 T alive -> bomb ALWAYS explodes
            // (fixes vanilla ghost-defuse-while-saving bug that caused 2.06x Defuse:Explode ratio).
            if (stageVal == PostPlantStageValue && atkAlive.Count > 0)
            {
                bool defenseCommits = DefenseCommitsField == null || Convert.ToBoolean(DefenseCommitsField.GetValue(null));
                if (!defenseCommits)
                {
                    MatchEngineZone.Lane plantedLane = BombPlantedLaneField != null
                        ? (MatchEngineZone.Lane)BombPlantedLaneField.GetValue(null)
                        : MatchEngineZone.Lane.a;

                    activeRound.bombPlanted = true;
                    activeRound.bombTimeLeft = -1f;
                    MatchUtil.CreateEvent(
                        MatchEvent.MatchEventType.bombExplode,
                        isAttacking: false, null, null, null,
                        BaseMatchPlayer.BulletHit.miss,
                        MatchEngineUtilityConnection.UtilityType.none,
                        plantedLane);

                    MatchUtil.activeMatchMap.EndRound();
                    activeRound.roundEndTimeLeft = 0f;
                    MatchUtil.activeMatchMap.ClearCachedActiveRound();
                    return false;
                }
            }

            // Case A: Post-plant with all Ts dead and >=1 CT alive -> realistic defuse odds (fixes vanilla Pow(1f, ...) bug)
            if (stageVal == PostPlantStageValue && atkAlive.Count == 0 && defAlive.Count > 0)
            {
                bool hasKit = defAlive.Exists(x => x != null && x.hasDefuseKit);
                int ppFights = PostPlantFightsField != null ? Convert.ToInt32(PostPlantFightsField.GetValue(null)) : 0;
                MatchEngineZone.Lane plantedLane = BombPlantedLaneField != null
                    ? (MatchEngineZone.Lane)BombPlantedLaneField.GetValue(null)
                    : MatchEngineZone.Lane.a;

                float defuseChance = MatchBalanceLogic.ComputePostPlantEmptySiteDefuseChance(hasKit, ppFights);
                if (UnityEngine.Random.value <= defuseChance)
                {
                    activeRound.bombTimeLeft = 10f;
                    activeRound.bombDefused = true;
                    MatchUtil.CreateEvent(
                        MatchEvent.MatchEventType.bombDefuse,
                        isAttacking: false, null, null, null,
                        BaseMatchPlayer.BulletHit.miss,
                        MatchEngineUtilityConnection.UtilityType.none,
                        plantedLane);
                }
                else
                {
                    activeRound.bombPlanted = true;
                    activeRound.bombTimeLeft = -1f;
                    MatchUtil.CreateEvent(
                        MatchEvent.MatchEventType.bombExplode,
                        isAttacking: false, null, null, null,
                        BaseMatchPlayer.BulletHit.miss,
                        MatchEngineUtilityConnection.UtilityType.none,
                        plantedLane);
                }

                MatchUtil.activeMatchMap.EndRound();
                activeRound.roundEndTimeLeft = 0f;
                MatchUtil.activeMatchMap.ClearCachedActiveRound();
                return false;
            }

            // Case B: Pre-plant execute while CTs still outnumber Ts on the executed site -> no free plant
            bool attackCommits = Convert.ToBoolean(AttackCommitsField.GetValue(null));
            if (stageVal != PostPlantStageValue && atkAlive.Count > 0 && defAlive.Count > 0 && attackCommits)
            {
                var atkDist = AttackLaneDistributionField.GetValue(null) as Dictionary<MatchEngineZone.Lane, List<BaseMatchPlayer>>;
                var defDist = DefenseLaneDistributionField.GetValue(null) as Dictionary<MatchEngineZone.Lane, List<BaseMatchPlayer>>;
                if (atkDist == null || defDist == null
                    || !atkDist.TryGetValue(MatchEngineZone.Lane.a, out var atkA)
                    || !atkDist.TryGetValue(MatchEngineZone.Lane.b, out var atkB))
                {
                    return true;
                }

                MatchEngineZone.Lane site = atkA.Count > atkB.Count
                    ? MatchEngineZone.Lane.a
                    : MatchEngineZone.Lane.b;
                var atkSiteList = site == MatchEngineZone.Lane.a ? atkA : atkB;
                int atkOnSite = atkSiteList.FindAll(p => p != null && !p.IsDead()).Count;
                int defOnSite = defDist.TryGetValue(site, out var defSiteList)
                    ? defSiteList.FindAll(p => p != null && !p.IsDead()).Count
                    : 0;

                if (defOnSite >= atkOnSite + 2)
                {
                    if (stageVal < LateStageValue)
                    {
                        StageField.SetValue(null, Enum.ToObject(StageField.FieldType, stageVal + 1));
                        return false;
                    }

                    // Late stage contested execute: only allow plant 50% of the time; otherwise time expires
                    if (UnityEngine.Random.value > 0.50f)
                    {
                        activeRound.timeLeft = -1;
                        MatchUtil.activeMatchMap.EndRound();
                        activeRound.roundEndTimeLeft = 0f;
                        MatchUtil.activeMatchMap.ClearCachedActiveRound();
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
