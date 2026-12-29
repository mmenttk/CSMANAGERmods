using System;
using System.Collections.Generic;
using System.Linq;
using TournamentExpansion.Models;

namespace TournamentExpansion.Core
{
    public sealed class HostCityEntry
    {
        public int NationId { get; }
        public int Region { get; } // 0 = EU, 1 = Americas, 2 = Asia/Oceania/MENA
        public string CityName { get; }
        public bool IsMajorTier { get; }

        public HostCityEntry(int nationId, int region, string cityName, bool isMajorTier)
        {
            NationId = nationId;
            Region = region;
            CityName = cityName;
            IsMajorTier = isMajorTier;
        }
    }

    public sealed class MajorOrganizerSpec
    {
        public string Name { get; }
        public string Pattern { get; }
        public int[] PreferredNationIds { get; }
        public int[] AllowedRegions { get; } // null/empty = global
        public int Weight { get; }
        public string Logo { get; }
        public string IgsTier { get; }

        public MajorOrganizerSpec(
            string name,
            string pattern,
            int[] preferredNationIds,
            int[] allowedRegions,
            int weight,
            string logo = "",
            string igsTier = "default")
        {
            Name = name;
            Pattern = pattern;
            PreferredNationIds = preferredNationIds ?? Array.Empty<int>();
            AllowedRegions = allowedRegions ?? Array.Empty<int>();
            Weight = weight;
            Logo = logo ?? "";
            IgsTier = string.IsNullOrEmpty(igsTier) ? "default" : igsTier;
        }
    }

    /// <summary>
    /// Pure, Unity-free logic for realistic CS LAN/Major host city pools (excluding blocked nations)
    /// and dynamic CS Major tournament organizer naming (PGL, BLAST.tv, IEM, ELEAGUE, etc.).
    /// Shared with unit tests.
    /// </summary>
    public static class MajorAndHostPoolLogic
    {
        public static readonly HashSet<int> DefaultExcludedNationIds = new HashSet<int>
        {
            1,   // Afghanistan
            12,  // Belarus
            24,  // Cuba
            30,  // Eritrea
            44,  // Iran
            45,  // Iraq
            47,  // Israel
            73,  // Palestine
            82,  // Russia
            88,  // Somalia
            95,  // Syria
            99,  // Ukraine
            105, // Venezuela
            109  // Lebanon
        };

        // Curated real-world Counter-Strike LAN & Major cities (48 cities across EU / Americas / Asia-Oceania-MENA).
        public static readonly IReadOnlyList<HostCityEntry> DefaultHostCities = new[]
        {
            // Europe (0)
            new HostCityEntry(27, 0, "Copenhagen", true),
            new HostCityEntry(34, 0, "Paris", true),
            new HostCityEntry(34, 0, "Lyon", false),
            new HostCityEntry(36, 0, "Cologne", true),
            new HostCityEntry(36, 0, "Berlin", true),
            new HostCityEntry(36, 0, "Hamburg", false),
            new HostCityEntry(36, 0, "Frankfurt", false),
            new HostCityEntry(78, 0, "Katowice", true),
            new HostCityEntry(78, 0, "Krakow", true),
            new HostCityEntry(78, 0, "Warsaw", false),
            new HostCityEntry(93, 0, "Stockholm", true),
            new HostCityEntry(93, 0, "Malmö", true),
            new HostCityEntry(13, 0, "Antwerp", true),
            new HostCityEntry(101, 0, "London", true),
            new HostCityEntry(101, 0, "Birmingham", false),
            new HostCityEntry(40, 0, "Budapest", true),
            new HostCityEntry(81, 0, "Bucharest", true),
            new HostCityEntry(81, 0, "Cluj-Napoca", true),
            new HostCityEntry(84, 0, "Belgrade", true),
            new HostCityEntry(79, 0, "Lisbon", true),
            new HostCityEntry(91, 0, "Madrid", false),
            new HostCityEntry(91, 0, "Barcelona", false),
            new HostCityEntry(66, 0, "Rotterdam", false),
            new HostCityEntry(58, 0, "St. Julian's", false),
            new HostCityEntry(33, 0, "Helsinki", false),
            new HostCityEntry(26, 0, "Prague", false),
            new HostCityEntry(8, 0, "Vienna", false),
            new HostCityEntry(98, 0, "Istanbul", false),

            // Americas (1)
            new HostCityEntry(102, 1, "Austin", true),
            new HostCityEntry(102, 1, "Boston", true),
            new HostCityEntry(102, 1, "Dallas", true),
            new HostCityEntry(102, 1, "Atlanta", true),
            new HostCityEntry(102, 1, "New York", true),
            new HostCityEntry(102, 1, "Columbus", true),
            new HostCityEntry(102, 1, "Chicago", false),
            new HostCityEntry(102, 1, "Los Angeles", false),
            new HostCityEntry(16, 1, "Rio de Janeiro", true),
            new HostCityEntry(16, 1, "São Paulo", true),
            new HostCityEntry(18, 1, "Montreal", true),
            new HostCityEntry(18, 1, "Toronto", false),
            new HostCityEntry(5, 1, "Buenos Aires", false),
            new HostCityEntry(59, 1, "Monterrey", false),

            // Asia / Oceania / MENA (2)
            new HostCityEntry(20, 2, "Shanghai", true),
            new HostCityEntry(20, 2, "Chengdu", true),
            new HostCityEntry(20, 2, "Beijing", false),
            new HostCityEntry(7, 2, "Melbourne", true),
            new HostCityEntry(7, 2, "Sydney", true),
            new HostCityEntry(85, 2, "Singapore", true),
            new HostCityEntry(57, 2, "Kuala Lumpur", false),
            new HostCityEntry(83, 2, "Riyadh", true),
            new HostCityEntry(100, 2, "Abu Dhabi", false),
            new HostCityEntry(51, 2, "Astana", true),
            new HostCityEntry(90, 2, "Seoul", false),
            new HostCityEntry(49, 2, "Tokyo", false)
        };

