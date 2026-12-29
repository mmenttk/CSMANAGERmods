using System;

namespace MatchEngineFixesAndBalance.Core
{
    /// <summary>
    /// Pure, Unity-free math for realistic CS Manager match variance and anti-snowball balance.
    /// Shared with unit tests.
    /// </summary>
    public static class MatchBalanceLogic
    {
        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static float Clamp01(float value) => Clamp(value, 0f, 1f);

        private static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);

        public static int ComputeEffectiveSkill(
            float baseSkill,
            float rolePenalty,
            float roleJitter01,
            int mapComfort,
            float teamCohesion,
            float totalMood,
            float burnoutNormalized,
            float consistency,
            bool isIgl,
            bool isMentalSkill,
            bool removeIglNerf,
            float flatJitterNeg1To1,
            float consistencyRand01)
        {
            float roleMod = rolePenalty * 0.75f * (0.9f + 0.2f * Clamp01(roleJitter01));
            float val = baseSkill - roleMod;

            float mapMult = Lerp(0.96f, 1.03f, Clamp01((mapComfort - 1f) / 99f));
            float cohMult = Lerp(0.96f, 1.03f, Clamp01((teamCohesion - 1f) / 99f));
            // Keep visible mood dropping naturally (for 2D UI & AI <70 timeout triggers)
            // while tightening its skill multiplier so slumps don't snowball into unbreakable streaks.
            float moodMult = Lerp(0.97f, 1.02f, Clamp01((totalMood - 1f) / 99f));
            val += baseSkill * ((mapMult - 1f) + (cohMult - 1f) + (moodMult - 1f));

            if (isIgl && !isMentalSkill && !removeIglNerf)
            {
                val *= 0.9f;
            }

            float burnT = (float)Math.Pow(Clamp01(burnoutNormalized), 1.5);
            float burnMult = Lerp(1f, 0.88f, burnT);
            val += baseSkill * (burnMult - 1f);

            val += flatJitterNeg1To1 * 0.85f;

            // Centered consistency around 1.0 instead of vanilla's [0.5, 1.0] penalty-only cliff
            float spread = Lerp(0.14f, 0.03f, Clamp01((consistency - 1f) / 19f));
            float consMult = Clamp(1f + (Clamp01(consistencyRand01) * 2f - 1f) * spread, 0.85f, 1.12f);
            val *= consMult;

            int rounded = (int)Math.Round(Clamp(val, 1.1f, 20f));
            return Math.Max(1, Math.Min(20, rounded));
        }

        public static float DampenRoundMoodDelta(float vanillaDelta) => vanillaDelta * 0.20f;

        /// <summary>
        /// Lowered composure mood floor (10.8–26.0 instead of 16.5–45.0) so players visibly drop
        /// into yellow/red and AI teams drop below 70 avg mood to trigger timeouts naturally.
        /// </summary>
        public static float ComputeComposureMoodFloor(float composure) =>
            Clamp(composure * 0.8f + 10f, 10f, 26f);

        public static float ComputeQuickSimCoverChance(
            float movement,
            float overview,
            float decisions,
            bool isEffectivelyAttacking,
            bool applySideBalance,
            float laneDefendDifficulty,
            bool applyMapBalance,
            bool isSniper = false)
        {
            float baseChance = movement / 160f + overview / 160f + decisions / 80f;
            if (applySideBalance)
            {
                baseChance += isEffectivelyAttacking ? -0.03f : 0.12f;
                if (isSniper)
                {
                    baseChance += 0.16f;
                }
            }
            if (applyMapBalance && !isEffectivelyAttacking)
            {
                float diff = Clamp(laneDefendDifficulty, 1f, 10f);
                float slope = diff <= 5.0f ? 0.022f : 0.010f;
                float mapDelta = Clamp((5.0f - diff) * slope, -0.06f, 0.055f);
                baseChance += mapDelta;
            }
            return Clamp(baseChance, 0.05f, 0.85f);
        }

        public static float ComputeNormalizedUtilityScore(float totalCarriedScore, int aliveFightersCount)
        {
            if (aliveFightersCount <= 0 || totalCarriedScore <= 0f)
            {
                return 0f;
            }
            float avg = totalCarriedScore / aliveFightersCount;
            float teamScale = 1f + Math.Min(aliveFightersCount - 1, 2) * 0.25f;
            return Clamp(avg * teamScale, 0f, 1.8f);
        }

