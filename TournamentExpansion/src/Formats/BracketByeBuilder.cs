using System;
using System.Collections.Generic;
using System.Linq;

namespace TournamentExpansion.Formats
{
    public sealed class BracketMatchNode
    {
        public int Index;                // 0-based within generated plan
        public int Round;                // 1-based round
        public int IndexInRound;         // 0-based within round
        public int InitialSeed1;         // 1-based group seed placed in slot 1 (0 = comes from feeder)
        public int InitialSeed2;         // 1-based group seed placed in slot 2 (0 = comes from feeder)
        public int WinnerNextMatchIndex = -1; // -1 = final match (no next match)
        public int WinnerNextSlot;       // 1 = team1, 2 = team2
        public bool IsGrandFinal;
    }

    public sealed class BracketPlan
    {
        public int TeamCount;
        public int BracketSize; // next power of 2 >= TeamCount
        public int Rounds;
        public int ByeCount;
        public List<BracketMatchNode> Matches = new List<BracketMatchNode>();
    }

    public sealed class SimpleMatchResult
    {
        public int MatchId;
        public int Round;
        public int IndexInRound;
        public int Team1Id;
        public int Team2Id;
        public int WinnerId;
        public bool IsFinished;
        public bool LowerBracket;
        public bool IsGrandFinal;
    }

    /// <summary>
    /// General seeded single-elimination bracket builder supporting non-power-of-2 team counts
    /// (e.g. 3, 5, 6, 7, 10, 12) where top seeds receive Round-1 byes and start in Round 2.
    /// </summary>
    public static class BracketByeBuilder
    {
        public static bool IsPowerOfTwo(int n)
        {
            return n > 0 && (n & (n - 1)) == 0;
        }

        public static int NextPowerOfTwo(int n)
        {
            if (n <= 1)
            {
                return 1;
            }
            int p = 1;
            while (p < n)
            {
                p <<= 1;
            }
            return p;
        }

        public static int CountRounds(int teamCount)
        {
            if (teamCount <= 1)
            {
                return 0;
            }
            int p = NextPowerOfTwo(teamCount);
            int rounds = 0;
            while (p > 1)
            {
                p >>= 1;
                rounds++;
            }
            return rounds;
        }

        /// <summary>
        /// Generates standard folded tournament seeding order for a power-of-2 bracket.
        /// Example: size=8 -> [1, 8, 4, 5, 2, 7, 3, 6].
        /// </summary>
        public static int[] GetSeedOrder(int bracketSize)
        {
            if (bracketSize < 1 || !IsPowerOfTwo(bracketSize))
            {
                throw new ArgumentException("bracketSize must be a power of 2 >= 1.", nameof(bracketSize));
            }
            if (bracketSize == 1)
            {
                return new[] { 1 };
            }

            var seeds = new List<int> { 1, 2 };
            while (seeds.Count < bracketSize)
            {
                int nextSum = seeds.Count * 2 + 1;
                var expanded = new List<int>(seeds.Count * 2);
                foreach (int s in seeds)
                {
                    expanded.Add(s);
                    expanded.Add(nextSum - s);
                }
                seeds = expanded;
            }
            return seeds.ToArray();
        }

        private sealed class BuildRef
        {
            public bool IsEmpty;
            public int Seed;        // > 0 if leaf seed
            public int MatchIndex = -1; // >= 0 if match node
        }

        public static BracketPlan BuildPlan(int teamCount)
        {
            if (teamCount < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(teamCount), "Bracket requires at least 2 teams.");
            }

            int bracketSize = NextPowerOfTwo(teamCount);
            int rounds = CountRounds(teamCount);
            int[] seedOrder = GetSeedOrder(bracketSize);

            var plan = new BracketPlan
            {
                TeamCount = teamCount,
                BracketSize = bracketSize,
                Rounds = rounds,
                ByeCount = bracketSize - teamCount
            };

            BuildRef BuildNode(int start, int length, int round)
            {
                if (length == 1)
                {
                    int seed = seedOrder[start];
                    if (seed <= teamCount)
                    {
                        return new BuildRef { Seed = seed };
                    }
                    return new BuildRef { IsEmpty = true };
                }

                int half = length / 2;
                var left = BuildNode(start, half, round - 1);
                var right = BuildNode(start + half, half, round - 1);

                if (left.IsEmpty && right.IsEmpty)
                {
                    return new BuildRef { IsEmpty = true };
                }
                if (left.IsEmpty)
                {
                    return right;
                }
                if (right.IsEmpty)
                {
                    return left;
                }

                var node = new BracketMatchNode
                {
                    Index = plan.Matches.Count,
                    Round = round,
                    IsGrandFinal = (round == rounds)
                };

                if (left.Seed > 0)
                {
                    node.InitialSeed1 = left.Seed;
                }
                else
                {
                    plan.Matches[left.MatchIndex].WinnerNextMatchIndex = node.Index;
                    plan.Matches[left.MatchIndex].WinnerNextSlot = 1;
                }

                if (right.Seed > 0)
                {
                    node.InitialSeed2 = right.Seed;
                }
                else
                {
                    plan.Matches[right.MatchIndex].WinnerNextMatchIndex = node.Index;
                    plan.Matches[right.MatchIndex].WinnerNextSlot = 2;
                }

                plan.Matches.Add(node);
                return new BuildRef { MatchIndex = node.Index };
            }

