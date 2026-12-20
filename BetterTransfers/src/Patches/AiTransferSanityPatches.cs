using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using BetterTransfers.Core;
using UnityEngine;

namespace BetterTransfers.Patches
{
    /// <summary>
    /// Bug 13 (CS Manager 1.12013 spec): AI Transfer Sanity toggles —
    /// mid-tournament user-team protection (ON by default), calm AI vultures,
    /// protect user starters, and freeze all AI transfers.
    /// </summary>
    [HarmonyPatch]
    public static class AiTransferSanityPatches
    {
        private static bool IsModActive => Plugin.EnableMod == null || Plugin.EnableMod.Value;

        private static bool IsProtectedUserStarter(Player player)
        {
            if (player == null || DataHandler.profile == null || DataHandler.profile.team <= 0)
            {
                return false;
            }
            var team = player.GetTeam();
            if (team == null || team.id != DataHandler.profile.team)
            {
                return false;
            }
            var c = player.GetPlayerContract();
            return c == null || (!c.benched && c.transferStatus != PlayerContract.TransferStatus.listed);
        }

        [HarmonyPatch(typeof(Team), nameof(Team.ProcessMakingBids))]
        [HarmonyPrefix]
        public static bool ProcessMakingBids_Prefix(
            Team __instance,
            HashSet<int> teamIdsInActiveTournaments,
            out List<PersonInterest> __state)
        {
            __state = null;
            if (!IsModActive || __instance == null)
            {
                return true;
            }

            if (Plugin.FreezeAllAiTransfers != null && Plugin.FreezeAllAiTransfers.Value)
            {
                return false;
            }

            if (Plugin.CalmAiVultures != null && Plugin.CalmAiVultures.Value)
            {
                var active = __instance.GetPlayers(active: true);
                if (active != null && active.Count >= 5 && __instance.recentSigningsScore > 0f)
                {
                    return false;
                }
            }

            // Protect user team from mid-tournament raids identically to AI teams (no Transpiler needed)
            if ((Plugin.ProtectUserMidTournament == null || Plugin.ProtectUserMidTournament.Value) &&
                teamIdsInActiveTournaments != null &&
                DataHandler.profile != null &&
                DataHandler.profile.team > 0 &&
                teamIdsInActiveTournaments.Contains(DataHandler.profile.team) &&
                __instance.personInterests != null)
            {
                var stashed = new List<PersonInterest>();
                for (int i = __instance.personInterests.Count - 1; i >= 0; i--)
                {
                    var pi = __instance.personInterests[i];
                    if (pi != null && pi.playerId != 0 && pi.bidStatus == PersonInterest.InterestBidStatus.none)
                    {
                        var player = DataHandler.FindPlayerById(pi.playerId);
                        if (IsProtectedUserStarter(player))
                        {
                            stashed.Add(pi);
                            __instance.personInterests.RemoveAt(i);
                        }
                    }
                }
                if (stashed.Count > 0)
                {
                    __state = stashed;
                }
            }

            return true;
        }

        [HarmonyPatch(typeof(Team), nameof(Team.ProcessMakingBids))]
        [HarmonyPostfix]
        public static void ProcessMakingBids_Postfix(Team __instance, List<PersonInterest> __state)
        {
            if (__instance?.personInterests == null || __state == null || __state.Count == 0)
            {
                return;
            }
            __instance.personInterests.AddRange(__state);
        }

