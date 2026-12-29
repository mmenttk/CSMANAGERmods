using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MatchEngineFixesAndBalance.Core;
using UnityEngine;

namespace MatchEngineFixesAndBalance.Patches
{
    /// <summary>
    /// Implements confirmed CS Manager 1.12013 bugfixes (Bugs 1–10) from CS_MANAGER_1.12013_BUG_FIX_SPEC.md
    /// using resilient Prefix/Postfix patches with zero fragile IL transpilers.
    /// (Bug 12 is already correct in 1.12013; Bug 11 is handled in StabilityPatches.)
    /// </summary>
    [HarmonyPatch]
    public static class CoreBugfixPatches
    {
        private static readonly FieldInfo PlayersInCoverField =
            AccessTools.Field(typeof(SimulationManager), "playersInCover");

        private static readonly FieldInfo LanesOfPlayersField =
            AccessTools.Field(typeof(SimulationManager), "lanesOfPlayers");

        private static readonly FieldInfo StageField =
            AccessTools.Field(typeof(SimulationManager), "stage");

        private static readonly FieldInfo TargetSelectionField =
            AccessTools.Field(typeof(SimulationManager), "targetSelection");

        private static readonly FieldInfo TimeUntilNextShotField =
            AccessTools.Field(typeof(SimulationManager), "timeUntilNextShot");

        private const int PostPlantStageValue = 5;

        private static readonly Dictionary<int, (int flasherId, int mapId, int roundNum)> LastFlasherByVictimId =
            new Dictionary<int, (int, int, int)>();

        private static bool IsModActive => Plugin.EnableMod == null || Plugin.EnableMod.Value;

        internal static bool IsPrePlant()
        {
            if (StageField == null)
            {
                return true;
            }
            object stageVal = StageField.GetValue(null);
            return stageVal == null || Convert.ToInt32(stageVal) != PostPlantStageValue;
        }

        internal static float GetLaneDefendDifficulty(Map map, MatchEngineZone.Lane lane)
        {
            if (map == null)
            {
                return 5f;
            }
            switch (lane)
            {
                case MatchEngineZone.Lane.a:
                    return map.aLaneDefendDifficulty;
                case MatchEngineZone.Lane.b:
                    return map.bLaneDefendDifficulty;
                case MatchEngineZone.Lane.mid:
                    return map.midLaneDefendDifficulty;
                default:
                    return 5f;
            }
        }

        // ===== Bug 1 — CRITICAL (Quick Sim): 1v1 Gauntlet / Zero Trade-Fragging =====
        [HarmonyPatch(typeof(SimulationManager), "GetPlayersForFightRound")]
        [HarmonyPrefix]
        public static bool GetPlayersForFightRound_Prefix(
            int round,
            List<BaseMatchPlayer> players,
            ref List<BaseMatchPlayer> __result)
        {
            if (!IsModActive || (Plugin.FixQuickSimMultiManFights != null && !Plugin.FixQuickSimMultiManFights.Value))
            {
                return true;
            }
            if (players == null)
            {
                return true;
            }

            bool balanceSide = Plugin.BalanceQuickSimSideAdvantage == null || Plugin.BalanceQuickSimSideAdvantage.Value;
            int maxCount = round <= 1 ? 2 : (balanceSide ? 3 : players.Count);
            var res = new List<BaseMatchPlayer>(Math.Min(maxCount, players.Count));
            foreach (var p in players)
            {
                if (p != null && !p.IsDead() && res.Count < maxCount)
                {
                    res.Add(p);
                }
            }
            __result = res;
            return false;
        }

