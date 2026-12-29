using System;
using HarmonyLib;
using PlayerTraits.Core;
using UnityEngine;

namespace PlayerTraits.Patches
{
    [HarmonyPatch]
    public static class TraitMatchPatches
    {
        private static int _lastClutchMatchId = -1;
        private static int _lastClutchMapId = -1;
        private static int _lastClutchRound = -1;
        private static int _lastClutchPlayerId = -1;

        [HarmonyPatch(typeof(DashboardManager), "Start")]
        [HarmonyPostfix]
        public static void DashboardStart_ClearCache_Postfix()
        {
            TraitSnapshotBuilder.ClearCache();
            _lastClutchMatchId = -1;
            _lastClutchMapId = -1;
            _lastClutchRound = -1;
            _lastClutchPlayerId = -1;
        }

        [HarmonyPatch(typeof(BaseMatchPlayer), nameof(BaseMatchPlayer.UpdateCurrentSkills))]
        [HarmonyPostfix]
        public static void UpdateCurrentSkills_ApplyTraits_Postfix(BaseMatchPlayer __instance)
        {
            try
            {
                if (!ShouldApplyMatchEffects() || __instance == null || __instance.currentSkills == null)
                {
                    return;
                }

                Player basePlayer = SafeFindPlayer(__instance.id) ?? __instance;
                var traits = TraitSnapshotBuilder.GetTraitsForPlayer(basePlayer);
                if (traits.Count == 0)
                {
                    return;
                }

                var ctx = BuildMatchContext(__instance, basePlayer);
                float strength = Plugin.EffectStrengthMultiplier?.Value ?? 1.0f;
                var m = TraitLogic.ComputeRoundMultipliers(traits, ctx, strength);
                float flat = 1.0f + m.BurnoutRecoveryBonus;

                var cs = __instance.currentSkills;
                cs.tracking = ClampSkill(cs.tracking * m.AimMult * flat);
                cs.sprayControl = ClampSkill(cs.sprayControl * m.AimMult * flat);
                cs.crosshairPlacement = ClampSkill(cs.crosshairPlacement * m.AimMult * flat);
                cs.flicks = ClampSkill(cs.flicks * m.AimMult * flat);
                cs.rifles = ClampSkill(cs.rifles * m.AimMult * flat);
                cs.snipers = ClampSkill(cs.snipers * m.AimMult * flat);

                cs.reactions = ClampSkill(cs.reactions * m.ReactionsMult * flat);
                cs.pistols = ClampSkill(cs.pistols * m.PistolMult * m.EcoWeaponMult * flat);
                cs.smgs = ClampSkill(cs.smgs * m.EcoWeaponMult * flat);
                cs.movement = ClampSkill(cs.movement * m.EcoWeaponMult * flat);

                cs.composure = ClampSkill(cs.composure * m.ComposureMult * flat);
                cs.consistency = ClampSkill(cs.consistency * m.ComposureMult * flat);

                cs.overview = ClampSkill(cs.overview * m.TacticalMult * flat);
                cs.decisions = ClampSkill(cs.decisions * m.TacticalMult * flat);
                cs.teamwork = ClampSkill(cs.teamwork * m.TacticalMult * flat);
                cs.utility = ClampSkill(cs.utility * m.TacticalMult * flat);

                cs.aggression = ClampSkill(cs.aggression * m.AggressionMult * flat);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"PlayerTraits UpdateCurrentSkills_Postfix error: {ex}");
            }
        }

