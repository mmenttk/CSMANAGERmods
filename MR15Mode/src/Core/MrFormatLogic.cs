using System;

namespace MR15Mode.Core
{
    /// <summary>
    /// Pure, Unity-free math for configurable MR (Max Rounds) formats (e.g. MR15 = 15 rounds/half, first to 16).
    /// </summary>
    public static class MrFormatLogic
    {
        public static int GetRoundsToWin(int roundsPerHalf)
        {
            return Math.Max(1, roundsPerHalf) + 1;
        }

        public static int GetRegulationRounds(int roundsPerHalf)
        {
            return Math.Max(1, roundsPerHalf) * 2;
        }

        public static bool IsFirstRoundOfHalf(int roundNumber, int roundsPerHalf, int otRoundsPerHalf)
        {
            int rph = Math.Max(1, roundsPerHalf);
            int otr = Math.Max(1, otRoundsPerHalf);
            int reg = rph * 2;

            if (roundNumber == 1 || roundNumber == rph + 1 || roundNumber == reg + 1)
            {
                return true;
            }
            if (roundNumber > reg)
            {
                return (roundNumber - reg - 1) % otr == 0;
            }
            return false;
        }

        public static bool IsLastRoundOfHalf(int roundNumber, int roundsPerHalf, int otRoundsPerHalf)
        {
            int rph = Math.Max(1, roundsPerHalf);
            int otr = Math.Max(1, otRoundsPerHalf);
            int reg = rph * 2;

            if (roundNumber == rph || roundNumber == reg)
            {
                return true;
            }
            if (roundNumber > reg)
            {
                return (roundNumber - reg) % otr == 0;
            }
            return false;
        }

        public static int GetHalfNumber(int roundNumber, int roundsPerHalf, int otRoundsPerHalf)
        {
            int rph = Math.Max(1, roundsPerHalf);
            int otr = Math.Max(1, otRoundsPerHalf);
            int reg = rph * 2;

            if (roundNumber <= rph)
            {
                return 1;
            }
            if (roundNumber <= reg)
            {
                return 2;
            }

            int half = 2;
            for (int r = reg + 1; r <= roundNumber; r += otr)
            {
                half++;
            }
            return half;
        }

        public static int DetermineMapWinner(
            int team1Id,
            int team2Id,
            int team1Rounds,
            int team2Rounds,
            int roundsPerHalf,
            int otRoundsPerHalf)
        {
            int rph = Math.Max(1, roundsPerHalf);
            int otr = Math.Max(1, otRoundsPerHalf);
            int win = rph + 1;
            int reg = rph * 2;
            int otFull = otr * 2;

            int minR = Math.Min(team1Rounds, team2Rounds);
            int maxR = Math.Max(team1Rounds, team2Rounds);

            if (team1Rounds >= win && team2Rounds <= rph - 1)
            {
                return team1Id;
            }
            if (team2Rounds >= win && team1Rounds <= rph - 1)
            {
                return team2Id;
            }

            if (maxR >= win)
            {
                int otIndex = 0;
                for (int rem = maxR + minR - reg; rem > 0; rem -= otFull)
                {
                    otIndex++;
                }
                int otTarget = rph + otr * otIndex + 1;
                if (team1Rounds >= otTarget && team1Rounds >= team2Rounds)
                {
                    return team1Id;
                }
                if (team2Rounds >= otTarget && team2Rounds >= team1Rounds)
                {
                    return team2Id;
                }
            }

            return 0;
        }

        public static int GetAttackingTeamId(
            int team1Id,
            int team2Id,
            int mapChoiceBy,
            int roundNumber,
            int roundsPerHalf,
            int otRoundsPerHalf)
        {
            int rph = Math.Max(1, roundsPerHalf);
            int otr = Math.Max(1, otRoundsPerHalf);
            int reg = rph * 2;
            int otFull = otr * 2;

            bool firstHalf = roundNumber <= rph;
            bool inOt = false;
            int otNum = 0;

            if (roundNumber > reg)
            {
                inOt = true;
                int otOffset = roundNumber - reg;
                firstHalf = ((otOffset - 1) % otFull + 1) <= otr;
                otNum = (otOffset - 1) / otFull + 1;
            }

            bool team1StartsAttack = mapChoiceBy == team1Id || mapChoiceBy == 0;
            int attacker;
            if (firstHalf)
            {
                attacker = team1StartsAttack ? team1Id : team2Id;
            }
            else
            {
                attacker = team1StartsAttack ? team2Id : team1Id;
            }

            if (inOt && otNum % 2 == 1)
            {
                attacker = attacker == team1Id ? team2Id : team1Id;
            }

            return attacker;
        }

        public static float ComputeScoreWeight(int team1Rounds, int team2Rounds, int roundsPerHalf)
        {
            float r1 = team1Rounds;
            float r2 = team2Rounds;
            float win = Math.Max(1, roundsPerHalf) + 1;
            float progress = Math.Clamp((r1 + r2) / (win * 2f), 0f, 1f);
            float diffNorm = (r1 - r2) / win;
            float scale = 0.5f + progress * 1.5f;
            return Math.Clamp(1f + diffNorm * scale, 0.25f, 1.75f);
        }
    }
}
