using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ProRegenNames.Core
{
    public enum RegionFlavor
    {
        Global,
        Nordic,
        WesternEu,
        EasternEuCis,
        BrazilSouthAmerica,
        NorthAmericaOceania,
        AsiaMena
    }

    public class RegenNameOptions
    {
        public bool UseRegionalFlavor { get; set; } = true;
        public bool AllowSubtleLeet { get; set; } = true;
        public bool AllowShortCapsTags { get; set; } = true;
        public List<string> CustomHandles { get; set; } = null;
    }

    public static class RegenNameLogic
    {
        // Curated original pro-CS-style roots (avoiding exact real-pro copies)
        private static readonly string[] GlobalRoots =
        {
            "kraz", "zolv", "mrek", "velik", "sorak", "zenko", "kalen", "drax", "nyx", "torin",
            "vexa", "kairo", "drim", "flak", "grit", "haze", "iron", "jolt", "kemp", "lurk",
            "mira", "nexo", "onyx", "pulse", "quell", "raze", "shiv", "takt", "vail", "wisp",
            "zero", "arc", "bolt", "crow", "dusk", "echo", "frost", "gale", "hawk", "jade",
            "kite", "lynx", "mist", "nova", "pike", "rift", "sage", "tide", "vale", "wren",
            "apex", "byte", "clip", "dart", "edge", "fuse", "grim", "hex", "ink", "jinx",
            "keen", "loom", "mask", "node", "orb", "peak", "quad", "rook", "scar", "trek",
            "vibe", "warp", "zeta", "brink", "crisp", "drift", "flare", "glint", "knack", "march",
            "nerve", "orbit", "prism", "quik", "reign", "spark", "trace", "vault", "zest", "braw"
        };

        private static readonly string[] NordicRoots =
        {
            "bjorn", "falk", "skov", "lund", "holm", "nors", "kold", "sven", "tord", "vig",
            "ask", "brim", "dalen", "erik", "finn", "gren", "hauk", "isak", "jarl", "keld",
            "lars", "malm", "nils", "odin", "pål", "rune", "sten", "torv", "ulf", "vik",
            "lind", "berg", "skog", "norr", "syd", "vest", "krog", "hvid", "svart", "blix",
            "krag", "mork", "snor", "thyr", "valk", "ekko", "fjell", "kyst", "myre", "stål"
        };

        private static readonly string[] WesternEuRoots =
        {
            "briz", "clair", "dorn", "faux", "gros", "hend", "jules", "klen", "leux", "morn",
            "noir", "parc", "quin", "raux", "sain", "trier", "vorn", "zack", "baud", "chen",
            "delp", "falken", "graf", "hertz", "kaiser", "loup", "marc", "neel", "otto", "pierre",
            "rene", "sieg", "toma", "valen", "weber", "yves", "zola", "alain", "bruno", "cedric",
            "dante", "fabre", "gaston", "hugo", "kevin", "leon", "mathis", "nico", "remi", "theo"
        };

        private static readonly string[] EasternEuCisRoots =
        {
            "volk", "sokol", "moroz", "grom", "bura", "krov", "zima", "tuman", "veter", "iskra",
            "kamen", "list", "mech", "ogon", "pula", "reka", "strel", "ten", "ugol", "zarya",
            "borya", "dima", "egor", "gleb", "igor", "kost", "lyov", "maks", "niko", "oleg",
            "pash", "roma", "stas", "tima", "vova", "yura", "zhor", "krak", "smok", "wilk",
            "orzel", "biel", "czar", "drak", "kosa", "mrok", "piotr", "radek", "tadek", "zenek",
            "sava", "milo", "jovan", "luka", "marko", "neman", "petar", "uros", "bogd", "darius"
        };

        private static readonly string[] BrazilSouthAmericaRoots =
        {
            "fogu", "lobo", "raio", "gelo", "neve", "sol", "lua", "faca", "bala", "mira",
            "chama", "vento", "pedra", "ouro", "prata", "furia", "garra", "bravo", "lento", "novo",
            "pato", "galo", "touro", "cobra", "tigre", "urso", "leao", "peixe", "bico", "teto",
            "nando", "caio", "lucas", "pedro", "raf", "davi", "guil", "tadeu", "renan", "thiago",
            "mateu", "bruno", "vitor", "jota", "biel", "kaue", "felps", "chelo", "kauan", "arthur",
            "taco", "gabi", "luan", "ruan", "igorz", "vini", "fabi", "dudu", "beto", "nicoz"
        };

        private static readonly string[] NorthAmericaOceaniaRoots =
        {
            "ace", "buck", "colt", "duke", "fletch", "grimm", "holt", "jax", "knox", "lane",
            "mace", "nash", "pike", "quinn", "reid", "seth", "tate", "vance", "wade", "zane",
            "blaze", "chase", "cruz", "dash", "flint", "grant", "hayes", "jace", "kane", "logan",
            "miles", "owen", "park", "rex", "shaw", "troy", "west", "york", "brock", "clay",
            "dean", "finn", "gage", "hank", "kyle", "mitch", "nick", "ross", "sam", "tyler"
        };

        private static readonly string[] AsiaMenaRoots =
        {
            "kuro", "shiro", "akira", "ren", "kai", "jin", "shin", "ryu", "sora", "taka",
            "yumi", "zen", "han", "ming", "wei", "long", "feng", "tao", "lin", "hao",
            "bata", "temu", "bold", "erden", "khur", "munkh", "sara", "tugs", "nara", "galt",
            "amir", "azad", "demir", "emre", "kagan", "mert", "onur", "tarik", "yigit", "zafer",
            "rami", "tariq", "zayd", "malik", "omar", "fadi", "nadim", "karim", "sami", "adi",
            "minho", "jun", "seong", "hyuk", "dong", "sang", "ho", "chan", "dae", "tae"
        };

        private static readonly string[] GlobalSuffixes =
        {
            "z", "zz", "N", "R", "X", "k", "y", "io", "ix", "ek", "er", "en", "is", "cs", "o", "a"
        };

        private static readonly string[] NordicSuffixes =
        {
            "en", "er", "z", "R", "N", "k", "y", "is", "zz", "sen", "lund", "o"
        };

        private static readonly string[] WesternEuSuffixes =
        {
            "o", "x", "z", "R", "N", "ix", "io", "y", "er", "en", "k", "zz"
        };

        private static readonly string[] EasternEuCisSuffixes =
        {
            "ov", "ek", "ich", "ok", "ik", "1", "z", "R", "k", "N", "y", "x"
        };

        private static readonly string[] BrazilSuffixes =
        {
            "inho", "zera", "z", "zz", "ao", "fps", "k", "x", "R", "N", "y", "in"
        };

        private static readonly string[] NorthAmericaSuffixes =
        {
            "y", "z", "R", "N", "X", "er", "s", "k", "zz", "e", "o", "2k"
        };

        private static readonly string[] AsiaMenaSuffixes =
        {
            "z", "k", "R", "N", "X", "o", "y", "en", "a", "ix", "zz", "e"
        };

        private static readonly string[] CleanFallbackSuffixes =
        {
            "z", "x", "k", "y", "cs", "2k", "N", "R", "zz", "io", "ix", "er"
        };

        private static readonly string[] Onsets =
        {
            "b", "br", "c", "cr", "d", "dr", "f", "fl", "g", "gr", "h", "j", "k", "kr",
            "l", "m", "n", "p", "pr", "r", "s", "sk", "sl", "sn", "st", "t", "tr", "v", "vr", "w", "z"
        };

        private static readonly string[] Nuclei =
        {
            "a", "e", "i", "o", "u", "ai", "ei", "ou", "y"
        };

        private static readonly string[] Codas =
        {
            "", "k", "l", "m", "n", "p", "r", "s", "t", "v", "x", "z", "rk", "rn", "lk", "nt", "st", "sh", "ch"
        };

        private static readonly string[] SecondSyllables =
        {
            "ak", "ek", "ik", "ok", "an", "en", "in", "on", "ar", "er", "ir", "or",
            "az", "ez", "iz", "oz", "ko", "ro", "so", "to", "vo", "zo", "ka", "ra", "sa", "ta"
        };

        private static readonly string[] ConsonantsForCaps =
        {
            "B", "C", "D", "F", "G", "H", "J", "K", "L", "M", "N", "P", "R", "S", "T", "V", "W", "X", "Z"
        };

        private static readonly Dictionary<string, RegionFlavor> NationLookup =
            new Dictionary<string, RegionFlavor>(StringComparer.OrdinalIgnoreCase)
            {
                // Nordic
                { "Denmark", RegionFlavor.Nordic },
                { "Sweden", RegionFlavor.Nordic },
                { "Norway", RegionFlavor.Nordic },
                { "Finland", RegionFlavor.Nordic },
                { "Iceland", RegionFlavor.Nordic },

                // Eastern EU / CIS / Balkans / Baltics
                { "Russia", RegionFlavor.EasternEuCis },
                { "Ukraine", RegionFlavor.EasternEuCis },
                { "Kazakhstan", RegionFlavor.EasternEuCis },
                { "Belarus", RegionFlavor.EasternEuCis },
                { "Poland", RegionFlavor.EasternEuCis },
                { "Czech Republic", RegionFlavor.EasternEuCis },
                { "Czechia", RegionFlavor.EasternEuCis },
                { "Slovakia", RegionFlavor.EasternEuCis },
                { "Serbia", RegionFlavor.EasternEuCis },
                { "Bosnia and Herzegovina", RegionFlavor.EasternEuCis },
                { "Bosnia", RegionFlavor.EasternEuCis },
                { "Croatia", RegionFlavor.EasternEuCis },
                { "Montenegro", RegionFlavor.EasternEuCis },
                { "Kosovo", RegionFlavor.EasternEuCis },
                { "North Macedonia", RegionFlavor.EasternEuCis },
                { "Romania", RegionFlavor.EasternEuCis },
                { "Bulgaria", RegionFlavor.EasternEuCis },
                { "Hungary", RegionFlavor.EasternEuCis },
                { "Lithuania", RegionFlavor.EasternEuCis },
                { "Latvia", RegionFlavor.EasternEuCis },
                { "Estonia", RegionFlavor.EasternEuCis },
                { "Moldova", RegionFlavor.EasternEuCis },
                { "Georgia", RegionFlavor.EasternEuCis },
                { "Armenia", RegionFlavor.EasternEuCis },
                { "Uzbekistan", RegionFlavor.EasternEuCis },

                // Brazil / South America / LatAm
                { "Brazil", RegionFlavor.BrazilSouthAmerica },
                { "Argentina", RegionFlavor.BrazilSouthAmerica },
                { "Chile", RegionFlavor.BrazilSouthAmerica },
                { "Uruguay", RegionFlavor.BrazilSouthAmerica },
                { "Peru", RegionFlavor.BrazilSouthAmerica },
                { "Colombia", RegionFlavor.BrazilSouthAmerica },
                { "Mexico", RegionFlavor.BrazilSouthAmerica },
                { "Venezuela", RegionFlavor.BrazilSouthAmerica },
                { "Ecuador", RegionFlavor.BrazilSouthAmerica },
                { "Paraguay", RegionFlavor.BrazilSouthAmerica },
                { "Bolivia", RegionFlavor.BrazilSouthAmerica },

                // NA / UK / Oceania
                { "United States", RegionFlavor.NorthAmericaOceania },
                { "USA", RegionFlavor.NorthAmericaOceania },
                { "Canada", RegionFlavor.NorthAmericaOceania },
                { "Australia", RegionFlavor.NorthAmericaOceania },
                { "New Zealand", RegionFlavor.NorthAmericaOceania },
                { "United Kingdom", RegionFlavor.NorthAmericaOceania },
                { "England", RegionFlavor.NorthAmericaOceania },
                { "Scotland", RegionFlavor.NorthAmericaOceania },
                { "Ireland", RegionFlavor.NorthAmericaOceania },

                // Asia / MENA
                { "China", RegionFlavor.AsiaMena },
                { "Mongolia", RegionFlavor.AsiaMena },
                { "South Korea", RegionFlavor.AsiaMena },
                { "Korea", RegionFlavor.AsiaMena },
                { "Japan", RegionFlavor.AsiaMena },
                { "Taiwan", RegionFlavor.AsiaMena },
                { "Hong Kong", RegionFlavor.AsiaMena },
                { "Thailand", RegionFlavor.AsiaMena },
                { "Vietnam", RegionFlavor.AsiaMena },
                { "Indonesia", RegionFlavor.AsiaMena },
                { "Philippines", RegionFlavor.AsiaMena },
                { "Malaysia", RegionFlavor.AsiaMena },
                { "Singapore", RegionFlavor.AsiaMena },
                { "India", RegionFlavor.AsiaMena },
                { "Pakistan", RegionFlavor.AsiaMena },
                { "Turkey", RegionFlavor.AsiaMena },
                { "Türkiye", RegionFlavor.AsiaMena },
                { "Israel", RegionFlavor.AsiaMena },
                { "Jordan", RegionFlavor.AsiaMena },
                { "Saudi Arabia", RegionFlavor.AsiaMena },
                { "UAE", RegionFlavor.AsiaMena },
                { "United Arab Emirates", RegionFlavor.AsiaMena },
                { "Lebanon", RegionFlavor.AsiaMena },
                { "Iran", RegionFlavor.AsiaMena },

                // Western EU
                { "France", RegionFlavor.WesternEu },
                { "Germany", RegionFlavor.WesternEu },
                { "Netherlands", RegionFlavor.WesternEu },
                { "Belgium", RegionFlavor.WesternEu },
                { "Spain", RegionFlavor.WesternEu },
                { "Portugal", RegionFlavor.WesternEu },
                { "Italy", RegionFlavor.WesternEu },
                { "Switzerland", RegionFlavor.WesternEu },
                { "Austria", RegionFlavor.WesternEu }
            };

        public static RegionFlavor ResolveRegionFlavor(string nationName, string regionName)
        {
            if (!string.IsNullOrWhiteSpace(nationName))
            {
                string trimmed = nationName.Trim();
                if (NationLookup.TryGetValue(trimmed, out var exact))
                {
                    return exact;
                }
            }

            if (!string.IsNullOrWhiteSpace(regionName))
            {
                string r = regionName.Trim();
                if (r.Equals("EU", StringComparison.OrdinalIgnoreCase)) return RegionFlavor.WesternEu;
                if (r.Equals("Americas", StringComparison.OrdinalIgnoreCase)) return RegionFlavor.NorthAmericaOceania;
                if (r.Equals("Asia", StringComparison.OrdinalIgnoreCase)) return RegionFlavor.AsiaMena;
            }

            return RegionFlavor.Global;
        }

        public static List<string> ParseCustomNamesText(string text)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(text))
            {
                return result;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var lines = text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
            foreach (var rawLine in lines)
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;

                int commentIdx = line.IndexOf('#');
                if (commentIdx >= 0)
                {
                    line = line.Substring(0, commentIdx).Trim();
                }

                string clean = SanitizeHandle(line);
                if (clean.Length >= 3 && clean.Length <= 14 && seen.Add(clean))
                {
                    result.Add(clean);
                }
            }
            return result;
        }

        public static string GenerateUniqueName(
            ISet<string> takenCaseInsensitive,
            RegionFlavor flavor,
            Random rng,
            RegenNameOptions options = null)
        {
            if (rng == null) rng = new Random();
            if (options == null) options = new RegenNameOptions();

            var activeFlavor = options.UseRegionalFlavor ? flavor : RegionFlavor.Global;
            var custom = options.CustomHandles != null && options.CustomHandles.Count > 0
                ? options.CustomHandles
                : null;

            for (int attempt = 0; attempt < 250; attempt++)
            {
                string candidate = GenerateCandidate(activeFlavor, rng, options, custom);
                if (!IsAcceptableCandidate(candidate))
                {
                    continue;
                }
                if (takenCaseInsensitive == null || !takenCaseInsensitive.Contains(candidate))
                {
                    return candidate;
                }
            }

            // Deterministic clean fallback (never random A8X9Q spam)
            string[] roots = GetRootsForFlavor(activeFlavor);
            for (int i = 0; i < 40; i++)
            {
                string baseRoot = SanitizeHandle(roots[rng.Next(roots.Length)]);
                string suffix = CleanFallbackSuffixes[rng.Next(CleanFallbackSuffixes.Length)];
                string candidate = ApplyCasing(baseRoot, rng) + suffix;
                if (IsAcceptableCandidate(candidate) && (takenCaseInsensitive == null || !takenCaseInsensitive.Contains(candidate)))
                {
                    return candidate;
                }
            }

            for (int n = 1; n <= 99; n++)
            {
                string baseRoot = SanitizeHandle(roots[rng.Next(roots.Length)]);
                string candidate = ApplyCasing(baseRoot, rng) + n.ToString("D2");
                if (IsAcceptableCandidate(candidate) && (takenCaseInsensitive == null || !takenCaseInsensitive.Contains(candidate)))
                {
                    return candidate;
                }
            }

            // Ultra-rare total saturation fallback
            return "pro_" + rng.Next(100, 999);
        }

        private static string GenerateCandidate(
            RegionFlavor flavor,
            Random rng,
            RegenNameOptions options,
            List<string> custom)
        {
            int roll = rng.Next(100);

            // 6% custom user handle pool when provided
            if (custom != null && roll < 6)
            {
                return custom[rng.Next(custom.Count)];
            }

            // Re-bucket into 0..93 across 5 core archetypes
            if (roll < 36)
            {
                // Archetype 1: Curated regional/global root (~30%)
                string root = PickRoot(flavor, rng);
                return ApplyCasing(SanitizeHandle(root), rng);
            }
            if (roll < 60)
            {
                // Archetype 2: Curated root + clean pro suffix (~24%)
                string root = SanitizeHandle(PickRoot(flavor, rng));
                string suffix = PickSuffix(flavor, rng);
                string baseCased = rng.Next(100) < 55 ? root.ToLowerInvariant() : TitleCase(root);
                return baseCased + suffix;
            }
            if (roll < 82)
            {
                // Archetype 3: Phonetic synthesized CS handle (~22%)
                string synth = SynthesizePhoneticTag(rng);
                if (rng.Next(100) < 28)
                {
                    synth += PickSuffix(flavor, rng);
                }
                return ApplyCasing(synth, rng);
            }
            if (roll < 92 && options.AllowSubtleLeet)
            {
                // Archetype 4: Subtle 1-character leet swap (~10%)
                string root = rng.Next(100) < 60 ? PickRoot(flavor, rng) : SynthesizePhoneticTag(rng);
                string clean = SanitizeHandle(root).ToLowerInvariant();
                return ApplySingleLeetSwap(clean, rng);
            }
            if (options.AllowShortCapsTags)
            {
                // Archetype 5: Short 3-4 letter ALL-CAPS pro tag (~8%)
                return GenerateShortCapsTag(rng);
            }

            // Fallback when optional styles are disabled: phonetic tag
            return ApplyCasing(SynthesizePhoneticTag(rng), rng);
        }

        private static string PickRoot(RegionFlavor flavor, Random rng)
        {
            if (flavor == RegionFlavor.Global || rng.Next(100) < 35)
            {
                return GlobalRoots[rng.Next(GlobalRoots.Length)];
            }
            string[] pool = GetRootsForFlavor(flavor);
            return pool[rng.Next(pool.Length)];
        }

        private static string[] GetRootsForFlavor(RegionFlavor flavor)
        {
            switch (flavor)
            {
                case RegionFlavor.Nordic: return NordicRoots;
                case RegionFlavor.WesternEu: return WesternEuRoots;
                case RegionFlavor.EasternEuCis: return EasternEuCisRoots;
                case RegionFlavor.BrazilSouthAmerica: return BrazilSouthAmericaRoots;
                case RegionFlavor.NorthAmericaOceania: return NorthAmericaOceaniaRoots;
                case RegionFlavor.AsiaMena: return AsiaMenaRoots;
                default: return GlobalRoots;
            }
        }

        private static string PickSuffix(RegionFlavor flavor, Random rng)
        {
            if (flavor == RegionFlavor.Global || rng.Next(100) < 40)
            {
                return GlobalSuffixes[rng.Next(GlobalSuffixes.Length)];
            }
            string[] pool;
            switch (flavor)
            {
                case RegionFlavor.Nordic: pool = NordicSuffixes; break;
                case RegionFlavor.WesternEu: pool = WesternEuSuffixes; break;
                case RegionFlavor.EasternEuCis: pool = EasternEuCisSuffixes; break;
                case RegionFlavor.BrazilSouthAmerica: pool = BrazilSuffixes; break;
                case RegionFlavor.NorthAmericaOceania: pool = NorthAmericaSuffixes; break;
                case RegionFlavor.AsiaMena: pool = AsiaMenaSuffixes; break;
                default: pool = GlobalSuffixes; break;
            }
            return pool[rng.Next(pool.Length)];
        }

        private static string SynthesizePhoneticTag(Random rng)
        {
            string onset = Onsets[rng.Next(Onsets.Length)];
            string nucleus = Nuclei[rng.Next(Nuclei.Length)];
            string coda = Codas[rng.Next(Codas.Length)];
            string first = onset + nucleus + coda;

            if (rng.Next(100) < 55 || first.Length < 4)
            {
                string second = SecondSyllables[rng.Next(SecondSyllables.Length)];
                // Avoid ugly triple vowels/consonants
                if (first.Length + second.Length <= 8)
                {
                    return first + second;
                }
            }
            return first;
        }

        private static string ApplyCasing(string handle, Random rng)
        {
            if (string.IsNullOrEmpty(handle)) return handle;
            int roll = rng.Next(100);
            if (roll < 52)
            {
                return handle.ToLowerInvariant();
            }
            if (roll < 88)
            {
                return TitleCase(handle);
            }
            // camelZ style: capitalize last letter if length >= 4
            string lower = handle.ToLowerInvariant();
            if (lower.Length >= 4 && char.IsLetter(lower[lower.Length - 1]))
            {
                return lower.Substring(0, lower.Length - 1) + char.ToUpperInvariant(lower[lower.Length - 1]);
            }
            return TitleCase(lower);
        }

        private static string ApplySingleLeetSwap(string lower, Random rng)
        {
            var indices = new List<int>();
            for (int i = 0; i < lower.Length; i++)
            {
                char c = lower[i];
                if (c == 'o' || c == 'i' || c == 'e' || c == 'a')
                {
                    indices.Add(i);
                }
            }
            if (indices.Count == 0)
            {
                return lower;
            }

            int pick = indices[rng.Next(indices.Count)];
            char replacement = lower[pick] switch
            {
                'o' => '0',
                'i' => '1',
                'e' => '3',
                'a' => '4',
                _ => lower[pick]
            };

            var chars = lower.ToCharArray();
            chars[pick] = replacement;
            return new string(chars);
        }

        private static string GenerateShortCapsTag(Random rng)
        {
            int len = rng.Next(100) < 60 ? 3 : 4;
            var sb = new StringBuilder(len);
            for (int i = 0; i < len; i++)
            {
                sb.Append(ConsonantsForCaps[rng.Next(ConsonantsForCaps.Length)]);
            }
            return sb.ToString();
        }

        private static string TitleCase(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            if (s.Length == 1) return s.ToUpperInvariant();
            return char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();
        }

        private static string SanitizeHandle(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var sb = new StringBuilder(raw.Length);
            foreach (char c in raw)
            {
                // Normalize accented Nordic/EU chars cleanly for CS handles
                if (c == 'å' || c == 'Å' || c == 'ä' || c == 'Ä') { sb.Append('a'); continue; }
                if (c == 'ö' || c == 'Ö' || c == 'ø' || c == 'Ø') { sb.Append('o'); continue; }
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-')
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        private static bool IsAcceptableCandidate(string candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate)) return false;
            return candidate.Length >= 3 && candidate.Length <= 14;
        }
    }
}
