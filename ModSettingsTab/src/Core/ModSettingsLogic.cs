using System;
using System.Collections.Generic;
using System.Text;

namespace ModSettingsTab.Core
{
    public class ModSettingDescriptor
    {
        public string PluginGuid { get; set; } = "";
        public string PluginName { get; set; } = "";
        public string PluginVersion { get; set; } = "";
        public string Section { get; set; } = "";
        public string Key { get; set; } = "";
        public string DisplayLabel { get; set; } = "";
        public string Description { get; set; } = "";
        public string ValueTypeName { get; set; } = "";
        public bool IsMasterEnable { get; set; }
        public bool IsDebug { get; set; }
    }

    public static class ModSettingsLogic
    {
        private static readonly HashSet<string> Acronyms = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "mr", "igs", "h2h", "mvp", "evp", "ai", "ui", "lan", "to", "tos",
            "smg", "awp", "hof", "db", "cs", "id", "ids", "csv", "ot", "mr15", "2d"
        };

        private static readonly Dictionary<string, int> DisplayOrder = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "com.csmanager.tournamentexpansion", 10 },
            { "com.csmanager.matchenginefixesandbalance", 20 },
            { "com.csmanager.mr15mode", 30 },
            { "com.csmanager.betterratingsandawards", 40 },
            { "com.csmanager.bettertransfers", 50 },
            { "com.csmanager.shotgunarsenal", 60 },
            { "com.csmanager.esportshistory", 70 },
            { "com.csmanager.playerbiographies", 80 },
            { "com.csmanager.playertraits", 90 },
            { "com.csmanager.proregennames", 100 },
            { "com.csmanager.smarteventscheduler", 105 },
            { "com.csmanager.playerretraining", 106 },
            { "com.csmanager.dynamicrivalries", 107 },
            { "com.csmanager.economyrebalancer", 108 },
            { "com.csmanager.modsettingstab", 110 }
        };

        public static string FormatSettingLabel(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return "";
            }

            string normalized = key.Replace('_', ' ').Trim();
            var sb = new StringBuilder(normalized.Length + 8);

            for (int i = 0; i < normalized.Length; i++)
            {
                char c = normalized[i];
                if (i > 0 && c != ' ')
                {
                    char prev = normalized[i - 1];
                    char next = i + 1 < normalized.Length ? normalized[i + 1] : '\0';

                    bool boundaryLowerToUpper = char.IsLower(prev) && char.IsUpper(c);
                    bool boundaryAcronymEnd = char.IsUpper(prev) && char.IsUpper(c) && next != '\0' && char.IsLower(next);
                    bool boundaryLetterToDigit = char.IsLetter(prev) && char.IsDigit(c) && !IsMr15Token(normalized, i - 2) && !IsH2HToken(normalized, i - 1);
                    bool boundaryDigitToLetter = char.IsDigit(prev) && char.IsLetter(c) && !Is2DToken(normalized, i - 1) && !IsH2HToken(normalized, i - 2);

                    if (boundaryLowerToUpper || boundaryAcronymEnd || boundaryLetterToDigit || boundaryDigitToLetter)
                    {
                        if (sb.Length > 0 && sb[sb.Length - 1] != ' ')
                        {
                            sb.Append(' ');
                        }
                    }
                }
                sb.Append(c);
            }

            var words = sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i];
                if (Acronyms.Contains(w))
                {
                    words[i] = w.ToUpperInvariant();
                }
                else if (w.Length > 1)
                {
                    words[i] = char.ToUpperInvariant(w[0]) + w.Substring(1);
                }
                else
                {
                    words[i] = w.ToUpperInvariant();
                }
            }

            return string.Join(" ", words);
        }

        private static bool IsMr15Token(string s, int startIdx)
        {
            if (startIdx < 0 || startIdx + 4 > s.Length) return false;
            return s.Substring(startIdx, 4).Equals("mr15", StringComparison.OrdinalIgnoreCase);
        }

        private static bool Is2DToken(string s, int digitIdx)
        {
            if (digitIdx < 0 || digitIdx + 2 > s.Length) return false;
            return s[digitIdx] == '2' && (s[digitIdx + 1] == 'D' || s[digitIdx + 1] == 'd');
        }

        private static bool IsH2HToken(string s, int startIdx)
        {
            if (startIdx < 0 || startIdx + 3 > s.Length) return false;
            return s.Substring(startIdx, 3).Equals("h2h", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsMasterEnableKey(string key)
        {
            return string.Equals(key, "EnableMod", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsDebugSectionOrKey(string section, string key)
        {
            return string.Equals(section, "Debug", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(key, "VerboseLogging", StringComparison.OrdinalIgnoreCase);
        }

        public static int GetPluginDisplayOrder(string pluginGuid)
        {
            if (string.IsNullOrWhiteSpace(pluginGuid))
            {
                return 999;
            }
            return DisplayOrder.TryGetValue(pluginGuid.Trim(), out int order) ? order : 999;
        }

        public static bool MatchesFilter(ModSettingDescriptor item, string searchQuery, bool showDebug)
        {
            if (item == null)
            {
                return false;
            }
            if (!showDebug && item.IsDebug)
            {
                return false;
            }
            if (string.IsNullOrWhiteSpace(searchQuery))
            {
                return true;
            }

            string q = searchQuery.Trim();
            return ContainsIgnoreCase(item.PluginName, q) ||
                   ContainsIgnoreCase(item.Section, q) ||
                   ContainsIgnoreCase(item.Key, q) ||
                   ContainsIgnoreCase(item.DisplayLabel, q) ||
                   ContainsIgnoreCase(item.Description, q);
        }

        public static int StepIntValue(int current, int delta)
        {
            return current + delta;
        }

        public static float StepFloatValue(float current, float delta)
        {
            return (float)Math.Round(current + delta, 2);
        }

        public static float ChooseFloatStep(float current)
        {
            float abs = Math.Abs(current);
            if (abs <= 3f) return 0.1f;
            if (abs <= 20f) return 0.5f;
            return 1.0f;
        }

        private static bool ContainsIgnoreCase(string haystack, string needle)
        {
            return !string.IsNullOrEmpty(haystack) &&
                   haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