        // ===== Bug 2 — HIGH (Quick Sim): Cover Roll Immediately Overwritten with false =====
        [HarmonyPatch(typeof(SimulationManager), "DoIsPlayerInCover")]
        [HarmonyPrefix]
        public static bool DoIsPlayerInCover_Prefix(BaseMatchPlayer player, bool isEffectivelyAttacking)
        {
            if (!IsModActive || (Plugin.FixQuickSimCoverRoll != null && !Plugin.FixQuickSimCoverRoll.Value))
            {
                return true;
            }
            if (player?.currentSkills == null)
            {
                return true;
            }

            var dict = PlayersInCoverField?.GetValue(null) as Dictionary<BaseMatchPlayer, bool>;
            if (dict == null)
            {
                return true;
            }

            bool applySideBalance = Plugin.BalanceQuickSimSideAdvantage == null || Plugin.BalanceQuickSimSideAdvantage.Value;
            bool applyMapBalance = (Plugin.EnableQuickSimMapSideBalance == null || Plugin.EnableQuickSimMapSideBalance.Value) && IsPrePlant();
            float laneDiff = 5f;
            if (applyMapBalance && LanesOfPlayersField?.GetValue(null) is Dictionary<BaseMatchPlayer, MatchEngineZone.Lane> laneDict
                && laneDict.TryGetValue(player, out var lane))
            {
                laneDiff = GetLaneDefendDifficulty(SimulationManager.map, lane);
            }

            float chance = MatchBalanceLogic.ComputeQuickSimCoverChance(
                player.currentSkills.movement,
                player.currentSkills.overview,
                player.currentSkills.decisions,
                isEffectivelyAttacking,
                applySideBalance,
                laneDiff,
                applyMapBalance,
                isSniper: player.GetBestWeaponCarried()?.type == Weapon.Type.sniper);
            dict[player] = UnityEngine.Random.value <= chance;
            return false;
        }

        // ===== Bug 3 — MEDIUM (Quick Sim): Round Momentum Cleared Every Round =====
        [HarmonyPatch(typeof(SimulationManager), "SimulateNextStep")]
        [HarmonyPrefix]
        public static void SimulateNextStep_PreserveMomentum_Prefix(
            out Dictionary<BaseMatchPlayer, List<(float, float)>> __state)
        {
            __state = null;
            if (!IsModActive || (Plugin.FixQuickSimRoundMomentum != null && !Plugin.FixQuickSimRoundMomentum.Value))
            {
                return;
            }
            var map = MatchUtil.activeMatchMap;
            if (map == null || map.GetActiveBaseMatchRound().hasBegun)
            {
                return;
            }

            __state = new Dictionary<BaseMatchPlayer, List<(float, float)>>();
            SnapshotTeamMomentum(map.team1, __state);
            SnapshotTeamMomentum(map.team2, __state);
        }

        private static void SnapshotTeamMomentum(
            BaseMatchTeam team,
            Dictionary<BaseMatchPlayer, List<(float, float)>> state)
        {
            if (team?.players == null) return;
            foreach (var p in team.players)
            {
                if (p?.moodChangesFromRounds != null && p.moodChangesFromRounds.Count > 0)
                {
                    // Keep up to the 3 most recent rounds so momentum decays naturally without runaway streaks
                    int count = Math.Min(3, p.moodChangesFromRounds.Count);
                    state[p] = p.moodChangesFromRounds.GetRange(0, count);
                }
            }
        }

        [HarmonyPatch(typeof(SimulationManager), "SimulateNextStep")]
        [HarmonyPostfix]
        public static void SimulateNextStep_PreserveMomentum_Postfix(
            Dictionary<BaseMatchPlayer, List<(float, float)>> __state)
        {
            if (__state == null || __state.Count == 0)
            {
                return;
            }
            foreach (var kv in __state)
            {
                var p = kv.Key;
                if (p?.moodChangesFromRounds != null && p.moodChangesFromRounds.Count == 0)
                {
                    p.moodChangesFromRounds.AddRange(kv.Value);
                }
            }
        }

