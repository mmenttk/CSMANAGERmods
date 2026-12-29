using System;
using System.Collections.Generic;
using System.Linq;
using EsportsHistory.Core;

namespace EsportsHistory.Patches
{
    internal static class HistorySnapshotBuilder
    {
        public static PlayerHistoryEntry BuildPlayerEntry(Player player, bool isRetired)
        {
            var entry = new PlayerHistoryEntry();
            if (player == null)
            {
                return entry;
            }

            entry.PlayerId = player.id;
            entry.Name = string.IsNullOrWhiteSpace(player.name) ? "Unknown" : player.name;
            entry.NationId = player.nation;
            entry.Age = player.age;
            entry.IsRetired = isRetired || player.isRetired;
            if (entry.IsRetired)
            {
                entry.RetirementYear = DataHandler.datetime?.year ?? 0;
            }

            try
            {
                var nation = DataHandler.FindNationById(player.nation);
                entry.NationName = nation?.GetName() ?? "";
            }
            catch
            {
                entry.NationName = "";
            }

            var teamNames = new List<string>();
            var teamIdsSeen = new HashSet<int>();

            try
            {
                var contract = player.GetPlayerContract();
                if (contract != null && contract.teamId > 0)
                {
                    var team = DataHandler.FindTeamById(contract.teamId);
                    if (team != null && !string.IsNullOrWhiteSpace(team.name))
                    {
                        entry.CurrentOrLastTeamName = team.name;
                        teamIdsSeen.Add(team.id);
                        teamNames.Add(team.name);
                    }
                }
            }
            catch
            {
                // leave empty
            }

            // Career stats
            try
            {
                var stats = player.GetCareerStats();
                if (stats != null && stats.Count > 0)
                {
                    int totalMaps = 0, wins = 0, losses = 0;
                    float ratingSum = 0f;
                    int top10Maps = 0;
                    float top10RatingSum = 0f;
                    int rounds = 0, kills = 0, damage = 0;
                    int latestYear = 0;
                    int latestTeamId = 0;

                    foreach (var cs in stats)
                    {
                        if (cs == null) continue;
                        int mc = cs.GetMatchesPlayed();
                        if (mc <= 0) continue;

                        totalMaps += mc;
                        wins += cs.matchesWon;
                        losses += cs.matchesLost;
                        ratingSum += cs.accumulativeRating;
                        rounds += cs.roundsPlayed;
                        kills += cs.accumulatedKills;
                        damage += cs.accumulatedDamage;

                        bool isTop10 = false;
                        try
                        {
                            isTop10 = cs.IsEligible(Profile.StatTopSort.top10);
                        }
                        catch
                        {
                            isTop10 = false;
                        }

                        if (isTop10)
                        {
                            top10Maps += mc;
                            top10RatingSum += cs.accumulativeRating;
                        }

                        if (cs.teamId > 0)
                        {
                            if (cs.year >= latestYear)
                            {
                                latestYear = cs.year;
                                latestTeamId = cs.teamId;
                            }
                            if (teamIdsSeen.Add(cs.teamId))
                            {
                                string tName = SafeGetTeamName(cs.teamId);
                                if (!string.IsNullOrWhiteSpace(tName))
                                {
                                    teamNames.Add(tName);
                                }
                            }
                        }
                    }

                    entry.CareerMaps = totalMaps;
                    entry.CareerWins = wins;
                    entry.CareerLosses = losses;
                    entry.CareerRating = totalMaps > 0 ? ratingSum / totalMaps : 0f;
                    entry.Top10Maps = top10Maps;
                    entry.Top10Rating = top10Maps > 0 ? top10RatingSum / top10Maps : 0f;
                    if (rounds > 0)
                    {
                        entry.Kpr = kills / (float)rounds;
                        entry.Adr = damage / (float)rounds;
                    }

                    if (string.IsNullOrWhiteSpace(entry.CurrentOrLastTeamName) && latestTeamId > 0)
                    {
                        entry.CurrentOrLastTeamName = SafeGetTeamName(latestTeamId);
                    }
                }
            }
            catch
            {
                // ignore broken stat rows
            }

            entry.TeamsPlayed = teamNames;

            // Awards
            if (player.playerAwards != null)
            {
                foreach (var a in player.playerAwards)
                {
                    if (a == null) continue;
                    switch (a.type)
                    {
                        case PlayerAward.Type.win:
                            entry.TotalTrophies++;
                            var wt = SafeFindTournamentByTemplate(a.tournamentTemplate);
                            if (wt != null)
                            {
                                bool isMajor = IsTournamentMajor(wt);
                                if (isMajor) entry.MajorsWon++;
                                else if (wt.reputation >= 13) entry.BigEventTrophies++;
                            }
                            break;

                        case PlayerAward.Type.mvp:
                            entry.TotalMvps++;
                            var mt = SafeFindTournamentByTemplate(a.tournamentTemplate);
                            if (mt != null && IsTournamentMajor(mt))
                            {
                                entry.MajorMvps++;
                            }
                            break;

                        case PlayerAward.Type.evp:
                            entry.TotalEvps++;
                            break;

                        case PlayerAward.Type.top20:
                            entry.Top20Count++;
                            if (a.top20Placement == 1)
                            {
                                entry.Top1Count++;
                            }
                            if (a.top20Placement > 0 && (entry.BestTop20Rank == 0 || a.top20Placement < entry.BestTop20Rank))
                            {
                                entry.BestTop20Rank = a.top20Placement;
                            }
                            break;
                    }
                }
            }

            HistoryLogic.ComputeHallOfFameScore(entry);
            return entry;
        }

