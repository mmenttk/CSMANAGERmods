using System;
using System.Collections.Generic;
using System.Reflection;
using BetterTransfers.Core;
using HarmonyLib;
using UnityEngine;

namespace BetterTransfers.Patches
{
    /// <summary>
    /// Fixes vanilla CS Manager 1.12013's AI staff revolving door:
    /// 1. DashboardManager.AiFireStaff (weekly random firing of best support staff)
    /// 2. DashboardManager.UpdateJobSecurity (inverted Lerp &amp; no Head Coach honeymoon)
    /// 3. Team.FillStaffTransferInterests (skill/potential-blind hiring, self-bidding,
    ///    missing contract interest check, and 6-month AI-to-AI poaching dominoes).
    /// </summary>
    [HarmonyPatch]
    public static class StaffStabilityPatches
    {
        private static readonly MethodInfo RemoveProfileStaffMethod =
            AccessTools.Method(typeof(DashboardManager), "RemoveProfileStaffFromTeam", new[] { typeof(bool) });

        private static readonly MethodInfo UpdateJobSecurityButtonMethod =
            AccessTools.Method(typeof(DashboardManager), "UpdateJobSecurityButton", Type.EmptyTypes);

        private static readonly MethodInfo CalculateInitialBidOnStaffMethod =
            AccessTools.Method(typeof(Team), "CalculateInitialBidOnStaff", new[] { typeof(PersonInterest) });

        private static bool IsModActive => Plugin.EnableMod == null || Plugin.EnableMod.Value;

        private static bool IsStaffFixActive =>
            IsModActive && (Plugin.FixStaffRevolvingDoor == null || Plugin.FixStaffRevolvingDoor.Value);

        private static StaffStabilityLogic.RoleKind MapRole(StaffContract.StaffRole role)
        {
            switch (role)
            {
                case StaffContract.StaffRole.headCoach:
                    return StaffStabilityLogic.RoleKind.HeadCoach;
                case StaffContract.StaffRole.assistantCoach:
                    return StaffStabilityLogic.RoleKind.AssistantCoach;
                case StaffContract.StaffRole.analyst:
                    return StaffStabilityLogic.RoleKind.Analyst;
                case StaffContract.StaffRole.performanceCoach:
                    return StaffStabilityLogic.RoleKind.PerformanceCoach;
                case StaffContract.StaffRole.scout:
                    return StaffStabilityLogic.RoleKind.Scout;
                case StaffContract.StaffRole.headOfAcademy:
                    return StaffStabilityLogic.RoleKind.HeadOfAcademy;
                default:
                    return StaffStabilityLogic.RoleKind.AssistantCoach;
            }
        }

        private static float GetRoleSkillAvg(Staff staff, StaffContract.StaffRole role)
        {
            if (staff == null || staff.skills == null)
            {
                return 0f;
            }

            return StaffStabilityLogic.GetRoleSkillAverage(
                MapRole(role),
                staff.skills.tactical,
                staff.skills.mental,
                staff.skills.discipline,
                staff.skills.motivation,
                staff.skills.youngsters,
                staff.skills.judgingAbility,
                staff.skills.judgingPotential);
        }

        private static bool IsContractExpiringSoon(StaffContract contract)
        {
            if (contract == null || contract.endDate == null || !contract.endDate.IsValid() || DataHandler.datetime == null)
            {
                return false;
            }

            return StaffStabilityLogic.MonthsUntilDate(
                DataHandler.datetime.year,
                DataHandler.datetime.month,
                contract.endDate.year,
                contract.endDate.month) <= 2;
        }

