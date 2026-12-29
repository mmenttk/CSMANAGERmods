using System;
using System.Collections.Generic;
using System.Linq;
using TournamentExpansion.Models;

namespace TournamentExpansion.Core
{
    public sealed class IgsTeamStanding
    {
        public int TeamId;
        public string TeamName = "";
        public int ActiveWins;
        public int ChampionshipWins;
        public int WindowStartSeq;
        public int RemainingChances;
        public bool IsOnMatchPoint;
        public bool NeedsChampionship;
        public List<string> EventNames = new List<string>();
        public List<int> CorePlayerIds = new List<int>();
        public List<string> CorePlayerNames = new List<string>();
    }

    public sealed class IgsOutcome
    {
        public bool Recorded;
        public bool GrandSlamWon;
        public int GrandSlamWinnerTeamId;
        public string GrandSlamWinnerName = "";
        public int GrandSlamPrize;
        public int CompletedSeasonNumber;
        public List<string> WinningEventNames = new List<string>();
        public List<int> WinningPlayerIds = new List<int>();
        public List<string> WinningPlayerNames = new List<string>();
        public bool SpoilerBonusTriggered;
        public int SpoilerTeamId;
        public string SpoilerTeamName = "";
        public int StoppedTeamId;
        public string StoppedTeamName = "";
        public int SpoilerBonusPrize;
    }