        [HarmonyPatch(typeof(Team), nameof(Team.GetRelevanceRatioOfPlayer))]
        [HarmonyPrefix]
        public static bool GetRelevanceRatioOfPlayer_Prefix(Player playerToCheck, ref float __result)
        {
            if (!IsModActive)
            {
                return true;
            }
            if (Plugin.ProtectUserStarters != null && Plugin.ProtectUserStarters.Value &&
                IsProtectedUserStarter(playerToCheck))
            {
                __result = 0f;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Fix vanilla Team.GetCommonPlayerScore passing absoluteNumber: true (Team.cs:1842),
        /// which inverted skill deficits into bonuses and triggered the +12 bargain exploit
        /// for washed veterans (e.g. KRIMZ). Also factors in youth upside / declining veteran drag.
        /// </summary>
        [HarmonyPatch(typeof(Team), nameof(Team.GetCommonPlayerScore))]
        [HarmonyPrefix]
        public static bool GetCommonPlayerScore_Prefix(
            Team __instance,
            Player player,
            bool includeOnTeamScores,
            ref float __result)
        {
            if (!IsModActive ||
                (Plugin.FixTransferEvaluationBugs != null && !Plugin.FixTransferEvaluationBugs.Value) ||
                __instance == null ||
                player == null)
            {
                return true;
            }

            Nation idealNation = __instance.GetIdealNation();
            Nation.Region idealRegion = __instance.GetIdealRegion();
            List<Player> active = __instance.GetPlayers(active: true) ?? new List<Player>();
            List<Player> benched = __instance.GetPlayers(active: false) ?? new List<Player>();

            (Language idealLanguage, float idealLanguageImportance) = __instance.GetIdealLanguage(__instance, active);
            float langScore = 0f;
            if (idealLanguage != null && player.languagesSpoken != null)
            {
                LanguageSpoken spoken = player.languagesSpoken.Find(x => x.languageId == idealLanguage.id);
                if (spoken != null)
                {
                    langScore = Mathf.Lerp(0f, 1f, ((float)spoken.languageSkill - 1f) / 19f);
                }
            }
            langScore *= idealLanguageImportance;

            float langPenalty = 0f;
            if (langScore == 0f)
            {
                float normLang = __instance.GetPlayerLanguageScoreNormalized(player);
                langPenalty = 1f - normLang + idealLanguageImportance;
            }

            float nationBonus = (idealNation != null && player.nation == idealNation.id) ? 1f : 0f;
            Nation playerNation = DataHandler.FindNationById(player.nation);
            float regionBonus = (idealRegion != Nation.Region.World && playerNation != null && playerNation.region == idealRegion) ? 1f : 0f;

            int idealSkill = (int)__instance.CalculateIdealSkill();
            List<int> unidealPositions = __instance.GetUnidealPositions() ?? new List<int>();

            // Fixed: signed skill & potential differences (vanilla passed absoluteNumber: true)
            float signedSkillDiff = player.GetIdealSkillDifference(idealSkill, absoluteNumber: false);
            float signedPotDiff = player.GetIdealPotentialDifference(idealSkill, absoluteNumber: false);
            float skillScore = AiTransferLogic.ComputeSkillScoreFactor(signedSkillDiff);
            float agePotAdj = AiTransferLogic.ComputeAgeAndPotentialAdjustment(signedSkillDiff, signedPotDiff, player.age);

            float repDiff = Mathf.Clamp(Mathf.Abs((float)__instance.reputation - (float)player.reputation), 0f, 9f);
            float repScore = Mathf.Lerp(1f, 0f, repDiff / 9f);

            float posScore = 1f;
            if (player.mapPositionAttributes != null)
            {
                foreach (MapPositionAttribute mpa in player.mapPositionAttributes)
                {
                    if (mpa.roleComfort == 10 && unidealPositions.Contains((int)mpa.positionType))
                    {
                        posScore -= 0.5f;
                    }
                }
            }
            if (posScore < 0f)
            {
                posScore = 0f;
            }

            PlayerContract contract = player.GetPlayerContract();
            float recentContractBonus = 0f;
            float wantsToLeavePenalty = 0f;
            float listedPenalty = 0f;
            if (includeOnTeamScores && active.Contains(player) && contract != null)
            {
                if (contract.transferStatus == PlayerContract.TransferStatus.listed)
                {
                    listedPenalty = 1f;
                }
                if (player.WantsToLeave())
                {
                    wantsToLeavePenalty = 1f;
                }
                if (!player.WantsToLeave() &&
                    contract.transferStatus != PlayerContract.TransferStatus.listed &&
                    player.DisinterestedDueToRecentlySigningNewContract())
                {
                    recentContractBonus = Mathf.Clamp01(Mathf.Lerp(1f, 0f, (float)player.GetMonthsSinceNewContract() / 6f));
                }
            }

            float bargainBonus = 0f;
            if (includeOnTeamScores && signedSkillDiff > 0f)
            {
                bool onOwnTeam = active.Contains(player) || benched.Contains(player);
                bool isPro = __instance.professionalStatus == Team.ProfessionalStatus.pro;
                bool isFreeAgent = contract == null || !contract.IsValid();
                bool isListed = contract != null && contract.transferStatus == PlayerContract.TransferStatus.listed;

                if ((isPro && isFreeAgent) || (isListed && !onOwnTeam) || onOwnTeam)
                {
                    float priceRatio = 1f;
                    if (!onOwnTeam && isPro && isListed)
                    {
                        float val = player.CalculatePlayerValue(considerBenchAndTransferAndWantsToLeaveStatus: false);
                        if (val > 0f)
                        {
                            priceRatio = Mathf.Clamp01((float)contract.askingPrice / val);
                        }
                    }

                    float repScale = onOwnTeam
                        ? 1f
                        : Mathf.Clamp01(((float)__instance.reputation - 10f) / 10f);

                    bargainBonus = AiTransferLogic.ComputeListedBargainFactor(signedSkillDiff, repScale, priceRatio);
                }
            }

            __result =
                langScore * 3.5f +
                nationBonus * 3.5f +
                regionBonus * 3.5f +
                skillScore * 8.5f +
                repScore * 2.5f +
                posScore * 3.5f +
                recentContractBonus * 20f +
                bargainBonus * 12f -
                wantsToLeavePenalty * 3f -
                listedPenalty * 6f -
                langPenalty * 4f +
                agePotAdj;

            return false;
        }

        [HarmonyPatch(typeof(Team), nameof(Team.GetRelevanceRatioOfPlayer))]
        [HarmonyPostfix]
        public static void GetRelevanceRatioOfPlayer_Postfix(
            Team __instance,
            Player playerToCheck,
            PersonInterest.RoleInterest roleInterest,
            ref float __result)
        {
            if (!IsModActive || __instance == null)
            {
                return;
            }
            if (Plugin.CalmAiVultures != null && Plugin.CalmAiVultures.Value)
            {
                var active = __instance.GetPlayers(active: true);
                if (active != null && active.Count >= 5)
                {
                    if (playerToCheck != null)
                    {
                        var roleStarters = GetRoleStarters(__instance, active, roleInterest);
                        if (roleStarters.Count > 0)
                        {
                            bool anyLeavingOrListed = roleStarters.Any(s =>
                                s != null &&
                                (s.WantsToLeave() ||
                                 s.GetPlayerContract()?.transferStatus == PlayerContract.TransferStatus.listed));

                            if (!anyLeavingOrListed)
                            {
                                Player weakest = null;
                                float weakestScore = float.MaxValue;
                                foreach (var s in roleStarters)
                                {
                                    if (s == null)
                                    {
                                        continue;
                                    }
                                    float score = __instance.GetCommonPlayerScore(s, includeOnTeamScores: false);
                                    if (score < weakestScore)
                                    {
                                        weakestScore = score;
                                        weakest = s;
                                    }
                                }

                                if (weakest != null &&
                                    AiTransferLogic.IsDowngradeSigning(
                                        playerToCheck.GetAllPracticalSkillTotal(),
                                        playerToCheck.GetTotalPotential(Person.PotentialType.player),
                                        playerToCheck.age,
                                        weakest.GetAllPracticalSkillTotal(),
                                        weakest.GetTotalPotential(Person.PotentialType.player),
                                        weakest.age,
                                        starterLeavingOrListed: false))
                                {
                                    __result = 0f;
                                    return;
                                }
                            }
                        }
                    }

                    __result = Mathf.Max(0f, __result - 0.35f);
                }
            }
        }

        private static List<Player> GetRoleStarters(
            Team team,
            List<Player> active,
            PersonInterest.RoleInterest roleInterest)
        {
            var result = new List<Player>();
            switch (roleInterest)
            {
                case PersonInterest.RoleInterest.iglPlayer:
                    result.AddRange(active.FindAll(x => x?.GetPlayerContract()?.igl == PlayerContract.RoleStatus.primary));
                    break;
                case PersonInterest.RoleInterest.sniperPlayer:
                    result.AddRange(active.FindAll(x => x?.GetPlayerContract()?.sniper == PlayerContract.RoleStatus.primary));
                    break;
                default:
                    result.AddRange(active);
                    var tactic = team.GetActiveGeneralTactic();
                    if (tactic != null)
                    {
                        result.RemoveAll(x => x != null && (x.id == tactic.iglId || x.id == tactic.sniperId));
                    }
                    break;
            }
            return result;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.IsEligibleAsTransferTarget))]
        [HarmonyPrefix]
        public static bool IsEligibleAsTransferTarget_Prefix(Player __instance, ref bool __result)
        {
            if (!IsModActive)
            {
                return true;
            }
            if (Plugin.ProtectUserStarters != null && Plugin.ProtectUserStarters.Value &&
                IsProtectedUserStarter(__instance))
            {
                __result = false;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(Team), nameof(Team.FillPlayerTransferInterests))]
        [HarmonyPrefix]
        public static bool FillPlayerTransferInterests_Prefix(
            Team __instance,
            HashSet<int> teamIdsInActiveTournaments)
        {
            if (!IsModActive)
            {
                return true;
            }
            if (Plugin.FreezeAllAiTransfers != null && Plugin.FreezeAllAiTransfers.Value)
            {
                return false;
            }
            if ((Plugin.FixTransferEvaluationBugs != null && !Plugin.FixTransferEvaluationBugs.Value) ||
                __instance == null ||
                __instance.personInterests == null ||
                DataHandler.players?.players == null)
            {
                return true;
            }

            var activePlayers = __instance.GetPlayers(active: true) ?? new List<Player>();
            var benchedPlayers = __instance.GetPlayers(active: false) ?? new List<Player>();

            var neededByRole = new Dictionary<PersonInterest.RoleInterest, int>();
            for (var role = PersonInterest.RoleInterest.iglPlayer; role <= PersonInterest.RoleInterest.regularPlayer; role++)
            {
                int count = __instance.personInterests.FindAll(x =>
                    x.roleInterest == role &&
                    x.bidStatus != PersonInterest.InterestBidStatus.teamCooldown &&
                    x.bidStatus != PersonInterest.InterestBidStatus.personCooldown).Count;
                neededByRole[role] = Mathf.Max(0, 2 - count);
            }

            if (!neededByRole.Values.Any(x => x > 0))
            {
                return false;
            }

            int idealReputation = __instance.reputation;
            int idealSkill = (int)__instance.CalculateIdealSkill();
            var shortlistByRole = new Dictionary<PersonInterest.RoleInterest, List<(Player, float)>>();
            for (var role = PersonInterest.RoleInterest.iglPlayer; role <= PersonInterest.RoleInterest.regularPlayer; role++)
            {
                shortlistByRole[role] = new List<(Player, float)>();
            }

            foreach (Player player in DataHandler.players.players)
            {
                if (player == null ||
                    !player.IsEligibleAsTransferTarget(idealReputation, idealSkill) ||
                    activePlayers.Contains(player) ||
                    benchedPlayers.Contains(player) ||
                    __instance.personInterests.Find(x => x.playerId == player.id && x.bidStatus != PersonInterest.InterestBidStatus.none) != null ||
                    player.DisinterestedDueToRecentlySigningNewContract())
                {
                    continue;
                }

                PlayerContract contract = player.GetPlayerContract();
                Team playerTeam = player.GetTeam();
                (int maxOffer, int minOffer) offers = __instance.GetOwnMaxAndOpponentMinOfferForPlayer(player);
                if (offers.minOffer > offers.maxOffer)
                {
                    continue;
                }

                float contractInterest = player.CalculatePlayerContractInterest(__instance).Item1;
                if (contractInterest < 0f)
                {
                    continue;
                }

                float interestScore = Mathf.Lerp(0f, 1f, contractInterest / 1.5f);
                float priceFactor = GetInterestAndBidScoreFromPriceFactor(__instance, offers.maxOffer, offers.minOffer, contract, playerTeam);
                float randomJitter = (UnityEngine.Random.value - 0.5f) * 5f;
                float activeTournamentPenalty = 0f;
                if (teamIdsInActiveTournaments != null &&
                    teamIdsInActiveTournaments.Count > 0 &&
                    playerTeam != null &&
                    contract != null &&
                    !contract.benched &&
                    contract.transferStatus != PlayerContract.TransferStatus.listed &&
                    teamIdsInActiveTournaments.Contains(playerTeam.id))
                {
                    activeTournamentPenalty = 1f;
                }

                float skillMult = 1f;
                float idealSkillDiff = player.GetIdealSkillDifference(idealSkill);
                if (idealSkillDiff < 0f)
                {
                    float idealPotDiff = player.GetIdealPotentialDifference(idealSkill);
                    if (idealPotDiff < 0f)
                    {
                        float skillT = Mathf.Lerp(0f, 1f, Mathf.Clamp(Mathf.Abs(idealSkillDiff), 0f, 40f) / 40f);
                        float potT = Mathf.Lerp(0f, 1f, Mathf.Clamp(Mathf.Abs(idealPotDiff), 0f, 40f) / 40f);
                        float t = Mathf.Min(skillT, potT);
                        skillMult = 1f - Mathf.Lerp(0f, 0.8f, t);
                    }
                }

                float greatOfferBonus = GetInterestAndBidScoreFromGreatOfferWithNoFriction(idealSkillDiff, player, priceFactor);
                float commonScore = __instance.GetCommonPlayerScore(player);
                if (commonScore > 0f)
                {
                    commonScore *= skillMult;
                }

                float baseScore = commonScore + interestScore + priceFactor * 2f * skillMult + randomJitter + greatOfferBonus - activeTournamentPenalty;
                float regularScore = baseScore + (1f - ((float)player.personality.desireToIgl - 1f) / 19f) + (1f - ((float)player.personality.desireToAwp - 1f) / 19f);
                float iglScore = baseScore + GetAdditionalRoleScoreForPlayer(player, igl: true);
                float sniperScore = baseScore + GetAdditionalRoleScoreForPlayer(player, igl: false);

                // Fixed vanilla typo (Team.cs:2006)
                AiTransferLogic.AdjustRoleScores(ref regularScore, ref iglScore, ref sniperScore, greatOfferBonus);

                for (var role = PersonInterest.RoleInterest.iglPlayer; role <= PersonInterest.RoleInterest.regularPlayer; role++)
                {
                    float roleScore = role switch
                    {
                        PersonInterest.RoleInterest.iglPlayer => iglScore,
                        PersonInterest.RoleInterest.sniperPlayer => sniperScore,
                        _ => regularScore
                    };

                    if (neededByRole[role] == 0)
                    {
                        continue;
                    }

                    var bucket = shortlistByRole[role];
                    if (neededByRole[role] > bucket.Count)
                    {
                        // Fixed vanilla typo (Team.cs:2037): store roleScore, not baseScore
                        bucket.Add((player, roleScore));
                    }
                    else
                    {
                        float lowestScore = float.MaxValue;
                        Player lowestPlayer = null;
                        foreach (var entry in bucket)
                        {
                            if (entry.Item2 < lowestScore)
                            {
                                lowestScore = entry.Item2;
                                lowestPlayer = entry.Item1;
                            }
                        }

                        if (roleScore > lowestScore && lowestPlayer != null)
                        {
                            bucket.RemoveAll(x => x.Item1 == lowestPlayer);
                            bucket.Add((player, roleScore));
                        }
                    }
                }
            }

            for (var role = PersonInterest.RoleInterest.iglPlayer; role <= PersonInterest.RoleInterest.regularPlayer; role++)
            {
                foreach (var entry in shortlistByRole[role])
                {
                    __instance.personInterests.Add(new PersonInterest
                    {
                        bidStatus = PersonInterest.InterestBidStatus.none,
                        daysUntilExpiry = 12,
                        urgency = PersonInterest.InterestUrgency.backup,
                        playerId = entry.Item1.id,
                        score = entry.Item2,
                        roleInterest = role
                    });
                }
            }

            return false;
        }

