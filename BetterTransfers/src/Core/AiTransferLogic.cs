using System;

namespace BetterTransfers.Core
{
    /// <summary>
    /// Pure, Unity-free transfer evaluation math fixing vanilla CS Manager 1.12013 bugs:
    /// - Team.GetCommonPlayerScore passing absoluteNumber: true (rewarding below-ideal skill)
    /// - Team.FillPlayerTransferInterests sniper role score corruption (num15 -= (num14 -= bonus))
    /// - Downgrade-signing guard for full 5-man AI rosters in CalmAiVultures.
    /// </summary>
    public static class AiTransferLogic
    {
        public static float ComputeSkillScoreFactor(float signedSkillDiff)
        {
            if (signedSkillDiff >= 0f)
            {
                return 1f + signedSkillDiff * 0.004f;
            }
            float deficit = Math.Min(40f, -signedSkillDiff);
            return 1f - (deficit / 40f);
        }

        public static float ComputeAgeAndPotentialAdjustment(float signedSkillDiff, float signedPotentialDiff, int age)
        {
            float bonus = 0f;
            if (age <= 23 && signedPotentialDiff > signedSkillDiff)
            {
                float upside = Math.Min(40f, signedPotentialDiff - signedSkillDiff) / 40f;
                float youthWeight = Math.Max(0f, Math.Min(1f, (24f - age) / 6f));
                bonus = upside * youthWeight * 1.5f;
            }

            float drag = 0f;
            if (age >= 29 && signedSkillDiff < 0f)
            {
                drag = Math.Min(1.5f, (age - 28) * 0.35f) * Math.Min(1f, -signedSkillDiff / 20f);
            }

            return bonus - drag;
        }

        public static float ComputeListedBargainFactor(float signedSkillDiff, float repScale, float priceRatio)
        {
            if (signedSkillDiff <= 0f)
            {
                return 0f;
            }
            float num17 = Math.Max(0f, Math.Min(1f, repScale)) - Math.Max(0f, Math.Min(1f, priceRatio));
            return Math.Max(0f, Math.Min(1f, signedSkillDiff / 20f)) * num17;
        }

        public static float ComputeEffectiveTalent(float practicalSkill, float totalPotential, int age)
        {
            float upside = Math.Max(0f, totalPotential - practicalSkill);
            float youthWeight = age <= 24 ? Math.Max(0f, Math.Min(1f, (25f - age) / 7f)) : 0f;
            return practicalSkill + upside * 0.35f * youthWeight;
        }

        public static bool IsDowngradeSigning(
            float candSkill,
            float candPotential,
            int candAge,
            float starterSkill,
            float starterPotential,
            int starterAge,
            bool starterLeavingOrListed)
        {
            if (starterLeavingOrListed)
            {
                return false;
            }
            float candEff = ComputeEffectiveTalent(candSkill, candPotential, candAge);
            float starterEff = ComputeEffectiveTalent(starterSkill, starterPotential, starterAge);
            return candSkill < starterSkill - 2f && candEff < starterEff;
        }

        public static void AdjustRoleScores(
            ref float regularScore,
            ref float iglScore,
            ref float sniperScore,
            float greatOfferBonus)
        {
            if (regularScore >= iglScore && regularScore >= sniperScore)
            {
                iglScore -= greatOfferBonus;
                sniperScore -= greatOfferBonus;
            }
            else if (iglScore >= regularScore && iglScore >= sniperScore)
            {
                regularScore -= greatOfferBonus;
                sniperScore -= greatOfferBonus;
            }
            else
            {
                regularScore -= greatOfferBonus;
                iglScore -= greatOfferBonus;
            }
        }
    }
}