        // ===== Bug 4 — MEDIUM (Quick Sim): Unused Utility in DoFight / DoShootingChance =====
        [HarmonyPatch(typeof(SimulationManager), "DoShootingChance")]
        [HarmonyPrefix]
        public static void DoShootingChance_WireUtility_Prefix(
            BaseMatchPlayer player,
            List<BaseMatchPlayer> attackersInRound,
            List<BaseMatchPlayer> defendersInRound,
            MatchEngineZone.Lane lane,
            ref float attackUtilityScore,
            ref float defenseUtilityScore)
        {
            if (!IsModActive)
            {
                return;
            }

            bool wireUtil = Plugin.FixQuickSimUtilityInFights == null || Plugin.FixQuickSimUtilityInFights.Value;
            if (wireUtil)
            {
                if (attackUtilityScore == 0f && attackersInRound != null)
                {
                    attackUtilityScore = ComputeCarriedUtilityScore(attackersInRound);
                }
                if (defenseUtilityScore == 0f && defendersInRound != null)
                {
                    defenseUtilityScore = ComputeCarriedUtilityScore(defendersInRound);
                }
            }

            bool applySideBalance = Plugin.BalanceQuickSimSideAdvantage == null || Plugin.BalanceQuickSimSideAdvantage.Value;
            bool applyMapBalance = Plugin.EnableQuickSimMapSideBalance == null || Plugin.EnableQuickSimMapSideBalance.Value;
            if (applySideBalance || applyMapBalance)
            {
                bool isPrePlant = IsPrePlant();
                float laneDiff = GetLaneDefendDifficulty(SimulationManager.map, lane);
                var (defHold, atkHold) = MatchBalanceLogic.ComputeQuickSimHoldUtilityAdjustments(
                    isPrePlant, applySideBalance, laneDiff, applyMapBalance);
                defenseUtilityScore = Mathf.Clamp(defenseUtilityScore + defHold, 0f, 12f);
                attackUtilityScore = Mathf.Clamp(attackUtilityScore + atkHold, 0f, 10f);
            }

            // Re-bolting AWPers unpeek behind cover instead of eating 10 free bullets during their 1.18s bolt cycle
            if (applySideBalance && player != null
                && TargetSelectionField?.GetValue(null) is Dictionary<BaseMatchPlayer, BaseMatchPlayer> targets
                && targets.TryGetValue(player, out var target)
                && target != null
                && !target.IsDead()
                && target.GetBestWeaponCarried()?.type == Weapon.Type.sniper
                && TimeUntilNextShotField?.GetValue(null) is Dictionary<BaseMatchPlayer, float> shotTimers
                && shotTimers.TryGetValue(target, out float cd)
                && cd > 0.35f)
            {
                if (PlayersInCoverField?.GetValue(null) is Dictionary<BaseMatchPlayer, bool> coverDict)
                {
                    coverDict[target] = true;
                }

                if (attackersInRound != null && attackersInRound.Contains(player))
                {
                    defenseUtilityScore = Mathf.Clamp(defenseUtilityScore + 1.6f, 0f, 12f);
                }
                else
                {
                    attackUtilityScore = Mathf.Clamp(attackUtilityScore + 1.6f, 0f, 10f);
                }
            }
        }

        private static float ComputeCarriedUtilityScore(List<BaseMatchPlayer> players)
        {
            float rawSum = 0f;
            int aliveCount = 0;
            foreach (var p in players)
            {
                if (p == null || p.IsDead() || p.currentSkills == null) continue;
                aliveCount++;
                float nades = p.flashes * 0.45f
                    + (p.hasSmoke ? 0.55f : 0f)
                    + (p.hasIncendiary ? 0.45f : 0f)
                    + (p.hasFrag ? 0.35f : 0f);
                if (nades > 0f)
                {
                    rawSum += nades * Mathf.Clamp(p.currentSkills.utility / 20f, 0.25f, 1.0f);
                }
            }

            bool normalize = Plugin.BalanceQuickSimSideAdvantage == null || Plugin.BalanceQuickSimSideAdvantage.Value;
            return normalize
                ? MatchBalanceLogic.ComputeNormalizedUtilityScore(rawSum, aliveCount)
                : Mathf.Clamp(rawSum, 0f, 6f);
        }

        // ===== Bug 6 (Tracker) — Record last flash thrower per blinded enemy in 2D matches =====
        [HarmonyPatch(typeof(MatchEngineManager), "HandleFlashUtility")]
        [HarmonyPostfix]
        public static void HandleFlashUtility_TrackFlasher_Postfix(
            MatchEngineUtilityObject utilityObject,
            bool hitTileMap)
        {
            if (!IsModActive || (Plugin.FixFlashAssists != null && !Plugin.FixFlashAssists.Value))
            {
                return;
            }
            if (!hitTileMap || utilityObject?.connection?.thrower == null || MatchUtil.activeMatchMap == null)
            {
                return;
            }

            var thrower = utilityObject.connection.thrower;
            int mapId = MatchUtil.activeMatchMap.mapId;
            int roundNum = MatchUtil.activeMatchMap.GetActiveBaseMatchRound()?.number ?? 0;

            var enemies = MatchEngineUtil.GetPlayersAlive(attackingTeamPlayers: !thrower.isAttacking);
            if (enemies == null)
            {
                return;
            }

            foreach (var enemy in enemies)
            {
                if (enemy != null && enemy.flashedScore > 0f)
                {
                    LastFlasherByVictimId[enemy.id] = (thrower.id, mapId, roundNum);
                }
            }
        }