        [HarmonyPatch(typeof(BaseMatchPlayer), nameof(BaseMatchPlayer.AddDamageTaken))]
        [HarmonyPostfix]
        public static void AddDamageTaken_ClutchMinister_Postfix(BaseMatchPlayer __instance)
        {
            try
            {
                if (!ShouldApplyMatchEffects() || __instance == null || !__instance.IsDead())
                {
                    return;
                }

                var map = MatchUtil.activeMatchMap;
                if (map == null || map.team1 == null || map.team2 == null)
                {
                    return;
                }

                BaseMatchTeam team = null;
                if (map.team1.players != null && map.team1.players.Contains(__instance))
                {
                    team = map.team1;
                }
                else if (map.team2.players != null && map.team2.players.Contains(__instance))
                {
                    team = map.team2;
                }
                if (team == null)
                {
                    return;
                }

                var alive = team.GetPlayersAlive();
                if (alive == null || alive.Count != 1)
                {
                    return;
                }

                var survivor = alive[0];
                if (survivor == null || survivor.currentSkills == null)
                {
                    return;
                }

                int matchId = (DataHandler.matchFromEngine ?? SimulationManager.activeMatch)?.id ?? -1;
                int mapId = map.mapId;
                int roundNum = map.GetActiveBaseMatchRound()?.number ?? -1;

                if (_lastClutchMatchId == matchId &&
                    _lastClutchMapId == mapId &&
                    _lastClutchRound == roundNum &&
                    _lastClutchPlayerId == survivor.id)
                {
                    return;
                }

                Player baseSurvivor = SafeFindPlayer(survivor.id) ?? survivor;
                var traits = TraitSnapshotBuilder.GetTraitsForPlayer(baseSurvivor);
                float boost = TraitLogic.ComputeClutchSkillBoost(traits, Plugin.EffectStrengthMultiplier?.Value ?? 1.0f);
                if (boost <= 1.0001f)
                {
                    return;
                }

                _lastClutchMatchId = matchId;
                _lastClutchMapId = mapId;
                _lastClutchRound = roundNum;
                _lastClutchPlayerId = survivor.id;

                var cs = survivor.currentSkills;
                cs.tracking = ClampSkill(cs.tracking * boost);
                cs.sprayControl = ClampSkill(cs.sprayControl * boost);
                cs.crosshairPlacement = ClampSkill(cs.crosshairPlacement * boost);
                cs.flicks = ClampSkill(cs.flicks * boost);
                cs.reactions = ClampSkill(cs.reactions * boost);
                cs.composure = ClampSkill(cs.composure * boost);
                cs.decisions = ClampSkill(cs.decisions * boost);

                Plugin.LogVerbose($"Clutch Minister activated for '{baseSurvivor.name}' (R{roundNum}, boost={boost:F2}x).");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"PlayerTraits AddDamageTaken_ClutchMinister_Postfix error: {ex}");
            }
        }

        [HarmonyPatch(typeof(BaseMatchPlayer), nameof(BaseMatchPlayer.GetMoodFromRounds))]
        [HarmonyPostfix]
        public static void GetMoodFromRounds_AdjustTraits_Postfix(BaseMatchPlayer __instance, ref float __result)
        {
            try
            {
                if (!ShouldApplyMatchEffects() || __instance == null)
                {
                    return;
                }

                Player basePlayer = SafeFindPlayer(__instance.id) ?? __instance;
                var traits = TraitSnapshotBuilder.GetTraitsForPlayer(basePlayer);
                if (traits.Count == 0)
                {
                    return;
                }

                __result = TraitLogic.AdjustRoundMoodDelta(traits, __result, Plugin.EffectStrengthMultiplier?.Value ?? 1.0f);
            }
            catch
            {
                // keep vanilla mood value
            }
        }

        private static bool ShouldApplyMatchEffects()
        {
            return (Plugin.EnableMod == null || Plugin.EnableMod.Value) &&
                   (Plugin.EnableMatchEffects == null || Plugin.EnableMatchEffects.Value);
        }

        private static TraitMatchContext BuildMatchContext(BaseMatchPlayer bmp, Player basePlayer)
        {
            var ctx = new TraitMatchContext
            {
                IsAttacking = bmp.isAttacking
            };

            try
            {
                var activeMatch = DataHandler.matchFromEngine ?? SimulationManager.activeMatch;
                var stage = activeMatch?.GetTournamentStage();
                var parent = stage?.GetParentTournament();

                if (stage != null)
                {
                    ctx.IsLan = stage.venue != TournamentStage.Venue.online;
                    bool isBracketOrFinal = stage.formatType == TournamentStage.Format.singleBracket ||
                                            stage.formatType == TournamentStage.Format.doubleBracket ||
                                            (parent != null && stage.stage >= Math.Max(0, parent.GetNumberOfStages() - 1));
                    bool isBigEvent = parent == null || parent.reputation >= 12 || parent.stickerMoneyHigh > 0;
                    ctx.IsPlayoffOrBigStage = isBracketOrFinal && isBigEvent;
                }
            }
            catch
            {
                ctx.IsLan = false;
                ctx.IsPlayoffOrBigStage = false;
            }

            int roundNum = 0;
            try
            {
                roundNum = MatchUtil.activeMatchMap?.GetActiveBaseMatchRound()?.number ?? 0;
            }
            catch
            {
                roundNum = 0;
            }

            int carriedTier = 1;
            try
            {
                carriedTier = bmp.GetBestWeaponCarried()?.tier ?? 1;
            }
            catch
            {
                carriedTier = 1;
            }

            ctx.IsPistolRound = roundNum == 1 || ((roundNum == 13 || roundNum == 16) && carriedTier <= 2 && !bmp.hasHelmet);
            ctx.IsEcoOrForceWeapon = !ctx.IsPistolRound && carriedTier <= 3;

            try
            {
                ctx.BurnoutNormalized = basePlayer?.burnout?.GetTotalBurnoutNormalized() ?? 0f;
            }
            catch
            {
                ctx.BurnoutNormalized = 0f;
            }

            return ctx;
        }

        private static Player SafeFindPlayer(int playerId)
        {
            if (playerId <= 0) return null;
            try
            {
                return DataHandler.FindPlayerById(playerId);
            }
            catch
            {
                return null;
            }
        }

        private static float ClampSkill(float value)
        {
            return Mathf.Clamp(value, 1f, 20.5f);
        }
    }
}