        public static (float defenseHoldBonus, float attackHoldBonus) ComputeQuickSimHoldUtilityAdjustments(
            bool isPrePlant,
            bool applySideBalance,
            float laneDefendDifficulty,
            bool applyMapBalance)
        {
            if (!isPrePlant)
            {
                return (0f, 0f);
            }

            float defBonus = applySideBalance ? 2.55f : 0f;
            float atkBonus = 0f;

            if (applyMapBalance)
            {
                float diffDelta = 5.0f - Clamp(laneDefendDifficulty, 1f, 10f);
                if (diffDelta >= 0f)
                {
                    // Cap extreme CT outlier lanes (e.g. Dust2 B=1) so they don't skew balanced maps heavily CT
                    float ctDelta = Math.Min(diffDelta, 2.6f);
                    defBonus += ctDelta * 1.05f;
                }
                else
                {
                    atkBonus += (-diffDelta) * 0.10f;
                    defBonus = Math.Max(0f, defBonus + diffDelta * 0.10f);
                }
            }

            return (Clamp(defBonus, 0f, 8f), Clamp(atkBonus, 0f, 3f));
        }

        public static float ComputePostPlantEmptySiteDefuseChance(bool hasDefuseKit, int postPlantFights)
        {
            float baseChance = hasDefuseKit ? 0.90f : 0.72f;
            float timePenalty = Math.Max(0, postPlantFights - 1) * (hasDefuseKit ? 0.06f : 0.15f);
            return Clamp(baseChance - timePenalty, 0.30f, 0.95f);
        }

        public static int ComputeEcoReserve(bool isAttacking, int lossBonus, bool isPrimarySniper)
        {
            int nextLossBonus = Math.Min(3400, Math.Max(1400, lossBonus) + 500);
            int targetBank = (isAttacking ? 3500 : 3800) + (isPrimarySniper ? 600 : 0);
            return Math.Max(0, targetBank - nextLossBonus);
        }

        public static float ComputeFullBuyThreshold(bool isAttacking, int lossBonus)
        {
            if (lossBonus >= 2900)
            {
                return isAttacking ? 3300f : 3500f;
            }
            if (lossBonus >= 2400)
            {
                return isAttacking ? 3450f : 3650f;
            }
            return isAttacking ? 3550f : 3750f;
        }

        public static bool ShouldForceBuyAfterPistolLoss(bool previousWasPistolRound, bool isAttacking, float rand01)
        {
            if (!previousWasPistolRound)
            {
                return false;
            }
            float chance = isAttacking ? 0.55f : 0.50f;
            return rand01 <= chance;
        }

        public static float ComputeQuickSimSniperDistanceScale(bool isQuickSim) =>
            isQuickSim ? 0.22f : 0.20f;

        public static float ComputeQuickSimWeaponDistanceScale(bool isQuickSim, bool isSniper, bool isPistolOrSmg)
        {
            if (isSniper)
            {
                return isQuickSim ? 0.22f : 0.20f;
            }
            if (isQuickSim && isPistolOrSmg)
            {
                // Eco / force-buy pistol & SMG setups play close-quarters angles/rushes instead of 20m rifle duels
                return 0.55f;
            }
            return 1.0f;
        }

        public static float ComputeBaseHitChanceCap(bool isSniper, float weaponAccuracy)
        {
            if (!isSniper)
            {
                return 0.80f;
            }
            return Clamp(0.80f + (weaponAccuracy - 36f) * 0.0045f, 0.80f, 0.90f);
        }

        public static float ComputeHeadshotRatio(float shootRecoil, bool isSniper)
        {
            float t = Clamp01(shootRecoil / 2f);
            if (isSniper)
            {
                return Lerp(0.75f, 0.30f, t) * 0.15f;
            }
            return Lerp(0.50f, 0.22f, t);
        }

        public static float CapFightRound2ShotCooldown(float currentCooldown) =>
            currentCooldown > 0.35f ? 0.25f : currentCooldown;

        public static float ComputeQuickSimRoundExecutionFactor(float rand01) =>
            Lerp(0.83f, 1.17f, Clamp01(rand01));

        public static bool ShouldUpgradeCarriedSmg(
            bool isFullBuy,
            bool isPrimarySmg,
            int weaponTier,
            int playerMoney,
            bool isAttacking)
        {
            if (!isFullBuy || !isPrimarySmg || weaponTier > 3)
            {
                return false;
            }
            int minUpgradeCash = isAttacking ? 3700 : 4100;
            return playerMoney >= minUpgradeCash;
        }

        public static float ComputeHitChanceSkillFactor(float skillsAverage) =>
            Lerp(0.90f, 1.06f, Clamp01(skillsAverage / 20f));

