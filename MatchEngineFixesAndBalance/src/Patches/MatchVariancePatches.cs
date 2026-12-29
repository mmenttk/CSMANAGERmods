using System.Collections.Generic;
using HarmonyLib;
using MatchEngineFixesAndBalance.Core;
using UnityEngine;

namespace MatchEngineFixesAndBalance.Patches
{
    /// <summary>
    /// Realistic Match Variance / Anti-Snowball patches:
    /// - Dampens UpdateCurrentSkills mood/cohesion/mapComfort/burnout cliffs and centers consistency around 1.0
    /// - Optionally removes the silent -10% non-mental skill nerf on IGLs
    /// - Dampens GetMoodFromRounds by 0.20x in Quick Sim only so 2D mood drops visibly and AI timeouts (< 70 avg mood) trigger naturally
    /// - Compresses CheckIfBulletHits skill multiplier from [0.78, 1.15] to [0.90, 1.06], adds Quick Sim close-quarters eco distance scaling, and adds symmetric per-round execution variance
    /// </summary>
    [HarmonyPatch]
    public static class MatchVariancePatches
    {
        private static bool IsModActive => Plugin.EnableMod == null || Plugin.EnableMod.Value;
        private static bool IsIglImpactActive => IsModActive && (Plugin.EnableIglTacticalImpact == null || Plugin.EnableIglTacticalImpact.Value);

        private static int _cachedRoundMapId;
        private static int _cachedRoundNumber;
        private static int _cachedRoundSeed;
        private static float _cachedAtkRoundFactor = 1f;
        private static float _cachedDefRoundFactor = 1f;

        private static int _cachedIglMapId;
        private static int _cachedIglRoundNumber;
        private static int _cachedIglRoundSeed;
        private static float _cachedAtkIglFactor = 1f;
        private static float _cachedDefIglFactor = 1f;

        private static bool CanSafelyGetDecisionPower(BaseMatchTeam team) =>
            team != null
            && team.players != null
            && team.players.Count > 0
            && team.GetEffectiveIgl()?.currentSkills != null
            && team.GetActiveGeneralTactic() != null;

        private static float ComputeTeamIglExecutionMultiplier(BaseMatchTeam team)
        {
            if (team == null || team.players == null || team.players.Count == 0)
            {
                return 1f;
            }

            BaseMatchPlayer igl = team.GetEffectiveIgl();
            var iglSkills = igl?.currentSkills ?? igl?.skills;
            if (igl == null || iglSkills == null)
            {
                return 1f;
            }

            GeneralTactic tactic = team.GetActiveGeneralTactic();
            BaseMatchPlayer sec = tactic != null && tactic.secondIglId > 0 && tactic.secondIglId != igl.id
                ? team.players.Find(x => x != null && x.id == tactic.secondIglId)
                : null;
            var secSkills = sec?.currentSkills ?? sec?.skills;
            bool hasSec = secSkills != null;

            float callingRating = MatchBalanceLogic.ComputeIglCallingRating(
                iglSkills.leadership,
                iglSkills.overview,
                iglSkills.decisions,
                hasSec ? secSkills.leadership : 0f,
                hasSec ? secSkills.overview : 0f,
                hasSec ? secSkills.decisions : 0f,
                hasSec);

            float decisionPower = CanSafelyGetDecisionPower(team) ? team.GetDecisionPower() : 0.42f;
            return MatchBalanceLogic.ComputeIglExecutionMultiplier(callingRating, decisionPower);
        }

        private static float GetIglExecutionMultiplier(bool isAttacking)
        {
            var map = MatchUtil.activeMatchMap;
            var round = map?.GetActiveBaseMatchRound();
            if (map == null || round == null || map.team1 == null || map.team2 == null)
            {
                return 1f;
            }

            if (map.mapId != _cachedIglMapId || round.number != _cachedIglRoundNumber || round.seed != _cachedIglRoundSeed)
            {
                _cachedIglMapId = map.mapId;
                _cachedIglRoundNumber = round.number;
                _cachedIglRoundSeed = round.seed;
                BaseMatchTeam atkTeam = map.team1.isAttacking ? map.team1 : map.team2;
                BaseMatchTeam defTeam = map.team1.isAttacking ? map.team2 : map.team1;
                _cachedAtkIglFactor = ComputeTeamIglExecutionMultiplier(atkTeam);
                _cachedDefIglFactor = ComputeTeamIglExecutionMultiplier(defTeam);
            }

            return isAttacking ? _cachedAtkIglFactor : _cachedDefIglFactor;
        }

