using System.Collections.Generic;

namespace PlayerBiographies.Core
{
    public enum BioTone
    {
        Roast,
        CleanFm
    }

    public enum TaglineTier
    {
        Legend,
        Elite,
        Notable,
        Meme,
        Warning,
        Neutral
    }

    public sealed class TeamStintSummary
    {
        public string TeamName { get; set; } = string.Empty;
        public int FirstYear { get; set; }
        public int LastYear { get; set; }
        public int Maps { get; set; }
        public float AvgRating { get; set; }
        public int TrophiesWon { get; set; }
    }

    public sealed class BioSection
    {
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
    }

    public sealed class PlayerBioSnapshot
    {
        // Identity & Status
        public int PlayerId { get; set; }
        public string Name { get; set; } = "Unknown";
        public int Age { get; set; }
        public string NationName { get; set; } = "Unknown";
        public int Reputation { get; set; }
        public int CurrentYear { get; set; } = 2026;
        public bool IsRetired { get; set; }
        public bool SetForRetirement { get; set; }
        public bool IsAcademy { get; set; }
        public bool IsTemporaryStandIn { get; set; }
        public int ScoutingKnowledge { get; set; } = 10;

        // Contract & Value
        public int CurrentTeamId { get; set; }
        public string CurrentTeamName { get; set; } = string.Empty;
        public int YearlySalary { get; set; }
        public int MarketValue { get; set; }
        public string ContractStatus { get; set; } = "Regular";
        public string AssignedIgl { get; set; } = "None";
        public string AssignedSniper { get; set; } = "None";
        public bool IsBenched { get; set; }
        public bool IsLoan { get; set; }
        public bool IsTransferListed { get; set; }
        public int AskingPrice { get; set; }
        public int MonthsBenchedOrFree { get; set; }
        public int MonthsSinceNewContract { get; set; }
        public int ContractEndYear { get; set; }

        // Skills (1-20 scale)
        public float Tracking { get; set; }
        public float SprayControl { get; set; }
        public float Reactions { get; set; }
        public float CrosshairPlacement { get; set; }
        public float Flicks { get; set; }
        public float Movement { get; set; }
        public float Pistols { get; set; }
        public float Smgs { get; set; }
        public float Rifles { get; set; }
        public float Snipers { get; set; }
        public float Overview { get; set; }
        public float Decisions { get; set; }
        public float Composure { get; set; }
        public float Teamwork { get; set; }
        public float Consistency { get; set; }
        public float Aggression { get; set; }
        public float Utility { get; set; }
        public float Leadership { get; set; }
        public int PracticalTotal { get; set; }
        public int PotentialTotal { get; set; }

        public float AimAvg => (Tracking + SprayControl + Reactions + CrosshairPlacement + Flicks) / 5f;
        public float BrainAvg => (Overview + Decisions + Teamwork + Composure) / 4f;

        public float SkillAverage
        {
            get
            {
                if (PracticalTotal > 0)
                {
                    return PracticalTotal / 16f;
                }

                return (Tracking + SprayControl + Reactions + CrosshairPlacement + Flicks +
                        Movement + Pistols + Smgs + Rifles + Snipers +
                        Overview + Decisions + Composure + Teamwork + Consistency + Utility) / 16f;
            }
        }

        // Personality & State
        public int QuietPassion { get; set; } = 10;
        public int KindMean { get; set; } = 10;
        public int LoyalMercenary { get; set; } = 10;
        public int ContentAmbition { get; set; } = 10;
        public int StressproneResilient { get; set; } = 10;
        public int DesireToIgl { get; set; }
        public int DesireToAwp { get; set; }
        public string PreferredPlaystyle { get; set; } = string.Empty;
        public float BurnoutTotal { get; set; }
        public float TotalMood { get; set; } = 50f;

        // Career Stats
        public int TotalMaps { get; set; }
        public int MatchesWon { get; set; }
        public int MatchesLost { get; set; }
        public float CareerRating { get; set; }
        public float Top10Rating { get; set; }
        public int Top10Maps { get; set; }
        public float Last3MonthsRating { get; set; }
        public int Last3MonthsMaps { get; set; }
        public float Kpr { get; set; }
        public float Dpr { get; set; }
        public float Adr { get; set; }
        public float OpeningSuccessPct { get; set; }
        public int PeakYear { get; set; }
        public float PeakYearRating { get; set; }
        public int WorstYear { get; set; }
        public float WorstYearRating { get; set; }
        public int CurrentTeamMaps { get; set; }
        public float CurrentTeamRating { get; set; }
        public int DistinctTeamsCount { get; set; }
        public List<TeamStintSummary> Stints { get; set; } = new List<TeamStintSummary>();

        // Awards & Trophies
        public int MajorWins { get; set; }
        public int STierWins { get; set; }
        public int OtherWins { get; set; }
        public int MvpCount { get; set; }
        public int EvpCount { get; set; }
        public int Top20Appearances { get; set; }
        public int BestTop20Rank { get; set; }
        public int BestTop20Year { get; set; }
        public int Top1Count { get; set; }
        public string LatestNotableWinName { get; set; } = string.Empty;
        public int LatestNotableWinYear { get; set; }
        public string NotableMvpEventName { get; set; } = string.Empty;

        // Transfer History
        public int SaleCount { get; set; }
        public int TotalTransferSpend { get; set; }
        public int BiggestBuyoutFee { get; set; }
        public string BiggestBuyoutFromTeam { get; set; } = string.Empty;
        public string BiggestBuyoutToTeam { get; set; } = string.Empty;
        public int BiggestBuyoutYear { get; set; }
        public int BenchCount { get; set; }
        public bool ReturnedToFormerOrg { get; set; }
        public string FormerOrgName { get; set; } = string.Empty;
        public int MostRecentSaleFee { get; set; }
        public string MostRecentSaleToTeam { get; set; } = string.Empty;
        public int MostRecentSaleYear { get; set; }

        // Social & Maps
        public List<string> FriendNames { get; set; } = new List<string>();
        public List<string> RivalNames { get; set; } = new List<string>();
        public List<string> LikedMaps { get; set; } = new List<string>();
        public List<string> DislikedMaps { get; set; } = new List<string>();
        public List<string> LanguageNames { get; set; } = new List<string>();
    }

    public sealed class PlayerBioResult
    {
        public string Tagline { get; set; } = "Circuit Grinder";
        public TaglineTier TaglineTier { get; set; } = TaglineTier.Neutral;
        public string HeaderSummary { get; set; } = string.Empty;
        public List<BioSection> Sections { get; set; } = new List<BioSection>();
        public List<string> TriviaBullets { get; set; } = new List<string>();
        public List<string> TimelineEntries { get; set; } = new List<string>();
        public string PlainTextForClipboard { get; set; } = string.Empty;
    }
}