    /// <summary>
    /// Pure, Unity-free Intel Grand Slam (IGS) engine following real ESL rules:
    /// 4 eligible wins inside a rolling 10-event window (min 1 Championship)
    /// maintaining a 3-of-5 player core, $1,000,000 Grand Slam prize, and
    /// $100,000 Giant-Killer spoiler bonus.
    /// Shared with unit tests.
    /// </summary>
    public static class IgsLogic
    {
        public static bool EntryMatchesLineup(
            IgsHistoryEntry entry,
            int teamId,
            IList<int> lineupPlayerIds,
            bool trackByCore,
            int minCoreSize)
        {
            if (entry == null)
            {
                return false;
            }

            bool hasLineup = lineupPlayerIds != null && lineupPlayerIds.Count > 0;
            bool hasEntryRoster = entry.winnerPlayerIds != null && entry.winnerPlayerIds.Count > 0;

            if (!trackByCore || !hasLineup || !hasEntryRoster)
            {
                return entry.winnerTeamId == teamId;
            }

            int req = Math.Max(1, minCoreSize);
            var lineupSet = new HashSet<int>();
            for (int i = 0; i < lineupPlayerIds.Count; i++)
            {
                if (lineupPlayerIds[i] > 0)
                {
                    lineupSet.Add(lineupPlayerIds[i]);
                }
            }

            if (lineupSet.Count == 0)
            {
                return entry.winnerTeamId == teamId;
            }

            int shared = 0;
            var counted = new HashSet<int>();
            for (int i = 0; i < entry.winnerPlayerIds.Count; i++)
            {
                int pid = entry.winnerPlayerIds[i];
                if (pid > 0 && lineupSet.Contains(pid) && counted.Add(pid))
                {
                    shared++;
                    if (shared >= req)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static IgsTeamStanding EvaluateLineupStanding(
            List<IgsHistoryEntry> orderedEvents,
            IgsConfig cfg,
            int teamId,
            string teamName,
            IList<int> lineupIds,
            IList<string> lineupNames,
            int latestSeq)
        {
            int winsReq = Math.Max(1, cfg.winsRequired);
            int windowSize = Math.Max(winsReq, cfg.windowSize);
            int minChamp = Math.Max(0, cfg.minChampionshipWins);

            var matchingWins = orderedEvents
                .Where(e => EntryMatchesLineup(e, teamId, lineupIds, cfg.trackByPlayerCore, cfg.minCoreSize))
                .ToList();

            if (matchingWins.Count == 0)
            {
                return null;
            }

            IgsTeamStanding best = null;
            foreach (var startWin in matchingWins)
            {
                int windowStart = startWin.sequenceIndex;
                int windowEnd = windowStart + windowSize - 1;

                if (windowEnd < latestSeq)
                {
                    continue;
                }

                var winsInWindow = matchingWins
                    .Where(w => w.sequenceIndex >= windowStart && w.sequenceIndex <= windowEnd)
                    .ToList();

                int activeWins = winsInWindow.Count;
                int champWins = winsInWindow.Count(w => w.isChampionship);
                int remaining = windowEnd - latestSeq;

                bool isBetter = best == null
                    || activeWins > best.ActiveWins
                    || (activeWins == best.ActiveWins && champWins > best.ChampionshipWins)
                    || (activeWins == best.ActiveWins && champWins == best.ChampionshipWins && remaining > best.RemainingChances);

                if (isBetter)
                {
                    best = new IgsTeamStanding
                    {
                        TeamId = teamId,
                        TeamName = !string.IsNullOrEmpty(teamName) ? teamName : $"Team #{teamId}",
                        ActiveWins = activeWins,
                        ChampionshipWins = champWins,
                        WindowStartSeq = windowStart,
                        RemainingChances = remaining,
                        NeedsChampionship = champWins < minChamp,
                        IsOnMatchPoint = activeWins == winsReq - 1 && remaining >= 1,
                        EventNames = winsInWindow.Select(w => w.tournamentName ?? $"#{w.tournamentId}").ToList(),
                        CorePlayerIds = lineupIds != null ? lineupIds.Where(id => id > 0).Distinct().ToList() : new List<int>(),
                        CorePlayerNames = lineupNames != null ? new List<string>(lineupNames) : new List<string>()
                    };
                }
            }

            return (best != null && best.ActiveWins > 0) ? best : null;
        }

        public static List<IgsTeamStanding> GetActiveStandings(
            IgsSaveState state,
            IgsConfig cfg,
            Dictionary<int, List<int>> currentTeamRosters = null,
            Dictionary<int, string> currentTeamNames = null)
        {
            var result = new List<IgsTeamStanding>();
            if (state?.currentWindowEvents == null || state.currentWindowEvents.Count == 0 || cfg == null || !cfg.enabled)
            {
                return result;
            }

            var events = state.currentWindowEvents
                .Where(e => e != null && e.winnerTeamId > 0)
                .OrderBy(e => e.sequenceIndex)
                .ToList();

            if (events.Count == 0)
            {
                return result;
            }

            int latestSeq = events[events.Count - 1].sequenceIndex;

            if (cfg.trackByPlayerCore && currentTeamRosters != null && currentTeamRosters.Count > 0)
            {
                var coveredTeamIds = new HashSet<int>();
                foreach (var kv in currentTeamRosters)
                {
                    int teamId = kv.Key;
                    var roster = kv.Value;
                    if (teamId <= 0 || roster == null || roster.Count == 0)
                    {
                        continue;
                    }

                    string teamName = null;
                    if (currentTeamNames != null && currentTeamNames.TryGetValue(teamId, out var resolvedName))
                    {
                        teamName = resolvedName;
                    }
                    if (string.IsNullOrEmpty(teamName))
                    {
                        var lastWin = events.LastOrDefault(e => e.winnerTeamId == teamId);
                        teamName = lastWin?.winnerTeamName ?? $"Team #{teamId}";
                    }

                    var standing = EvaluateLineupStanding(events, cfg, teamId, teamName, roster, null, latestSeq);
                    if (standing != null)
                    {
                        result.Add(standing);
                        coveredTeamIds.Add(teamId);
                    }
                }

                // Graceful fallback for legacy events lacking player IDs whose org isn't in currentTeamRosters
                foreach (var legacyGroup in events
                    .Where(e => (e.winnerPlayerIds == null || e.winnerPlayerIds.Count == 0) && !coveredTeamIds.Contains(e.winnerTeamId))
                    .GroupBy(e => e.winnerTeamId))
                {
                    int teamId = legacyGroup.Key;
                    var teamWins = legacyGroup.OrderBy(e => e.sequenceIndex).ToList();
                    string teamName = teamWins[teamWins.Count - 1].winnerTeamName ?? $"Team #{teamId}";
                    var standing = EvaluateLineupStanding(events, cfg, teamId, teamName, null, null, latestSeq);
                    if (standing != null)
                    {
                        result.Add(standing);
                    }
                }
            }
            else
            {
                foreach (var teamGroup in events.GroupBy(e => e.winnerTeamId))
                {
                    int teamId = teamGroup.Key;
                    var teamWins = teamGroup.OrderBy(e => e.sequenceIndex).ToList();
                    var latestWin = teamWins[teamWins.Count - 1];
                    string teamName = latestWin.winnerTeamName ?? $"Team #{teamId}";
                    List<int> lineupIds = cfg.trackByPlayerCore ? latestWin.winnerPlayerIds : null;
                    List<string> lineupNames = cfg.trackByPlayerCore ? latestWin.winnerPlayerNames : null;

                    var standing = EvaluateLineupStanding(events, cfg, teamId, teamName, lineupIds, lineupNames, latestSeq);
                    if (standing != null)
                    {
                        result.Add(standing);
                    }
                }
            }

            return result
                .OrderByDescending(s => s.ActiveWins)
                .ThenByDescending(s => s.ChampionshipWins)
                .ThenByDescending(s => s.RemainingChances)
                .ThenBy(s => s.TeamName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static IgsOutcome RecordEligibleTournamentResult(
            IgsSaveState state,
            IgsConfig cfg,
            int tournamentId,
            int template,
            string tournamentName,
            int year,
            int month,
            bool isChampionship,
            int winnerTeamId,
            string winnerTeamName,
            int runnerUpTeamId,
            string runnerUpTeamName,
            List<int> winnerPlayerIds = null,
            List<string> winnerPlayerNames = null,
            List<int> runnerUpPlayerIds = null)
        {
            var outcome = new IgsOutcome();
            if (state == null || cfg == null || !cfg.enabled || winnerTeamId <= 0)
            {
                return outcome;
            }

            state.currentWindowEvents ??= new List<IgsHistoryEntry>();
            state.completedSeasons ??= new List<IgsSeasonRecord>();
            state.spoilerBonuses ??= new List<IgsSpoilerRecord>();
            state.processedTournamentIds ??= new List<int>();
            if (state.currentSeason <= 0)
            {
                state.currentSeason = 1;
            }

            if (tournamentId > 0 && state.processedTournamentIds.Contains(tournamentId))
            {
                return outcome;
            }

            int winsReq = Math.Max(1, cfg.winsRequired);
            int windowSize = Math.Max(winsReq, cfg.windowSize);
            int minChamp = Math.Max(0, cfg.minChampionshipWins);

            var cleanWinnerIds = winnerPlayerIds != null ? winnerPlayerIds.Where(id => id > 0).Distinct().ToList() : new List<int>();
            var cleanWinnerNames = winnerPlayerNames != null ? new List<string>(winnerPlayerNames) : new List<string>();
            var cleanRunnerUpIds = runnerUpPlayerIds != null ? runnerUpPlayerIds.Where(id => id > 0).Distinct().ToList() : null;

            // 1. Check Giant-Killer Spoiler Bonus BEFORE adding this win
            if (runnerUpTeamId > 0 && runnerUpTeamId != winnerTeamId && cfg.spoilerBonus > 0 && state.currentWindowEvents.Count > 0)
            {
                var orderedPre = state.currentWindowEvents
                    .Where(e => e != null && e.winnerTeamId > 0)
                    .OrderBy(e => e.sequenceIndex)
                    .ToList();

                if (orderedPre.Count > 0)
                {
                    int latestSeq = orderedPre[orderedPre.Count - 1].sequenceIndex;
                    IList<int> ruLineup = cleanRunnerUpIds;
                    if (cfg.trackByPlayerCore && (ruLineup == null || ruLineup.Count == 0))
                    {
                        var ruLastWin = orderedPre.LastOrDefault(e => e.winnerTeamId == runnerUpTeamId);
                        if (ruLastWin?.winnerPlayerIds != null && ruLastWin.winnerPlayerIds.Count > 0)
                        {
                            ruLineup = ruLastWin.winnerPlayerIds;
                        }
                    }

                    var ru = EvaluateLineupStanding(orderedPre, cfg, runnerUpTeamId, runnerUpTeamName, ruLineup, null, latestSeq);
                    if (ru != null && ru.IsOnMatchPoint && (!ru.NeedsChampionship || isChampionship))
                    {
                        outcome.SpoilerBonusTriggered = true;
                        outcome.SpoilerTeamId = winnerTeamId;
                        outcome.SpoilerTeamName = winnerTeamName ?? $"Team #{winnerTeamId}";
                        outcome.StoppedTeamId = runnerUpTeamId;
                        outcome.StoppedTeamName = !string.IsNullOrEmpty(runnerUpTeamName) ? runnerUpTeamName : ru.TeamName;
                        outcome.SpoilerBonusPrize = cfg.spoilerBonus;

                        state.spoilerBonuses.Add(new IgsSpoilerRecord
                        {
                            seasonNumber = state.currentSeason,
                            spoilerTeamId = winnerTeamId,
                            spoilerTeamName = outcome.SpoilerTeamName,
                            stoppedTeamId = runnerUpTeamId,
                            stoppedTeamName = outcome.StoppedTeamName,
                            tournamentName = tournamentName ?? "",
                            year = year,
                            month = month,
                            bonusAwarded = cfg.spoilerBonus
                        });
                    }
                }
            }

            // 2. Append this tournament result to the current season window
            int nextSeq = state.currentWindowEvents.Count > 0
                ? state.currentWindowEvents.Max(e => e.sequenceIndex) + 1
                : 1;

            state.currentWindowEvents.Add(new IgsHistoryEntry
            {
                sequenceIndex = nextSeq,
                seasonNumber = state.currentSeason,
                tournamentId = tournamentId,
                tournamentTemplate = template,
                tournamentName = tournamentName ?? "",
                year = year,
                month = month,
                isChampionship = isChampionship,
                winnerTeamId = winnerTeamId,
                winnerTeamName = winnerTeamName ?? $"Team #{winnerTeamId}",
                runnerUpTeamId = runnerUpTeamId,
                runnerUpTeamName = runnerUpTeamName ?? "",
                winnerPlayerIds = cleanWinnerIds,
                winnerPlayerNames = cleanWinnerNames
            });

            if (tournamentId > 0)
            {
                state.processedTournamentIds.Add(tournamentId);
            }
            outcome.Recorded = true;

            // 3. Check if winner lineup completed the Intel Grand Slam in any rolling window ending with nextSeq
            var winnerWins = state.currentWindowEvents
                .Where(e => EntryMatchesLineup(e, winnerTeamId, cleanWinnerIds, cfg.trackByPlayerCore, cfg.minCoreSize))
                .OrderBy(e => e.sequenceIndex)
                .ToList();

            foreach (var startWin in winnerWins)
            {
                int windowStart = startWin.sequenceIndex;
                int windowEnd = windowStart + windowSize - 1;
                if (nextSeq < windowStart || nextSeq > windowEnd)
                {
                    continue;
                }

                var winsInWindow = winnerWins
                    .Where(w => w.sequenceIndex >= windowStart && w.sequenceIndex <= windowEnd)
                    .ToList();

                int champCount = winsInWindow.Count(w => w.isChampionship);
                if (winsInWindow.Count >= winsReq && champCount >= minChamp)
                {
                    int completedSeason = state.currentSeason;
                    var eventNames = winsInWindow.Select(w => w.tournamentName ?? $"#{w.tournamentId}").ToList();

                    state.completedSeasons.Add(new IgsSeasonRecord
                    {
                        seasonNumber = completedSeason,
                        winnerTeamId = winnerTeamId,
                        winnerTeamName = winnerTeamName ?? $"Team #{winnerTeamId}",
                        completedYear = year,
                        completedMonth = month,
                        prizeAwarded = cfg.grandSlamPrize,
                        winningEventNames = eventNames,
                        winningPlayerIds = new List<int>(cleanWinnerIds),
                        winningPlayerNames = new List<string>(cleanWinnerNames)
                    });

                    outcome.GrandSlamWon = true;
                    outcome.GrandSlamWinnerTeamId = winnerTeamId;
                    outcome.GrandSlamWinnerName = winnerTeamName ?? $"Team #{winnerTeamId}";
                    outcome.GrandSlamPrize = cfg.grandSlamPrize;
                    outcome.CompletedSeasonNumber = completedSeason;
                    outcome.WinningEventNames = eventNames;
                    outcome.WinningPlayerIds = new List<int>(cleanWinnerIds);
                    outcome.WinningPlayerNames = new List<string>(cleanWinnerNames);

                    // Advance to next Grand Slam season and clear active window
                    state.currentSeason++;
                    state.currentWindowEvents.Clear();
                    break;
                }
            }

            return outcome;
        }

        public static (string Subject, List<string> Paragraphs) BuildGrandSlamEmailContent(
            IgsOutcome outcome,
            int nextSeasonNumber,
            bool isUserTeam)
        {
            string winner = string.IsNullOrWhiteSpace(outcome?.GrandSlamWinnerName) ? "Champion" : outcome.GrandSlamWinnerName;
            int season = outcome?.CompletedSeasonNumber ?? 1;
            int prize = outcome?.GrandSlamPrize ?? 1000000;
            var events = outcome?.WinningEventNames ?? new List<string>();
            string eventsLine = events.Count > 0 ? string.Join("  •  ", events) : "Eligible IGS Circuit Events";

            string subject = $"★ INTEL GRAND SLAM SEASON {season}: {winner} Win ${prize:N0}!";
            var paragraphs = new List<string>
            {
                isUserTeam
                    ? $"Congratulations! {winner} have conquered the Intel Grand Slam Season {season}, etching their name into Counter-Strike history and securing the ${prize:N0} gold-bar bonus prize."
                    : $"Official Circuit Announcement: {winner} have conquered the Intel Grand Slam Season {season}, securing the ${prize:N0} grand prize bonus.",
                $"Qualifying Titles: {eventsLine}."
            };

            if (outcome?.WinningPlayerNames != null && outcome.WinningPlayerNames.Count > 0)
            {
                paragraphs.Add($"Winning Core: {string.Join(", ", outcome.WinningPlayerNames)}.");
            }

            paragraphs.Add($"${prize:N0} has been credited directly to {winner}'s prize money ledger. Intel Grand Slam Season {Math.Max(1, nextSeasonNumber)} is now officially open!");

            return (subject, paragraphs);
        }

        public static (string Subject, List<string> Paragraphs) BuildSpoilerEmailContent(
            IgsOutcome outcome,
            string tournamentName,
            bool isUserTeam)
        {
            string spoiler = string.IsNullOrWhiteSpace(outcome?.SpoilerTeamName) ? "Spoiler" : outcome.SpoilerTeamName;
            string stopped = string.IsNullOrWhiteSpace(outcome?.StoppedTeamName) ? "Contender" : outcome.StoppedTeamName;
            int bonus = outcome?.SpoilerBonusPrize ?? 100000;
            string eventLabel = string.IsNullOrWhiteSpace(tournamentName) ? "an IGS event" : tournamentName;

            string subject = $"★ IGS GIANT-KILLER: {spoiler} Deny {stopped} (${bonus:N0} Bonus)";
            var paragraphs = new List<string>
            {
                isUserTeam
                    ? $"Giant-Killer Alert! {spoiler} defeated {stopped} while they were on Intel Grand Slam Match Point at {eventLabel}, denying the title run and earning a ${bonus:N0} spoiler bonus."
                    : $"{spoiler} defeated {stopped} on Intel Grand Slam Match Point at {eventLabel}, denying the Grand Slam run and claiming the ${bonus:N0} Giant-Killer spoiler bonus.",
                $"${bonus:N0} has been credited to {spoiler}'s prize money ledger. The Intel Grand Slam race continues!"
            };

            return (subject, paragraphs);
        }
    }
}