        public static List<PlayerHistoryEntry> BuildAllPlayerEntries()
        {
            var active = new List<PlayerHistoryEntry>();
            if (DataHandler.players?.players != null)
            {
                foreach (var p in DataHandler.players.players)
                {
                    if (p == null) continue;
                    active.Add(BuildPlayerEntry(p, p.isRetired));
                }
            }
            return HistoryLogic.MergeActiveAndRetired(active, HistoryPersistence.State?.RetiredLegends);
        }

        public static List<TeamTrophyRecord> BuildTeamTrophies()
        {
            var list = new List<TeamTrophyRecord>();
            if (DataHandler.tournaments?.tournaments == null)
            {
                return list;
            }

            foreach (var t in DataHandler.tournaments.tournaments)
            {
                if (t == null || !t.outdated)
                {
                    continue;
                }

                Team winner = null;
                try
                {
                    winner = t.GetWinner();
                }
                catch
                {
                    winner = null;
                }

                if (winner == null || winner.id <= 0)
                {
                    continue;
                }

                Datetime dt = null;
                try
                {
                    dt = t.GetEndDatetime() ?? t.GetStartDatetime();
                }
                catch
                {
                    dt = null;
                }

                int year = dt?.year ?? (DataHandler.datetime?.year ?? 2026);
                int month = dt?.month ?? 1;
                bool isMajor = IsTournamentMajor(t);
                bool isBig = HistoryLogic.IsBigEvent(t.reputation, isMajor);

                var rosterNames = new List<string>();
                try
                {
                    var tMatches = t.GetAllMatches();
                    if (tMatches != null && tMatches.Count > 0)
                    {
                        var winningMatch = tMatches
                            .Where(m => m != null && (m.played || m.IsFinished()) && m.GetWinner() == winner.id)
                            .OrderByDescending(m => m.datetime != null ? (m.datetime.year * 10000 + m.datetime.month * 100 + m.datetime.day) : 0)
                            .ThenByDescending(m => m.id)
                            .FirstOrDefault();

                        if (winningMatch != null)
                        {
                            var pids = winningMatch.team1Id == winner.id ? winningMatch.team1PlayerIds : winningMatch.team2PlayerIds;
                            if (pids != null)
                            {
                                foreach (int pid in pids)
                                {
                                    string name = ResolvePlayerName(pid);
                                    if (!string.IsNullOrWhiteSpace(name))
                                    {
                                        rosterNames.Add(name);
                                    }
                                }
                            }
                        }
                    }
                }
                catch
                {
                    // fallback below
                }

                if (rosterNames.Count == 0)
                {
                    try
                    {
                        var activePlayers = winner.GetPlayers(active: true);
                        if (activePlayers != null)
                        {
                            foreach (var p in activePlayers.Take(5))
                            {
                                if (p != null && !string.IsNullOrWhiteSpace(p.name))
                                {
                                    rosterNames.Add(p.name);
                                }
                            }
                        }
                    }
                    catch
                    {
                        // ignore
                    }
                }

                string displayName = "";
                try
                {
                    displayName = t.GetName(Tournament.NameType.excludingCity);
                }
                catch
                {
                    displayName = t.name;
                }
                if (string.IsNullOrWhiteSpace(displayName))
                {
                    displayName = t.name ?? $"Tournament #{t.id}";
                }

                list.Add(new TeamTrophyRecord
                {
                    TournamentId = t.id,
                    TournamentName = displayName,
                    TeamId = winner.id,
                    TeamName = winner.name ?? $"Team #{winner.id}",
                    Year = year,
                    Month = month,
                    Reputation = t.reputation,
                    IsMajor = isMajor,
                    IsBigEvent = isBig,
                    RosterNames = rosterNames
                });
            }

            return list;
        }

