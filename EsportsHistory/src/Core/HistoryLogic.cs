using System;
using System.Collections.Generic;
using System.Linq;

namespace EsportsHistory.Core
{
    public enum LeaderboardCategory
    {
        HallOfFame,
        Majors,
        Mvps,
        Trophies,
        Top10Rating,
        Top20Count,
        MapsPlayed
    }

    public class PlayerHistoryEntry
    {
        public int PlayerId { get; set; }
        public string Name { get; set; } = "";
        public int NationId { get; set; }
        public string NationName { get; set; } = "";
        public bool IsRetired { get; set; }
        public int RetirementYear { get; set; }
        public int Age { get; set; }
        public string CurrentOrLastTeamName { get; set; } = "";
        public List<string> TeamsPlayed { get; set; } = new List<string>();
        public int CareerMaps { get; set; }
        public int CareerWins { get; set; }
        public int CareerLosses { get; set; }
        public float CareerRating { get; set; }
        public int Top10Maps { get; set; }
        public float Top10Rating { get; set; }
        public float Adr { get; set; }
        public float Kpr { get; set; }
        public int MajorsWon { get; set; }
        public int BigEventTrophies { get; set; }
        public int TotalTrophies { get; set; }
        public int MajorMvps { get; set; }
        public int TotalMvps { get; set; }
        public int TotalEvps { get; set; }
        public int Top20Count { get; set; }
        public int Top1Count { get; set; }
        public int BestTop20Rank { get; set; }
        public float HallOfFameScore { get; set; }
        public string HallOfFameTier { get; set; } = "COMPETITOR";
        public bool BecameStaff { get; set; }
        public int StaffId { get; set; }
        public string StaffRoleLabel { get; set; } = "";
    }

    public class TeamTrophyRecord
    {
        public int TournamentId { get; set; }
        public string TournamentName { get; set; } = "";
        public int TeamId { get; set; }
        public string TeamName { get; set; } = "";
        public int Year { get; set; }
        public int Month { get; set; }
        public int Reputation { get; set; }
        public bool IsMajor { get; set; }
        public bool IsBigEvent { get; set; }
        public List<string> RosterNames { get; set; } = new List<string>();
    }

    public class EraRecord
    {
        public int TeamId { get; set; }
        public string TeamName { get; set; } = "";
        public int StartYear { get; set; }
        public int StartMonth { get; set; }
        public int EndYear { get; set; }
        public int EndMonth { get; set; }
        public int MajorsWon { get; set; }
        public int BigEventsWon { get; set; }
        public int TotalTrophiesInSpan { get; set; }
        public float EraScore { get; set; }
        public string TierLabel { get; set; } = "DOMINANT RUN";
        public List<string> NotableEvents { get; set; } = new List<string>();
        public List<string> CorePlayers { get; set; } = new List<string>();
    }

    public class H2HMapResult
    {
        public int MapId { get; set; }
        public string MapName { get; set; } = "";
        public int WinnerTeamId { get; set; }
    }

    public class H2HMatchInput
    {
        public int MatchId { get; set; }
        public int Team1Id { get; set; }
        public int Team2Id { get; set; }
        public int WinnerTeamId { get; set; }
        public int Team1MapsWon { get; set; }
        public int Team2MapsWon { get; set; }
        public int SortDateKey { get; set; }
        public string DateLabel { get; set; } = "";
        public List<H2HMapResult> MapResults { get; set; } = new List<H2HMapResult>();
    }

    public class MapH2HRecord
    {
        public int MapId { get; set; }
        public string MapName { get; set; } = "";
        public int Wins { get; set; }
        public int Losses { get; set; }
    }

    public class H2HSummary
    {
        public int MyTeamId { get; set; }
        public int OpponentTeamId { get; set; }
        public int SeriesPlayed { get; set; }
        public int SeriesWins { get; set; }
        public int SeriesLosses { get; set; }
        public int MapsWon { get; set; }
        public int MapsLost { get; set; }
        public int CurrentStreakCount { get; set; }
        public List<bool> MyRecentForm { get; set; } = new List<bool>();
        public List<bool> OpponentRecentForm { get; set; } = new List<bool>();
        public List<MapH2HRecord> MapBreakdown { get; set; } = new List<MapH2HRecord>();
        public string LastMeetingLabel { get; set; } = "";
    }