        public static readonly IReadOnlyList<MajorOrganizerSpec> DefaultMajorOrganizers = new[]
        {
            new MajorOrganizerSpec("PGL",           "PGL Major {city} {year}",          Array.Empty<int>(),  null,               22, "", IgsTiers.None),
            new MajorOrganizerSpec("BLAST.tv",      "BLAST.tv {city} Major {year}",     Array.Empty<int>(),  null,               20, "", IgsTiers.None),
            new MajorOrganizerSpec("IEM",           "IEM {city} Major {year}",          Array.Empty<int>(),  null,               18, "", IgsTiers.Championship),
            new MajorOrganizerSpec("StarLadder",    "StarLadder {city} Major {year}",   new[] { 51, 40, 36 }, new[] { 0, 1, 2 }, 12, "", IgsTiers.None),
            new MajorOrganizerSpec("ELEAGUE",       "ELEAGUE Major: {city} {year}",     new[] { 102, 18, 16 }, new[] { 0, 1 },    9, "", IgsTiers.None),
            new MajorOrganizerSpec("ESL One",       "ESL One {city} Major {year}",      new[] { 36, 78, 16 }, new[] { 0, 1 },    10, "", IgsTiers.Championship),
            new MajorOrganizerSpec("FACEIT",        "FACEIT Major: {city} {year}",      new[] { 101 },       new[] { 0, 1 },      8, "", IgsTiers.None),
            new MajorOrganizerSpec("DreamHack",     "DreamHack {city} Major {year}",    new[] { 93, 81, 36 }, new[] { 0 },        7, "", IgsTiers.None),
            new MajorOrganizerSpec("MLG",           "MLG {city} Major {year}",          new[] { 102, 18 },   new[] { 1 },        12, "", IgsTiers.None),
            new MajorOrganizerSpec("Perfect World", "Perfect World {city} Major {year}", new[] { 20 },       null,                8, "", IgsTiers.None)
        };

        public static List<MajorOrganizerRule> CreateDefaultOrganizerRules()
        {
            return DefaultMajorOrganizers.Select(s => new MajorOrganizerRule
            {
                name = s.Name,
                pattern = s.Pattern,
                logo = s.Logo ?? "",
                igsTier = s.IgsTier ?? "default",
                weight = s.Weight,
                preferredNationIds = s.PreferredNationIds != null ? new List<int>(s.PreferredNationIds) : new List<int>(),
                allowedRegions = s.AllowedRegions != null ? new List<int>(s.AllowedRegions) : new List<int>(),
                enabled = true
            }).ToList();
        }

