using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using TournamentExpansion.Models;
using UnityEngine;

namespace TournamentExpansion.Core
{
    public static class ExtensionRegistry
    {
        public const string SidecarFileName = "tournament_extensions.json";
        public const string SaveFolderName = "TournamentExpansionSaves";
        public const string SaveExtension = ".tmod.json";

        public static TournamentExtensionsConfig DatabaseConfig { get; private set; } = new TournamentExtensionsConfig();
        public static SaveModState State { get; private set; } = new SaveModState();
        public static bool IsCreatingNewGame { get; internal set; }
        public static string ActiveSaveName { get; private set; } = "";

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore
        };

        public static string GetDatabaseSidecarPath(string databaseName, bool isWorkshop)
        {
            if (string.IsNullOrEmpty(databaseName))
            {
                return null;
            }
            return isWorkshop
                ? Path.Combine(databaseName, SidecarFileName)
                : Path.Combine(Application.persistentDataPath, "Databases", databaseName, SidecarFileName);
        }

        public static string GetSaveSidecarPath(string saveNameOrPath)
        {
            string saveName = Path.GetFileNameWithoutExtension(saveNameOrPath ?? "");
            if (string.IsNullOrEmpty(saveName))
            {
                return null;
            }
            return Path.Combine(Application.persistentDataPath, SaveFolderName, saveName + SaveExtension);
        }

