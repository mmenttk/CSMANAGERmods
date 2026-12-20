using System;
using System.Collections.Generic;
using System.Linq;
using TournamentExpansion.Formats;
using TournamentExpansion.Models;

namespace TournamentExpansion.Core
{
    public sealed class ValidationIssue
    {
        public string Severity; // "OK", "WARN", "ERROR"
        public string Message;

        public ValidationIssue(string severity, string message)
        {
            Severity = severity;
            Message = message;
        }

        public override string ToString() => $"[{Severity}] {Message}";
    }

    public sealed class StageValidationInput
    {
        public int Stage;
        public string Name;
        public int FormatType; // 0=single, 1=league, 2=swiss, 3=double
        public int Participants;
        public int Groups;
        public int DaysOfWeekCount;
        public int RequiredWins;
        public int MaxLosses;
        public int NextStagePrizeCount;
        public int Region;
        public StageExtensionConfig Config;
    }

    /// <summary>
    /// Pure, Unity-free helpers for Spring/Fall location pinning, annual frequency,
    /// DB Editor string parsing, and the Tournament Validation Harness.
    /// Shared with unit tests.
    /// </summary>
    public static class TournamentHarnessLogic
    {
        public const string ScheduleBoth = "both";
        public const string ScheduleSpringOnly = "springOnly";
        public const string ScheduleFallOnly = "fallOnly";

        public static SeasonLocationPin ResolveSeasonPin(TournamentLocationRule rule, bool isSpring)
        {
            if (rule == null)
            {
                return null;
            }
            var pin = isSpring ? rule.springLocation : rule.fallLocation;
            return (pin != null && pin.IsActive) ? pin : null;
        }

        public static bool ShouldKeepSeasonInstance(TournamentLocationRule rule, bool isSpring)
        {
            if (rule == null || string.IsNullOrEmpty(rule.annualSchedule))
            {
                return true;
            }
            if (string.Equals(rule.annualSchedule, ScheduleSpringOnly, StringComparison.OrdinalIgnoreCase))
            {
                return isSpring;
            }
            if (string.Equals(rule.annualSchedule, ScheduleFallOnly, StringComparison.OrdinalIgnoreCase))
            {
                return !isSpring;
            }
            return true;
        }

        public static string CycleAnnualSchedule(string current)
        {
            if (string.Equals(current, ScheduleSpringOnly, StringComparison.OrdinalIgnoreCase))
            {
                return ScheduleFallOnly;
            }
            if (string.Equals(current, ScheduleFallOnly, StringComparison.OrdinalIgnoreCase))
            {
                return ScheduleBoth;
            }
            return ScheduleSpringOnly;
        }

        public static Dictionary<int, string> ParseCustomRoundNames(string raw)
        {
            var result = new Dictionary<int, string>();
            if (string.IsNullOrWhiteSpace(raw))
            {
                return result;
            }

            foreach (var part in raw.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0 || eq >= part.Length - 1)
                {
                    continue;
                }
                string left = part.Substring(0, eq).Trim();
                string right = part.Substring(eq + 1).Trim();
                if (int.TryParse(left, out int round) && round > 0 && !string.IsNullOrEmpty(right))
                {
                    result[round] = right;
                }
            }
            return result;
        }

        public static string FormatCustomRoundNames(Dictionary<int, string> map)
        {
            if (map == null || map.Count == 0)
            {
                return "";
            }
            return string.Join(", ", map.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}"));
        }