        [HarmonyPatch(typeof(DashboardManager), "AiFireStaff")]
        [HarmonyPrefix]
        public static bool AiFireStaff_Prefix()
        {
            if (!IsStaffFixActive || (Plugin.FixRandomAiStaffFiring != null && !Plugin.FixRandomAiStaffFiring.Value))
            {
                return true;
            }

            if (DataHandler.teams?.teams == null || DataHandler.profile == null)
            {
                return false;
            }

            int teamId = UnityEngine.Random.Range(1, 146);
            if (teamId == DataHandler.profile.team)
            {
                return false;
            }

            Team team = DataHandler.FindTeamById(teamId);
            if (team == null)
            {
                return false;
            }

            List<StaffContract> contracts = DataHandler.FindStaffContractsByTeam(team.id);
            if (contracts == null || contracts.Count == 0)
            {
                return false;
            }

            var candidates = new List<(Staff staff, float roleAvg)>();
            foreach (StaffContract contract in contracts)
            {
                if (contract == null || contract.role == StaffContract.StaffRole.headCoach)
                {
                    continue;
                }

                Staff staff = DataHandler.FindStaffById(contract.staffId);
                if (staff == null || staff.id == DataHandler.profile.staffId)
                {
                    continue;
                }

                candidates.Add((staff, GetRoleSkillAvg(staff, contract.role)));
            }

            // Fixed: sort ASCENDING (worst role fit first) instead of vanilla's descending best-first
            candidates.Sort((a, b) => a.roleAvg.CompareTo(b.roleAvg));

            foreach (var entry in candidates)
            {
                if (StaffStabilityLogic.ShouldAiConsiderReleasingSupportStaff(
                    entry.staff.GetMonthsSinceNewContract(),
                    entry.staff.reputation,
                    team.reputation,
                    entry.roleAvg))
                {
                    if (UnityEngine.Random.value <= 0.10f)
                    {
                        Plugin.LogVerbose($"[StaffStability] {team.name} releasing underqualified staff {entry.staff.name} (roleAvg={entry.roleAvg:F1}, rep={entry.staff.reputation}/{team.reputation}, tenure={entry.staff.GetMonthsSinceNewContract()}m).");
                        TransferFunctions.FireStaff(entry.staff.id, severance: false);
                        break;
                    }
                }
            }

            return false;
        }

        [HarmonyPatch(typeof(DashboardManager), "UpdateJobSecurity")]
        [HarmonyPrefix]
        public static bool UpdateJobSecurity_Prefix(DashboardManager __instance)
        {
            if (!IsStaffFixActive || (Plugin.StabilizeAiHeadCoachFiring != null && !Plugin.StabilizeAiHeadCoachFiring.Value))
            {
                return true;
            }

            if (DataHandler.teams?.teams == null || DataHandler.profile == null)
            {
                return true;
            }

            foreach (Team team in DataHandler.teams.teams)
            {
                if (team?.jobSecurity == null)
                {
                    continue;
                }

                if (team.jobSecurity.gracePeriod > 0)
                {
                    team.jobSecurity.gracePeriod -= 7;
                }

                team.jobSecurity.SetSecurityFromRanking(team.GetTotalRankingPoints().totalPoints);
                team.jobSecurity.SetSecurityFromLeague(team);
                team.jobSecurity.SetSecurityFromChampionship(team);

                float jobSecurity = team.jobSecurity.GetJobSecurity(profileTeam: false);
                if (team.jobSecurity.gracePeriod <= 0 && team.id != DataHandler.profile.team)
                {
                    Staff coach = DataHandler.FindStaffByTeamAndRole(team.id, StaffContract.StaffRole.headCoach);
                    if (coach != null && coach.id != DataHandler.profile.staffId)
                    {
                        float chance = StaffStabilityLogic.ComputeCoachSackWeeklyChance(
                            jobSecurity,
                            coach.GetMonthsSinceNewContract());
                        if (chance > 0f && UnityEngine.Random.value <= chance)
                        {
                            Plugin.LogVerbose($"[StaffStability] {team.name} sacking HC {coach.name} (jobSecurity={jobSecurity:F2}, tenure={coach.GetMonthsSinceNewContract()}m, chance={chance:P2}).");
                            TransferFunctions.FireStaff(coach.id);
                            team.jobSecurity.gracePeriod = Math.Max(team.jobSecurity.gracePeriod, 90);
                        }
                    }
                }

                if (team.id == DataHandler.profile.team)
                {
                    team.jobSecurity.SetSecurityFromBudget(team);
                    team.jobSecurity.SetSecurityFromSquadComposition(team);
                    if (team.jobSecurity.securityFromLongevity < 1f)
                    {
                        team.jobSecurity.securityFromLongevity += 0.01f;
                    }

                    float num2 = 0f;
                    jobSecurity = team.jobSecurity.GetJobSecurity(profileTeam: true);
                    if (!PauseFunctions.Instance.IsUnfireable() &&
                        jobSecurity <= 0.3f &&
                        ((DataHandler.datetime.month == 7 && DataHandler.datetime.day <= 15) ||
                         (DataHandler.datetime.year != 2026 && DataHandler.datetime.month == 1 && DataHandler.datetime.day <= 15)))
                    {
                        num2 = (1f - jobSecurity) / 2f;
                    }

                    if (num2 != 0f && UnityEngine.Random.value <= 1f)
                    {
                        RemoveProfileStaffMethod?.Invoke(__instance, new object[] { true });
                    }
                }
            }

            UpdateJobSecurityButtonMethod?.Invoke(__instance, null);
            return false;
        }