    public class HistorySaveState
    {
        public int Version { get; set; } = 1;
        public string SaveName { get; set; } = "";
        public List<PlayerHistoryEntry> RetiredLegends { get; set; } = new List<PlayerHistoryEntry>();
    }

    public static class HistoryLogic
    {
        public static bool IsMajorEvent(int stickerMoneyHigh, bool hasStickerMoney, string tournamentName)
        {
            if (hasStickerMoney || stickerMoneyHigh > 0)
            {
                return true;
            }
            return !string.IsNullOrEmpty(tournamentName) &&
                   tournamentName.IndexOf("major", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsBigEvent(int reputation, bool isMajor)
        {
            return isMajor || reputation >= 13;
        }

        public static bool ShouldArchiveRetiredPlayer(PlayerHistoryEntry e, int minMaps = 10)
        {
            if (e == null)
            {
                return false;
            }
            int threshold = Math.Max(0, minMaps);
            return e.CareerMaps >= threshold ||
                   e.TotalTrophies > 0 ||
                   e.TotalMvps > 0 ||
                   e.TotalEvps > 0 ||
                   e.Top20Count > 0;
        }

        public static float ComputeHallOfFameScore(PlayerHistoryEntry e)
        {
            if (e == null)
            {
                return 0f;
            }

            float score = 0f;
            score += e.MajorsWon * 28f;
            score += e.MajorMvps * 20f;
            score += Math.Max(0, e.TotalMvps - e.MajorMvps) * 11f;
            score += e.TotalEvps * 4.5f;
            score += e.BigEventTrophies * 6f;
            score += Math.Max(0, e.TotalTrophies - e.MajorsWon - e.BigEventTrophies) * 1.5f;
            score += e.Top1Count * 22f;
            score += e.Top20Count * 6f;

            if (e.BestTop20Rank > 0 && e.BestTop20Rank <= 5)
            {
                score += (6 - e.BestTop20Rank) * 2.5f;
            }

            if (e.Top10Maps >= 25)
            {
                score += Math.Max(0f, (e.Top10Rating - 1.00f) * 90f);
            }

            score += Math.Min(Math.Max(0, e.CareerMaps), 500) * 0.03f;

            e.HallOfFameScore = (float)Math.Round(score, 1);
            e.HallOfFameTier = ClassifyHallOfFameTier(e.HallOfFameScore);
            return e.HallOfFameScore;
        }

        public static string ClassifyHallOfFameTier(float score)
        {
            if (score >= 180f) return "IMMORTAL";
            if (score >= 105f) return "HALL OF FAME";
            if (score >= 55f) return "LEGEND";
            if (score >= 25f) return "NOTABLE PRO";
            return "COMPETITOR";
        }

        public static List<PlayerHistoryEntry> MergeActiveAndRetired(
            IEnumerable<PlayerHistoryEntry> active,
            IEnumerable<PlayerHistoryEntry> retired)
        {
            var byId = new Dictionary<int, PlayerHistoryEntry>();

            if (retired != null)
            {
                foreach (var entry in retired)
                {
                    if (entry == null) continue;
                    ComputeHallOfFameScore(entry);
                    if (entry.PlayerId > 0)
                    {
                        byId[entry.PlayerId] = entry;
                    }
                    else
                    {
                        byId[-(byId.Count + 1)] = entry;
                    }
                }
            }

            if (active != null)
            {
                foreach (var entry in active)
                {
                    if (entry == null) continue;
                    ComputeHallOfFameScore(entry);
                    if (entry.PlayerId > 0)
                    {
                        byId[entry.PlayerId] = entry;
                    }
                    else
                    {
                        byId[-(byId.Count + 1)] = entry;
                    }
                }
            }

            return byId.Values.ToList();
        }

        public static List<PlayerHistoryEntry> RankLeaderboard(
            IEnumerable<PlayerHistoryEntry> entries,
            LeaderboardCategory category,
            int limit = 50,
            int minTop10Maps = 30)
        {
            if (entries == null || limit <= 0)
            {
                return new List<PlayerHistoryEntry>();
            }

            var list = entries.Where(e => e != null).ToList();
            foreach (var e in list)
            {
                if (e.HallOfFameScore <= 0f || string.IsNullOrEmpty(e.HallOfFameTier))
                {
                    ComputeHallOfFameScore(e);
                }
            }

            IOrderedEnumerable<PlayerHistoryEntry> sorted;
            switch (category)
            {
                case LeaderboardCategory.Top10Rating:
                    sorted = list
                        .Where(e => e.Top10Maps >= minTop10Maps)
                        .OrderByDescending(e => e.Top10Rating)
                        .ThenByDescending(e => e.Top10Maps)
                        .ThenByDescending(e => e.HallOfFameScore)
                        .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase);
                    break;

                case LeaderboardCategory.Majors:
                    sorted = list
                        .OrderByDescending(e => e.MajorsWon)
                        .ThenByDescending(e => e.MajorMvps)
                        .ThenByDescending(e => e.HallOfFameScore)
                        .ThenByDescending(e => e.CareerRating)
                        .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase);
                    break;

                case LeaderboardCategory.Mvps:
                    sorted = list
                        .OrderByDescending(e => e.TotalMvps)
                        .ThenByDescending(e => e.MajorMvps)
                        .ThenByDescending(e => e.TotalEvps)
                        .ThenByDescending(e => e.HallOfFameScore)
                        .ThenByDescending(e => e.CareerRating)
                        .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase);
                    break;

                case LeaderboardCategory.Trophies:
                    sorted = list
                        .OrderByDescending(e => e.TotalTrophies)
                        .ThenByDescending(e => e.MajorsWon)
                        .ThenByDescending(e => e.BigEventTrophies)
                        .ThenByDescending(e => e.HallOfFameScore)
                        .ThenByDescending(e => e.CareerRating)
                        .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase);
                    break;