        // ===== Bug 5 (Sniper Kills) & Bug 6 (Flash Assists) on kill inside CreateRoundPlayerStat =====
        [HarmonyPatch(typeof(MatchUtil), nameof(MatchUtil.CreateRoundPlayerStat))]
        [HarmonyPostfix]
        public static void CreateRoundPlayerStat_SniperAndFlash_Postfix(
            BaseMatchPlayer shooter,
            BaseMatchPlayer target,
            BaseMatchPlayer.BulletHit bulletHit)
        {
            if (!IsModActive || target == null || !target.IsDead() || shooter == null)
            {
                return;
            }
            var map = MatchUtil.activeMatchMap;
            if (map?.playerStats == null)
            {
                return;
            }

            // Bug 5 — Sniper Kills: check shooter's weapon instead of victim's weapon
            if (Plugin.FixSniperKills == null || Plugin.FixSniperKills.Value)
            {
                if (bulletHit != BaseMatchPlayer.BulletHit.miss)
                {
                    var shooterWeapon = shooter.GetBestWeaponCarried();
                    var targetWeapon = target.GetBestWeaponCarried();
                    bool vanillaAlreadyRecorded = targetWeapon != null && targetWeapon.type == Weapon.Type.sniper;
                    if (!vanillaAlreadyRecorded && shooterWeapon != null && shooterWeapon.type == Weapon.Type.sniper)
                    {
                        var shooterStat = map.playerStats.Find(x => x != null && x.GetPlayerId() == shooter.id);
                        shooterStat?.AddKillToMatrix(target.id, MapPlayerStatMatrixKills.MatrixKillType.sniperKill);
                    }
                }
            }

            // Bug 6 — Flash Assists: credit flasher if victim was blinded during this map/round
            if (Plugin.FixFlashAssists == null || Plugin.FixFlashAssists.Value)
            {
                if (target is MatchEnginePlayer mep && mep.flashedScore > 0f &&
                    LastFlasherByVictimId.TryGetValue(target.id, out var info))
                {
                    int roundNum = map.GetActiveBaseMatchRound()?.number ?? 0;
                    if (info.mapId == map.mapId && info.roundNum == roundNum &&
                        info.flasherId > 0 && info.flasherId != shooter.id)
                    {
                        var flasherStat = map.playerStats.Find(x => x != null && x.GetPlayerId() == info.flasherId);
                        if (flasherStat != null)
                        {
                            flasherStat.EnsureCorrectSize();
                            flasherStat.data[MapPlayerStat.flashAssists]++;
                        }
                    }
                    LastFlasherByVictimId.Remove(target.id);
                }
            }
        }

        // ===== Bug 7 — HIGH (Dead Stat): PlayerSkills.composure Never Used in Matches =====
        [HarmonyPatch(typeof(BaseMatchPlayer), nameof(BaseMatchPlayer.GetTotalMood))]
        [HarmonyPostfix]
        public static void GetTotalMood_ComposureFloor_Postfix(BaseMatchPlayer __instance, ref float __result)
        {
            if (!IsModActive || (Plugin.FixComposureStat != null && !Plugin.FixComposureStat.Value))
            {
                return;
            }
            if (__instance?.skills == null)
            {
                return;
            }

            float floor = MatchBalanceLogic.ComputeComposureMoodFloor(__instance.skills.composure);
            if (__result < floor)
            {
                __result = floor;
            }
        }

        // ===== Bug 8 — MEDIUM (Progression): Skill Growth Clamped at 20.5f Instead of 20.0f =====
        [HarmonyPatch(typeof(PlayerSkills), nameof(PlayerSkills.ChangeSkill))]
        [HarmonyPostfix]
        public static void ChangeSkill_Clamp20_Postfix(PlayerSkills __instance, int skillId)
        {
            if (!IsModActive || (Plugin.FixSkillCap20 != null && !Plugin.FixSkillCap20.Value))
            {
                return;
            }
            if (__instance == null)
            {
                return;
            }

            if (__instance.GetSkillById(skillId) > 20f)
            {
                __instance.SetSkillById(skillId, 20);
            }
        }

