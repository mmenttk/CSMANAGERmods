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

            float mapMult = Lerp(0.90f, 1.07f, Clamp01((mapComfort - 1f) / 99f));
            float cohMult = Lerp(0.90f, 1.06f, Clamp01((teamCohesion - 1f) / 99f));
            float moodMult = Lerp(0.91f, 1.06f, Clamp01((totalMood - 1f) / 99f));
            val += baseSkill * ((mapMult - 1f) + (cohMult - 1f) + (moodMult - 1f));

            if (isIgl && !isMentalSkill && !removeIglNerf)
            {
                val *= 0.9f;
            }

            float burnT = (float)Math.Pow(Clamp01(burnoutNormalized), 1.5);
            float burnMult = Lerp(1f, 0.80f, burnT);
            val += baseSkill * (burnMult - 1f);

            val += flatJitterNeg1To1 * 0.85f;

            // Centered consistency around 1.0 instead of vanilla's [0.5, 1.0] penalty-only cliff
            float spread = Lerp(0.14f, 0.03f, Clamp01((consistency - 1f) / 19f));
            float consMult = Clamp(1f + (Clamp01(consistencyRand01) * 2f - 1f) * spread, 0.85f, 1.12f);
            val *= consMult;

            int rounded = (int)Math.Round(Clamp(val, 1.1f, 20f));
            return Math.Max(1, Math.Min(20, rounded));
        }

        public static float DampenRoundMoodDelta(float vanillaDelta) => vanillaDelta * 0.45f;

        public static float ComputeHitChanceSkillFactor(float skillsAverage) =>
            Lerp(0.86f, 1.09f, Clamp01(skillsAverage / 20f));
    }
}
