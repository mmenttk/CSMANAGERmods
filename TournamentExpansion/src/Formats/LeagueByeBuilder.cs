using System;
using System.Collections.Generic;

namespace TournamentExpansion.Formats
{
    public sealed class LeagueMatchSlot
    {
        public int Round;       // 1-based
        public int MatchIndex;  // 0-based within round
        public int Seed1;       // 1-based team slot (1..teamCount)
        public int Seed2;       // 1-based team slot (1..teamCount)
    }

    public sealed class LeagueSchedule
    {
        public int TeamCount;
        public int Rounds;
        public int MatchesPerRound;
        public bool HasByes;
        public List<LeagueMatchSlot> Matches = new List<LeagueMatchSlot>();
        public Dictionary<int, int> ByeSeedByRound = new Dictionary<int, int>(); // round -> 1-based seed with bye
    }

    /// <summary>
    /// Pure Berger / Circle Method round-robin scheduler supporting both even and odd team counts.
    /// For odd n, produces n rounds with (n - 1) / 2 real matches per round and 1 team resting (bye) per round.
    /// </summary>
    public static class LeagueByeBuilder
    {
        public static int CountRounds(int teamCount)
        {
            if (teamCount <= 1)
            {
                return 0;
            }
            return (teamCount % 2 == 0) ? (teamCount - 1) : teamCount;
        }

        public static int MatchesPerRound(int teamCount)
        {
            if (teamCount <= 1)
            {
                return 0;
            }
            return teamCount / 2;
        }

        public static LeagueSchedule BuildSchedule(int teamCount)
        {
            if (teamCount < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(teamCount), "League requires at least 2 teams.");
            }

            bool hasByes = (teamCount % 2) != 0;
            int virtualCount = hasByes ? teamCount + 1 : teamCount; // virtual slot == virtualCount represents BYE
            int rounds = virtualCount - 1;
            int pairsPerRound = virtualCount / 2;

            var schedule = new LeagueSchedule
            {
                TeamCount = teamCount,
                Rounds = rounds,
                MatchesPerRound = teamCount / 2,
                HasByes = hasByes
            };

            // Circle method: slot 1 fixed, ring holds [2..virtualCount]
            int fixedSlot = 1;
            var ring = new List<int>(virtualCount - 1);
            for (int s = 2; s <= virtualCount; s++)
            {
                ring.Add(s);
            }

            for (int round = 1; round <= rounds; round++)
            {
                var line = new int[virtualCount];
                line[0] = fixedSlot;
                for (int i = 0; i < ring.Count; i++)
                {
                    line[i + 1] = ring[i];
                }

                int matchIndex = 0;
                for (int i = 0; i < pairsPerRound; i++)
                {
                    int a = line[i];
                    int b = line[virtualCount - 1 - i];

                    if (hasByes && a == virtualCount)
                    {
                        schedule.ByeSeedByRound[round] = b;
                        continue;
                    }
                    if (hasByes && b == virtualCount)
                    {
                        schedule.ByeSeedByRound[round] = a;
                        continue;
                    }

                    // Alternate home/away slightly for even balance
                    int seed1 = (round % 2 == 0 && i == 0) ? b : a;
                    int seed2 = (round % 2 == 0 && i == 0) ? a : b;

                    schedule.Matches.Add(new LeagueMatchSlot
                    {
                        Round = round,
                        MatchIndex = matchIndex++,
                        Seed1 = seed1,
                        Seed2 = seed2
                    });
                }

                // Rotate ring clockwise: move last item to front
                int last = ring[ring.Count - 1];
                ring.RemoveAt(ring.Count - 1);
                ring.Insert(0, last);
            }

            return schedule;
        }
    }
}
