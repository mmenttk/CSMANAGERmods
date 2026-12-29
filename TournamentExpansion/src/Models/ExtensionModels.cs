using System;
using System.Collections.Generic;

namespace TournamentExpansion.Models
{
    public static class StageModes
    {
        public const string Default = "default";
        public const string LeagueWithByes = "leagueWithByes";
        public const string SingleElimWithByes = "singleElimWithByes";
        public const string FullDoubleElim = "fullDoubleElim";
        public const string GslDoubleElim = "gslDoubleElim";
    }

    public static class IgsTiers
    {
        public const string None = "none";
        public const string Eligible = "eligible";
        public const string Championship = "championship";
    }

    public static class AwardTiers
    {
        public const string Auto = "auto";
        public const string Major = "major";
        public const string SuperElite = "superElite";
        public const string BigEvent = "bigEvent";
        public const string Medium = "medium";
        public const string Minor = "minor";
        public const string None = "none";
    }

    [Serializable]
    public class IgsEventRule
    {
        public int template;
        public string igsTier = IgsTiers.None; // "none", "eligible", "championship"

        public IgsEventRule Clone()
        {
            return new IgsEventRule
            {
                template = template,
                igsTier = string.IsNullOrEmpty(igsTier) ? IgsTiers.None : igsTier
            };
        }
    }

    [Serializable]
    public class IgsConfig
    {
        public bool enabled = true;
        public int winsRequired = 4;
        public int windowSize = 10;
        public int minChampionshipWins = 1;
        public int grandSlamPrize = 1000000;
        public int spoilerBonus = 100000;
        public bool trackByPlayerCore = true;
        public int minCoreSize = 3;
        public List<IgsEventRule> eventRules = new List<IgsEventRule>();

        public IgsConfig Clone()
        {
            var copy = new IgsConfig
            {
                enabled = enabled,
                winsRequired = winsRequired > 0 ? winsRequired : 4,
                windowSize = windowSize > 0 ? windowSize : 10,
                minChampionshipWins = Math.Max(0, minChampionshipWins),
                grandSlamPrize = Math.Max(0, grandSlamPrize),
                spoilerBonus = Math.Max(0, spoilerBonus),
                trackByPlayerCore = trackByPlayerCore,
                minCoreSize = minCoreSize > 0 ? minCoreSize : 3,
                eventRules = new List<IgsEventRule>()
            };
            if (eventRules != null)
            {
                foreach (var r in eventRules)
                {
                    if (r != null) copy.eventRules.Add(r.Clone());
                }
            }
            return copy;
        }
    }

    [Serializable]
    public class TournamentAwardRule
    {
        public int template;
        public string awardTier = AwardTiers.Auto;
        public float weightOverride;
        public int mvpCountOverride = -1;
        public int evpCountOverride = -1;

        public TournamentAwardRule Clone()
        {
            return new TournamentAwardRule
            {
                template = template,
                awardTier = string.IsNullOrEmpty(awardTier) ? AwardTiers.Auto : awardTier,
                weightOverride = weightOverride,
                mvpCountOverride = mvpCountOverride,
                evpCountOverride = evpCountOverride
            };
        }
    }

    [Serializable]
    public class IgsHistoryEntry
    {
        public int sequenceIndex;
        public int seasonNumber;
        public int tournamentId;
        public int tournamentTemplate;
        public string tournamentName = "";
        public int year;
        public int month;
        public bool isChampionship;
        public int winnerTeamId;
        public string winnerTeamName = "";
        public int runnerUpTeamId;
        public string runnerUpTeamName = "";
        public List<int> winnerPlayerIds = new List<int>();
        public List<string> winnerPlayerNames = new List<string>();
    }

    [Serializable]
    public class IgsSeasonRecord
    {
        public int seasonNumber;
        public int winnerTeamId;
        public string winnerTeamName = "";
        public int completedYear;
        public int completedMonth;
        public int prizeAwarded;
        public List<string> winningEventNames = new List<string>();
        public List<int> winningPlayerIds = new List<int>();
        public List<string> winningPlayerNames = new List<string>();
    }