            BuildNode(0, bracketSize, rounds);

            // Sort by Round ascending, keeping original subtree traversal order, then remap indices cleanly
            var ordered = plan.Matches
                .OrderBy(m => m.Round)
                .ThenBy(m => m.Index)
                .ToList();

            var oldToNew = new Dictionary<int, int>(ordered.Count);
            var countByRound = new Dictionary<int, int>();
            for (int i = 0; i < ordered.Count; i++)
            {
                oldToNew[ordered[i].Index] = i;
                ordered[i].Index = i;
                if (!countByRound.TryGetValue(ordered[i].Round, out int c))
                {
                    c = 0;
                }
                ordered[i].IndexInRound = c;
                countByRound[ordered[i].Round] = c + 1;
            }

            foreach (var m in ordered)
            {
                if (m.WinnerNextMatchIndex >= 0)
                {
                    m.WinnerNextMatchIndex = oldToNew[m.WinnerNextMatchIndex];
                }
            }

            plan.Matches = ordered;
            return plan;
        }

        /// <summary>
        /// Computes 1-based group placement for a team in a single-elim bracket (with or without byes).
        /// Returns 0 if the team is still alive / not yet eliminated and final not finished.
        /// </summary>
        public static int ComputeGroupPosition(int teamId, int teamCount, List<SimpleMatchResult> groupMatches, int totalRounds)
        {
            if (groupMatches == null || groupMatches.Count == 0)
            {
                return 0;
            }

            var teamMatches = groupMatches
                .Where(m => m.Team1Id == teamId || m.Team2Id == teamId)
                .OrderBy(m => m.Round)
                .ToList();

            if (teamMatches.Count == 0)
            {
                return 0;
            }

            if (teamMatches.Any(m => !m.IsFinished))
            {
                return 0;
            }

            // Final match decides 1st / 2nd
            var finalMatch = teamMatches.FirstOrDefault(m => m.Round == totalRounds);
            if (finalMatch != null)
            {
                return finalMatch.WinnerId == teamId ? 1 : 2;
            }

            // Find the round in which this team lost
            var lossMatch = teamMatches.FirstOrDefault(m => m.WinnerId != 0 && m.WinnerId != teamId);
            if (lossMatch == null)
            {
                return 0;
            }

            int eliminatedAfterLaterRounds = groupMatches.Count(m => m.Round > lossMatch.Round);
            // Total teams alive AFTER lossMatch.Round finishes equals (laterMatchesCount + 1)
            int aliveAfterRound = eliminatedAfterLaterRounds + 1;

            var sameRoundMatches = groupMatches
                .Where(m => m.Round == lossMatch.Round)
                .OrderBy(m => m.IndexInRound)
                .ThenBy(m => m.MatchId)
                .ToList();

            int idx = sameRoundMatches.FindIndex(m => m.MatchId == lossMatch.MatchId);
            if (idx < 0)
            {
                idx = 0;
            }

            return Math.Min(teamCount, Math.Max(1, aliveAfterRound + 1 + idx));
        }

        /// <summary>
        /// Computes the worst possible (minimum guaranteed) 1-based group position for a team.
        /// If eliminated, returns exact position; if still alive, returns (teams surviving prior rounds).
        /// </summary>
        public static int ComputeGroupMinGuaranteedPosition(int teamId, int teamCount, List<SimpleMatchResult> groupMatches, int totalRounds)
        {
            int finalPos = ComputeGroupPosition(teamId, teamCount, groupMatches, totalRounds);
            if (finalPos > 0)
            {
                return finalPos;
            }

            var teamMatches = groupMatches
                .Where(m => m.Team1Id == teamId || m.Team2Id == teamId)
                .ToList();

            if (teamMatches.Count == 0)
            {
                return teamCount;
            }

            int highestRound = teamMatches.Max(m => m.Round);
            if (highestRound == totalRounds)
            {
                return 2; // Guaranteed at least runner-up
            }

            // Worst case: team loses in highestRound, placing behind all survivors of later rounds
            int matchesAfterHighest = groupMatches.Count(m => m.Round > highestRound);
            int sameRoundCount = groupMatches.Count(m => m.Round == highestRound);
            return Math.Min(teamCount, Math.Max(1, matchesAfterHighest + 1 + sameRoundCount));
        }

        /// <summary>
        /// Computes the round number in which a given 1-based overall position is eliminated.
        /// </summary>
        public static int ComputeRoundOfPosition(int position, int teamCount, List<SimpleMatchResult> groupMatches, int totalRounds)
        {
            int remaining = teamCount;
            for (int round = 1; round <= totalRounds; round++)
            {
                int roundMatches = groupMatches.Count(m => m.Round == round);
                remaining -= roundMatches;
                if (remaining < position)
                {
                    return round;
                }
            }
            return totalRounds;
        }
    }
}