        public static string GetRegionLabel(int region)
        {
            switch (region)
            {
                case 0: return "EU";
                case 1: return "Americas";
                case 2: return "Asia/MENA";
                default: return "Global";
            }
        }

        public static string FormatCityReferenceLabel(HostCityEntry entry, string nationName)
        {
            if (entry == null) return "";
            string nat = string.IsNullOrWhiteSpace(nationName) ? $"Nation #{entry.NationId}" : nationName.Trim();
            string tier = entry.IsMajorTier ? " [MAJOR]" : "";
            return $"{entry.NationId}:{entry.CityName}  ({nat} • {GetRegionLabel(entry.Region)}){tier}";
        }

        private static readonly Dictionary<int, int> NationToRegionFallback = BuildNationRegionLookup();

        private static Dictionary<int, int> BuildNationRegionLookup()
        {
            var dict = new Dictionary<int, int>();
            foreach (var c in DefaultHostCities)
            {
                dict[c.NationId] = c.Region;
            }
            return dict;
        }

        public static List<HostCityEntry> ParseHostCityPool(
            IEnumerable<string> rawEntries,
            Func<string, (int nationId, int region)> nationNameResolver = null)
        {
            var result = new List<HostCityEntry>();
            if (rawEntries == null)
            {
                return result;
            }

            foreach (var raw in rawEntries)
            {
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }

                string trimmed = raw.Trim();
                int colon = trimmed.IndexOf(':');
                if (colon > 0 && colon < trimmed.Length - 1)
                {
                    string left = trimmed.Substring(0, colon).Trim();
                    string city = trimmed.Substring(colon + 1).Trim();
                    if (string.IsNullOrEmpty(city))
                    {
                        continue;
                    }

                    if (int.TryParse(left, out int nationId) && nationId > 0)
                    {
                        int region = NationToRegionFallback.TryGetValue(nationId, out int reg) ? reg : -1;
                        result.Add(new HostCityEntry(nationId, region, city, true));
                    }
                    else if (nationNameResolver != null)
                    {
                        var resolved = nationNameResolver(left);
                        if (resolved.nationId > 0)
                        {
                            result.Add(new HostCityEntry(resolved.nationId, resolved.region, city, true));
                        }
                    }
                }
                else
                {
                    // City-name lookup against curated CS pool
                    var match = DefaultHostCities.FirstOrDefault(
                        c => string.Equals(c.CityName, trimmed, StringComparison.OrdinalIgnoreCase));
                    if (match != null)
                    {
                        result.Add(match);
                    }
                }
            }

            return result;
        }

        public static List<HostCityEntry> ParseHostCityPoolCsv(
            string csv,
            Func<string, (int nationId, int region)> nationNameResolver = null)
        {
            if (string.IsNullOrWhiteSpace(csv))
            {
                return new List<HostCityEntry>();
            }
            var parts = csv.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return ParseHostCityPool(parts, nationNameResolver);
        }