    [Serializable]
    public class IgsSpoilerRecord
    {
        public int seasonNumber;
        public int spoilerTeamId;
        public string spoilerTeamName = "";
        public int stoppedTeamId;
        public string stoppedTeamName = "";
        public string tournamentName = "";
        public int year;
        public int month;
        public int bonusAwarded;
    }

    [Serializable]
    public class IgsSaveState
    {
        public int currentSeason = 1;
        public List<IgsHistoryEntry> currentWindowEvents = new List<IgsHistoryEntry>();
        public List<IgsSeasonRecord> completedSeasons = new List<IgsSeasonRecord>();
        public List<IgsSpoilerRecord> spoilerBonuses = new List<IgsSpoilerRecord>();
        public List<int> processedTournamentIds = new List<int>();
    }

    [Serializable]
    public class TournamentExtensionsConfig
    {
        public int schemaVersion = 1;
        public List<StageExtensionConfig> stages = new List<StageExtensionConfig>();
        public List<QualifierLinkRule> qualifierLinks = new List<QualifierLinkRule>();
        public List<TournamentNamingRule> namingRules = new List<TournamentNamingRule>();
        public List<TournamentLocationRule> locationRules = new List<TournamentLocationRule>();
        public IgsConfig igsConfig = new IgsConfig();
        public List<TournamentAwardRule> awardRules = new List<TournamentAwardRule>();
        public MajorOverrideConfig majorOverrides = new MajorOverrideConfig();
        public ExtensionSettings settings = new ExtensionSettings();
    }

    [Serializable]
    public class SeasonLocationPin
    {
        public int nationId;            // 0 = dynamic/vanilla
        public int cityIndex;           // 0-based index into Nation cities
        public string customCityName;   // Optional free-text override (e.g. "Katowice", "Cologne")

        public bool IsActive => nationId > 0 || !string.IsNullOrWhiteSpace(customCityName);

        public SeasonLocationPin Clone()
        {
            return new SeasonLocationPin
            {
                nationId = nationId,
                cityIndex = cityIndex,
                customCityName = customCityName
            };
        }
    }

    [Serializable]
    public class TournamentLocationRule
    {
        public int template;
        public string annualSchedule = "both"; // "both", "springOnly", "fallOnly"
        public SeasonLocationPin springLocation = new SeasonLocationPin();
        public SeasonLocationPin fallLocation = new SeasonLocationPin();
        public List<string> customHostPool = new List<string>();

        public TournamentLocationRule Clone()
        {
            return new TournamentLocationRule
            {
                template = template,
                annualSchedule = string.IsNullOrEmpty(annualSchedule) ? "both" : annualSchedule,
                springLocation = springLocation != null ? springLocation.Clone() : new SeasonLocationPin(),
                fallLocation = fallLocation != null ? fallLocation.Clone() : new SeasonLocationPin(),
                customHostPool = customHostPool != null ? new List<string>(customHostPool) : new List<string>()
            };
        }
    }

    [Serializable]
    public class TournamentNamingRule
    {
        public int template;
        public string baseName;             // Optional override for {name}; falls back to original DB tournament.name
        public string pattern;              // e.g. "{name} Season {edition}" or "{city} Major {year}"
        public string springPattern;        // Optional override when IsSpring() == true
        public string fallPattern;          // Optional override when IsSpring() == false
        public string springLabel = "Spring";
        public string fallLabel = "Fall";
        public string onlineCityLabel = ""; // Used when tournament has no LAN city (empty trims cleanly)
        public int editionStart = 1;
        public List<string> namePool = new List<string>(); // Optional rotating base names per edition
        public string springLogo = "";      // Optional dynamic logo override for Spring editions
        public string fallLogo = "";        // Optional dynamic logo override for Fall editions

        public TournamentNamingRule Clone()
        {
            return new TournamentNamingRule
            {
                template = template,
                baseName = baseName,
                pattern = pattern,
                springPattern = springPattern,
                fallPattern = fallPattern,
                springLabel = springLabel,
                fallLabel = fallLabel,
                onlineCityLabel = onlineCityLabel,
                editionStart = editionStart,
                namePool = namePool != null ? new List<string>(namePool) : new List<string>(),
                springLogo = springLogo ?? "",
                fallLogo = fallLogo ?? ""
            };
        }
    }