        private static float GetInterestAndBidScoreFromPriceFactor(
            Team team,
            int maxOffer,
            int minOffer,
            PlayerContract contract,
            Team contractedTeam)
        {
            float score = 1f;
            if (maxOffer > 0)
            {
                score = ((float)maxOffer - (float)minOffer) / Mathf.Max(maxOffer, 1f);
                if (contract == null || !contract.IsValid() || !contract.IsFixed())
                {
                    score *= 0.5f;
                }
                else if (contractedTeam != null && contractedTeam.professionalStatus == Team.ProfessionalStatus.semiPro)
                {
                    score *= 0.75f;
                }
                else
                {
                    float maxRoof = team.GetMaxOfferRoof();
                    if (maxRoof >= (float)minOffer && team.professionalStatus == Team.ProfessionalStatus.pro && maxRoof > 0f)
                    {
                        float ratio = (float)minOffer / maxRoof;
                        score += 1f - ratio;
                        if (score > 1f)
                        {
                            score = 1f;
                        }
                    }
                }
            }
            return score;
        }

        private static float GetInterestAndBidScoreFromGreatOfferWithNoFriction(
            float idealSkillDifferenceNonAbs,
            Player player,
            float priceFactorNormalized)
        {
            if (idealSkillDifferenceNonAbs > 0f &&
                player.GetPlayerContract() != null &&
                (player.GetPlayerContract().benched || player.GetPlayerContract().transferStatus == PlayerContract.TransferStatus.listed))
            {
                float norm = Mathf.Clamp(Mathf.Abs(idealSkillDifferenceNonAbs), 0f, 40f) / 40f;
                return Mathf.Lerp(0f, 1f, norm) * 7f * priceFactorNormalized;
            }
            return 0f;
        }

        private static float GetAdditionalRoleScoreForPlayer(Player player, bool igl)
        {
            if (igl)
            {
                return ((float)player.personality.desireToIgl - 1f) / 19f * 4f;
            }
            return ((float)player.personality.desireToAwp - 1f) / 19f * 4f;
        }

        [HarmonyPatch(typeof(Team), nameof(Team.FillStaffTransferInterests))]
        [HarmonyPrefix]
        public static bool FillStaffTransferInterests_Prefix(bool includePlayer)
        {
            if (!IsModActive)
            {
                return true;
            }
            if (Plugin.FreezeAllAiTransfers != null && Plugin.FreezeAllAiTransfers.Value)
            {
                // Preserve includePlayer == true so Profile.ApplyForJob still works
                return includePlayer;
            }
            return true;
        }
    }
}
