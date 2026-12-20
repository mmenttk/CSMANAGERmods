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
        public bool SpoilerBonusTriggered;
        public int SpoilerTeamId;
        public string SpoilerTeamName = "";
        public int StoppedTeamId;
        public string StoppedTeamName = "";
        public int SpoilerBonusPrize;
    }

    /// <summary>
    /// Pure, Unity-free Intel Grand Slam (IGS) engine following real ESL rules:
    /// 4 eligible wins inside a rolling 10-event window (min 1 Championship),
    /// $1,000,000 Grand Slam prize, and $100,000 Giant-Killer spoiler bonus.
    /// Shared with unit tests.
    /// </summary>
    public static class IgsLogic
    {
        public static List<IgsTeamStanding> GetActiveStandings(IgsSaveState state, IgsConfig cfg)
        {
            var result = new List<IgsTeamStanding>();
            if (state?.currentWindowEvents == null || state.currentWindowEvents.Count == 0 || cfg == null || !cfg.enabled)
            {
                return result;
            }

            int winsReq = Math.Max(1, cfg.winsRequired);
            int windowSize = Math.Max(winsReq, cfg.windowSize);
            int minChamp = Math.Max(0, cfg.minChampionshipWins);

            var events = state.currentWindowEvents
                .Where(e => e != null && e.winnerTeamId > 0)
                .OrderBy(e => e.sequenceIndex)
                .ToList();

            if (events.Count == 0)
            {
                return result;
            }

            int latestSeq = events[events.Count - 1].sequenceIndex;

            foreach (var teamGroup in events.GroupBy(e => e.winnerTeamId))
            {
                int teamId = teamGroup.Key;
                var teamWins = teamGroup.OrderBy(e => e.sequenceIndex).ToList();
                string teamName = teamWins[teamWins.Count - 1].winnerTeamName ?? $"Team #{teamId}";

                IgsTeamStanding best = null;

                foreach (var startWin in teamWins)
                {
                    int windowStart = startWin.sequenceIndex;
                    int windowEnd = windowStart + windowSize - 1;

                    // Only evaluate windows that haven't expired yet
                    if (windowEnd < latestSeq)
                    {
                        continue;
                    }

                    var winsInWindow = teamWins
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
                            TeamName = teamName,
                            ActiveWins = activeWins,
                            ChampionshipWins = champWins,
                            WindowStartSeq = windowStart,
                            RemainingChances = remaining,
                            NeedsChampionship = champWins < minChamp,
                            IsOnMatchPoint = activeWins == winsReq - 1 && remaining >= 1,
                            EventNames = winsInWindow.Select(w => w.tournamentName ?? $"#{w.tournamentId}").ToList()
                        };
                    }
                }

                if (best != null && best.ActiveWins > 0)
                {
                    result.Add(best);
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
            string runnerUpTeamName)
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

            // 1. Check Giant-Killer Spoiler Bonus BEFORE adding this win
            if (runnerUpTeamId > 0 && runnerUpTeamId != winnerTeamId && cfg.spoilerBonus > 0)
            {
                var preStandings = GetActiveStandings(state, cfg);
                var ru = preStandings.FirstOrDefault(s => s.TeamId == runnerUpTeamId);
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
                runnerUpTeamName = runnerUpTeamName ?? ""
            });

            if (tournamentId > 0)
            {
                state.processedTournamentIds.Add(tournamentId);
            }
            outcome.Recorded = true;

            // 3. Check if winnerTeamId completed the Intel Grand Slam in any rolling window ending with nextSeq
            var winnerWins = state.currentWindowEvents
                .Where(e => e != null && e.winnerTeamId == winnerTeamId)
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
                        winningEventNames = eventNames
                    });

                    outcome.GrandSlamWon = true;
                    outcome.GrandSlamWinnerTeamId = winnerTeamId;
                    outcome.GrandSlamWinnerName = winnerTeamName ?? $"Team #{winnerTeamId}";
                    outcome.GrandSlamPrize = cfg.grandSlamPrize;
                    outcome.CompletedSeasonNumber = completedSeason;
                    outcome.WinningEventNames = eventNames;

                    // Advance to next Grand Slam season and clear active window
                    state.currentSeason++;
                    state.currentWindowEvents.Clear();
                    break;
                }
            }

            return outcome;
        }
    }
}