    [Serializable]
    public class StageExtensionConfig
    {
        public int parentTemplate;
        public int stage;
        public int? regionEligibility;
        public string mode = StageModes.Default;
        public int advanceCountPerGroup = 2;
        public bool playGrandFinal = true;
        public bool seededByes = true;
        public int? byeCount;
        public string customName;
        public Dictionary<int, string> customRoundNames = new Dictionary<int, string>();

        public StageExtensionConfig Clone()
        {
            return new StageExtensionConfig
            {
                parentTemplate = parentTemplate,
                stage = stage,
                regionEligibility = regionEligibility,
                mode = mode,
                advanceCountPerGroup = advanceCountPerGroup,
                playGrandFinal = playGrandFinal,
                seededByes = seededByes,
                byeCount = byeCount,
                customName = customName,
                customRoundNames = customRoundNames != null
                    ? new Dictionary<int, string>(customRoundNames)
                    : new Dictionary<int, string>()
            };
        }

        public bool Matches(int template, int stageIndex, int region)
        {
            if (parentTemplate != template || stage != stageIndex)
            {
                return false;
            }
            if (regionEligibility.HasValue && regionEligibility.Value != region)
            {
                return false;
            }
            return true;
        }
    }

    public static class QualifierDuplicatePolicies
    {
        public const string WorldRanking = "worldRanking"; // Duplicate winner's extra slot releases to VRS / World Ranking invite
        public const string NextEligible = "nextEligible"; // Roll down to next non-qualified finisher in the same stage
    }

    [Serializable]
    public class QualifierLinkRule
    {
        public int sourceTemplate;
        public int sourceStage;
        public int? sourceRegion;
        public int minPosition = 1;
        public int maxPosition = 1;
        public int targetTemplate;
        public int targetStage = 1;
        public int? targetRegion;
        public int priority = 10;
        public string duplicatePolicy = QualifierDuplicatePolicies.WorldRanking;

        public int SpotCount => Math.Max(0, maxPosition - minPosition + 1);

        public bool MatchesSource(int template, int stageIndex, int region)
        {
            if (sourceTemplate != template || sourceStage != stageIndex)
            {
                return false;
            }
            if (sourceRegion.HasValue && sourceRegion.Value != region && sourceRegion.Value != 3 && region != 3)
            {
                return false;
            }
            return true;
        }

        public bool MatchesTarget(int template, int stageIndex, int region)
        {
            if (targetTemplate != template || targetStage != stageIndex)
            {
                return false;
            }
            if (targetRegion.HasValue && targetRegion.Value != region && targetRegion.Value != 3 && region != 3)
            {
                return false;
            }
            return true;
        }

        public QualifierLinkRule Clone()
        {
            return new QualifierLinkRule
            {
                sourceTemplate = sourceTemplate,
                sourceStage = sourceStage,
                sourceRegion = sourceRegion,
                minPosition = minPosition,
                maxPosition = maxPosition,
                targetTemplate = targetTemplate,
                targetStage = targetStage,
                targetRegion = targetRegion,
                priority = priority,
                duplicatePolicy = string.IsNullOrEmpty(duplicatePolicy) ? QualifierDuplicatePolicies.WorldRanking : duplicatePolicy
            };
        }
    }

    [Serializable]
    public class MajorOrganizerRule
    {
        public string name = "";
        public string pattern = "";
        public string logo = "";            // "" or "auto" = auto-match DB logos, "default" = keep template logo, or exact texture name
        public string igsTier = "default";  // "default" = inherit template, "none", "eligible", "championship"
        public int weight = 10;
        public List<int> preferredNationIds = new List<int>();
        public List<int> allowedRegions = new List<int>(); // empty = global; 0=EU, 1=AM, 2=Asia/MENA
        public bool enabled = true;