        // ===== Bug 9 — HIGH (2D Engine Fairness): AI Hijacks User-Called Timeouts =====
        [HarmonyPatch(typeof(MatchEngineManager), nameof(MatchEngineManager.HandleAITimeoutChanges))]
        [HarmonyPrefix]
        public static bool HandleAITimeoutChanges_Prefix(int ___timeOutBy)
        {
            if (!IsModActive || (Plugin.FixAITimeoutHijack != null && !Plugin.FixAITimeoutHijack.Value))
            {
                return true;
            }
            return DataHandler.profile == null || ___timeOutBy != DataHandler.profile.team;
        }

        // ===== Bug 10 — MEDIUM (2D Engine): LOS Shooting Hesitation on Residual Recoil =====
        [HarmonyPatch(typeof(MatchEngineUtil), nameof(MatchEngineUtil.GetShootingScore))]
        [HarmonyPostfix]
        public static void GetShootingScore_FixHesitation_Postfix(float recoilFactorShooting, ref float __result)
        {
            if (!IsModActive || (Plugin.Fix2DShootingHesitation != null && !Plugin.Fix2DShootingHesitation.Value))
            {
                return;
            }
            if (recoilFactorShooting < 0.25f && __result < 1.0f)
            {
                __result = 1.0f;
            }
        }

        // ===== Bug 11 — News / H2H: DataHandler.FindRecentMatches Sorts Oldest-First =====
        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.FindRecentMatches))]
        [HarmonyPrefix]
        public static bool FindRecentMatches_SortDescending_Prefix(
            int team1Id, int team2Id, int maxMatches, ref List<Match> __result)
        {
            if (!IsModActive || (Plugin.FixRecentMatchesSort != null && !Plugin.FixRecentMatchesSort.Value))
            {
                return true;
            }

            if (DataHandler.matches?.matches == null)
            {
                __result = new List<Match>();
                return false;
            }

            List<Match> list;
            if (team1Id != 0 && team2Id != 0)
            {
                list = DataHandler.matches.matches.FindAll(
                    x => x != null && x.IsFinished() && x.ContainsTeam(team1Id) && x.ContainsTeam(team2Id));
            }
            else if (team1Id != 0)
            {
                list = DataHandler.matches.matches.FindAll(
                    x => x != null && x.IsFinished() && x.ContainsTeam(team1Id));
            }
            else if (team2Id != 0)
            {
                list = DataHandler.matches.matches.FindAll(
                    x => x != null && x.IsFinished() && x.ContainsTeam(team2Id));
            }
            else
            {
                list = DataHandler.matches.matches.FindAll(
                    x => x != null && x.IsFinished());
            }

            list.Sort((m1, m2) =>
            {
                Datetime dt1 = m1?.datetime;
                Datetime dt2 = m2?.datetime;
                return MatchBalanceLogic.CompareRecentMatchDesc(
                    dt1?.year ?? 0, dt1?.month ?? 0, dt1?.day ?? 0, dt1?.hour ?? 0, m1?.id ?? 0,
                    dt2?.year ?? 0, dt2?.month ?? 0, dt2?.day ?? 0, dt2?.hour ?? 0, m2?.id ?? 0);
            });

            if (maxMatches <= 0)
            {
                list.Clear();
            }
            else if (list.Count > maxMatches)
            {
                list.RemoveRange(maxMatches, list.Count - maxMatches);
            }

            __result = list;
            return false;
        }

        // ===== Bug 12 — Career Stats: PlayerCareerStat.IsEligible(top30) Excludes Top 30 & Includes Top 50 =====
        [HarmonyPatch(typeof(PlayerCareerStat), nameof(PlayerCareerStat.IsEligible))]
        [HarmonyPrefix]
        public static bool IsEligible_FixTop30_Prefix(
            PlayerCareerStat __instance, Profile.StatTopSort statTopSortToUse, ref bool __result)
        {
            if (!IsModActive || (Plugin.FixTop30StatFilter != null && !Plugin.FixTop30StatFilter.Value) || __instance == null)
            {
                return true;
            }

            __result = MatchBalanceLogic.IsCareerStatEligible((int)statTopSortToUse, (int)__instance.opponentRank);
            return false;
        }
    }
}
