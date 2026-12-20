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
    /// - Dampens GetMoodFromRounds snowball swings
    /// - Compresses CheckIfBulletHits skill multiplier from [0.78, 1.15] to [0.86, 1.09]
    /// </summary>
    [HarmonyPatch]
    public static class MatchVariancePatches
    {
        private static bool IsModActive => Plugin.EnableMod == null || Plugin.EnableMod.Value;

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
        public static void GetMoodFromRounds_Postfix(ref float __result)
        {
            if (!IsModActive || (Plugin.EnableAntiSnowballVariance != null && !Plugin.EnableAntiSnowballVariance.Value))
            {
                return;
            }
            __result = MatchBalanceLogic.DampenRoundMoodDelta(__result);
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
            float sniperScale = (bestWeaponCarried.type == Weapon.Type.sniper) ? 0.2f : 1f;
            float effDist = distanceToTarget * sniperScale;
            float baseHitChance = Mathf.Clamp(Mathf.Lerp(0.8f, minBase, effDist / (acc * 2f)), minBase, 0.8f);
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
            // Compressed from vanilla [0.78, 1.15] to [0.86, 1.09]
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

            if (UnityEngine.Random.value <= hitChance)
            {
                float hsRatio = Mathf.Lerp(0.75f, 0.3f, shootRecoil / 2f);
                float hsChance = hitChance * hsRatio;
                if (bestWeaponCarried.type == Weapon.Type.sniper)
                {
                    hsChance *= 0.15f;
                }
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
