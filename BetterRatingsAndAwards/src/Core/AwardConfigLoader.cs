using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace BetterRatingsAndAwards.Core
{
    /// <summary>
    /// Standalone reader for optional awardRules and majorOverrides.template from the active database's
    /// tournament_extensions.json, keeping BetterRatingsAndAwards zero-dependency on TournamentExpansion.
    /// </summary>
    public static class AwardConfigLoader
    {
        public const string SidecarFileName = "tournament_extensions.json";

        private sealed class SidecarAwardDto
        {
            public List<AwardRuleConfig> awardRules = new List<AwardRuleConfig>();
            public MajorOverrideDto majorOverrides = new MajorOverrideDto();
        }

        private sealed class MajorOverrideDto
        {
            public int template = 9;
        }

        private static string _loadedDbKey;
        private static SidecarAwardDto _cached = new SidecarAwardDto();

        private static void EnsureLoaded()
        {
            string dbName = DataHandler.customDataBaseToUse ?? "";
            bool isWorkshop = DataHandler.useWorkshopDatabase;
            string key = $"{isWorkshop}|{dbName}";
            if (string.Equals(_loadedDbKey, key, StringComparison.Ordinal))
            {
                return;
            }

            _loadedDbKey = key;
            _cached = new SidecarAwardDto();

            if (string.IsNullOrEmpty(dbName))
            {
                return;
            }

            try
            {
                string path = isWorkshop
                    ? Path.Combine(dbName, SidecarFileName)
                    : Path.Combine(Application.persistentDataPath, "Databases", dbName, SidecarFileName);

                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var parsed = JsonConvert.DeserializeObject<SidecarAwardDto>(json);
                    if (parsed != null)
                    {
                        if (parsed.awardRules == null) parsed.awardRules = new List<AwardRuleConfig>();
                        if (parsed.majorOverrides == null) parsed.majorOverrides = new MajorOverrideDto();
                        _cached = parsed;
                        Plugin.LogVerbose($"Loaded {_cached.awardRules.Count} award rule(s) from '{path}'.");
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"Failed to read optional {SidecarFileName} for DB '{dbName}': {ex.Message}");
            }
        }

        public static AwardRuleConfig GetAwardRule(int template)
        {
            EnsureLoaded();
            return _cached.awardRules?.FirstOrDefault(r => r != null && r.template == template);
        }

        public static int GetMajorTemplate()
        {
            EnsureLoaded();
            return _cached.majorOverrides != null && _cached.majorOverrides.template > 0
                ? _cached.majorOverrides.template
                : 9;
        }
    }
}
