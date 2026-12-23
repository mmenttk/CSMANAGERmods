using System;
using System.Collections.Generic;
using System.Linq;
using PlayerBiographies.Core;

namespace PlayerBiographies.Patches
{
    internal static class PlayerBioSnapshotBuilder
    {
        public static PlayerBioSnapshot Build(Player player)
        {
            var s = new PlayerBioSnapshot();
            if (player == null)
            {
                return s;
            }

            s.PlayerId = player.id;
            s.Name = string.IsNullOrWhiteSpace(player.name) ? "Unknown" : player.name;
            s.Age = player.age;
            s.Reputation = player.reputation;
            s.CurrentYear = DataHandler.datetime?.year ?? 2026;
            s.IsRetired = player.isRetired;
            s.SetForRetirement = player.setForRetirement;
            s.IsAcademy = player.academyPlayer;
            s.IsTemporaryStandIn = player.temporaryStandIn;
            s.MonthsBenchedOrFree = player.monthsBenchedOrWithoutContract;
            s.MonthsSinceNewContract = player.monthsSinceNewContract;

            try
            {
                s.ScoutingKnowledge = player.GetCurrentKnowledge();
            }
            catch
            {
                s.ScoutingKnowledge = 10;
            }

            try
            {
                var nation = DataHandler.FindNationById(player.nation);
                s.NationName = nation?.GetName() ?? "Unknown";
            }
            catch
            {
                s.NationName = "Unknown";
            }

            try
            {
                s.PreferredPlaystyle = NameFunctions.GetPlaystyleName(player.preferredMentality) ?? string.Empty;
            }
            catch
            {
                s.PreferredPlaystyle = string.Empty;
            }

            // Contract
            PlayerContract contract = null;
            try
            {
                contract = player.GetPlayerContract();
            }
            catch
            {
                // leave null
            }

            if (contract != null)
            {
                s.CurrentTeamId = contract.teamId;
                try
                {
                    s.CurrentTeamName = DataHandler.FindTeamById(contract.teamId)?.name ?? string.Empty;
                }
                catch
                {
                    s.CurrentTeamName = string.Empty;
                }

                s.YearlySalary = contract.GetYearlySalary();
                s.ContractStatus = FormatStatus(contract.status);
                s.AssignedIgl = FormatRole(contract.igl);
                s.AssignedSniper = FormatRole(contract.sniper);
                s.IsBenched = contract.benched;
                s.IsLoan = contract.contractType == PlayerContract.ContractType.loan;
                s.IsTransferListed = contract.transferStatus == PlayerContract.TransferStatus.listed;
                s.AskingPrice = contract.askingPrice;
                s.ContractEndYear = contract.endDate?.year ?? s.CurrentYear;
            }

            try
            {
                s.MarketValue = player.CalculatePlayerValue(true);
            }
            catch
            {
                s.MarketValue = 0;
            }

            // Skills
            if (player.skills != null)
            {
                s.Tracking = player.skills.tracking;
                s.SprayControl = player.skills.sprayControl;
                s.Reactions = player.skills.reactions;
                s.CrosshairPlacement = player.skills.crosshairPlacement;
                s.Flicks = player.skills.flicks;
                s.Movement = player.skills.movement;
                s.Pistols = player.skills.pistols;
                s.Smgs = player.skills.smgs;
                s.Rifles = player.skills.rifles;
                s.Snipers = player.skills.snipers;
                s.Overview = player.skills.overview;
                s.Decisions = player.skills.decisions;
                s.Composure = player.skills.composure;
                s.Teamwork = player.skills.teamwork;
                s.Consistency = player.skills.consistency;
                s.Aggression = player.skills.aggression;
                s.Utility = player.skills.utility;
                s.Leadership = player.skills.leadership;
            }

            try
            {
                s.PracticalTotal = player.GetAllPracticalSkillTotal();
            }
            catch
            {
                s.PracticalTotal = 0;
            }

            if (player.potential != null && player.potential.Count > 0)
            {
                int potSum = 0;
                foreach (var kv in player.potential)
                {
                    if (kv.Key != 16 && kv.Key != 18)
                    {
                        potSum += kv.Value;
                    }
                }
                s.PotentialTotal = potSum;
            }

            // Personality
            if (player.personality != null)
            {
                s.QuietPassion = player.personality.quietPassion;
                s.KindMean = player.personality.kindMean;
                s.LoyalMercenary = player.personality.loyalMercenary;
                s.ContentAmbition = player.personality.contentAmbition;
                s.StressproneResilient = player.personality.stressproneResillient;
                s.DesireToIgl = player.personality.desireToIgl;
                s.DesireToAwp = player.personality.desireToAwp;
            }

            try
            {
                s.BurnoutTotal = player.burnout?.GetTotalBurnout() ?? 0f;
            }
            catch
            {
                s.BurnoutTotal = 0f;
            }

            try
            {
                s.TotalMood = player.mood != null ? player.mood.GetTotalMood(player).totalMood : 50f;
            }
            catch
            {
                s.TotalMood = 50f;
            }

            PopulateCareerStats(player, s);
            PopulateAwards(player, s);
            PopulateTransfers(player, s);
            PopulateSocialAndMaps(player, s);

            return s;
        }