        public MajorOrganizerRule Clone()
        {
            return new MajorOrganizerRule
            {
                name = name ?? "",
                pattern = pattern ?? "",
                logo = logo ?? "",
                igsTier = string.IsNullOrEmpty(igsTier) ? "default" : igsTier,
                weight = weight,
                preferredNationIds = preferredNationIds != null ? new List<int>(preferredNationIds) : new List<int>(),
                allowedRegions = allowedRegions != null ? new List<int>(allowedRegions) : new List<int>(),
                enabled = enabled
            };
        }
    }

    [Serializable]
    public class MajorOverrideConfig
    {
        public int template = 9;
        public bool allowCustomStageCount = true;
        public List<int> stickerStageIndices = new List<int>();
        public int playoffStageIndex;
        public List<MajorOrganizerRule> organizerRules = new List<MajorOrganizerRule>();

        public MajorOverrideConfig Clone()
        {
            var copy = new MajorOverrideConfig
            {
                template = template,
                allowCustomStageCount = allowCustomStageCount,
                stickerStageIndices = stickerStageIndices != null ? new List<int>(stickerStageIndices) : new List<int>(),
                playoffStageIndex = playoffStageIndex,
                organizerRules = new List<MajorOrganizerRule>()
            };
            if (organizerRules != null)
            {
                foreach (var r in organizerRules)
                {
                    if (r != null) copy.organizerRules.Add(r.Clone());
                }
            }
            return copy;
        }
    }

    [Serializable]
    public class ExtensionSettings
    {
        public bool relaxQualifierOverlapHardStop = true;
        public bool enableSponsorNullGuard = true;
    }

    [Serializable]
    public class MatchRoute
    {
        public int winnerMatchId;
        public int winnerSlot; // 0 = first empty, 1 = team1Id, 2 = team2Id
        public int loserMatchId;
        public int loserSlot; // 0 = first empty, 1 = team1Id, 2 = team2Id
        public int seedSlot1; // 1-based group seed directly placed into team1Id during PopulateMatches (0 = none)
        public int seedSlot2; // 1-based group seed directly placed into team2Id during PopulateMatches (0 = none)
        public bool isGrandFinal;
        public bool isGslDecider;
        public int bracketRound; // round index within its bracket (UB or LB)
        public int stageId;
        public int groupId;
        public string bracketTag = "";
    }

    [Serializable]
    public class SaveModState
    {
        public int schemaVersion = 1;
        public string databaseName = "";
        public Dictionary<int, MatchRoute> matchRoutes = new Dictionary<int, MatchRoute>();
        public Dictionary<int, StageExtensionConfig> stageConfigs = new Dictionary<int, StageExtensionConfig>();
        public List<QualifierLinkRule> qualifierLinks = new List<QualifierLinkRule>();
        public MajorOverrideConfig majorOverrides = new MajorOverrideConfig();
        public Dictionary<string, List<int>> filledQualifierSlots = new Dictionary<string, List<int>>();
        public List<int> fallbackTriggeredStageIds = new List<int>();
        public List<int> processedQualifierSourceStageIds = new List<int>();
        public List<TournamentNamingRule> namingRules = new List<TournamentNamingRule>();
        public List<TournamentLocationRule> locationRules = new List<TournamentLocationRule>();
        public IgsConfig igsConfig = new IgsConfig();
        public List<TournamentAwardRule> awardRules = new List<TournamentAwardRule>();
        public IgsSaveState igsState = new IgsSaveState();
        public Dictionary<int, string> tournamentCityOverrides = new Dictionary<int, string>();
        public Dictionary<int, string> baseTemplateNames = new Dictionary<int, string>();
        public Dictionary<int, string> baseTemplateLogos = new Dictionary<int, string>();
        public Dictionary<int, string> tournamentOrganizerById = new Dictionary<int, string>();
        public Dictionary<int, string> tournamentIgsTierOverrides = new Dictionary<int, string>();
        public Dictionary<int, int> editionCounters = new Dictionary<int, int>();
        public List<int> formattedTournamentIds = new List<int>();
        public Dictionary<int, List<string>> recentHostCitiesByTemplate = new Dictionary<int, List<string>>();
        public string lastMajorOrganizer = "";
    }
}