        [HarmonyPatch(typeof(Team), nameof(Team.FillStaffTransferInterests))]
        [HarmonyPrefix]
        public static bool FillStaffTransferInterests_Prefix(Team __instance, bool includePlayer)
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

            bool improveHiring = Plugin.ImproveAiStaffHiring == null || Plugin.ImproveAiStaffHiring.Value;
            bool protectUserStaff = Plugin.ProtectUserStaff != null && Plugin.ProtectUserStaff.Value;

            if (!IsStaffFixActive || (!improveHiring && !protectUserStaff))
            {
                return true;
            }

            if (__instance == null || __instance.personInterests == null || DataHandler.staffers?.staffers == null)
            {
                return true;
            }

            List<StaffContract> teamContracts = DataHandler.FindStaffContractsByTeam(__instance.id) ?? new List<StaffContract>();
            int profileStaffId = DataHandler.profile != null ? DataHandler.profile.staffId : 0;
            int profileTeamId = DataHandler.profile != null ? DataHandler.profile.team : 0;

            for (int i = 0; i <= 5; i++)
            {
                StaffContract.StaffRole staffRole = (StaffContract.StaffRole)i;
                if (__instance.personInterests.Find(x =>
                        x.staffContractOffer != null &&
                        x.staffContractOffer.IsValid() &&
                        x.staffContractOffer.role == staffRole &&
                        x.bidStatus != PersonInterest.InterestBidStatus.personCooldown &&
                        x.bidStatus != PersonInterest.InterestBidStatus.teamCooldown) != null)
                {
                    continue;
                }

                StaffContract incumbentContract = teamContracts.Find(x => x.role == staffRole);
                bool hasIncumbent = incumbentContract != null;
                Staff incumbent = hasIncumbent ? DataHandler.FindStaffById(incumbentContract.staffId) : null;
                bool incumbentRetiring = incumbent != null && incumbent.setForRetirement;
                bool incumbentExpiringSoon = IsContractExpiringSoon(incumbentContract);
                bool requireClearUpgrade = false;

                if (hasIncumbent && incumbent != null)
                {
                    bool playerApplyingForHc = includePlayer && staffRole == StaffContract.StaffRole.headCoach;
                    if (!playerApplyingForHc)
                    {
                        if (improveHiring)
                        {
                            if (!StaffStabilityLogic.ShouldAiHuntReplacementForFilledRole(
                                incumbent.GetMonthsSinceNewContract(),
                                staffRole == StaffContract.StaffRole.headCoach,
                                incumbentRetiring,
                                incumbentExpiringSoon,
                                UnityEngine.Random.value))
                            {
                                continue;
                            }
                            requireClearUpgrade = !incumbentRetiring && !incumbentExpiringSoon;
                        }
                        else
                        {
                            if (UnityEngine.Random.value > 0.001f)
                            {
                                continue;
                            }
                        }
                    }
                }

                float bestScore = improveHiring ? -5f : 0f;
                Staff bestStaff = null;
                float bestRoleAvg = 0f;
                int bestRolePot = 0;

                foreach (Staff staff in DataHandler.staffers.staffers)
                {
                    if (staff == null)
                    {
                        continue;
                    }

                    bool isProfileApplying = includePlayer && profileStaffId == staff.id && staffRole == StaffContract.StaffRole.headCoach;
                    if (!isProfileApplying)
                    {
                        if (staff.setForRetirement)
                        {
                            continue;
                        }
                        if (!includePlayer && profileStaffId == staff.id)
                        {
                            continue;
                        }
                        if (staffRole != StaffContract.StaffRole.headCoach && profileStaffId == staff.id)
                        {
                            continue;
                        }
                        if (staff.DisinterestedDueToRecentlySigningNewContract())
                        {
                            continue;
                        }
                        if (__instance.personInterests.Find(x => x.staffId == staff.id) != null)
                        {
                            continue;
                        }
                        if (Math.Abs(__instance.reputation - staff.reputation) > 9)
                        {
                            continue;
                        }
                        CareerInterest ci = staff.careerInterests?.Find(x => x.roleType == staffRole);
                        if (ci == null || ci.roleInterest < 10)
                        {
                            continue;
                        }
                    }

                    StaffContract candContract = staff.GetStaffContract();
                    bool isValidContract = candContract != null && candContract.IsValid();
                    if (isValidContract && candContract.rejectAllStaffOffers)
                    {
                        continue;
                    }

                    // Bugfix: never let a team bid on or hunt its own current staffer
                    if (isValidContract && candContract.teamId == __instance.id)
                    {
                        continue;
                    }

                    // Optional user staff protection
                    if (protectUserStaff &&
                        profileTeamId > 0 &&
                        staff.id != profileStaffId &&
                        isValidContract &&
                        candContract.teamId == profileTeamId)
                    {
                        continue;
                    }

                    bool isFixed = isValidContract && candContract.IsFixed();
                    Team candTeam = (isValidContract && candContract.teamId > 0)
                        ? DataHandler.FindTeamById(candContract.teamId)
                        : null;

                    if (profileStaffId != staff.id && isFixed && candTeam != null)
                    {
                        int maxOffer = __instance.CalculateMaxOfferForStaff(staff);
                        if (candTeam.CalculateMinOfferForStaff(staff) > maxOffer)
                        {
                            continue;
                        }
                    }

                    if (improveHiring && !isProfileApplying)
                    {
                        if (isFixed && candTeam != null &&
                            !StaffStabilityLogic.CanAiPoachEmployedStaff(
                                staff.GetMonthsSinceNewContract(),
                                __instance.reputation,
                                candTeam.reputation,
                                isFixedContract: true,
                                IsContractExpiringSoon(candContract)))
                        {
                            continue;
                        }

                        if (staff.CalculateStaffContractInterest(__instance) < 0f)
                        {
                            continue;
                        }
                    }

                    float score;
                    float roleAvg = 0f;
                    int rolePot = 0;

                    if (improveHiring)
                    {
                        roleAvg = GetRoleSkillAvg(staff, staffRole);
                        rolePot = staff.GetPotentialForRole(staffRole);
                        int roleInterestVal = staff.careerInterests?.Find(x => x.roleType == staffRole)?.roleInterest ?? 10;
                        int langSkill = staff.languagesSpoken?.Find(x => x.languageId == __instance.teamCohesion.mainLanguage)?.languageSkill ?? 0;
                        bool isPeerOrBetterPoach = isFixed && candTeam != null && candTeam.reputation >= __instance.reputation - 1;

                        score = StaffStabilityLogic.ComputeStaffCandidateScore(
                            roleAvg,
                            rolePot,
                            roleInterestVal,
                            langSkill,
                            __instance.reputation,
                            staff.reputation,
                            isFreeAgentOrNonFixed: !isFixed,
                            isPeerOrBetterTeamPoach: isPeerOrBetterPoach,
                            isProfileApplying: isProfileApplying);
                    }
                    else
                    {
                        float freeAgentBonus = !isFixed ? 1f : 0f;
                        int langSkill = staff.languagesSpoken?.Find(x => x.languageId == __instance.teamCohesion.mainLanguage)?.languageSkill ?? 0;
                        int roleInterestVal = staff.careerInterests?.Find(x => x.roleType == staffRole)?.roleInterest ?? 0;
                        score = Mathf.Lerp(0f, 4f, (float)langSkill / 20f)
                            + Mathf.Lerp(0f, 50f, (float)roleInterestVal / 20f)
                            + freeAgentBonus * 5f;
                        if (profileStaffId == staff.id)
                        {
                            int repBonus = 8 + (staff.reputation - __instance.reputation) * 5;
                            if (repBonus > 0)
                            {
                                score += repBonus;
                            }
                        }
                        else
                        {
                            score += 8 - Math.Abs(__instance.reputation - staff.reputation) * 5;
                        }
                    }

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestStaff = staff;
                        bestRoleAvg = roleAvg;
                        bestRolePot = rolePot;
                    }
                }