        [HarmonyPatch(typeof(BaseMatchTeam), nameof(BaseMatchTeam.SetOverviewPowerForRound))]
        [HarmonyPostfix]
        public static void SetOverviewPowerForRound_Postfix(BaseMatchTeam __instance)
        {
            if (!IsIglImpactActive || !CanSafelyGetDecisionPower(__instance))
            {
                return;
            }
            __instance.overviewPowerForRound = MatchBalanceLogic.ComputeEnhancedOverviewPower(
                __instance.overviewPowerForRound,
                __instance.GetDecisionPower());
        }

        private static float GetQuickSimRoundExecutionFactor(bool isAttacking)
        {
            if (MatchEngineUtil.matchEngineMap != null)
            {
                return 1f;
            }
            if (Plugin.EnableAntiSnowballVariance != null && !Plugin.EnableAntiSnowballVariance.Value)
            {
                return 1f;
            }

            var map = MatchUtil.activeMatchMap;
            var round = map?.GetActiveBaseMatchRound();
            if (map == null || round == null)
            {
                return 1f;
            }

            if (map.mapId != _cachedRoundMapId || round.number != _cachedRoundNumber || round.seed != _cachedRoundSeed)
            {
                _cachedRoundMapId = map.mapId;
                _cachedRoundNumber = round.number;
                _cachedRoundSeed = round.seed;
                _cachedAtkRoundFactor = MatchBalanceLogic.ComputeQuickSimRoundExecutionFactor(UnityEngine.Random.value);
                _cachedDefRoundFactor = MatchBalanceLogic.ComputeQuickSimRoundExecutionFactor(UnityEngine.Random.value);
            }

            return isAttacking ? _cachedAtkRoundFactor : _cachedDefRoundFactor;
        }

        [HarmonyPatch(typeof(BaseMatchPlayer), nameof(BaseMatchPlayer.UpdateCurrentSkills))]
        [HarmonyPrefix]
        public static bool UpdateCurrentSkills_Prefix(
            BaseMatchPlayer __instance,
            int mapId,
            int mapComfort,
            float teamCohesion,
            bool isAttacking,
            MapTactic mapTactic,
            GeneralTactic generalTactic)
        {
            if (!IsModActive || __instance?.skills == null || __instance.currentSkills == null)
            {
                return true;
            }
            if (Plugin.EnableAntiSnowballVariance == null || !Plugin.EnableAntiSnowballVariance.Value)
            {
                return true;
            }

            Player player = DataHandler.FindPlayerById(__instance.id);
            if (player?.skills == null || mapTactic == null)
            {
                return true;
            }

            bool isIgl = generalTactic != null && generalTactic.iglId == __instance.id;
            bool removeIglNerf = Plugin.RemoveIglSkillNerf == null || Plugin.RemoveIglSkillNerf.Value;
            float totalMood = __instance.GetTotalMood();
            float burnoutNorm = player.burnout != null ? player.burnout.GetTotalBurnoutNormalized() : 0f;

            var playerRole = mapTactic.GetPlayerRoleBySide(__instance.id, !isAttacking);
            MapPositionAttribute mapPosAttr = null;
            if (playerRole != null && player.mapPositionAttributes != null)
            {
                var roleAttrType = player.FindMapRoleAttributeByMapRoleType(playerRole.positionType)?.positionType;
                if (roleAttrType.HasValue)
                {
                    mapPosAttr = player.mapPositionAttributes.Find(x => x.positionType == roleAttrType.Value);
                }
            }

            bool likeMap = player.mapOpinions?.Find(x => x.mapId == mapId)?.like ?? true;
            float avgRolePenalty = mapPosAttr != null ? mapPosAttr.GetAverageSkillPenalty(likeMap) : 0f;

            for (int i = 1; i <= 18; i++)
            {
                if (i == 15 || i == 16)
                {
                    continue;
                }

                float baseSkill = __instance.skills.GetSkillById(i);
                bool isMental = __instance.skills.IsSkillMental(i);
                int effective = MatchBalanceLogic.ComputeEffectiveSkill(
                    baseSkill,
                    avgRolePenalty,
                    UnityEngine.Random.value,
                    mapComfort,
                    teamCohesion,
                    totalMood,
                    burnoutNorm,
                    player.skills.consistency,
                    isIgl,
                    isMental,
                    removeIglNerf,
                    UnityEngine.Random.Range(-1f, 1f),
                    UnityEngine.Random.value);

                __instance.currentSkills.SetSkillById(i, effective);
            }

            return false;
        }

