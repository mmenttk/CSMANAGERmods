using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TournamentExpansion.Formats;
using TournamentExpansion.Models;

namespace TournamentExpansion.Core
{
    /// <summary>
    /// Pure, Unity-free tournament/stage/round naming helpers. Shared with unit tests.
    /// </summary>
    public static class TournamentNameFormatter
    {
        private static readonly HashSet<string> KnownPlainStageKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "Groups",
            "Group",
            "Group Stage",
            "Playoffs",
            "Final",
            "European Qualifier",
            "Americas Qualifier",
            "Asian Qualifier",
            "European Groups",
            "Americas Groups",
            "Asian Groups",
            "Qualifier",
            "European Play-in",
            "Americas Play-in",
            "Asian Play-in",
            "Stage 1",
            "Stage 2"
        };

        private static readonly (int value, string symbol)[] RomanTable =
        {
            (1000, "M"), (900, "CM"), (500, "D"), (400, "CD"),
            (100, "C"),  (90, "XC"),  (50, "L"),  (40, "XL"),
            (10, "X"),   (9, "IX"),   (5, "V"),   (4, "IV"),
            (1, "I")
        };

        public static string ToRoman(int number)
        {
            if (number <= 0 || number > 3999)
            {
                return number.ToString();
            }

            var sb = new StringBuilder();
            int remaining = number;
            foreach (var (value, symbol) in RomanTable)
            {
                while (remaining >= value)
                {
                    sb.Append(symbol);
                    remaining -= value;
                }
            }
            return sb.ToString();
        }

        public static string FormatTournamentName(
            TournamentNamingRule rule,
            string fallbackBaseName,
            string city,
            string country,
            int year,
            bool isSpring,
            int edition,
            string organizer = "")
        {
            if (rule == null)
            {
                return fallbackBaseName ?? "";
            }

            string pattern = null;
            if (isSpring && !string.IsNullOrEmpty(rule.springPattern))
            {
                pattern = rule.springPattern;
            }
            else if (!isSpring && !string.IsNullOrEmpty(rule.fallPattern))
            {
                pattern = rule.fallPattern;
            }
            else
            {
                pattern = rule.pattern;
            }

            string baseName;
            if (rule.namePool != null && rule.namePool.Count > 0)
            {
                int idx = (edition - rule.editionStart) % rule.namePool.Count;
                if (idx < 0)
                {
                    idx += rule.namePool.Count;
                }
                baseName = rule.namePool[idx];
            }
            else
            {
                baseName = !string.IsNullOrEmpty(rule.baseName) ? rule.baseName : (fallbackBaseName ?? "");
            }

            if (string.IsNullOrEmpty(pattern))
            {
                return baseName;
            }

            string resolvedCity = !string.IsNullOrEmpty(city) ? city : (rule.onlineCityLabel ?? "");
            string resolvedCountry = country ?? "";
            string season = isSpring
                ? (!string.IsNullOrEmpty(rule.springLabel) ? rule.springLabel : "Spring")
                : (!string.IsNullOrEmpty(rule.fallLabel) ? rule.fallLabel : "Fall");

            string result = pattern
                .Replace("{organizer}", organizer ?? "")
                .Replace("{name}", baseName)
                .Replace("{city}", resolvedCity)
                .Replace("{country}", resolvedCountry)
                .Replace("{year}", year.ToString())
                .Replace("{season}", season)
                .Replace("{edition}", edition.ToString())
                .Replace("{roman}", ToRoman(edition));

            // Collapse multiple spaces left by empty tokens (e.g. empty {city}) and trim
            result = Regex.Replace(result, @"\s{2,}", " ").Trim();
            return result;
        }

        public static bool ShouldAppendCity(string currentName, string city)
        {
            if (string.IsNullOrWhiteSpace(city))
            {
                return false;
            }
            if (string.IsNullOrWhiteSpace(currentName))
            {
                return true;
            }
            return currentName.IndexOf(city.Trim(), StringComparison.OrdinalIgnoreCase) < 0;
        }

        public static bool IsKnownStageLocalizationKey(string rawKey)
        {
            if (string.IsNullOrWhiteSpace(rawKey))
            {
                return false;
            }
            if (rawKey.EndsWith("__CONTEXT_TOURNAMENT_STAGE_NAME", StringComparison.Ordinal))
            {
                return true;
            }
            return KnownPlainStageKeys.Contains(rawKey);
        }

        /// <summary>
        /// For non-power-of-2 single-elimination brackets whose Round 1 maps to Round of 16/32 in vanilla,
        /// return the exact team count label (e.g. "ROUND OF 12", "ROUND OF 24").
        /// Returns null when vanilla's label is already accurate (e.g. 6-team Quarterfinals or power-of-2 brackets).
        /// </summary>
        public static string GetSmartSingleBracketRoundName(int round, int totalRounds, int participantsPerGroup)
        {
            if (round != 1 || participantsPerGroup < 2 || BracketByeBuilder.IsPowerOfTwo(participantsPerGroup))
            {
                return null;
            }
            if (totalRounds - round >= 3)
            {
                return $"ROUND OF {participantsPerGroup}";
            }
            return null;
        }
    }
}