                if (bestStaff == null)
                {
                    continue;
                }

                if (improveHiring &&
                    requireClearUpgrade &&
                    incumbent != null &&
                    !(includePlayer && bestStaff.id == profileStaffId))
                {
                    float incRoleAvg = GetRoleSkillAvg(incumbent, staffRole);
                    int incRolePot = incumbent.GetPotentialForRole(staffRole);
                    if (!StaffStabilityLogic.IsClearStaffUpgrade(
                        bestRoleAvg,
                        bestRolePot,
                        incRoleAvg,
                        incRolePot,
                        staffRole == StaffContract.StaffRole.headCoach))
                    {
                        continue;
                    }
                }

                PersonInterest personInterest = new PersonInterest
                {
                    staffId = bestStaff.id,
                    staffRoleInterest = staffRole,
                    teamPatience = 100,
                    personPatience = 100
                };

                StaffContract staffContract2 = DataHandler.FindStaffContractByStaff(bestStaff.id);
                if (staffContract2 != null && staffContract2.IsFixed())
                {
                    object bidResult = CalculateInitialBidOnStaffMethod?.Invoke(__instance, new object[] { personInterest });
                    if (bidResult is int bid)
                    {
                        personInterest.buyoutPrice = bid;
                    }
                }

                if (profileStaffId != bestStaff.id &&
                    staffContract2 != null &&
                    staffContract2.IsValid() &&
                    staffContract2.IsFixed() &&
                    staffContract2.teamId == profileTeamId)
                {
                    personInterest.bidStatus = PersonInterest.InterestBidStatus.bidMade;
                    EmailFunctions.PopulateAndSendMail(new Email
                    {
                        type = EmailFunctions.EmailType.buyoutOffered,
                        senderName = __instance.name,
                        senderAddress = __instance.name,
                        senderDomainNumber = __instance.id,
                        senderLogoType = Email.LogoType.team,
                        teamId = __instance.id,
                        personInterest = personInterest,
                        mustRespond = true
                    });
                }
                else
                {
                    if (personInterest.staffId != profileStaffId &&
                        staffContract2 != null &&
                        staffContract2.IsValid() &&
                        staffContract2.teamId == profileTeamId)
                    {
                        EmailFunctions.PopulateAndSendMail(new Email
                        {
                            type = EmailFunctions.EmailType.contractOfferedToNonFixedPerson,
                            staffId = staffContract2.staffId,
                            teamId = __instance.id,
                            senderName = __instance.GetTeamSenderName(profileTeam: true),
                            senderAddress = __instance.name,
                            senderDomainNumber = __instance.id,
                            senderLogoType = Email.LogoType.team,
                            mustRespond = false
                        });
                    }

                    personInterest.daysUntilResponse = UnityEngine.Random.Range(6, 10);
                    personInterest.staffContractOffer = RegenFunctions.CreateContractForStaff(bestStaff, __instance, staffRole);
                    personInterest.bidStatus = PersonInterest.InterestBidStatus.awaitingFinalResponse;
                }

                __instance.personInterests.Add(personInterest);
            }

            return false;
        }
    }
}