        [HarmonyPatch(typeof(BaseMatchPlayer), nameof(BaseMatchPlayer.UpdateCurrentSkills))]
        [HarmonyPostfix]
        public static void UpdateCurrentSkills_RemoveIglNerfOnly_Postfix(
            BaseMatchPlayer __instance,
            GeneralTactic generalTactic)
        {
            if (!IsModActive || __instance?.skills == null || __instance.currentSkills == null)
            {
                return;
            }
            // Only needed when anti-snowball Prefix let vanilla run while RemoveIglSkillNerf is enabled
            if (Plugin.EnableAntiSnowballVariance != null && Plugin.EnableAntiSnowballVariance.Value)
            {
                return;
            }
            if (Plugin.RemoveIglSkillNerf == null || !Plugin.RemoveIglSkillNerf.Value)
            {
                return;
            }
            if (generalTactic == null || generalTactic.iglId != __instance.id)
            {
                return;
            }

            for (int i = 1; i <= 18; i++)
            {
                if (i == 15 || i == 16 || __instance.skills.IsSkillMental(i))
                {
                    continue;
                }
                int nerfed = (int)__instance.currentSkills.GetSkillById(i);
                int restored = Mathf.Clamp(Mathf.RoundToInt(nerfed / 0.9f), 1, 20);
                __instance.currentSkills.SetSkillById(i, restored);
            }
        }

        [HarmonyPatch(typeof(BaseMatchPlayer), nameof(BaseMatchPlayer.GetMoodFromRounds))]
        [HarmonyPostfix]
        public static void GetMoodFromRounds_QuickSimOnly_Postfix(BaseMatchPlayer __instance, ref float __result)
        {
            if (!IsModActive)
            {
                return;
            }

            // CRITICAL: Do NOT dampen 2D match mood so visible mood drops and AI <70 timeout triggers work naturally.
            bool antiSnowballActive = Plugin.EnableAntiSnowballVariance == null || Plugin.EnableAntiSnowballVariance.Value;
            if (antiSnowballActive && MatchEngineUtil.matchEngineMap == null)
            {
                __result = MatchBalanceLogic.DampenRoundMoodDelta(__result);
            }

            if (IsIglImpactActive && __result < 0f && __instance != null && MatchUtil.activeMatchMap != null)
            {
                var map = MatchUtil.activeMatchMap;
                BaseMatchTeam team = null;
                if (map.team1?.players != null && map.team1.players.Contains(__instance))
                {
                    team = map.team1;
                }
                else if (map.team2?.players != null && map.team2.players.Contains(__instance))
                {
                    team = map.team2;
                }

                float leadership = 10.5f;
                var igl = team?.GetEffectiveIgl();
                var iglSkills = igl?.currentSkills ?? igl?.skills;
                if (iglSkills != null)
                {
                    leadership = iglSkills.leadership;
                }

                __result *= MatchBalanceLogic.ComputeIglLossMoodShield(leadership);
            }
        }

