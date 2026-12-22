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

    public sealed class DynamicAwardBudget
    {
        public int MvpCount;
        public int MinEvpCount;
        public int MaxEvpCount;
        public int TargetEvpCount;
        public float EvpScoreFloor;
        public float RelativeToMvpFloor;
        public bool AllowGroupStageBreakoutEvp;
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

            float perfRating;
            if (c.PlayoffMaps > 0)
            {
                float playoffWeight = forMvp
                    ? Clamp(0.20f + 0.05f * c.PlayoffMaps, 0.25f, 0.50f)
                    : Clamp(0.18f + 0.035f * c.PlayoffMaps, 0.20f, 0.40f);
                perfRating = (1f - playoffWeight) * c.OverallRating + playoffWeight * c.PlayoffRating;
            }
            else
            {
                perfRating = 0.90f * c.OverallRating;
            }

            if (c.GrandFinalMaps > 0)
            {
                float gfDelta = c.GrandFinalRating - c.OverallRating;
                perfRating += forMvp
                    ? 0.12f * gfDelta
                    : 0.08f * Math.Max(0f, gfDelta);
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

        /// <summary>
        /// Computes a dynamic MVP/EVP award budget from tournament tier, field size, attending field strength
        /// (Top-10 / Top-20 teams), and annual big-event calendar density.
        /// Supports up to 13 EVPs on 20–32 team Majors/Super-Elites/Big Events (EPL S16 scale).
        /// </summary>
        public static DynamicAwardBudget ComputeDynamicAwardBudget(
            string tier,
            int reputation,
            int teamCount,
            int top10Teams,
            int top20Teams,
            int annualBigEvents,
            int mvpOverride = -1,
            int evpOverride = -1)
        {
            bool isMajor = string.Equals(tier, AwardTiers.Major, StringComparison.OrdinalIgnoreCase);
            bool isSuperElite = string.Equals(tier, AwardTiers.SuperElite, StringComparison.OrdinalIgnoreCase);
            bool isBigEvent = string.Equals(tier, AwardTiers.BigEvent, StringComparison.OrdinalIgnoreCase);
            bool isMedium = string.Equals(tier, AwardTiers.Medium, StringComparison.OrdinalIgnoreCase);
            bool isMinor = string.Equals(tier, AwardTiers.Minor, StringComparison.OrdinalIgnoreCase);

            int effectiveAnnualBig = annualBigEvents <= 0 ? 14 : annualBigEvents;
            bool stackedTier1 = top10Teams >= 6 || top20Teams >= 12;
            bool strongField = top10Teams >= 3 || top20Teams >= 7;
            bool weakField = top20Teams <= 2 && top10Teams == 0;
            bool largeField = teamCount >= 20;
            bool smallField = teamCount > 0 && teamCount <= 8;
            bool tinyField = teamCount > 0 && teamCount <= 6;

            int mvp = 0;
            if (isMajor || isSuperElite || isBigEvent)
            {
                mvp = (weakField && reputation < 14 && !isMajor) ? 0 : 1;
            }
            else if (isMedium)
            {
                mvp = (strongField || effectiveAnnualBig <= 12) ? 1 : 0;
            }
            else if (isMinor)
            {
                mvp = stackedTier1 ? 1 : 0;
            }

            int minEvp = 0;
            int maxEvp = 0;
            float baseFloor = 9.99f;

            if (isMajor)
            {
                minEvp = largeField ? 4 : 3;
                maxEvp = largeField ? 12 : 9;
                baseFloor = 1.10f;
            }
            else if (isSuperElite || (isBigEvent && stackedTier1))
            {
                minEvp = largeField ? 4 : 3;
                maxEvp = largeField ? 11 : 8;
                baseFloor = 1.11f;
            }
            else if (isBigEvent)
            {
                minEvp = largeField ? 3 : 2;
                maxEvp = largeField ? 10 : 7;
                baseFloor = 1.12f;
            }
            else if (isMedium)
            {
                minEvp = strongField ? 2 : 1;
                maxEvp = strongField ? 6 : 4;
                baseFloor = 1.14f;
            }
            else if (isMinor)
            {
                minEvp = 0;
                maxEvp = strongField ? 3 : 2;
                baseFloor = 1.16f;
            }

            // Calendar-density adaptation (applied before small/tiny caps)
            if (effectiveAnnualBig <= 14 && maxEvp > 0)
            {
                maxEvp = Math.Min(13, maxEvp + 1);
                baseFloor -= 0.01f;
                if (isMajor || isSuperElite || isBigEvent)
                {
                    minEvp = Math.Min(maxEvp, Math.Max(minEvp, largeField ? 3 : 2));
                }
            }
            else if (effectiveAnnualBig >= 19 && maxEvp > 0)
            {
                maxEvp = Math.Max(minEvp, maxEvp - 2);
                baseFloor += 0.04f;
            }

            if (weakField && !isMajor && reputation < 16)
            {
                maxEvp = Math.Min(maxEvp, 3);
                minEvp = Math.Min(minEvp, 1);
                baseFloor += 0.04f;
            }

            if (tinyField)
            {
                maxEvp = Math.Min(maxEvp, 4);
                minEvp = Math.Min(minEvp, 2);
            }
            else if (smallField)
            {
                maxEvp = Math.Min(maxEvp, 5);
                minEvp = Math.Min(minEvp, 2);
            }

            if (mvpOverride >= 0)
            {
                mvp = Math.Min(1, mvpOverride);
            }
            if (evpOverride >= 0)
            {
                int capped = Math.Min(13, evpOverride);
                minEvp = capped;
                maxEvp = capped;
            }

            maxEvp = Math.Max(0, Math.Min(13, maxEvp));
            minEvp = Math.Max(0, Math.Min(maxEvp, minEvp));

            return new DynamicAwardBudget
            {
                MvpCount = mvp,
                MinEvpCount = minEvp,
                MaxEvpCount = maxEvp,
                TargetEvpCount = (minEvp + maxEvp + 1) / 2,
                EvpScoreFloor = baseFloor,
                RelativeToMvpFloor = 0.72f,
                AllowGroupStageBreakoutEvp = isMajor || isSuperElite || isBigEvent
            };
        }

        /// <summary>
        /// Selects MVP + dynamic merit-based EVPs inside the given budget envelope.
        /// Stops awarding EVPs once remaining candidates fall below the placement-aware merit bar,
        /// while backfilling up to MinEvpCount at prestigious events.
        /// </summary>
        public static List<int> SelectDynamicTournamentAwards(
            List<TournamentMvpCandidate> candidates,
            DynamicAwardBudget budget,
            out int awardedMvpCount,
            out int awardedEvpCount)
        {
            awardedMvpCount = 0;
            awardedEvpCount = 0;
            var result = new List<int>();
            if (candidates == null || candidates.Count == 0 || budget == null)
            {
                return result;
            }

            var eligible = candidates.Where(c => c != null && c.PlayerId > 0 && c.TotalMaps > 0).ToList();
            if (eligible.Count == 0)
            {
                return result;
            }

            var chosen = new HashSet<int>();
            float mvpEvpScaleScore = 0f;

            // Pick MVP(s)
            if (budget.MvpCount > 0)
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
                    if (awardedMvpCount >= budget.MvpCount) break;
                    if (chosen.Add(m.PlayerId))
                    {
                        result.Add(m.PlayerId);
                        awardedMvpCount++;
                        if (mvpEvpScaleScore <= 0f)
                        {
                            mvpEvpScaleScore = ScoreMvpCandidate(m, forMvp: false);
                        }
                    }
                }
            }

            if (budget.MaxEvpCount <= 0)
            {
                return result;
            }

            var evpBase = eligible.Where(c => !chosen.Contains(c.PlayerId)).ToList();
            var evpPool = evpBase.Count(c => c.TotalMaps >= 2) >= Math.Max(1, budget.MinEvpCount)
                ? evpBase.Where(c => c.TotalMaps >= 2).ToList()
                : evpBase;

            var orderedEvps = evpPool
                .OrderByDescending(c => ScoreMvpCandidate(c, forMvp: false))
                .ThenByDescending(c => c.TotalMaps)
                .ThenBy(c => c.TeamPlacement)
                .ToList();

            // Pass 1: merit-based EVPs up to MaxEvpCount
            int breakoutCount = 0;
            foreach (var c in orderedEvps)
            {
                if (awardedEvpCount >= budget.MaxEvpCount) break;

                float score = ScoreMvpCandidate(c, forMvp: false);
                float required;
                if (c.TeamPlacement <= 4)
                {
                    if (c.OverallRating < 1.10f) continue;
                    required = budget.EvpScoreFloor;
                }
                else if (c.TeamPlacement <= 8)
                {
                    if (c.OverallRating < 1.13f) continue;
                    required = budget.EvpScoreFloor + 0.02f;
                }
                else
                {
                    if (!budget.AllowGroupStageBreakoutEvp ||
                        c.TeamPlacement > 16 ||
                        c.TotalMaps < 5 ||
                        c.OverallRating < 1.28f ||
                        breakoutCount >= 2)
                    {
                        continue;
                    }
                    // Group-stage breakouts already lack playoff maps and carry a 0.765x placement/no-playoff penalty,
                    // so evaluate their raw tournament rating + ADR against the elevated breakout floor instead of double-penalizing.
                    score = c.OverallRating + (c.Adr > 0f ? Clamp((c.Adr - 74f) * 0.0012f, -0.04f, 0.05f) : 0f);
                    required = budget.EvpScoreFloor + 0.14f;
                }

                float cappedMvpRef = Math.Min(mvpEvpScaleScore, 1.38f);
                if (c.TeamPlacement <= 8 && cappedMvpRef > 0f && score < cappedMvpRef * budget.RelativeToMvpFloor)
                {
                    continue;
                }
                if (score >= required && chosen.Add(c.PlayerId))
                {
                    if (c.TeamPlacement > 8) breakoutCount++;
                    result.Add(c.PlayerId);
                    awardedEvpCount++;
                }
            }

            // Pass 2: backfill up to MinEvpCount from remaining Top-8 standouts (>= 1.08 rating)
            if (awardedEvpCount < budget.MinEvpCount)
            {
                foreach (var c in orderedEvps)
                {
                    if (awardedEvpCount >= budget.MinEvpCount) break;
                    if (chosen.Contains(c.PlayerId)) continue;
                    if (c.TeamPlacement <= 8 && c.OverallRating >= 1.08f && chosen.Add(c.PlayerId))
                    {
                        result.Add(c.PlayerId);
                        awardedEvpCount++;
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