        public static void LoadDatabaseConfig(string databaseName, bool isWorkshop)
        {
            try
            {
                string path = GetDatabaseSidecarPath(databaseName, isWorkshop);
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var parsed = JsonConvert.DeserializeObject<TournamentExtensionsConfig>(json);
                    if (parsed != null)
                    {
                        EnsureDefaults(parsed);
                        DatabaseConfig = parsed;
                        Plugin.Log?.LogInfo(
                            $"Loaded {SidecarFileName} for DB '{databaseName}': " +
                            $"{parsed.stages.Count} stage configs, {parsed.qualifierLinks.Count} qualifier links.");
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Failed to load {SidecarFileName} for DB '{databaseName}': {ex}");
            }

            DatabaseConfig = new TournamentExtensionsConfig();
        }

        public static void ResetDatabaseConfig()
        {
            DatabaseConfig = new TournamentExtensionsConfig();
        }

        public static void SaveDatabaseConfig(string databaseName, bool isWorkshop = false)
        {
            try
            {
                string targetPath = GetDatabaseSidecarPath(databaseName, isWorkshop);
                if (string.IsNullOrEmpty(targetPath))
                {
                    return;
                }
                EnsureDefaults(DatabaseConfig);
                DatabaseConfig.stages.RemoveAll(s => s == null || s.stage <= 0);
                bool hasContent =
                    DatabaseConfig.stages.Count > 0 ||
                    DatabaseConfig.qualifierLinks.Count > 0 ||
                    DatabaseConfig.namingRules.Count > 0 ||
                    DatabaseConfig.locationRules.Count > 0 ||
                    DatabaseConfig.awardRules.Count > 0 ||
                    (DatabaseConfig.igsConfig?.eventRules?.Count ?? 0) > 0 ||
                    (DatabaseConfig.majorOverrides?.stickerStageIndices?.Count ?? 0) > 0 ||
                    (DatabaseConfig.majorOverrides?.organizerRules?.Count ?? 0) > 0;

                if (!hasContent && !File.Exists(targetPath))
                {
                    return;
                }

                string dir = Path.GetDirectoryName(targetPath);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                string tmpPath = targetPath + ".tmp";
                string json = JsonConvert.SerializeObject(DatabaseConfig, JsonSettings);
                File.WriteAllText(tmpPath, json);
                if (File.Exists(targetPath))
                {
                    File.Delete(targetPath);
                }
                File.Move(tmpPath, targetPath);
                Plugin.Log?.LogInfo(
                    $"Saved {SidecarFileName} for DB '{databaseName}': " +
                    $"{DatabaseConfig.stages.Count} stages, {DatabaseConfig.qualifierLinks.Count} qualifiers, " +
                    $"{DatabaseConfig.namingRules.Count} naming rules, {DatabaseConfig.locationRules.Count} location rules.");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Failed to save {SidecarFileName} for DB '{databaseName}': {ex}");
            }
        }

        public static void ResetStateForNewGame(string databaseName)
        {
            EnsureDefaults(DatabaseConfig);
            State = new SaveModState
            {
                schemaVersion = 1,
                databaseName = databaseName ?? "",
                matchRoutes = new Dictionary<int, MatchRoute>(),
                stageConfigs = new Dictionary<int, StageExtensionConfig>(),
                qualifierLinks = DatabaseConfig.qualifierLinks.Select(q => q.Clone()).ToList(),
                namingRules = DatabaseConfig.namingRules.Select(r => r.Clone()).ToList(),
                locationRules = DatabaseConfig.locationRules.Select(r => r.Clone()).ToList(),
                igsConfig = DatabaseConfig.igsConfig != null ? DatabaseConfig.igsConfig.Clone() : new IgsConfig(),
                awardRules = DatabaseConfig.awardRules != null ? DatabaseConfig.awardRules.Select(r => r.Clone()).ToList() : new List<TournamentAwardRule>(),
                igsState = new IgsSaveState(),
                tournamentCityOverrides = new Dictionary<int, string>(),
                baseTemplateNames = new Dictionary<int, string>(),
                baseTemplateLogos = new Dictionary<int, string>(),
                tournamentOrganizerById = new Dictionary<int, string>(),
                tournamentIgsTierOverrides = new Dictionary<int, string>(),
                editionCounters = new Dictionary<int, int>(),
                formattedTournamentIds = new List<int>(),
                recentHostCitiesByTemplate = new Dictionary<int, List<string>>(),
                lastMajorOrganizer = "",
                majorOverrides = DatabaseConfig.majorOverrides != null ? DatabaseConfig.majorOverrides.Clone() : new MajorOverrideConfig(),
                filledQualifierSlots = new Dictionary<string, List<int>>(),
                fallbackTriggeredStageIds = new List<int>(),
                processedQualifierSourceStageIds = new List<int>()
            };
        }

        public static void BindStageConfigs(IEnumerable<TournamentStage> stages)
        {
            if (stages == null || State == null)
            {
                return;
            }
            EnsureDefaults(DatabaseConfig);
            foreach (var stage in stages)
            {
                if (stage == null || stage.id <= 0)
                {
                    continue;
                }
                if (State.stageConfigs.ContainsKey(stage.id))
                {
                    continue;
                }
                var templateCfg = FindDatabaseStageConfig(stage.parentTemplate, stage.stage, (int)stage.regionEligibility);
                if (templateCfg != null)
                {
                    State.stageConfigs[stage.id] = templateCfg.Clone();
                    Plugin.LogVerbose(
                        $"Bound stage config '{templateCfg.mode}' to stage id={stage.id} " +
                        $"(tpl={stage.parentTemplate}, stage={stage.stage}, region={stage.regionEligibility}).");
                }
            }
        }

        public static StageExtensionConfig FindDatabaseStageConfig(int parentTemplate, int stageIndex, int region)
        {
            if (DatabaseConfig?.stages == null)
            {
                return null;
            }
            // Prefer exact region match first, then wildcard (regionEligibility == null)
            var exact = DatabaseConfig.stages.FirstOrDefault(s =>
                s.parentTemplate == parentTemplate && s.stage == stageIndex &&
                s.regionEligibility.HasValue && s.regionEligibility.Value == region);
            if (exact != null)
            {
                return exact;
            }
            return DatabaseConfig.stages.FirstOrDefault(s =>
                s.parentTemplate == parentTemplate && s.stage == stageIndex &&
                !s.regionEligibility.HasValue);
        }

        public static StageExtensionConfig GetStageConfig(TournamentStage stage)
        {
            if (stage == null)
            {
                return null;
            }
            if (State?.stageConfigs != null && State.stageConfigs.TryGetValue(stage.id, out var runtimeCfg))
            {
                return runtimeCfg;
            }
            var dbCfg = FindDatabaseStageConfig(stage.parentTemplate, stage.stage, (int)stage.regionEligibility);
            if (dbCfg != null && State?.stageConfigs != null && stage.id > 0)
            {
                var cloned = dbCfg.Clone();
                State.stageConfigs[stage.id] = cloned;
                return cloned;
            }
            return dbCfg;
        }

        public static IEnumerable<QualifierLinkRule> GetActiveQualifierLinks()
        {
            if (State?.qualifierLinks != null && State.qualifierLinks.Count > 0)
            {
                return State.qualifierLinks;
            }
            if (DatabaseConfig?.qualifierLinks != null)
            {
                return DatabaseConfig.qualifierLinks;
            }
            return Array.Empty<QualifierLinkRule>();
        }

        public static void EnsureDatabaseConfigLoadedForActiveSave()
        {
            bool needsLoad = DatabaseConfig == null ||
                ((DatabaseConfig.namingRules == null || DatabaseConfig.namingRules.Count == 0) &&
                 (DatabaseConfig.locationRules == null || DatabaseConfig.locationRules.Count == 0) &&
                 (DatabaseConfig.awardRules == null || DatabaseConfig.awardRules.Count == 0) &&
                 ((DatabaseConfig.igsConfig?.eventRules?.Count ?? 0) == 0) &&
                 ((DatabaseConfig.majorOverrides?.organizerRules?.Count ?? 0) == 0) &&
                 (DatabaseConfig.stages == null || DatabaseConfig.stages.Count == 0));

            if (needsLoad && !string.IsNullOrEmpty(DataHandler.customDataBaseToUse))
            {
                LoadDatabaseConfig(DataHandler.customDataBaseToUse, DataHandler.useWorkshopDatabase);
            }

            if (State != null && DatabaseConfig?.namingRules != null && DatabaseConfig.namingRules.Count > 0)
            {
                State.namingRules ??= new List<TournamentNamingRule>();
                if (State.namingRules.Count == 0)
                {
                    State.namingRules = DatabaseConfig.namingRules.Select(r => r.Clone()).ToList();
                }
            }
            if (State != null && DatabaseConfig?.locationRules != null && DatabaseConfig.locationRules.Count > 0)
            {
                State.locationRules ??= new List<TournamentLocationRule>();
                if (State.locationRules.Count == 0)
                {
                    State.locationRules = DatabaseConfig.locationRules.Select(r => r.Clone()).ToList();
                }
            }
            if (State != null && DatabaseConfig?.igsConfig != null && (DatabaseConfig.igsConfig.eventRules?.Count ?? 0) > 0)
            {
                State.igsConfig ??= new IgsConfig();
                State.igsConfig.eventRules ??= new List<IgsEventRule>();
                if (State.igsConfig.eventRules.Count == 0)
                {
                    State.igsConfig = DatabaseConfig.igsConfig.Clone();
                }
            }
            if (State != null && DatabaseConfig?.awardRules != null && DatabaseConfig.awardRules.Count > 0)
            {
                State.awardRules ??= new List<TournamentAwardRule>();
                if (State.awardRules.Count == 0)
                {
                    State.awardRules = DatabaseConfig.awardRules.Select(r => r.Clone()).ToList();
                }
            }
            if (State != null && DatabaseConfig?.majorOverrides?.organizerRules != null && DatabaseConfig.majorOverrides.organizerRules.Count > 0)
            {
                State.majorOverrides ??= new MajorOverrideConfig();
                State.majorOverrides.organizerRules ??= new List<MajorOrganizerRule>();
                if (State.majorOverrides.organizerRules.Count == 0)
                {
                    State.majorOverrides.organizerRules = DatabaseConfig.majorOverrides.organizerRules.Select(r => r.Clone()).ToList();
                }
            }
            if (State != null)
            {
                State.igsState ??= new IgsSaveState();
                State.baseTemplateLogos ??= new Dictionary<int, string>();
                State.tournamentOrganizerById ??= new Dictionary<int, string>();
                State.tournamentIgsTierOverrides ??= new Dictionary<int, string>();
            }
        }

        public static IgsConfig GetIgsConfig()
        {
            if (State?.igsConfig != null && (State.igsConfig.eventRules?.Count ?? 0) > 0)
            {
                return State.igsConfig;
            }
            if (DatabaseConfig?.igsConfig != null)
            {
                return DatabaseConfig.igsConfig;
            }
            return State?.igsConfig ?? new IgsConfig();
        }

        public static string GetIgsEventTier(int template)
        {
            var cfg = GetIgsConfig();
            var rule = cfg?.eventRules?.FirstOrDefault(r => r != null && r.template == template);
            return (rule != null && !string.IsNullOrEmpty(rule.igsTier)) ? rule.igsTier : IgsTiers.None;
        }

        public static string GetIgsEventTierForTournament(Tournament t)
        {
            if (t == null)
            {
                return IgsTiers.None;
            }

            string templateTier = GetIgsEventTier(t.template);
            string perTourney = null;
            State?.tournamentIgsTierOverrides?.TryGetValue(t.id, out perTourney);

            string orgIgs = null;
            bool isMajor = t.HasStickerMoney() || t.template == GetMajorOverrides().template;
            if (isMajor && string.IsNullOrEmpty(perTourney))
            {
                string orgName = null;
                State?.tournamentOrganizerById?.TryGetValue(t.id, out orgName);
                var customRules = GetMajorOverrides()?.organizerRules;
                if (!string.IsNullOrEmpty(orgName))
                {
                    var matchRule = customRules?.FirstOrDefault(r => r != null && string.Equals(r.name, orgName, StringComparison.OrdinalIgnoreCase));
                    if (matchRule != null)
                    {
                        orgIgs = matchRule.igsTier;
                    }
                    else
                    {
                        var defSpec = MajorAndHostPoolLogic.DefaultMajorOrganizers
                            .FirstOrDefault(o => string.Equals(o.Name, orgName, StringComparison.OrdinalIgnoreCase));
                        orgIgs = defSpec?.IgsTier;
                    }
                }
                else if (!string.IsNullOrEmpty(t.name))
                {
                    // Fallback: infer organizer from Major name prefix (e.g. "IEM Cologne Major 2027")
                    var matchRule = customRules?.FirstOrDefault(r =>
                        r != null && !string.IsNullOrWhiteSpace(r.name)
                        && t.name.IndexOf(r.name, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (matchRule != null)
                    {
                        orgIgs = matchRule.igsTier;
                    }
                    else
                    {
                        var defSpec = MajorAndHostPoolLogic.DefaultMajorOrganizers
                            .FirstOrDefault(o => t.name.IndexOf(o.Name, StringComparison.OrdinalIgnoreCase) >= 0);
                        orgIgs = defSpec?.IgsTier;
                    }
                }
            }

            return MajorAndHostPoolLogic.ResolveEffectiveIgsTier(perTourney, orgIgs, templateTier);
        }

        public static void SetDatabaseIgsEventTier(int template, string tier)
        {
            EnsureDefaults(DatabaseConfig);
            DatabaseConfig.igsConfig ??= new IgsConfig();
            DatabaseConfig.igsConfig.eventRules ??= new List<IgsEventRule>();

            var existing = DatabaseConfig.igsConfig.eventRules.FirstOrDefault(r => r != null && r.template == template);
            if (string.IsNullOrEmpty(tier) || string.Equals(tier, IgsTiers.None, StringComparison.OrdinalIgnoreCase))
            {
                if (existing != null)
                {
                    DatabaseConfig.igsConfig.eventRules.Remove(existing);
                }
                return;
            }

            if (existing == null)
            {
                DatabaseConfig.igsConfig.eventRules.Add(new IgsEventRule
                {
                    template = template,
                    igsTier = tier
                });
            }
            else
            {
                existing.igsTier = tier;
            }
        }

        public static TournamentAwardRule GetAwardRule(int template)
        {
            if (State?.awardRules != null)
            {
                var found = State.awardRules.FirstOrDefault(r => r != null && r.template == template);
                if (found != null)
                {
                    return found;
                }
            }
            if (DatabaseConfig?.awardRules != null)
            {
                var found = DatabaseConfig.awardRules.FirstOrDefault(r => r != null && r.template == template);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        public static TournamentAwardRule GetOrCreateDatabaseAwardRule(int template)
        {
            EnsureDefaults(DatabaseConfig);
            var existing = DatabaseConfig.awardRules.FirstOrDefault(r => r != null && r.template == template);
            if (existing == null)
            {
                existing = new TournamentAwardRule { template = template };
                DatabaseConfig.awardRules.Add(existing);
            }
            return existing;
        }

        public static TournamentLocationRule GetLocationRule(int template)
        {
            if (State?.locationRules != null)
            {
                var found = State.locationRules.FirstOrDefault(r => r != null && r.template == template);
                if (found != null)
                {
                    return found;
                }
            }
            if (DatabaseConfig?.locationRules != null)
            {
                var found = DatabaseConfig.locationRules.FirstOrDefault(r => r != null && r.template == template);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        public static TournamentLocationRule GetOrCreateDatabaseLocationRule(int template)
        {
            EnsureDefaults(DatabaseConfig);
            var existing = DatabaseConfig.locationRules.FirstOrDefault(r => r != null && r.template == template);
            if (existing == null)
            {
                existing = new TournamentLocationRule { template = template };
                DatabaseConfig.locationRules.Add(existing);
            }
            existing.springLocation ??= new SeasonLocationPin();
            existing.fallLocation ??= new SeasonLocationPin();
            existing.customHostPool ??= new List<string>();
            return existing;
        }

        public static TournamentNamingRule GetOrCreateDatabaseNamingRule(int template)
        {
            EnsureDefaults(DatabaseConfig);
            var existing = DatabaseConfig.namingRules.FirstOrDefault(r => r != null && r.template == template);
            if (existing == null)
            {
                existing = new TournamentNamingRule { template = template };
                DatabaseConfig.namingRules.Add(existing);
            }
            return existing;
        }

        public static StageExtensionConfig GetOrCreateDatabaseStageConfig(int template, int stageIndex, int region)
        {
            EnsureDefaults(DatabaseConfig);
            var existing = DatabaseConfig.stages.FirstOrDefault(s =>
                s != null && s.parentTemplate == template && s.stage == stageIndex &&
                (!s.regionEligibility.HasValue || s.regionEligibility.Value == region));
            if (existing == null)
            {
                existing = new StageExtensionConfig
                {
                    parentTemplate = template,
                    stage = stageIndex,
                    regionEligibility = region
                };
                DatabaseConfig.stages.Add(existing);
            }
            existing.customRoundNames ??= new Dictionary<int, string>();
            return existing;
        }

        public static TournamentNamingRule GetNamingRule(int template)
        {
            if (State?.namingRules != null)
            {
                var found = State.namingRules.FirstOrDefault(r => r != null && r.template == template);
                if (found != null)
                {
                    return found;
                }
            }
            if (DatabaseConfig?.namingRules != null)
            {
                var found = DatabaseConfig.namingRules.FirstOrDefault(r => r != null && r.template == template);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        public static MajorOverrideConfig GetMajorOverrides()
        {
            if (State?.majorOverrides != null)
            {
                return State.majorOverrides;
            }
            return DatabaseConfig?.majorOverrides ?? new MajorOverrideConfig();
        }

        public static MatchRoute GetMatchRoute(int matchId)
        {
            if (State?.matchRoutes != null && State.matchRoutes.TryGetValue(matchId, out var route))
            {
                return route;
            }
            return null;
        }

        public static void SetMatchRoute(int matchId, MatchRoute route)
        {
            if (State == null)
            {
                State = new SaveModState();
            }
            if (State.matchRoutes == null)
            {
                State.matchRoutes = new Dictionary<int, MatchRoute>();
            }
            State.matchRoutes[matchId] = route;
        }

        public static void ClearStageRoutes(int stageId)
        {
            if (State?.matchRoutes == null)
            {
                return;
            }
            var toRemove = State.matchRoutes
                .Where(kv => kv.Value != null && kv.Value.stageId == stageId)
                .Select(kv => kv.Key)
                .ToList();
            foreach (var k in toRemove)
            {
                State.matchRoutes.Remove(k);
            }
        }

        public static bool ShouldRelaxOverlap()
        {
            bool pluginToggle = Plugin.RelaxQualifierOverlapHardStop == null || Plugin.RelaxQualifierOverlapHardStop.Value;
            bool dbToggle = DatabaseConfig?.settings == null || DatabaseConfig.settings.relaxQualifierOverlapHardStop;
            return pluginToggle && dbToggle;
        }

        public static bool ShouldGuardSponsors()
        {
            bool pluginToggle = Plugin.EnableSponsorNullGuard == null || Plugin.EnableSponsorNullGuard.Value;
            bool dbToggle = DatabaseConfig?.settings == null || DatabaseConfig.settings.enableSponsorNullGuard;
            return pluginToggle && dbToggle;
        }

        public static bool AreLinkedQualifierAndTarget(int templateA, int templateB)
        {
            if (templateA == templateB)
            {
                return false;
            }
            foreach (var rule in GetActiveQualifierLinks())
            {
                if ((rule.sourceTemplate == templateA && rule.targetTemplate == templateB) ||
                    (rule.sourceTemplate == templateB && rule.targetTemplate == templateA))
                {
                    return true;
                }
            }
            return false;
        }

        public static void SaveState(string saveNameOrPath)
        {
            try
            {
                string targetPath = GetSaveSidecarPath(saveNameOrPath);
                if (string.IsNullOrEmpty(targetPath))
                {
                    return;
                }
                ActiveSaveName = Path.GetFileNameWithoutExtension(saveNameOrPath);
                State ??= new SaveModState();
                State.databaseName = !string.IsNullOrEmpty(DataHandler.customDataBaseToUse)
                    ? DataHandler.customDataBaseToUse
                    : (State.databaseName ?? "");
                string dir = Path.GetDirectoryName(targetPath);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                string tmpPath = targetPath + ".tmp";
                string json = JsonConvert.SerializeObject(State, JsonSettings);
                File.WriteAllText(tmpPath, json);
                if (File.Exists(targetPath))
                {
                    File.Delete(targetPath);
                }
                File.Move(tmpPath, targetPath);
                Plugin.LogVerbose($"Saved mod state to '{targetPath}' ({State?.matchRoutes?.Count ?? 0} match routes).");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Failed to save mod state for '{saveNameOrPath}': {ex}");
            }
        }

        public static void LoadState(string saveNameOrPath)
        {
            ActiveSaveName = Path.GetFileNameWithoutExtension(saveNameOrPath ?? "");
            // Always clear previous save's DB sidecar so rules never leak across different saves/vanilla
            ResetDatabaseConfig();
            try
            {
                string path = GetSaveSidecarPath(saveNameOrPath);
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var loaded = JsonConvert.DeserializeObject<SaveModState>(json);
                    if (loaded != null)
                    {
                        EnsureStateDefaults(loaded);
                        State = loaded;
                        if (!string.IsNullOrEmpty(loaded.databaseName))
                        {
                            LoadDatabaseConfig(loaded.databaseName, DataHandler.useWorkshopDatabase);
                        }
                        Plugin.Log?.LogInfo(
                            $"Loaded mod state for save '{ActiveSaveName}': " +
                            $"{loaded.matchRoutes.Count} routes, {loaded.stageConfigs.Count} stage configs, {loaded.qualifierLinks.Count} qualifier links.");
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Failed to load mod state for '{saveNameOrPath}': {ex}");
            }

            // Vanilla save without companion file: start with empty state (do not inject DB rules unless DB matches later)
            State = new SaveModState
            {
                databaseName = DataHandler.customDataBaseToUse ?? ""
            };
            Plugin.LogVerbose($"No mod sidecar found for save '{ActiveSaveName}'; initialized empty state.");
        }

        private static void EnsureDefaults(TournamentExtensionsConfig cfg)
        {
            cfg.stages ??= new List<StageExtensionConfig>();
            cfg.qualifierLinks ??= new List<QualifierLinkRule>();
            cfg.namingRules ??= new List<TournamentNamingRule>();
            cfg.locationRules ??= new List<TournamentLocationRule>();
            cfg.igsConfig ??= new IgsConfig();
            cfg.igsConfig.eventRules ??= new List<IgsEventRule>();
            cfg.awardRules ??= new List<TournamentAwardRule>();
            cfg.majorOverrides ??= new MajorOverrideConfig();
            cfg.majorOverrides.stickerStageIndices ??= new List<int>();
            cfg.majorOverrides.organizerRules ??= new List<MajorOrganizerRule>();
            cfg.settings ??= new ExtensionSettings();
        }

        private static void EnsureStateDefaults(SaveModState s)
        {
            s.matchRoutes ??= new Dictionary<int, MatchRoute>();
            s.stageConfigs ??= new Dictionary<int, StageExtensionConfig>();
            s.qualifierLinks ??= new List<QualifierLinkRule>();
            s.namingRules ??= new List<TournamentNamingRule>();
            s.locationRules ??= new List<TournamentLocationRule>();
            s.igsConfig ??= new IgsConfig();
            s.igsConfig.eventRules ??= new List<IgsEventRule>();
            s.awardRules ??= new List<TournamentAwardRule>();
            s.igsState ??= new IgsSaveState();
            s.igsState.currentWindowEvents ??= new List<IgsHistoryEntry>();
            s.igsState.completedSeasons ??= new List<IgsSeasonRecord>();
            s.igsState.spoilerBonuses ??= new List<IgsSpoilerRecord>();
            s.igsState.processedTournamentIds ??= new List<int>();
            s.tournamentCityOverrides ??= new Dictionary<int, string>();
            s.baseTemplateNames ??= new Dictionary<int, string>();
            s.baseTemplateLogos ??= new Dictionary<int, string>();
            s.tournamentOrganizerById ??= new Dictionary<int, string>();
            s.tournamentIgsTierOverrides ??= new Dictionary<int, string>();
            s.editionCounters ??= new Dictionary<int, int>();
            s.formattedTournamentIds ??= new List<int>();
            s.recentHostCitiesByTemplate ??= new Dictionary<int, List<string>>();
            s.lastMajorOrganizer ??= "";
            s.majorOverrides ??= new MajorOverrideConfig();
            s.majorOverrides.stickerStageIndices ??= new List<int>();
            s.majorOverrides.organizerRules ??= new List<MajorOrganizerRule>();
            s.filledQualifierSlots ??= new Dictionary<string, List<int>>();
            s.fallbackTriggeredStageIds ??= new List<int>();
            s.processedQualifierSourceStageIds ??= new List<int>();
        }
    }
}