        [HarmonyPatch(typeof(BaseMatchPlayer), nameof(BaseMatchPlayer.CheckIfBulletHits))]
        [HarmonyPrefix]
        public static bool CheckIfBulletHits_Prefix(
            BaseMatchPlayer __instance,
            bool targetIsMoving,
            bool targetInCover,
            float distanceToTarget,
            bool throughSmokePenalty,
            float externalAccuracyPenalty,
            float flashedPenalty,
            float greyScreenPenalty,
            float alertness,
            float penaltyFromFriendliesBlocking,
            bool debug,
            ref (BaseMatchPlayer.BulletHit BulletHit, float HitChance) __result)
        {
            if (!IsModActive || (Plugin.CompressBulletHitVariance != null && !Plugin.CompressBulletHitVariance.Value))
            {
                return true;
            }
            if (__instance == null)
            {
                return true;
            }

            Weapon bestWeaponCarried = __instance.GetBestWeaponCarried();
            if (bestWeaponCarried == null)
            {
                __result = (BaseMatchPlayer.BulletHit.miss, 0f);
                return false;
            }

            float acc = bestWeaponCarried.accuracy;
            if (throughSmokePenalty)
            {
                acc /= 2f;
            }
            if (targetInCover)
            {
                acc *= 0.75f;
            }

            float shootRecoil = __instance.recoilFactorFromShooting;
            float minBase = bestWeaponCarried.accuracy / 400f;
            bool isQuickSim = MatchEngineUtil.matchEngineMap == null;
            bool isSniper = bestWeaponCarried.type == Weapon.Type.sniper;
            bool isPistolOrSmg = bestWeaponCarried.type == Weapon.Type.pistol || bestWeaponCarried.type == Weapon.Type.smg;
            float distScale = MatchBalanceLogic.ComputeQuickSimWeaponDistanceScale(isQuickSim, isSniper, isPistolOrSmg);
            float effDist = distanceToTarget * distScale;
            float maxBase = MatchBalanceLogic.ComputeBaseHitChanceCap(isSniper, bestWeaponCarried.accuracy);
            float baseHitChance = Mathf.Clamp(Mathf.Lerp(maxBase, minBase, effDist / (acc * 2f)), minBase, maxBase);
            float distPenalty = 1f - effDist / 100f;
            float moveRecoilPenalty = __instance.recoilFactorFromMoving * bestWeaponCarried.movingAccuracyPenalty * 1.1f;
            float shootRecoilPenalty = __instance.recoilFactorFromShooting / 6f;

            float wTracking = Mathf.Lerp(0f, 0.5f, shootRecoil / 2f);
            float wCrosshair = Mathf.Lerp(0.5f, 0f, shootRecoil / 2f);
            float wSpray = targetIsMoving ? Mathf.Lerp(0f, 0.3f, UnityEngine.Random.value) : 0f;
            float wFlicks = targetIsMoving ? (0.3f - wSpray) : 0f;
            float wWeapon = 1f - wTracking - wCrosshair - wSpray - wFlicks;

            float alertnessFactor = 1f;
            if (alertness >= 0.5f)
            {
                alertnessFactor = Mathf.Lerp(1f, 1.2f, alertness * 2f - 1f);
            }
            else
            {
                alertnessFactor = Mathf.Lerp(0.5f, 1f, alertness * 2f);
            }

            var players = new BaseMatchPlayer[1] { __instance };
            var weights = new Dictionary<int, float>
            {
                [2] = wTracking,
                [4] = wCrosshair,
                [1] = wSpray,
                [5] = wFlicks
            };
            if (bestWeaponCarried.type == Weapon.Type.pistol) weights[7] = wWeapon;
            else if (bestWeaponCarried.type == Weapon.Type.smg) weights[8] = wWeapon;
            else if (bestWeaponCarried.type == Weapon.Type.rifle) weights[9] = wWeapon;
            else weights[10] = wWeapon;

            float skillsAverage = MatchEngineUtil.GetSkillsAverage(weights, players);
            // Compressed from vanilla [0.78, 1.15] to [0.90, 1.06]
            float skillFactor = MatchBalanceLogic.ComputeHitChanceSkillFactor(skillsAverage);

            float hitChance = baseHitChance
                * distPenalty
                * skillFactor
                * (1f - moveRecoilPenalty)
                * (1f - shootRecoilPenalty)
                * (1f - externalAccuracyPenalty)
                * (1f - flashedPenalty)
                * (1f - greyScreenPenalty)
                * alertnessFactor
                * (1f - penaltyFromFriendliesBlocking);

            if (isQuickSim)
            {
                hitChance = Mathf.Clamp(hitChance * GetQuickSimRoundExecutionFactor(__instance.isAttacking), 0f, 0.95f);
            }

            if (IsIglImpactActive)
            {
                hitChance = Mathf.Clamp(hitChance * GetIglExecutionMultiplier(__instance.isAttacking), 0f, 0.95f);
            }

            if (UnityEngine.Random.value <= hitChance)
            {
                float hsRatio = MatchBalanceLogic.ComputeHeadshotRatio(shootRecoil, isSniper);
                float hsChance = hitChance * hsRatio;
                if (UnityEngine.Random.value <= hsChance)
                {
                    __result = (BaseMatchPlayer.BulletHit.headshot, hitChance);
                    return false;
                }
                __result = (BaseMatchPlayer.BulletHit.body, hitChance);
                return false;
            }

            __result = (BaseMatchPlayer.BulletHit.miss, hitChance);
            return false;
        }
    }
}