        public static string FormatHostCityPoolCsv(IEnumerable<string> entries)
        {
            if (entries == null)
            {
                return "";
            }
            return string.Join(", ", entries.Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e.Trim()));
        }

        public static HashSet<int> ParseExcludedNationIds(string csv)
        {
            if (csv == null)
            {
                return new HashSet<int>(DefaultExcludedNationIds);
            }

            var set = new HashSet<int>();
            if (string.IsNullOrWhiteSpace(csv))
            {
                return set;
            }

            foreach (var part in csv.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(part.Trim(), out int id) && id > 0)
                {
                    set.Add(id);
                }
            }
            return set;
        }

        public static List<string> ParseOrganizerListCsv(string csv)
        {
            if (string.IsNullOrWhiteSpace(csv))
            {
                return new List<string>();
            }
            return csv.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static HostCityEntry PickHostCity(
            bool isMajorOrArenaTier,
            int? restrictToRegion,
            IReadOnlyList<HostCityEntry> customPool,
            ISet<int> excludedNationIds,
            IReadOnlyList<string> recentCities,
            double rand01,
            double regionRoll01)
        {
            bool usingCustom = customPool != null && customPool.Count > 0;
            List<HostCityEntry> candidates;
            if (usingCustom)
            {
                candidates = customPool.Where(c => c != null && c.NationId > 0).ToList();
            }
            else
            {
                var majorOnly = isMajorOrArenaTier
                    ? DefaultHostCities.Where(c => c.IsMajorTier).ToList()
                    : DefaultHostCities.ToList();
                candidates = majorOnly.Count > 0 ? majorOnly : DefaultHostCities.ToList();
            }

            if (excludedNationIds != null && excludedNationIds.Count > 0)
            {
                var filtered = candidates.Where(c => !excludedNationIds.Contains(c.NationId)).ToList();
                if (filtered.Count > 0)
                {
                    candidates = filtered;
                }
                else
                {
                    // Fallback to full default pool minus excluded nations if custom pool was fully blocked
                    var fallback = DefaultHostCities.Where(c => !excludedNationIds.Contains(c.NationId)).ToList();
                    if (fallback.Count > 0)
                    {
                        candidates = fallback;
                    }
                }
            }

            if (restrictToRegion.HasValue && restrictToRegion.Value >= 0 && restrictToRegion.Value <= 2)
            {
                var inRegion = candidates.Where(c => c.Region == restrictToRegion.Value).ToList();
                if (inRegion.Count > 0)
                {
                    candidates = inRegion;
                }
            }
            else if (isMajorOrArenaTier && !usingCustom)
            {
                // Realistic global Major regional split: 60% EU, 25% Americas, 15% Asia/Oceania/MENA
                int targetRegion = regionRoll01 < 0.60 ? 0 : (regionRoll01 < 0.85 ? 1 : 2);
                var regional = candidates.Where(c => c.Region == targetRegion).ToList();
                if (regional.Count > 0)
                {
                    candidates = regional;
                }
            }

            if (recentCities != null && recentCities.Count > 0)
            {
                var recentSet = new HashSet<string>(recentCities.Where(s => !string.IsNullOrEmpty(s)), StringComparer.OrdinalIgnoreCase);
                var fresh = candidates.Where(c => !recentSet.Contains(c.CityName)).ToList();
                if (fresh.Count > 0)
                {
                    candidates = fresh;
                }
            }

            if (candidates.Count == 0)
            {
                return DefaultHostCities[0];
            }

            double r = Math.Max(0.0, Math.Min(0.999999, rand01));
            int idx = (int)Math.Floor(r * candidates.Count);
            if (idx < 0) idx = 0;
            if (idx >= candidates.Count) idx = candidates.Count - 1;
            return candidates[idx];
        }

        public static MajorOrganizerSpec PickMajorOrganizerRule(
            IReadOnlyList<MajorOrganizerRule> customRules,
            int nationId,
            int region,
            string lastOrganizer,
            IReadOnlyList<string> legacyCsvOrgs,
            double rand01)
        {
            if (customRules != null && customRules.Count > 0)
            {
                var enabled = customRules
                    .Where(x => x != null && x.enabled && !string.IsNullOrWhiteSpace(x.name) && x.weight > 0)
                    .ToList();

                if (enabled.Count > 0)
                {
                    var weighted = new List<(MajorOrganizerSpec spec, int weight)>();
                    foreach (var rule in enabled)
                    {
                        if (rule.allowedRegions != null && rule.allowedRegions.Count > 0 && region >= 0 && !rule.allowedRegions.Contains(region))
                        {
                            continue;
                        }

                        int w = rule.weight;
                        if (rule.preferredNationIds != null && rule.preferredNationIds.Contains(nationId))
                        {
                            w = string.Equals(rule.name, "Perfect World", StringComparison.OrdinalIgnoreCase) && nationId == 20
                                ? w * 6
                                : w * 2;
                        }

                        string pat = !string.IsNullOrWhiteSpace(rule.pattern)
                            ? rule.pattern
                            : $"{rule.name.Trim()} {{city}} Major {{year}}";

                        weighted.Add((new MajorOrganizerSpec(
                            rule.name.Trim(),
                            pat,
                            rule.preferredNationIds?.ToArray(),
                            rule.allowedRegions?.ToArray(),
                            rule.weight,
                            rule.logo ?? "",
                            rule.igsTier ?? "default"), w));
                    }

                    if (weighted.Count == 0)
                    {
                        // If region filter excluded every custom rule, fall back to all enabled rules
                        foreach (var rule in enabled)
                        {
                            string pat = !string.IsNullOrWhiteSpace(rule.pattern)
                                ? rule.pattern
                                : $"{rule.name.Trim()} {{city}} Major {{year}}";
                            weighted.Add((new MajorOrganizerSpec(
                                rule.name.Trim(),
                                pat,
                                rule.preferredNationIds?.ToArray(),
                                rule.allowedRegions?.ToArray(),
                                rule.weight,
                                rule.logo ?? "",
                                rule.igsTier ?? "default"), rule.weight));
                        }
                    }

                    if (weighted.Count > 1 && !string.IsNullOrWhiteSpace(lastOrganizer))
                    {
                        var withoutLast = weighted.Where(x => !string.Equals(x.spec.Name, lastOrganizer, StringComparison.OrdinalIgnoreCase)).ToList();
                        if (withoutLast.Count > 0)
                        {
                            weighted = withoutLast;
                        }
                    }

                    double r = Math.Max(0.0, Math.Min(0.999999, rand01));
                    int total = weighted.Sum(x => x.weight);
                    double target = r * total;
                    double acc = 0.0;
                    foreach (var item in weighted)
                    {
                        acc += item.weight;
                        if (target < acc) return item.spec;
                    }
                    return weighted[weighted.Count - 1].spec;
                }
            }

            return PickMajorOrganizer(nationId, region, lastOrganizer, legacyCsvOrgs, rand01);
        }

        public static string ResolveEffectiveIgsTier(
            string perTournamentOverride,
            string organizerIgsTier,
            string templateIgsTier)
        {
            if (!string.IsNullOrWhiteSpace(perTournamentOverride)
                && !string.Equals(perTournamentOverride, "default", StringComparison.OrdinalIgnoreCase))
            {
                return perTournamentOverride;
            }
            if (!string.IsNullOrWhiteSpace(organizerIgsTier)
                && !string.Equals(organizerIgsTier, "default", StringComparison.OrdinalIgnoreCase))
            {
                return organizerIgsTier;
            }
            return string.IsNullOrWhiteSpace(templateIgsTier) ? IgsTiers.None : templateIgsTier;
        }

        public static string ResolveDynamicLogo(
            string organizerName,
            string configuredLogo,
            IReadOnlyCollection<string> availableLogoNames,
            IReadOnlyList<(string TournamentName, string Logo)> dbTournamentLogos,
            string fallbackLogo)
        {
            if (string.Equals(configuredLogo, "default", StringComparison.OrdinalIgnoreCase))
            {
                return fallbackLogo ?? "";
            }

            if (!string.IsNullOrWhiteSpace(configuredLogo)
                && !string.Equals(configuredLogo, "auto", StringComparison.OrdinalIgnoreCase))
            {
                string trimmed = configuredLogo.Trim();
                if (availableLogoNames != null && availableLogoNames.Count > 0)
                {
                    var exact = availableLogoNames.FirstOrDefault(n => string.Equals(n, trimmed, StringComparison.OrdinalIgnoreCase));
                    if (!string.IsNullOrEmpty(exact)) return exact;
                }
                return trimmed;
            }

            if (string.IsNullOrWhiteSpace(organizerName))
            {
                return fallbackLogo ?? "";
            }

            var keys = BuildOrganizerLogoKeys(organizerName);
            if (availableLogoNames != null && availableLogoNames.Count > 0)
            {
                // 1a. Prefer explicit "<key>_major" or "<key>major"
                foreach (var key in keys)
                {
                    var majorTex = availableLogoNames.FirstOrDefault(n =>
                        !string.IsNullOrEmpty(n)
                        && (n.IndexOf(key + "_major", StringComparison.OrdinalIgnoreCase) >= 0
                            || n.IndexOf(key + "major", StringComparison.OrdinalIgnoreCase) >= 0));
                    if (!string.IsNullOrEmpty(majorTex)) return majorTex;
                }

                // 1b. Exact match
                foreach (var key in keys)
                {
                    var exact = availableLogoNames.FirstOrDefault(n => string.Equals(n, key, StringComparison.OrdinalIgnoreCase));
                    if (!string.IsNullOrEmpty(exact)) return exact;
                }

                // 1c. Substring match (ignore super short 2-char keys like "pw" to avoid false positives)
                foreach (var key in keys.Where(k => k.Length >= 3))
                {
                    var sub = availableLogoNames.FirstOrDefault(n =>
                        !string.IsNullOrEmpty(n) && n.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (!string.IsNullOrEmpty(sub)) return sub;
                }
            }

            // 2. Borrow logo from an existing DB tournament with matching organizer name (e.g. "IEM Katowice")
            if (dbTournamentLogos != null && dbTournamentLogos.Count > 0)
            {
                foreach (var key in keys.Where(k => k.Length >= 3))
                {
                    var match = dbTournamentLogos.FirstOrDefault(t =>
                        !string.IsNullOrWhiteSpace(t.TournamentName)
                        && !string.IsNullOrWhiteSpace(t.Logo)
                        && t.TournamentName.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0
                        && (availableLogoNames == null || availableLogoNames.Count == 0
                            || availableLogoNames.Any(n => string.Equals(n, t.Logo, StringComparison.OrdinalIgnoreCase))));
                    if (!string.IsNullOrWhiteSpace(match.Logo))
                    {
                        return match.Logo;
                    }
                }
            }

            return fallbackLogo ?? "";
        }

        private static List<string> BuildOrganizerLogoKeys(string organizerName)
        {
            var keys = new List<string>();
            string clean = organizerName.Trim();
            void Add(string s)
            {
                if (!string.IsNullOrWhiteSpace(s) && !keys.Contains(s, StringComparer.OrdinalIgnoreCase))
                {
                    keys.Add(s);
                }
            }

            Add(clean);
            string lower = clean.ToLowerInvariant();
            if (lower.StartsWith("blast")) { Add("blast"); }
            if (lower.StartsWith("esl one")) { Add("eslone"); Add("esl"); }
            else if (lower.StartsWith("esl")) { Add("esl"); }
            if (lower == "iem" || lower.Contains("intel extreme")) { Add("iem"); Add("intel"); }
            if (lower.Contains("perfect world")) { Add("perfectworld"); Add("pw"); }
            if (lower.Contains("starladder")) { Add("starladder"); Add("sl"); }
            if (lower.Contains("dreamhack")) { Add("dreamhack"); Add("dh"); }
            int dot = clean.IndexOf('.');
            if (dot > 1) Add(clean.Substring(0, dot));
            int sp = clean.IndexOf(' ');
            if (sp > 1) Add(clean.Substring(0, sp));
            return keys;
        }

        public static MajorOrganizerSpec PickMajorOrganizer(
            int nationId,
            int region,
            string lastOrganizer,
            IReadOnlyList<string> customOrganizers,
            double rand01)
        {
            double r = Math.Max(0.0, Math.Min(0.999999, rand01));

            if (customOrganizers != null && customOrganizers.Count > 0)
            {
                var pool = customOrganizers
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Select(s => s.Trim())
                    .ToList();

                if (pool.Count > 1 && !string.IsNullOrWhiteSpace(lastOrganizer))
                {
                    var withoutLast = pool.Where(s => !string.Equals(s, lastOrganizer, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (withoutLast.Count > 0)
                    {
                        pool = withoutLast;
                    }
                }

                string chosen = pool.Count > 0 ? pool[(int)Math.Floor(r * pool.Count)] : "PGL";
                var known = DefaultMajorOrganizers.FirstOrDefault(
                    o => string.Equals(o.Name, chosen, StringComparison.OrdinalIgnoreCase));
                return known ?? new MajorOrganizerSpec(chosen, $"{chosen} {{city}} Major {{year}}", Array.Empty<int>(), null, 10);
            }

            var weighted = new List<(MajorOrganizerSpec spec, int weight)>();
            foreach (var spec in DefaultMajorOrganizers)
            {
                // Strict regional / nation gating for region-specific TOs
                if (string.Equals(spec.Name, "MLG", StringComparison.OrdinalIgnoreCase))
                {
                    if (nationId != 102 && nationId != 18) continue;
                }
                else if (string.Equals(spec.Name, "StarLadder", StringComparison.OrdinalIgnoreCase))
                {
                    if (region == 2 && nationId != 51) continue;
                }
                else if (spec.AllowedRegions.Length > 0 && region >= 0 && !spec.AllowedRegions.Contains(region))
                {
                    continue;
                }

                int w = spec.Weight;
                if (string.Equals(spec.Name, "Perfect World", StringComparison.OrdinalIgnoreCase))
                {
                    w = nationId == 20 ? spec.Weight * 8 : (region == 2 ? 2 : 1);
                    if (region != 2) continue; // Keep Perfect World Majors in Asia
                }
                else if (spec.PreferredNationIds.Contains(nationId))
                {
                    if (string.Equals(spec.Name, "ELEAGUE", StringComparison.OrdinalIgnoreCase))
                    {
                        w = spec.Weight * 3;
                    }
                    else if (string.Equals(spec.Name, "FACEIT", StringComparison.OrdinalIgnoreCase))
                    {
                        w = spec.Weight * 2;
                    }
                    else
                    {
                        w = (int)Math.Round(spec.Weight * 1.5);
                    }
                }

                if (w > 0)
                {
                    weighted.Add((spec, w));
                }
            }

            if (weighted.Count == 0)
            {
                weighted.Add((DefaultMajorOrganizers[0], 1));
            }

            if (weighted.Count > 1 && !string.IsNullOrWhiteSpace(lastOrganizer))
            {
                var withoutLast = weighted.Where(x => !string.Equals(x.spec.Name, lastOrganizer, StringComparison.OrdinalIgnoreCase)).ToList();
                if (withoutLast.Count > 0)
                {
                    weighted = withoutLast;
                }
            }

            int totalWeight = weighted.Sum(x => x.weight);
            double target = r * totalWeight;
            double acc = 0.0;
            foreach (var item in weighted)
            {
                acc += item.weight;
                if (target < acc)
                {
                    return item.spec;
                }
            }

            return weighted[weighted.Count - 1].spec;
        }

        public static string FormatMajorName(MajorOrganizerSpec spec, string city, int year)
        {
            string resolvedCity = string.IsNullOrWhiteSpace(city) ? "World" : city.Trim();
            string pattern = (spec != null && !string.IsNullOrWhiteSpace(spec.Pattern))
                ? spec.Pattern
                : "{organizer} {city} Major {year}";
            string orgName = spec?.Name ?? "PGL";

            return pattern
                .Replace("{organizer}", orgName)
                .Replace("{city}", resolvedCity)
                .Replace("{year}", year.ToString())
                .Trim();
        }

        public static bool ShouldUseDynamicMajorNaming(TournamentNamingRule rule)
        {
            if (rule == null || string.IsNullOrWhiteSpace(rule.pattern))
            {
                return true;
            }
            if (rule.pattern.IndexOf("{organizer}", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            return string.Equals(rule.pattern.Trim(), "{city} Major {year}", StringComparison.OrdinalIgnoreCase);
        }

        public const int MaxSafeStickerMoney = 2_000_000_000;

        /// <summary>
        /// Resolves Major sticker money pool bounds using either explicit USD overrides or a multiplier,
        /// safely clamped to [0, MaxSafeStickerMoney] to avoid int32 overflow in Random.Range(low, high + 2).
        /// </summary>
        public static (int low, int high) ResolveStickerPoolRange(
            int dbLow,
            int dbHigh,
            float multiplier,
            int lowOverride,
            int highOverride)
        {
            long lo;
            long hi;

            if (lowOverride > 0 || highOverride > 0)
            {
                lo = lowOverride > 0 ? lowOverride : Math.Max(0, dbLow);
                hi = highOverride > 0 ? highOverride : Math.Max(lo, Math.Max(0L, dbHigh));
            }
            else if (multiplier > 0f && Math.Abs(multiplier - 1f) > 0.001f)
            {
                lo = (long)Math.Round(Math.Max(0, dbLow) * (double)multiplier);
                hi = (long)Math.Round(Math.Max(0, dbHigh) * (double)multiplier);
            }
            else
            {
                lo = Math.Max(0L, dbLow);
                hi = Math.Max(0L, dbHigh);
            }

            if (lo > MaxSafeStickerMoney) lo = MaxSafeStickerMoney;
            if (hi > MaxSafeStickerMoney) hi = MaxSafeStickerMoney;
            if (hi < lo) hi = lo;
            return ((int)lo, (int)hi);
        }

        public static bool IsGenericCityMajorName(string name, string city, int year)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }
            string trimmed = name.Trim();
            if (!string.IsNullOrWhiteSpace(city))
            {
                string expected = $"{city.Trim()} Major {year}";
                if (string.Equals(trimmed, expected, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            // Also catch e.g. "World Major 2027"
            return string.Equals(trimmed, $"World Major {year}", StringComparison.OrdinalIgnoreCase);
        }
    }
}