        public static int CompareRecentMatchDesc(
            int year1, int month1, int day1, int hour1, int id1,
            int year2, int month2, int day2, int hour2, int id2)
        {
            int cmp = year2.CompareTo(year1);
            if (cmp != 0) return cmp;
            cmp = month2.CompareTo(month1);
            if (cmp != 0) return cmp;
            cmp = day2.CompareTo(day1);
            if (cmp != 0) return cmp;
            cmp = hour2.CompareTo(hour1);
            if (cmp != 0) return cmp;
            return id2.CompareTo(id1);
        }

        // Profile.StatTopSort: 0=all, 1=top50, 2=top30, 3=top10
        public static bool IsCareerStatEligible(int filterRank, int opponentRank) => filterRank switch
        {
            0 => true,
            1 => opponentRank >= 1,
            2 => opponentRank >= 2,
            3 => opponentRank == 3,
            _ => false
        };

        public static float Compute2DUtilityLeftTimingScore(float teamSmokesAndMolliesRemaining) =>
            Clamp01(teamSmokesAndMolliesRemaining / 10f);

        public static float Compute2DOffensiveUtilityThrowScore(
            float vanillaScore,
            float timingScore,
            float utilityTimeBias,
            float alreadyThrownDivider,
            int throwersAssigned,
            bool isPlaybook,
            bool isOffensiveIntention)
        {
            if (isPlaybook || !isOffensiveIntention)
            {
                return vanillaScore;
            }
            // Preserve friendly-fire / LOS block (-1000f penalty in vanilla) and already-positive throws
            if (vanillaScore > 0f || vanillaScore < -500f)
            {
                return vanillaScore;
            }
            if (throwersAssigned > 0 || alreadyThrownDivider > 1.25f)
            {
                return vanillaScore;
            }

            float div = Math.Max(1f, alreadyThrownDivider);
            return (timingScore - utilityTimeBias + 0.55f) / div - 0.12f;
        }

        public static bool ShouldTargetSpottedEnemyTile(float overviewPower, float rand01)
        {
            float chance = Clamp01(0.50f + 0.35f * Clamp01(overviewPower));
            if (chance > 0.85f) chance = 0.85f;
            if (chance < 0.50f) chance = 0.50f;
            return rand01 <= chance;
        }

        public static float ComputeIglCallingRating(
            float primaryLeadership,
            float primaryOverview,
            float primaryDecisions,
            float secondaryLeadership,
            float secondaryOverview,
            float secondaryDecisions,
            bool hasSecondaryIgl)
        {
            float primary = Clamp(primaryLeadership, 1f, 20f) * 0.40f
                + Clamp(primaryOverview, 1f, 20f) * 0.35f
                + Clamp(primaryDecisions, 1f, 20f) * 0.25f;
            if (!hasSecondaryIgl)
            {
                return primary;
            }
            float secondary = Clamp(secondaryLeadership, 1f, 20f) * 0.40f
                + Clamp(secondaryOverview, 1f, 20f) * 0.35f
                + Clamp(secondaryDecisions, 1f, 20f) * 0.25f;
            return primary * 0.78f + secondary * 0.22f;
        }

        public static float ComputeIglExecutionMultiplier(float iglCallingRating, float teamDecisionPower)
        {
            float staticPart = Clamp((iglCallingRating - 10.5f) / 9.5f, -1f, 1f) * 0.042f;
            float roundCallPart = Clamp((teamDecisionPower - 0.42f) / 0.40f, -1f, 1f) * 0.013f;
            return Clamp(1f + staticPart + roundCallPart, 0.955f, 1.055f);
        }

        public static float ComputeEnhancedOverviewPower(float vanillaOverviewPower, float teamDecisionPower)
        {
            float decNorm = Clamp(teamDecisionPower * 1.15f, 0f, 1f);
            return Clamp(Clamp01(vanillaOverviewPower) * 0.60f + decNorm * 0.40f, 0.05f, 1f);
        }

        public static float ComputeIglFastRotateBonus(float teamDecisionPower) =>
            Clamp((teamDecisionPower - 0.42f) * 0.45f, -0.12f, 0.18f);

        public static float ComputeIglLossMoodShield(float primaryLeadership)
        {
            if (primaryLeadership >= 10.5f)
            {
                return Lerp(1.00f, 0.65f, (primaryLeadership - 10.5f) / 9.5f);
            }
            return Lerp(1.15f, 1.00f, (primaryLeadership - 1f) / 9.5f);
        }
    }
}
