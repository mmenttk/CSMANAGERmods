using System;

namespace BetterTransfers.Core
{
    /// <summary>
    /// Pure, Unity-free AI staff stability logic fixing vanilla CS Manager 1.12013's
    /// staff revolving door:
    /// - DashboardManager.AiFireStaff sorting DESCENDING (firing the BEST staffer) on a 50% coin flip
    /// - DashboardManager.UpdateJobSecurity inverted Lerp &amp; no Head Coach honeymoon
    /// - Team.FillStaffTransferInterests ignoring staff skill/potential, self-bidding,
    ///   skipping contract interest, and 6-month AI-to-AI poaching dominoes.
    /// </summary>
    public static class StaffStabilityLogic
    {
        public enum RoleKind
        {
            HeadCoach = 0,
            AssistantCoach = 1,
            Analyst = 2,
            PerformanceCoach = 3,
            Scout = 4,
            HeadOfAcademy = 5
        }

        public static float ComputeCoachSackWeeklyChance(float jobSecurity, int coachMonthsOnTeam)
        {
            if (jobSecurity >= 0.35f)
            {
                return 0f;
            }

            if (coachMonthsOnTeam < 4)
            {
                return 0f;
            }

            if (coachMonthsOnTeam < 6)
            {
                return jobSecurity < 0.08f ? 0.005f : 0f;
            }

            float js = Math.Max(0f, Math.Min(0.35f, jobSecurity));
            float baseChance;
            if (js < 0.20f)
            {
                float t = js / 0.20f;
                baseChance = 0.030f + (0.008f - 0.030f) * t;
            }
            else
            {
                float t = (js - 0.20f) / 0.15f;
                baseChance = 0.008f + (0.002f - 0.008f) * t;
            }

            if (coachMonthsOnTeam < 12)
            {
                baseChance *= 0.5f;
            }

            return baseChance;
        }

        public static float GetRoleSkillAverage(
            RoleKind role,
            float tactical,
            float mental,
            float discipline,
            float motivation,
            float youngsters,
            float judgingAbility,
            float judgingPotential)
        {
            switch (role)
            {
                case RoleKind.HeadCoach:
                case RoleKind.AssistantCoach:
                case RoleKind.HeadOfAcademy:
                    return (tactical + mental + discipline + motivation + youngsters) / 5f;
                case RoleKind.Analyst:
                    return (tactical + discipline + youngsters) / 3f;
                case RoleKind.PerformanceCoach:
                    return (mental + motivation + youngsters) / 3f;
                case RoleKind.Scout:
                    return (judgingAbility + judgingPotential) / 2f;
                default:
                    return (tactical + mental + discipline + motivation + youngsters) / 5f;
            }
        }

        public static bool ShouldAiConsiderReleasingSupportStaff(
            int staffMonthsOnTeam,
            int staffRep,
            int teamRep,
            float staffRoleSkillAvg)
        {
            if (staffMonthsOnTeam < 18)
            {
                return false;
            }

            if (staffRep <= teamRep - 5)
            {
                return true;
            }

            if (teamRep >= 14 && staffRoleSkillAvg < 10.5f)
            {
                return true;
            }

            if (teamRep >= 10 && staffRoleSkillAvg < 7.5f)
            {
                return true;
            }

            return staffRoleSkillAvg < 5.0f;
        }

        public static bool ShouldAiHuntReplacementForFilledRole(
            int incumbentMonthsOnTeam,
            bool isHeadCoach,
            bool incumbentRetiring,
            bool contractExpiringSoon,
            float dailyRoll)
        {
            if (incumbentRetiring || contractExpiringSoon)
            {
                return true;
            }

            if (isHeadCoach && incumbentMonthsOnTeam < 18)
            {
                return false;
            }

            if (!isHeadCoach && incumbentMonthsOnTeam < 12)
            {
                return false;
            }

            return dailyRoll <= 0.00025f;
        }

        public static bool CanAiPoachEmployedStaff(
            int staffMonthsOnTeam,
            int hiringTeamRep,
            int currentTeamRep,
            bool isFixedContract,
            bool contractExpiringSoon)
        {
            if (!isFixedContract || contractExpiringSoon)
            {
                return true;
            }

            if (staffMonthsOnTeam >= 18)
            {
                return true;
            }

            if (hiringTeamRep >= currentTeamRep + 4 && staffMonthsOnTeam >= 10)
            {
                return true;
            }

            return false;
        }

        public static bool IsClearStaffUpgrade(
            float candRoleAvg,
            int candRolePotential,
            float incRoleAvg,
            int incRolePotential,
            bool isHeadCoach)
        {
            float minGain = isHeadCoach ? 2.5f : 2.0f;
            if (candRoleAvg >= incRoleAvg + minGain)
            {
                return true;
            }

            return candRoleAvg >= incRoleAvg + (minGain - 0.75f) &&
                   candRolePotential >= incRolePotential + 2;
        }

        public static float ComputeStaffCandidateScore(
            float roleSkillAvg,
            int rolePotential,
            int roleInterest,
            int languageSkill,
            int teamRep,
            int staffRep,
            bool isFreeAgentOrNonFixed,
            bool isPeerOrBetterTeamPoach,
            bool isProfileApplying)
        {
            float score = 0f;
            score += Math.Max(0f, Math.Min(20f, roleSkillAvg)) * 2.5f;
            score += Math.Max(0, Math.Min(10, rolePotential)) * 1.2f;
            score += Math.Max(0f, Math.Min(20f, roleInterest)) * 1.0f;
            score += Math.Max(0f, Math.Min(20f, languageSkill)) * 0.3f;
            score += isFreeAgentOrNonFixed ? 16f : 0f;

            if (!isFreeAgentOrNonFixed && isPeerOrBetterTeamPoach)
            {
                score -= 8f;
            }

            if (isProfileApplying)
            {
                int repBonus = 8 + (staffRep - teamRep) * 3;
                if (repBonus > 0)
                {
                    score += repBonus;
                }
                score += 20f;
            }
            else
            {
                score += 8f - Math.Abs(teamRep - staffRep) * 2.5f;
            }

            return score;
        }

        public static int MonthsUntilDate(int currentYear, int currentMonth, int targetYear, int targetMonth)
        {
            return (targetYear - currentYear) * 12 + (targetMonth - currentMonth);
        }
    }
}