        public static List<H2HMatchInput> BuildFinishedMatches()
        {
            var list = new List<H2HMatchInput>();
            if (DataHandler.matches?.matches == null)
            {
                return list;
            }

            foreach (var m in DataHandler.matches.matches)
            {
                if (m == null) continue;
                bool finished = false;
                try
                {
                    finished = m.played || m.IsFinished();
                }
                catch
                {
                    finished = m.played;
                }
                if (!finished) continue;

                int winnerId = 0;
                int t1Maps = 0;
                int t2Maps = 0;
                try
                {
                    winnerId = m.GetWinner();
                    t1Maps = m.GetMapsWon(m.team1Id);
                    t2Maps = m.GetMapsWon(m.team2Id);
                }
                catch
                {
                    continue;
                }

                if (winnerId <= 0) continue;

                int sortKey = m.datetime != null
                    ? (m.datetime.year * 10000 + m.datetime.month * 100 + m.datetime.day)
                    : 0;
                string dateLabel = m.datetime != null
                    ? $"{m.datetime.year:D4}-{m.datetime.month:D2}-{m.datetime.day:D2}"
                    : "";

                var mapResults = new List<H2HMapResult>();
                if (m.matchMaps != null)
                {
                    foreach (var bm in m.matchMaps)
                    {
                        if (bm == null) continue;
                        try
                        {
                            if (!bm.IsFinished(m) && (bm.baseMatchRounds == null || bm.baseMatchRounds.Count == 0))
                            {
                                continue;
                            }
                            int mapWinner = bm.GetWinner(m);
                            if (mapWinner <= 0) continue;
                            string mapName = DataHandler.FindMapById(bm.mapId)?.name ?? $"Map {bm.mapId}";
                            mapResults.Add(new H2HMapResult
                            {
                                MapId = bm.mapId,
                                MapName = mapName,
                                WinnerTeamId = mapWinner
                            });
                        }
                        catch
                        {
                            // ignore malformed map
                        }
                    }
                }

                list.Add(new H2HMatchInput
                {
                    MatchId = m.id,
                    Team1Id = m.team1Id,
                    Team2Id = m.team2Id,
                    WinnerTeamId = winnerId,
                    Team1MapsWon = t1Maps,
                    Team2MapsWon = t2Maps,
                    SortDateKey = sortKey,
                    DateLabel = dateLabel,
                    MapResults = mapResults
                });
            }

            return list;
        }

        private static bool IsTournamentMajor(Tournament t)
        {
            if (t == null) return false;
            bool hasSticker = false;
            try
            {
                hasSticker = t.HasStickerMoney();
            }
            catch
            {
                hasSticker = false;
            }
            return HistoryLogic.IsMajorEvent(t.stickerMoneyHigh, hasSticker, t.name);
        }

        private static Tournament SafeFindTournamentByTemplate(int templateId)
        {
            if (templateId == -1) return null;
            try
            {
                return DataHandler.FindTournamentByTemplate(templateId);
            }
            catch
            {
                return null;
            }
        }

        private static string SafeGetTeamName(int teamId)
        {
            try
            {
                return DataHandler.FindTeamById(teamId)?.name ?? "";
            }
            catch
            {
                return "";
            }
        }

        private static string ResolvePlayerName(int playerId)
        {
            try
            {
                var p = DataHandler.FindPlayerById(playerId);
                if (p != null && !string.IsNullOrWhiteSpace(p.name))
                {
                    return p.name;
                }
            }
            catch
            {
                // fallback to archive
            }

            var archived = HistoryPersistence.State?.RetiredLegends?.FirstOrDefault(x => x != null && x.PlayerId == playerId);
            return archived?.Name ?? "";
        }
    }
}