        private static void PopulateCareerStats(Player player, PlayerBioSnapshot s)
        {
            List<PlayerCareerStat> stats = null;
            try
            {
                stats = player.GetCareerStats();
            }
            catch
            {
                // leave null
            }

            if (stats != null && stats.Count > 0)
            {
                int totalMatches = 0, wins = 0, losses = 0;
                float ratingSum = 0f;
                int top10Matches = 0;
                float top10RatingSum = 0f;
                int rounds = 0, kills = 0, deaths = 0, damage = 0, ok = 0, od = 0;
                int curTeamMatches = 0;
                float curTeamRatingSum = 0f;

                var yearMap = new Dictionary<int, (int matches, float ratingSum)>();
                var teamMap = new Dictionary<int, (int firstYear, int lastYear, int matches, float ratingSum)>();

                foreach (var cs in stats)
                {
                    if (cs == null) continue;
                    int mc = cs.GetMatchesPlayed();
                    if (mc <= 0) continue;

                    totalMatches += mc;
                    wins += cs.matchesWon;
                    losses += cs.matchesLost;
                    ratingSum += cs.accumulativeRating;
                    rounds += cs.roundsPlayed;
                    kills += cs.accumulatedKills;
                    deaths += cs.accumulateDeaths;
                    damage += cs.accumulatedDamage;
                    ok += cs.accumulatedOpeningKills;
                    od += cs.accumulatedOpeningDeaths;

                    if (cs.IsEligible(Profile.StatTopSort.top10))
                    {
                        top10Matches += mc;
                        top10RatingSum += cs.accumulativeRating;
                    }

                    if (s.CurrentTeamId > 0 && cs.teamId == s.CurrentTeamId)
                    {
                        curTeamMatches += mc;
                        curTeamRatingSum += cs.accumulativeRating;
                    }

                    if (!yearMap.TryGetValue(cs.year, out var yr))
                    {
                        yr = (0, 0f);
                    }
                    yearMap[cs.year] = (yr.matches + mc, yr.ratingSum + cs.accumulativeRating);

                    if (cs.teamId > 0)
                    {
                        if (!teamMap.TryGetValue(cs.teamId, out var tm))
                        {
                            tm = (cs.year, cs.year, 0, 0f);
                        }
                        teamMap[cs.teamId] = (
                            Math.Min(tm.firstYear, cs.year),
                            Math.Max(tm.lastYear, cs.year),
                            tm.matches + mc,
                            tm.ratingSum + cs.accumulativeRating);
                    }
                }

                s.TotalMaps = totalMatches;
                s.MatchesWon = wins;
                s.MatchesLost = losses;
                s.CareerRating = totalMatches > 0 ? ratingSum / totalMatches : 0f;
                s.Top10Maps = top10Matches;
                s.Top10Rating = top10Matches > 0 ? top10RatingSum / top10Matches : 0f;
                s.CurrentTeamMaps = curTeamMatches;
                s.CurrentTeamRating = curTeamMatches > 0 ? curTeamRatingSum / curTeamMatches : 0f;
                s.DistinctTeamsCount = teamMap.Count;

                if (rounds > 0)
                {
                    s.Kpr = kills / (float)rounds;
                    s.Dpr = deaths / (float)rounds;
                    s.Adr = damage / (float)rounds;
                    int attempts = ok + od;
                    s.OpeningSuccessPct = attempts > 0 ? (ok * 100f) / attempts : 0f;
                }

                foreach (var kv in yearMap.Where(kv => kv.Value.matches >= 10))
                {
                    float avg = kv.Value.ratingSum / kv.Value.matches;
                    if (s.PeakYear == 0 || avg > s.PeakYearRating)
                    {
                        s.PeakYear = kv.Key;
                        s.PeakYearRating = avg;
                    }
                    if (s.WorstYear == 0 || avg < s.WorstYearRating)
                    {
                        s.WorstYear = kv.Key;
                        s.WorstYearRating = avg;
                    }
                }

                var trophiesByTeam = new Dictionary<int, int>();
                if (player.playerAwards != null)
                {
                    foreach (var a in player.playerAwards)
                    {
                        if (a != null && a.type == PlayerAward.Type.win && a.teamId > 0)
                        {
                            trophiesByTeam[a.teamId] = trophiesByTeam.TryGetValue(a.teamId, out int c) ? c + 1 : 1;
                        }
                    }
                }

                foreach (var kv in teamMap.OrderBy(k => k.Value.firstYear).ThenBy(k => k.Value.lastYear))
                {
                    string teamName = DataHandler.FindTeamById(kv.Key)?.name ?? $"Team #{kv.Key}";
                    s.Stints.Add(new TeamStintSummary
                    {
                        TeamName = teamName,
                        FirstYear = kv.Value.firstYear,
                        LastYear = kv.Value.lastYear,
                        Maps = kv.Value.matches,
                        AvgRating = kv.Value.matches > 0 ? kv.Value.ratingSum / kv.Value.matches : 0f,
                        TrophiesWon = trophiesByTeam.TryGetValue(kv.Key, out int tw) ? tw : 0
                    });
                }
            }

            try
            {
                s.Last3MonthsMaps = player.GetMatchesPlayedLastThreeMonths();
                s.Last3MonthsRating = player.GetRatingLastThreeMonths();
            }
            catch
            {
                s.Last3MonthsMaps = 0;
                s.Last3MonthsRating = 0f;
            }
        }