                case LeaderboardCategory.Top20Count:
                    sorted = list
                        .OrderByDescending(e => e.Top20Count)
                        .ThenByDescending(e => e.Top1Count)
                        .ThenByDescending(e => e.HallOfFameScore)
                        .ThenByDescending(e => e.CareerRating)
                        .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase);
                    break;

                case LeaderboardCategory.MapsPlayed:
                    sorted = list
                        .OrderByDescending(e => e.CareerMaps)
                        .ThenByDescending(e => e.HallOfFameScore)
                        .ThenByDescending(e => e.CareerRating)
                        .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase);
                    break;

                case LeaderboardCategory.HallOfFame:
                default:
                    sorted = list
                        .OrderByDescending(e => e.HallOfFameScore)
                        .ThenByDescending(e => e.MajorsWon)
                        .ThenByDescending(e => e.TotalMvps)
                        .ThenByDescending(e => e.CareerRating)
                        .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase);
                    break;
            }

            return sorted.Take(limit).ToList();
        }

        public static List<EraRecord> DetectTeamEras(IEnumerable<TeamTrophyRecord> trophies, int windowMonths = 18)
        {
            var result = new List<EraRecord>();
            if (trophies == null)
            {
                return result;
            }

            var eligible = trophies
                .Where(t => t != null && t.TeamId > 0 && (t.IsMajor || t.IsBigEvent))
                .ToList();

            foreach (var group in eligible.GroupBy(t => t.TeamId))
            {
                var teamEvents = group
                    .OrderBy(t => t.Year * 12 + t.Month)
                    .ThenBy(t => t.TournamentId)
                    .ToList();

                if (teamEvents.Count < 3 && teamEvents.Count(t => t.IsMajor) < 2)
                {
                    continue;
                }

                var rawSpans = new List<(int start, int end)>();
                for (int i = 0; i < teamEvents.Count; i++)
                {
                    int startMonth = teamEvents[i].Year * 12 + teamEvents[i].Month;
                    int j = i;
                    while (j + 1 < teamEvents.Count &&
                           (teamEvents[j + 1].Year * 12 + teamEvents[j + 1].Month) - startMonth <= windowMonths)
                    {
                        j++;
                    }

                    int count = j - i + 1;
                    int majors = 0;
                    for (int k = i; k <= j; k++)
                    {
                        if (teamEvents[k].IsMajor) majors++;
                    }

                    if (majors >= 2 || count >= 4 || (majors >= 1 && count >= 3))
                    {
                        rawSpans.Add((i, j));
                    }
                }

                if (rawSpans.Count == 0)
                {
                    continue;
                }

                // Merge overlapping or adjacent qualifying spans
                var merged = new List<(int start, int end)>();
                var current = rawSpans[0];
                for (int i = 1; i < rawSpans.Count; i++)
                {
                    var next = rawSpans[i];
                    if (next.start <= current.end + 1)
                    {
                        current = (current.start, Math.Max(current.end, next.end));
                    }
                    else
                    {
                        merged.Add(current);
                        current = next;
                    }
                }
                merged.Add(current);

                foreach (var span in merged)
                {
                    var spanEvents = teamEvents.GetRange(span.start, span.end - span.start + 1);
                    int majorsWon = spanEvents.Count(t => t.IsMajor);
                    int bigEventsWon = spanEvents.Count(t => !t.IsMajor && t.IsBigEvent);
                    int totalInSpan = spanEvents.Count;

                    float eraScore = majorsWon * 35f + bigEventsWon * 12f + totalInSpan * 2f;
                    string tierLabel;
                    if (majorsWon >= 3 || (majorsWon >= 2 && majorsWon + bigEventsWon >= 5))
                    {
                        tierLabel = "DYNASTY";
                    }
                    else if (majorsWon >= 2 || (majorsWon + bigEventsWon >= 5))
                    {
                        tierLabel = "ERA";
                    }
                    else
                    {
                        tierLabel = "DOMINANT RUN";
                    }

                    var rosterCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    foreach (var ev in spanEvents)
                    {
                        if (ev.RosterNames == null) continue;
                        foreach (var playerName in ev.RosterNames)
                        {
                            if (string.IsNullOrWhiteSpace(playerName)) continue;
                            string trimmed = playerName.Trim();
                            rosterCounts[trimmed] = rosterCounts.TryGetValue(trimmed, out int c) ? c + 1 : 1;
                        }
                    }

                    var corePlayers = rosterCounts
                        .OrderByDescending(kv => kv.Value)
                        .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                        .Take(5)
                        .Select(kv => kv.Key)
                        .ToList();

                    var notableEvents = spanEvents
                        .OrderByDescending(t => t.IsMajor)
                        .ThenByDescending(t => t.Reputation)
                        .ThenBy(t => t.Year * 12 + t.Month)
                        .Take(5)
                        .Select(t => string.IsNullOrWhiteSpace(t.TournamentName) ? $"Event ({t.Year})" : t.TournamentName)
                        .ToList();

                    var first = spanEvents[0];
                    var last = spanEvents[spanEvents.Count - 1];

                    result.Add(new EraRecord
                    {
                        TeamId = first.TeamId,
                        TeamName = string.IsNullOrWhiteSpace(last.TeamName) ? first.TeamName : last.TeamName,
                        StartYear = first.Year,
                        StartMonth = first.Month,
                        EndYear = last.Year,
                        EndMonth = last.Month,
                        MajorsWon = majorsWon,
                        BigEventsWon = bigEventsWon,
                        TotalTrophiesInSpan = totalInSpan,
                        EraScore = (float)Math.Round(eraScore, 1),
                        TierLabel = tierLabel,
                        NotableEvents = notableEvents,
                        CorePlayers = corePlayers
                    });
                }
            }

            return result
                .OrderByDescending(e => e.EraScore)
                .ThenByDescending(e => e.EndYear * 12 + e.EndMonth)
                .ThenBy(e => e.TeamName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static H2HSummary ComputeHeadToHead(
            int myTeamId,
            int opponentTeamId,
            IEnumerable<H2HMatchInput> finishedMatches)
        {
            var summary = new H2HSummary
            {
                MyTeamId = myTeamId,
                OpponentTeamId = opponentTeamId
            };

            if (finishedMatches == null || myTeamId <= 0 || opponentTeamId <= 0)
            {
                return summary;
            }

            var ordered = finishedMatches
                .Where(m => m != null && m.WinnerTeamId > 0)
                .OrderBy(m => m.SortDateKey)
                .ThenBy(m => m.MatchId)
                .ToList();

            var myForm = new List<bool>();
            var oppForm = new List<bool>();
            var h2hMatches = new List<H2HMatchInput>();
            var mapRecords = new Dictionary<int, MapH2HRecord>();

            foreach (var m in ordered)
            {
                bool involvesMy = m.Team1Id == myTeamId || m.Team2Id == myTeamId;
                bool involvesOpp = m.Team1Id == opponentTeamId || m.Team2Id == opponentTeamId;

                if (involvesMy)
                {
                    myForm.Add(m.WinnerTeamId == myTeamId);
                }
                if (involvesOpp)
                {
                    oppForm.Add(m.WinnerTeamId == opponentTeamId);
                }

                if (involvesMy && involvesOpp)
                {
                    h2hMatches.Add(m);
                    bool iWon = m.WinnerTeamId == myTeamId;
                    summary.SeriesPlayed++;
                    if (iWon) summary.SeriesWins++;
                    else summary.SeriesLosses++;

                    int myMaps = m.Team1Id == myTeamId ? m.Team1MapsWon : m.Team2MapsWon;
                    int oppMaps = m.Team1Id == myTeamId ? m.Team2MapsWon : m.Team1MapsWon;
                    summary.MapsWon += Math.Max(0, myMaps);
                    summary.MapsLost += Math.Max(0, oppMaps);

                    if (m.MapResults != null)
                    {
                        foreach (var mr in m.MapResults)
                        {
                            if (mr == null || mr.WinnerTeamId <= 0) continue;
                            if (!mapRecords.TryGetValue(mr.MapId, out var rec))
                            {
                                rec = new MapH2HRecord
                                {
                                    MapId = mr.MapId,
                                    MapName = string.IsNullOrWhiteSpace(mr.MapName) ? $"Map #{mr.MapId}" : mr.MapName
                                };
                                mapRecords[mr.MapId] = rec;
                            }
                            if (mr.WinnerTeamId == myTeamId) rec.Wins++;
                            else if (mr.WinnerTeamId == opponentTeamId) rec.Losses++;
                        }
                    }
                }
            }

            if (myForm.Count > 5)
            {
                myForm = myForm.GetRange(myForm.Count - 5, 5);
            }
            if (oppForm.Count > 5)
            {
                oppForm = oppForm.GetRange(oppForm.Count - 5, 5);
            }
            summary.MyRecentForm = myForm;
            summary.OpponentRecentForm = oppForm;

            if (h2hMatches.Count > 0)
            {
                var latest = h2hMatches[h2hMatches.Count - 1];
                bool latestWin = latest.WinnerTeamId == myTeamId;
                int myMaps = latest.Team1Id == myTeamId ? latest.Team1MapsWon : latest.Team2MapsWon;
                int oppMaps = latest.Team1Id == myTeamId ? latest.Team2MapsWon : latest.Team1MapsWon;
                string wl = latestWin ? "W" : "L";
                summary.LastMeetingLabel = string.IsNullOrWhiteSpace(latest.DateLabel)
                    ? $"{wl} {myMaps}-{oppMaps}"
                    : $"{wl} {myMaps}-{oppMaps} ({latest.DateLabel})";

                int streak = 0;
                for (int i = h2hMatches.Count - 1; i >= 0; i--)
                {
                    bool won = h2hMatches[i].WinnerTeamId == myTeamId;
                    if (won == latestWin) streak++;
                    else break;
                }
                summary.CurrentStreakCount = latestWin ? streak : -streak;
            }

            summary.MapBreakdown = mapRecords.Values
                .Where(r => r.Wins + r.Losses > 0)
                .OrderByDescending(r => r.Wins + r.Losses)
                .ThenBy(r => r.MapName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return summary;
        }
    }
}
