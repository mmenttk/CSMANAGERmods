using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterRatingsAndAwards.Core
{
    public static class AwardTiers
    {
        public const string Auto = "auto";
        public const string Major = "major";
        public const string SuperElite = "superElite";
        public const string BigEvent = "bigEvent";
        public const string Medium = "medium";
        public const string Minor = "minor";
        public const string None = "none";
    }

    public sealed class AwardRuleConfig
    {
        public int template;
        public string awardTier = AwardTiers.Auto;
        public float weightOverride;
        public int mvpCountOverride = -1;
        public int evpCountOverride = -1;
    }

    public sealed class TournamentMvpCandidate
    {
        public int PlayerId;
        public int TeamId;
        public int TeamPlacement = 8;
        public float OverallRating;
        public float PlayoffRating;
        public float GrandFinalRating;
        public int TotalMaps;
        public int PlayoffMaps;
        public int GrandFinalMaps;
        public float Adr;
        public float OpeningKillDiffPerRound;
    }

    public sealed class Top20Candidate
    {
        public int PlayerId;
        public float Top10Rating;
        public int Top10Matches;
        public float Top30Rating;
        public int Top30Matches;
        public float AllRating;
        public int AllMatches;
        public float BigEventRating;
        public int BigEventMatches;
        public float WeightedMvpPoints;
        public float WeightedEvpPoints;
        public float WeightedWinPoints;
        public int MvpCount;
        public int EvpCount;
    }

    /// <summary>
    /// Pure, Unity-free competitive rating, prestige-tiered MVP/EVP selection,
    /// and HLTV-style Top 20 Players of the Year formulas. Shared with unit tests.
    /// </summary>
    public static class RatingAndAwardsLogic
    {
        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        /// <summary>
        /// True HLTV Rating 2.1-style calibration (mean ~1.00–1.01, normalizing CS Manager's
        /// 27-damage assist threshold and avoiding Impact double-counting).
        /// Uses KPR, DPR, ADR, estimated KAST, and multi-kill + opening/assist Impact.
        /// </summary>
        public static float ComputeRating21(
            int rounds,
            int kills,
            int deaths,
            int assists,
            int flashAssists,
            int damage,
            int oneKs,
            int twoKs,
            int threeKs,
            int fourKs,
            int fiveKs,
            int openingKills,
            int openingDeaths)
        {
            if (rounds <= 0)
            {
                return 0f;
            }

            float r = rounds;
            float kpr = kills / r;
            float dpr = deaths / r;
            float adr = damage / r;
            // CS Manager awards assists at 27 damage vs CS2's 41 damage (~+43% more assists)
            float apr = (assists * 0.70f + 0.65f * flashAssists) / r;

            int roundsWithKill = oneKs + twoKs + threeKs + fourKs + fiveKs;
            if (roundsWithKill <= 0 && kills > 0)
            {
                roundsWithKill = Math.Min(rounds, (int)Math.Round(kills * 0.72f));
            }
            else
            {
                roundsWithKill = Math.Min(rounds, Math.Max(0, roundsWithKill));
            }

            float pK = Clamp(roundsWithKill / r, 0f, 1f);
            float pS = Clamp((rounds - deaths) / r, 0f, 1f);
            float pA = Clamp(apr, 0f, 1f);
            float pT = Clamp(0.18f * dpr, 0f, 0.22f);
            float estKast = Clamp(1f - (1f - pK) * (1f - pS) * (1f - pA) * (1f - pT), 0.15f, 1.0f);

            float multiKillRate = (twoKs + 2.5f * threeKs + 4.5f * fourKs + 7.0f * fiveKs) / r;
            float okpr = openingKills / r;
            float odpr = openingDeaths / r;

            float impact = 1.45f * kpr + 0.35f * apr - 0.20f + 0.45f * multiKillRate + 0.85f * (okpr - 0.55f * odpr);
            float raw = 0.0073f * (estKast * 100f) + 0.3591f * kpr - 0.5329f * dpr + 0.2372f * impact + 0.0032f * adr + 0.1390f;

            return (float)Math.Round(Clamp(raw, 0.05f, 3.00f), 2);
        }

        public static string ResolveAwardTier(
            AwardRuleConfig rule,
            int template,
            int reputation,
            int stickerMoneyHigh,
            bool isMajorTemplate)
        {
            if (rule != null && !string.IsNullOrEmpty(rule.awardTier) &&
                !string.Equals(rule.awardTier, AwardTiers.Auto, StringComparison.OrdinalIgnoreCase))
            {
                return rule.awardTier;
            }

            if (isMajorTemplate || stickerMoneyHigh > 0)
            {
                return AwardTiers.Major;
            }
            if (reputation >= 18)
            {
                return AwardTiers.SuperElite;
            }
            if (reputation >= 14)
            {
                return AwardTiers.BigEvent;
            }
            if (reputation >= 11)
            {
                return AwardTiers.Medium;
            }
            if (reputation >= 8)
            {
                return AwardTiers.Minor;
            }
            return AwardTiers.None;
        }

        public static float GetTierPrestigeWeight(string tier, float weightOverride = 0f)
        {
            if (weightOverride > 0f)
            {
                return Clamp(weightOverride, 0.05f, 1.50f);
            }

            if (string.Equals(tier, AwardTiers.Major, StringComparison.OrdinalIgnoreCase)) return 1.00f;
            if (string.Equals(tier, AwardTiers.SuperElite, StringComparison.OrdinalIgnoreCase)) return 0.85f;
            if (string.Equals(tier, AwardTiers.BigEvent, StringComparison.OrdinalIgnoreCase)) return 0.65f;
            if (string.Equals(tier, AwardTiers.Medium, StringComparison.OrdinalIgnoreCase)) return 0.40f;
            if (string.Equals(tier, AwardTiers.Minor, StringComparison.OrdinalIgnoreCase)) return 0.20f;
            return 0.00f;
        }

        public static (int mvpCount, int evpCount) GetAwardCountsForTier(
            string tier,
            int mvpOverride = -1,
            int evpOverride = -1)
        {
            int mvp = 0;
            int evp = 0;

            if (string.Equals(tier, AwardTiers.Major, StringComparison.OrdinalIgnoreCase))
            {
                mvp = 1;
                evp = 7;
            }
            else if (string.Equals(tier, AwardTiers.SuperElite, StringComparison.OrdinalIgnoreCase))
            {
                mvp = 1;
                evp = 6;
            }
            else if (string.Equals(tier, AwardTiers.BigEvent, StringComparison.OrdinalIgnoreCase))
            {
                mvp = 1;
                evp = 5;
            }
            else if (string.Equals(tier, AwardTiers.Medium, StringComparison.OrdinalIgnoreCase))
            {
                mvp = 1;
                evp = 3;
            }
            else if (string.Equals(tier, AwardTiers.Minor, StringComparison.OrdinalIgnoreCase))
            {
                mvp = 0;
                evp = 2;
            }

            if (mvpOverride >= 0) mvp = mvpOverride;
            if (evpOverride >= 0) evp = evpOverride;
            return (mvp, evp);
        }

        /// <summary>
        /// Performance-based, playoff-weighted tournament MVP/EVP scoring with zero reputation bias.
        /// Champion receives a clean edge for MVP, while a historic runner-up carry can still beat them.
        /// </summary>
        public static float ScoreMvpCandidate(TournamentMvpCandidate c, bool forMvp)
        {
            if (c == null || c.TotalMaps <= 0)
            {
                return 0f;
            }

            float perfRating = c.PlayoffMaps > 0
                ? 0.45f * c.OverallRating + 0.55f * c.PlayoffRating
                : 0.90f * c.OverallRating;

            if (c.GrandFinalMaps > 0)
            {
                perfRating += 0.12f * (c.GrandFinalRating - c.OverallRating);
            }

            // Micro impact tie-breakers from ADR and opening duel differential
            if (c.Adr > 0f)
            {
                perfRating += Clamp((c.Adr - 74f) * 0.0012f, -0.04f, 0.05f);
            }
            perfRating += Clamp(c.OpeningKillDiffPerRound * 0.35f, -0.03f, 0.04f);

            // Sample-size confidence prevents a 1-map stand-in from stealing MVP
            float sampleFactor = Clamp(0.70f + 0.30f * Math.Min(1f, c.TotalMaps / 5f), 0.70f, 1.0f);

            float placementMult;
            if (forMvp)
            {
                if (c.TeamPlacement <= 1) placementMult = 1.11f;
                else if (c.TeamPlacement == 2) placementMult = 1.03f;
                else if (c.TeamPlacement <= 4) placementMult = 0.95f;
                else if (c.TeamPlacement <= 8) placementMult = 0.88f;
                else placementMult = 0.78f;
            }
            else
            {
                if (c.TeamPlacement <= 1) placementMult = 1.04f;
                else if (c.TeamPlacement == 2) placementMult = 1.02f;
                else if (c.TeamPlacement <= 4) placementMult = 0.99f;
                else if (c.TeamPlacement <= 8) placementMult = 0.94f;
                else placementMult = 0.85f;
            }

            return perfRating * sampleFactor * placementMult;
        }

        public static List<int> SelectTournamentAwards(
            List<TournamentMvpCandidate> candidates,
            int mvpCount,
            int evpCount,
            int honorableMentionCount = 0)
        {
            var result = new List<int>();
            if (candidates == null || candidates.Count == 0)
            {
                return result;
            }

            var eligible = candidates.Where(c => c != null && c.PlayerId > 0 && c.TotalMaps > 0).ToList();
            if (eligible.Count == 0)
            {
                return result;
            }

            var chosen = new HashSet<int>();

            // Pick MVP(s): require TotalMaps >= 2 whenever at least one candidate played 2+ maps
            if (mvpCount > 0)
            {
                var mvpPool = eligible.Any(c => c.TotalMaps >= 2)
                    ? eligible.Where(c => c.TotalMaps >= 2).ToList()
                    : eligible;

                var orderedMvps = mvpPool
                    .OrderByDescending(c => ScoreMvpCandidate(c, forMvp: true))
                    .ThenByDescending(c => c.TotalMaps)
                    .ThenBy(c => c.TeamPlacement)
                    .ToList();

                foreach (var m in orderedMvps)
                {
                    if (result.Count >= mvpCount) break;
                    if (chosen.Add(m.PlayerId))
                    {
                        result.Add(m.PlayerId);
                    }
                }
            }

            // Pick EVP(s) and honorable mentions
            int remaining = Math.Max(0, evpCount) + Math.Max(0, honorableMentionCount);
            if (remaining > 0)
            {
                var orderedEvps = eligible
                    .Where(c => !chosen.Contains(c.PlayerId))
                    .OrderByDescending(c => ScoreMvpCandidate(c, forMvp: false))
                    .ThenByDescending(c => c.TotalMaps)
                    .ThenBy(c => c.TeamPlacement)
                    .ToList();

                int added = 0;
                foreach (var e in orderedEvps)
                {
                    if (added >= remaining) break;
                    if (chosen.Add(e.PlayerId))
                    {
                        result.Add(e.PlayerId);
                        added++;
                    }
                }
            }

            return result;
        }

        public static float ComputeBlendedTop20Rating(Top20Candidate c)
        {
            if (c == null)
            {
                return 0f;
            }

            float weightedSum = 0f;
            float weightTotal = 0f;

            if (c.Top10Matches > 0 && c.Top10Rating > 0f)
            {
                weightedSum += c.Top10Rating * 0.45f;
                weightTotal += 0.45f;
            }
            if (c.Top30Matches > 0 && c.Top30Rating > 0f)
            {
                weightedSum += c.Top30Rating * 0.30f;
                weightTotal += 0.30f;
            }
            if (c.BigEventMatches > 0 && c.BigEventRating > 0f)
            {
                weightedSum += c.BigEventRating * 0.15f;
                weightTotal += 0.15f;
            }
            if (c.AllMatches > 0 && c.AllRating > 0f)
            {
                weightedSum += c.AllRating * 0.10f;
                weightTotal += 0.10f;
            }

            if (weightTotal <= 0f)
            {
                return 0f;
            }

            float blended = weightedSum / weightTotal;
            // Mild prestige penalty if player played zero Top-10 matches so Tier-3 farmers cannot crack Top 20
            if (c.Top10Matches == 0)
            {
                blended *= 0.90f;
            }
            return blended;
        }

        /// <summary>
        /// Full HLTV-style balanced Top 20 Players of the Year score.
        /// Blends Top-10/30/Big-Event/All ratings, smooth sample-size multiplier, and prestige-weighted MVP/EVP bonuses.
        /// </summary>
        public static float ComputeTop20Score(Top20Candidate c)
        {
            if (c == null)
            {
                return 0f;
            }

            if (c.AllMatches < 10)
            {
                return 0f;
            }
            if (c.Top30Matches + c.BigEventMatches == 0 && c.MvpCount == 0 && c.EvpCount == 0)
            {
                return 0f;
            }

            float blendedRating = ComputeBlendedTop20Rating(c);
            if (blendedRating <= 0f)
            {
                return 0f;
            }

            float effectiveMatches = c.Top10Matches * 1.25f + c.Top30Matches * 0.60f + c.BigEventMatches * 0.75f;
            float sampleMult = 0.60f + 0.40f * Clamp(effectiveMatches / 40f, 0f, 1f);

            float awardBonus = c.WeightedMvpPoints * 0.14f
                + c.WeightedEvpPoints * 0.055f
                + Math.Min(0.06f, c.WeightedWinPoints * 0.015f);

            return (blendedRating * sampleMult) + awardBonus;
        }

        /// <summary>
        /// Mid-year CSTV Award Race score: Major MVP = 100, Big MVP = 65, Major EVP = 35, Minor MVP = 20.
        /// </summary>
        public static float ComputeAwardRaceScore(float weightedMvpPoints, float weightedEvpPoints)
        {
            return weightedMvpPoints * 100f + weightedEvpPoints * 35f;
        }
    }
}