        private static void PopulateAwards(Player player, PlayerBioSnapshot s)
        {
            if (player.playerAwards == null)
            {
                return;
            }

            int latestWinScore = 0;
            int bestMvpRep = -1;

            foreach (var a in player.playerAwards)
            {
                if (a == null) continue;

                switch (a.type)
                {
                    case PlayerAward.Type.win:
                        if (a.tournamentTemplate != -1)
                        {
                            var t = DataHandler.FindTournamentByTemplate(a.tournamentTemplate);
                            int rep = t?.reputation ?? 0;
                            bool hasSticker = false;
                            if (t != null)
                            {
                                try
                                {
                                    hasSticker = t.HasStickerMoney();
                                }
                                catch
                                {
                                    hasSticker = false;
                                }
                            }
                            bool isMajor = t != null && BiographyGenerator.IsMajorEvent(t.stickerMoneyHigh, hasSticker, t.name);
                            if (isMajor) s.MajorWins++;
                            else if (rep >= 13) s.STierWins++;
                            else s.OtherWins++;

                            int score = a.year * 100 + a.month + (rep >= 13 ? 10 : 0);
                            if (t != null && !string.IsNullOrWhiteSpace(t.name) && score >= latestWinScore)
                            {
                                latestWinScore = score;
                                s.LatestNotableWinName = t.name;
                                s.LatestNotableWinYear = a.year;
                            }
                        }
                        break;

                    case PlayerAward.Type.mvp:
                        s.MvpCount++;
                        if (a.tournamentTemplate != -1)
                        {
                            var t = DataHandler.FindTournamentByTemplate(a.tournamentTemplate);
                            int rep = t?.reputation ?? 0;
                            if (t != null && !string.IsNullOrWhiteSpace(t.name) && rep > bestMvpRep)
                            {
                                bestMvpRep = rep;
                                s.NotableMvpEventName = t.name;
                            }
                        }
                        break;

                    case PlayerAward.Type.evp:
                        s.EvpCount++;
                        break;

                    case PlayerAward.Type.top20:
                        s.Top20Appearances++;
                        if (a.top20Placement == 1)
                        {
                            s.Top1Count++;
                        }
                        if (a.top20Placement > 0 && (s.BestTop20Rank == 0 || a.top20Placement < s.BestTop20Rank))
                        {
                            s.BestTop20Rank = a.top20Placement;
                            s.BestTop20Year = a.year;
                        }
                        break;
                }
            }
        }