        public static List<int> ParseIntCsv(string raw)
        {
            var list = new List<int>();
            if (string.IsNullOrWhiteSpace(raw))
            {
                return list;
            }
            foreach (var token in raw.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(token.Trim(), out int val) && !list.Contains(val))
                {
                    list.Add(val);
                }
            }
            list.Sort();
            return list;
        }

        public static string FormatIntCsv(List<int> values)
        {
            if (values == null || values.Count == 0)
            {
                return "";
            }
            return string.Join(", ", values);
        }

        public static string FormatRegion(int region) => region switch
        {
            0 => "Europe",
            1 => "Americas",
            2 => "Asia",
            3 => "Worldwide",
            _ => $"Region {region}"
        };

        public static List<ValidationIssue> ValidateTournamentSetup(
            string tournamentName,
            List<StageValidationInput> stages,
            List<QualifierLinkRule> incomingQualifiers = null)
        {
            var issues = new List<ValidationIssue>();
            string label = string.IsNullOrWhiteSpace(tournamentName) ? "Tournament" : tournamentName;

            if (stages == null || stages.Count == 0)
            {
                issues.Add(new ValidationIssue("ERROR", $"{label} has no stages configured."));
                return issues;
            }

            var orderedStages = stages.OrderBy(s => s.Stage).ToList();
            var stageNumbers = orderedStages.Select(s => s.Stage).Distinct().OrderBy(n => n).ToList();

            // Check gap in stage numbers
            for (int expected = 1; expected <= stageNumbers.Max(); expected++)
            {
                if (!stageNumbers.Contains(expected))
                {
                    issues.Add(new ValidationIssue("ERROR", $"Missing stage number {expected} (sequence has gaps)."));
                }
            }

            if (stageNumbers.Max() > 4)
            {
                issues.Add(new ValidationIssue("OK", $"{stageNumbers.Max()} stages detected — mod handles 5+ stage date generation automatically."));
            }

            foreach (var st in orderedStages)
            {
                string stLabel = $"Stage {st.Stage} ({(string.IsNullOrWhiteSpace(st.Name) ? "Unnamed" : st.Name)})";

                if (st.Participants < 2)
                {
                    issues.Add(new ValidationIssue("ERROR", $"{stLabel}: participants ({st.Participants}) must be >= 2."));
                    continue;
                }
                if (st.Groups <= 0)
                {
                    issues.Add(new ValidationIssue("ERROR", $"{stLabel}: groups ({st.Groups}) must be >= 1."));
                    continue;
                }
                if (st.Participants % st.Groups != 0)
                {
                    issues.Add(new ValidationIssue("WARN", $"{stLabel}: {st.Participants} teams not evenly divisible by {st.Groups} groups."));
                }
                if (st.DaysOfWeekCount <= 0)
                {
                    issues.Add(new ValidationIssue("ERROR", $"{stLabel}: daysOfWeekPlayed is empty."));
                }

                int perGroup = st.Participants / st.Groups;
                int rounds = 0;
                int totalMatches = 0;
                string formatNote = "";

                if (st.FormatType == 0) // singleBracket
                {
                    rounds = BracketByeBuilder.CountRounds(perGroup);
                    totalMatches = st.Groups * (perGroup - 1);
                    int byes = BracketByeBuilder.NextPowerOfTwo(perGroup) - perGroup;
                    formatNote = byes > 0 ? $"Single-Elim w/ {byes} bye(s)/grp" : "Single-Elim";
                }
                else if (st.FormatType == 1) // league
                {
                    rounds = LeagueByeBuilder.CountRounds(perGroup);
                    totalMatches = st.Groups * (perGroup * (perGroup - 1) / 2);
                    formatNote = (perGroup % 2 != 0) ? "League w/ byes" : "League";
                }
                else if (st.FormatType == 2) // swiss
                {
                    int rw = st.RequiredWins > 0 ? st.RequiredWins : 3;
                    int ml = st.MaxLosses > 0 ? st.MaxLosses : 2;
                    rounds = rw + ml;
                    totalMatches = st.Groups * (perGroup * rounds / 2);
                    formatNote = $"Swiss ({rw}W/{ml}L)";
                }
                else // doubleBracket
                {
                    var effCfg = st.Config;
                    if (effCfg == null && st.NextStagePrizeCount > 0)
                    {
                        effCfg = new StageExtensionConfig
                        {
                            mode = StageModes.GslDoubleElim,
                            playGrandFinal = false,
                            advanceCountPerGroup = Math.Max(1, st.NextStagePrizeCount / st.Groups)
                        };
                    }
                    var plan = DoubleElimBuilder.BuildPlan(perGroup, effCfg);
                    rounds = plan.ScheduleRounds;
                    totalMatches = st.Groups * plan.Matches.Count;
                    formatNote = plan.IsGslMode ? $"GSL (adv {plan.AdvanceCountPerGroup}/grp)" : "Full Double-Elim";
                }

                issues.Add(new ValidationIssue("OK", $"{stLabel}: {formatNote} — {st.Participants} teams, {rounds} rounds, ~{totalMatches} matches."));
            }

            // Check inter-stage progression flow
            for (int i = 0; i < stageNumbers.Count - 1; i++)
            {
                int curNum = stageNumbers[i];
                int nextNum = stageNumbers[i + 1];
                var curStages = orderedStages.Where(s => s.Stage == curNum).ToList();
                var nextStages = orderedStages.Where(s => s.Stage == nextNum).ToList();

                foreach (var cur in curStages.Where(c => c.NextStagePrizeCount > 0))
                {
                    if (!nextStages.Any(n => n.Region == 3 || n.Region == cur.Region))
                    {
                        issues.Add(new ValidationIssue("ERROR",
                            $"Stage {curNum}->{nextNum}: region mismatch! Stage {curNum} ({FormatRegion(cur.Region)}) cannot advance into Stage {nextNum} ({FormatRegion(nextStages.First().Region)}) — set Stage {nextNum} region to Worldwide."));
                    }
                }

                int advancing = curStages.Sum(s => s.NextStagePrizeCount);
                int nextCapacity = nextStages.Sum(s => s.Participants);
                int externalIn = incomingQualifiers?
                    .Where(q => q.targetStage == nextNum)
                    .Sum(q => q.SpotCount) ?? 0;

                if (advancing + externalIn > nextCapacity)
                {
                    issues.Add(new ValidationIssue("ERROR",
                        $"Stage {curNum}->{nextNum}: {advancing} internal + {externalIn} external advancing exceeds Stage {nextNum} capacity ({nextCapacity})."));
                }
                else if (advancing + externalIn < nextCapacity)
                {
                    int invites = nextCapacity - advancing - externalIn;
                    issues.Add(new ValidationIssue("OK",
                        $"Stage {nextNum}: {advancing} internal + {externalIn} external qualifier(s), {invites} direct invite/open spot(s)."));
                }
                else
                {
                    issues.Add(new ValidationIssue("OK",
                        $"Stage {nextNum}: exact fill ({advancing} internal + {externalIn} external = {nextCapacity})."));
                }
            }

            return issues;
        }
    }
}