        private static void PopulateTransfers(Player player, PlayerBioSnapshot s)
        {
            var allTransfers = DataHandler.transferHistories?.transferHistories;
            if (allTransfers == null)
            {
                return;
            }

            var sales = allTransfers
                .Where(th => th != null &&
                             th.personType == TransferHistory.PersonType.player &&
                             th.personId == player.id)
                .OrderBy(th => th.datetime?.year ?? 0)
                .ThenBy(th => th.datetime?.month ?? 0)
                .ThenBy(th => th.datetime?.day ?? 0)
                .ToList();

            var seenOrgIds = new HashSet<int>();
            int mostRecentScore = 0;

            foreach (var th in sales)
            {
                if (th.transferType == TransferHistory.TransferType.toBench)
                {
                    s.BenchCount++;
                    continue;
                }

                if (th.transferType != TransferHistory.TransferType.sale)
                {
                    continue;
                }

                s.SaleCount++;
                if (th.purchasePrice > 0)
                {
                    s.TotalTransferSpend += th.purchasePrice;
                }

                if (th.fromTeamId > 0)
                {
                    seenOrgIds.Add(th.fromTeamId);
                }

                if (th.otherTeamId > 0 && seenOrgIds.Contains(th.otherTeamId))
                {
                    s.ReturnedToFormerOrg = true;
                    s.FormerOrgName = DataHandler.FindTeamById(th.otherTeamId)?.name ?? s.FormerOrgName;
                }

                if (th.purchasePrice > s.BiggestBuyoutFee)
                {
                    s.BiggestBuyoutFee = th.purchasePrice;
                    s.BiggestBuyoutFromTeam = DataHandler.FindTeamById(th.fromTeamId)?.name ?? string.Empty;
                    s.BiggestBuyoutToTeam = DataHandler.FindTeamById(th.otherTeamId)?.name ?? string.Empty;
                    s.BiggestBuyoutYear = th.datetime?.year ?? 0;
                }

                int recScore = (th.datetime?.year ?? 0) * 10000 + (th.datetime?.month ?? 0) * 100 + (th.datetime?.day ?? 0);
                if (recScore >= mostRecentScore)
                {
                    mostRecentScore = recScore;
                    s.MostRecentSaleFee = th.purchasePrice;
                    s.MostRecentSaleToTeam = DataHandler.FindTeamById(th.otherTeamId)?.name ?? string.Empty;
                    s.MostRecentSaleYear = th.datetime?.year ?? 0;
                }
            }
        }

        private static void PopulateSocialAndMaps(Player player, PlayerBioSnapshot s)
        {
            try
            {
                var rels = DataHandler.FindPlayerRelationshipsByPlayer(player.id);
                if (rels != null)
                {
                    foreach (var rel in rels)
                    {
                        if (rel == null) continue;
                        var other = rel.GetOtherPlayer(player.id);
                        if (other == null || string.IsNullOrWhiteSpace(other.name)) continue;

                        if (rel.type == PlayerRelationship.Type.rival)
                        {
                            s.RivalNames.Add(other.name);
                        }
                        else if (rel.type == PlayerRelationship.Type.friend)
                        {
                            s.FriendNames.Add(other.name);
                        }
                    }
                }
            }
            catch
            {
                // ignore missing relationship table
            }

            if (player.mapOpinions != null)
            {
                foreach (var op in player.mapOpinions)
                {
                    if (op == null) continue;
                    string mapName = DataHandler.FindMapById(op.mapId)?.name;
                    if (string.IsNullOrWhiteSpace(mapName)) continue;

                    if (op.like) s.LikedMaps.Add(mapName);
                    else s.DislikedMaps.Add(mapName);
                }
            }

            if (player.languagesSpoken != null)
            {
                foreach (var lang in player.languagesSpoken)
                {
                    if (lang == null) continue;
                    string langName = DataHandler.FindLanguageById(lang.languageId)?.GetName();
                    if (!string.IsNullOrWhiteSpace(langName))
                    {
                        s.LanguageNames.Add(langName);
                    }
                }
            }
        }

        private static string FormatStatus(PlayerContract.PlayerStatus status) => status switch
        {
            PlayerContract.PlayerStatus.star => "Star",
            PlayerContract.PlayerStatus.regular => "Regular",
            PlayerContract.PlayerStatus.support => "Support",
            PlayerContract.PlayerStatus.expendable => "Expendable",
            _ => "Regular"
        };

        private static string FormatRole(PlayerContract.RoleStatus role) => role switch
        {
            PlayerContract.RoleStatus.primary => "Primary",
            PlayerContract.RoleStatus.secondary => "Secondary",
            _ => "None"
        };
    }
}
