using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using TournamentExpansion.Core;
using TournamentExpansion.Models;
using UnityEngine;
using UnityEngine.UIElements;
using UiLabel = UnityEngine.UIElements.Label;

namespace TournamentExpansion.Patches
{
    [HarmonyPatch]
    public static class IgsPatches
    {
        private const string IgsBannerName = "TModIgsRaceBanner";
        private const string RawEmailPrefix = "TMOD_RAW:";

        private static readonly Color BgCard = new Color(0.106f, 0.133f, 0.173f, 0.96f);   // #1b222c
        private static readonly Color BgPill = new Color(0.137f, 0.176f, 0.231f, 1f);      // #232d3b
        private static readonly Color BgPillGold = new Color(0.275f, 0.220f, 0.086f, 1f);  // #463816
        private static readonly Color BorderGold = new Color(0.898f, 0.725f, 0.298f, 1f);  // #e5b94c
        private static readonly Color TextGold = new Color(0.961f, 0.808f, 0.369f, 1f);    // #f5ce5e
        private static readonly Color TextPrimary = new Color(0.93f, 0.95f, 0.98f, 1f);    // #eef2f7
        private static readonly Color TextMuted = new Color(0.58f, 0.65f, 0.74f, 1f);      // #94a6bd
        private static readonly Color TextMint = new Color(0.361f, 0.878f, 0.722f, 1f);    // #5ce0b8

        private static IgsConfig GetEffectiveIgsConfig()
        {
            var baseCfg = ExtensionRegistry.GetIgsConfig();
            if (baseCfg == null)
            {
                return null;
            }
            var cfg = baseCfg.Clone();
            bool pluginToggle = Plugin.IgsTrackByPlayerCore == null || Plugin.IgsTrackByPlayerCore.Value;
            cfg.trackByPlayerCore = cfg.trackByPlayerCore && pluginToggle;
            return cfg;
        }

        private static (List<int> Ids, List<string> Names) GetActiveLineup(Team team)
        {
            var ids = new List<int>();
            var names = new List<string>();
            if (team == null)
            {
                return (ids, names);
            }

            var players = team.GetPlayers(active: true);
            if (players == null)
            {
                return (ids, names);
            }

            foreach (var p in players)
            {
                if (p != null && p.id > 0)
                {
                    ids.Add(p.id);
                    names.Add(!string.IsNullOrEmpty(p.name) ? p.name : $"#{p.id}");
                }
            }

            return (ids, names);
        }

        private static (List<int> Ids, List<string> Names) GetHistoricalWinningLineup(Team winner, int tournamentId)
        {
            if (winner?.trophyHistories != null && tournamentId > 0)
            {
                var trophy = winner.trophyHistories.Find(x => x != null && x.tournamentId == tournamentId);
                if (trophy?.winningPlayerIds != null && trophy.winningPlayerIds.Count > 0)
                {
                    var ids = new List<int>();
                    var names = new List<string>();
                    foreach (int pid in trophy.winningPlayerIds)
                    {
                        if (pid <= 0) continue;
                        ids.Add(pid);
                        var p = DataHandler.FindPlayerById(pid);
                        names.Add(p != null && !string.IsNullOrEmpty(p.name) ? p.name : $"#{pid}");
                    }
                    if (ids.Count > 0)
                    {
                        return (ids, names);
                    }
                }
            }

            return GetActiveLineup(winner);
        }

        private static void BackfillMissingCoreRosters(IgsSaveState igsState)
        {
            if (igsState == null)
            {
                return;
            }

            if (igsState.currentWindowEvents != null)
            {
                foreach (var entry in igsState.currentWindowEvents)
                {
                    if (entry == null || (entry.winnerPlayerIds != null && entry.winnerPlayerIds.Count > 0))
                    {
                        continue;
                    }
                    var team = DataHandler.FindTeamById(entry.winnerTeamId);
                    var (ids, names) = GetHistoricalWinningLineup(team, entry.tournamentId);
                    if (ids.Count > 0)
                    {
                        entry.winnerPlayerIds = ids;
                        entry.winnerPlayerNames = names;
                    }
                }
            }

            if (igsState.completedSeasons != null)
            {
                foreach (var season in igsState.completedSeasons)
                {
                    if (season == null || (season.winningPlayerIds != null && season.winningPlayerIds.Count > 0))
                    {
                        continue;
                    }
                    var team = DataHandler.FindTeamById(season.winnerTeamId);
                    if (team?.trophyHistories == null)
                    {
                        continue;
                    }
                    var trophy = team.trophyHistories
                        .LastOrDefault(x => x != null && x.year == season.completedYear && x.winningPlayerIds != null && x.winningPlayerIds.Count > 0);
                    if (trophy != null)
                    {
                        var ids = new List<int>();
                        var names = new List<string>();
                        foreach (int pid in trophy.winningPlayerIds)
                        {
                            if (pid <= 0) continue;
                            ids.Add(pid);
                            var p = DataHandler.FindPlayerById(pid);
                            names.Add(p != null && !string.IsNullOrEmpty(p.name) ? p.name : $"#{pid}");
                        }
                        if (ids.Count > 0)
                        {
                            season.winningPlayerIds = ids;
                            season.winningPlayerNames = names;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Ensures database rules are loaded for active saves and chronologically backfills any
        /// already-concluded eligible tournaments into igsState (without retroactive cash payout).
        /// </summary>
        private static void EnsureIgsBackfilled(int excludeTournamentId = 0)
        {
            ExtensionRegistry.EnsureDatabaseConfigLoadedForActiveSave();
            var igsCfg = GetEffectiveIgsConfig();
            if (igsCfg == null || !igsCfg.enabled || DataHandler.tournaments?.tournaments == null)
            {
                return;
            }

            ExtensionRegistry.State.igsState ??= new IgsSaveState();
            var igsState = ExtensionRegistry.State.igsState;
            igsState.processedTournamentIds ??= new List<int>();
            BackfillMissingCoreRosters(igsState);

            var candidates = DataHandler.tournaments.tournaments
                .Where(t => t != null && t.outdated && t.id > 0 && t.id != excludeTournamentId && !igsState.processedTournamentIds.Contains(t.id))
                .Where(t =>
                {
                    string tier = ExtensionRegistry.GetIgsEventTierForTournament(t);
                    return !string.IsNullOrEmpty(tier) && !string.Equals(tier, IgsTiers.None, StringComparison.OrdinalIgnoreCase);
                })
                .OrderBy(t =>
                {
                    var d = t.GetStartDatetime();
                    return d != null ? d.year * 10000L + d.month * 100L + d.day : 0L;
                })
                .ThenBy(t => t.id)
                .ToList();

            int backfilled = 0;
            foreach (var t in candidates)
            {
                var winner = t.GetWinner();
                if (winner == null)
                {
                    continue;
                }

                Team runnerUp = null;
                var finalStage = t.GetFinalStageOfTournament()
                    ?? t.GetAllStages()?.OrderByDescending(s => s.stage).FirstOrDefault();
                if (finalStage != null)
                {
                    var p2 = finalStage.GetParticipantAtPosition(2);
                    if (p2 != null && p2.teamId > 0)
                    {
                        runnerUp = DataHandler.FindTeamById(p2.teamId);
                    }
                }

                string tier = ExtensionRegistry.GetIgsEventTierForTournament(t);
                bool isChampionship = string.Equals(tier, IgsTiers.Championship, StringComparison.OrdinalIgnoreCase);
                var start = t.GetStartDatetime();

                var (winnerIds, winnerNames) = GetHistoricalWinningLineup(winner, t.id);
                var (runnerUpIds, _) = GetActiveLineup(runnerUp);

                var outcome = IgsLogic.RecordEligibleTournamentResult(
                    igsState,
                    igsCfg,
                    t.id,
                    t.template,
                    t.name,
                    start?.year ?? 0,
                    start?.month ?? 0,
                    isChampionship,
                    winner.id,
                    winner.name,
                    runnerUp?.id ?? 0,
                    runnerUp?.name ?? "",
                    winnerIds,
                    winnerNames,
                    runnerUpIds);

                if (outcome.Recorded)
                {
                    backfilled++;
                }
            }

            if (backfilled > 0)
            {
                Plugin.Log?.LogInfo($"[IGS] Backfilled {backfilled} concluded eligible tournament(s) into IGS Season {igsState.currentSeason}.");
            }
        }

        /// <summary>
        /// Records completed IGS-eligible tournaments right after GiveAwards, pays out
        /// the $1,000,000 Grand Slam prize and/or $100,000 Giant-Killer spoiler bonus.
        /// </summary>
        [HarmonyPatch(typeof(Tournament), nameof(Tournament.GiveAwards))]
        [HarmonyPostfix]
        public static void GiveAwards_RecordIgs_Postfix(Tournament __instance)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            if (Plugin.EnableIgsSystem != null && !Plugin.EnableIgsSystem.Value)
            {
                return;
            }
            if (__instance == null)
            {
                return;
            }

            try
            {
                EnsureIgsBackfilled(__instance.id);
                var igsCfg = GetEffectiveIgsConfig();
                if (igsCfg == null || !igsCfg.enabled)
                {
                    return;
                }

                string igsTier = ExtensionRegistry.GetIgsEventTierForTournament(__instance);
                if (string.IsNullOrEmpty(igsTier) || string.Equals(igsTier, IgsTiers.None, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                bool isChampionship = string.Equals(igsTier, IgsTiers.Championship, StringComparison.OrdinalIgnoreCase);
                var winner = __instance.GetWinner();
                if (winner == null)
                {
                    return;
                }

                Team runnerUp = null;
                var finalStage = __instance.GetFinalStageOfTournament()
                    ?? __instance.GetAllStages()?.OrderByDescending(s => s.stage).FirstOrDefault();
                if (finalStage != null)
                {
                    var p2 = finalStage.GetParticipantAtPosition(2);
                    if (p2 != null && p2.teamId > 0)
                    {
                        runnerUp = DataHandler.FindTeamById(p2.teamId);
                    }
                }

                ExtensionRegistry.State.igsState ??= new IgsSaveState();
                int year = DataHandler.datetime?.year ?? 0;
                int month = DataHandler.datetime?.month ?? 0;

                var (winnerIds, winnerNames) = GetActiveLineup(winner);
                var (runnerUpIds, _) = GetActiveLineup(runnerUp);

                var outcome = IgsLogic.RecordEligibleTournamentResult(
                    ExtensionRegistry.State.igsState,
                    igsCfg,
                    __instance.id,
                    __instance.template,
                    __instance.name,
                    year,
                    month,
                    isChampionship,
                    winner.id,
                    winner.name,
                    runnerUp?.id ?? 0,
                    runnerUp?.name ?? "",
                    winnerIds,
                    winnerNames,
                    runnerUpIds);

                bool financeUpdated = false;
                bool sendEmails = Plugin.EnableIgsEmails == null || Plugin.EnableIgsEmails.Value;
                int userTeamId = DataHandler.profile?.team ?? -1;

                if (outcome.GrandSlamWon && outcome.GrandSlamPrize > 0)
                {
                    winner.teamFinances?.AddPrizeMoney(outcome.GrandSlamPrize);
                    Plugin.Log?.LogInfo(
                        $"[IGS] SEASON {outcome.CompletedSeasonNumber} CHAMPION: {winner.name} wins " +
                        $"${outcome.GrandSlamPrize:N0} Intel Grand Slam! ({string.Join(", ", outcome.WinningEventNames)})");
                    if (userTeamId > 0 && winner.id == userTeamId)
                    {
                        financeUpdated = true;
                    }
                    if (sendEmails)
                    {
                        var (subject, paragraphs) = IgsLogic.BuildGrandSlamEmailContent(
                            outcome,
                            ExtensionRegistry.State.igsState.currentSeason,
                            userTeamId > 0 && winner.id == userTeamId);
                        SendIgsEmail(subject, paragraphs, __instance, winner.id);
                    }
                }

                if (outcome.SpoilerBonusTriggered && outcome.SpoilerBonusPrize > 0)
                {
                    winner.teamFinances?.AddPrizeMoney(outcome.SpoilerBonusPrize);
                    Plugin.Log?.LogInfo(
                        $"[IGS] GIANT-KILLER SPOILER: {winner.name} stops {outcome.StoppedTeamName} on Match Point " +
                        $"at '{__instance.name}' and wins ${outcome.SpoilerBonusPrize:N0} bonus!");
                    if (userTeamId > 0 && winner.id == userTeamId)
                    {
                        financeUpdated = true;
                    }
                    if (sendEmails)
                    {
                        var (subject, paragraphs) = IgsLogic.BuildSpoilerEmailContent(
                            outcome,
                            __instance.name,
                            userTeamId > 0 && winner.id == userTeamId);
                        SendIgsEmail(subject, paragraphs, __instance, winner.id);
                    }
                }

                if (financeUpdated)
                {
                    var dm = UnityEngine.Object.FindFirstObjectByType<DashboardManager>();
                    if (dm != null)
                    {
                        AccessTools.Method(typeof(DashboardManager), "UpdateTopBarFinance")?.Invoke(dm, null);
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[IGS] Failed recording tournament result for '{__instance.name}': {ex}");
            }
        }

        /// <summary>
        /// Renders a native Intel Grand Slam Race tracker banner directly above TournamentsList
        /// inside the Tournaments Home screen. Runs even on ShowTournamentHome's early-return path.
        /// </summary>
        [HarmonyPatch(typeof(DashboardManager), "ShowTournamentHome")]
        [HarmonyPostfix]
        public static void ShowTournamentHome_UpdateIgsBanner_Postfix(DashboardManager __instance)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            if (Plugin.EnableIgsSystem != null && !Plugin.EnableIgsSystem.Value)
            {
                return;
            }

            try
            {
                var uiRoot = Traverse.Create(__instance).Field("uiTournamentHomeRoot").GetValue<VisualElement>();
                var listView = uiRoot?.Q<ListView>("TournamentsList");
                if (listView?.parent == null)
                {
                    return;
                }

                uiRoot.Q<VisualElement>(IgsBannerName)?.RemoveFromHierarchy();

                EnsureIgsBackfilled();

                var igsCfg = GetEffectiveIgsConfig();
                var igsState = ExtensionRegistry.State?.igsState ?? new IgsSaveState();
                bool hasRulesOrHistory = (igsCfg?.eventRules?.Count ?? 0) > 0
                    || (igsState.currentWindowEvents?.Count ?? 0) > 0
                    || (igsState.completedSeasons?.Count ?? 0) > 0;

                if (igsCfg == null || !igsCfg.enabled || !hasRulesOrHistory)
                {
                    return;
                }

                var banner = new VisualElement { name = IgsBannerName };
                banner.style.flexDirection = FlexDirection.Column;
                banner.style.flexShrink = 0;
                banner.style.flexGrow = 0;
                banner.style.width = Length.Percent(100);
                banner.style.minHeight = 62;
                banner.style.backgroundColor = BgCard;
                banner.style.borderLeftWidth = 3;
                banner.style.borderLeftColor = BorderGold;
                banner.style.borderTopLeftRadius = 5;
                banner.style.borderTopRightRadius = 5;
                banner.style.borderBottomLeftRadius = 5;
                banner.style.borderBottomRightRadius = 5;
                banner.style.paddingTop = 10;
                banner.style.paddingBottom = 10;
                banner.style.paddingLeft = 14;
                banner.style.paddingRight = 14;
                banner.style.marginTop = 4;
                banner.style.marginBottom = 10;

                // Top row: Title, rule summary, optional History toggle
                var topRow = new VisualElement();
                topRow.style.flexDirection = FlexDirection.Row;
                topRow.style.justifyContent = Justify.SpaceBetween;
                topRow.style.alignItems = Align.Center;
                topRow.style.flexShrink = 0;
                topRow.style.minHeight = 20;
                topRow.style.marginBottom = 6;

                var title = new UiLabel($"INTEL GRAND SLAM  •  SEASON {Math.Max(1, igsState.currentSeason)}");
                title.style.fontSize = 12;
                title.style.unityFontStyleAndWeight = FontStyle.Bold;
                title.style.color = TextGold;
                topRow.Add(title);

                var rightTop = new VisualElement();
                rightTop.style.flexDirection = FlexDirection.Row;
                rightTop.style.alignItems = Align.Center;

                string prizeStr = FormatCompactMoney(igsCfg.grandSlamPrize);
                string spoilerStr = FormatCompactMoney(igsCfg.spoilerBonus);
                string coreNote = igsCfg.trackByPlayerCore ? $"  •  {igsCfg.minCoreSize}/5 core" : "";
                var rulesLbl = new UiLabel(
                    $"{igsCfg.winsRequired} wins in {igsCfg.windowSize} events  •  min {igsCfg.minChampionshipWins} ★ Championship{coreNote}  •  {prizeStr} / {spoilerStr} spoiler");
                rulesLbl.style.fontSize = 11;
                rulesLbl.style.color = TextMuted;
                rightTop.Add(rulesLbl);

                bool hasHistory = (igsState.completedSeasons?.Count ?? 0) > 0 || (igsState.spoilerBonuses?.Count ?? 0) > 0;
                VisualElement historyDrawer = null;
                if (hasHistory)
                {
                    var histBtn = new VisualElement();
                    histBtn.AddToClassList("hover-effect");
                    histBtn.AddToClassList("standard-click");
                    histBtn.style.backgroundColor = BgPill;
                    histBtn.style.borderTopLeftRadius = 3;
                    histBtn.style.borderTopRightRadius = 3;
                    histBtn.style.borderBottomLeftRadius = 3;
                    histBtn.style.borderBottomRightRadius = 3;
                    histBtn.style.paddingLeft = 8;
                    histBtn.style.paddingRight = 8;
                    histBtn.style.paddingTop = 2;
                    histBtn.style.paddingBottom = 2;
                    histBtn.style.marginLeft = 10;

                    var histLbl = new UiLabel("History");
                    histLbl.style.fontSize = 10;
                    histLbl.style.color = TextPrimary;
                    histLbl.pickingMode = PickingMode.Ignore;
                    histBtn.Add(histLbl);

                    histBtn.RegisterCallback<MouseUpEvent>(_ =>
                    {
                        if (historyDrawer != null)
                        {
                            historyDrawer.style.display = historyDrawer.style.display == DisplayStyle.None
                                ? DisplayStyle.Flex
                                : DisplayStyle.None;
                        }
                    });
                    rightTop.Add(histBtn);
                }

                topRow.Add(rightTop);
                banner.Add(topRow);

                // Contenders row
                var currentTeamRosters = new Dictionary<int, List<int>>();
                var currentTeamNames = new Dictionary<int, string>();
                if (igsCfg.trackByPlayerCore && DataHandler.teams?.teams != null)
                {
                    foreach (var tm in DataHandler.teams.teams)
                    {
                        if (tm == null || tm.id <= 0) continue;
                        var (ids, _) = GetActiveLineup(tm);
                        if (ids.Count > 0)
                        {
                            currentTeamRosters[tm.id] = ids;
                            currentTeamNames[tm.id] = tm.name ?? $"Team #{tm.id}";
                        }
                    }
                }
                var standings = IgsLogic.GetActiveStandings(igsState, igsCfg, currentTeamRosters, currentTeamNames);
                if (standings.Count == 0)
                {
                    var empty = new UiLabel(
                        $"Season {Math.Max(1, igsState.currentSeason)} open — win {igsCfg.winsRequired} eligible events (incl. {igsCfg.minChampionshipWins} Championship) within {igsCfg.windowSize} events.");
                    empty.style.fontSize = 11;
                    empty.style.color = TextMuted;
                    empty.style.flexShrink = 0;
                    empty.style.minHeight = 20;
                    banner.Add(empty);
                }
                else
                {
                    var pillsRow = new VisualElement();
                    pillsRow.style.flexDirection = FlexDirection.Row;
                    pillsRow.style.flexWrap = Wrap.Wrap;
                    pillsRow.style.alignItems = Align.Center;
                    pillsRow.style.flexShrink = 0;
                    pillsRow.style.minHeight = 24;

                    foreach (var st in standings.Take(8))
                    {
                        var pill = new VisualElement();
                        pill.style.flexDirection = FlexDirection.Row;
                        pill.style.alignItems = Align.Center;
                        pill.style.backgroundColor = st.IsOnMatchPoint ? BgPillGold : BgPill;
                        pill.style.borderTopLeftRadius = 4;
                        pill.style.borderTopRightRadius = 4;
                        pill.style.borderBottomLeftRadius = 4;
                        pill.style.borderBottomRightRadius = 4;
                        pill.style.paddingLeft = 8;
                        pill.style.paddingRight = 8;
                        pill.style.paddingTop = 4;
                        pill.style.paddingBottom = 4;
                        pill.style.marginRight = 8;
                        pill.style.marginBottom = 4;
                        if (st.IsOnMatchPoint)
                        {
                            pill.style.borderTopWidth = 1;
                            pill.style.borderBottomWidth = 1;
                            pill.style.borderLeftWidth = 1;
                            pill.style.borderRightWidth = 1;
                            pill.style.borderTopColor = BorderGold;
                            pill.style.borderBottomColor = BorderGold;
                            pill.style.borderLeftColor = BorderGold;
                            pill.style.borderRightColor = BorderGold;
                        }

                        string star = st.ChampionshipWins > 0 ? "★ " : "";
                        var nameLbl = new UiLabel($"{star}{st.TeamName}  {st.ActiveWins}/{igsCfg.winsRequired}");
                        nameLbl.style.fontSize = 11;
                        nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                        nameLbl.style.color = st.IsOnMatchPoint ? TextGold : TextPrimary;
                        pill.Add(nameLbl);

                        var remLbl = new UiLabel($"  ({st.RemainingChances} left)");
                        remLbl.style.fontSize = 10;
                        remLbl.style.color = TextMuted;
                        pill.Add(remLbl);

                        if (st.IsOnMatchPoint)
                        {
                            var mpLbl = new UiLabel("  MATCH POINT");
                            mpLbl.style.fontSize = 10;
                            mpLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                            mpLbl.style.color = TextGold;
                            pill.Add(mpLbl);
                        }

                        pillsRow.Add(pill);
                    }

                    banner.Add(pillsRow);
                }

                // Collapsible History drawer
                if (hasHistory)
                {
                    historyDrawer = new VisualElement();
                    historyDrawer.style.display = DisplayStyle.None;
                    historyDrawer.style.flexShrink = 0;
                    historyDrawer.style.marginTop = 6;
                    historyDrawer.style.paddingTop = 6;
                    historyDrawer.style.borderTopWidth = 1;
                    historyDrawer.style.borderTopColor = new Color(0.157f, 0.200f, 0.259f, 1f);

                    foreach (var s in (igsState.completedSeasons ?? new List<IgsSeasonRecord>()).OrderByDescending(x => x.seasonNumber))
                    {
                        string coreSuffix = (s.winningPlayerNames != null && s.winningPlayerNames.Count > 0)
                            ? $"  [{string.Join(", ", s.winningPlayerNames)}]"
                            : "";
                        var lbl = new UiLabel(
                            $"★ Season {s.seasonNumber}: {s.winnerTeamName} ({s.completedYear}) — ${s.prizeAwarded.ToString("N0", CultureInfo.InvariantCulture)}{coreSuffix}");
                        lbl.style.fontSize = 11;
                        lbl.style.color = TextGold;
                        lbl.style.marginBottom = 2;
                        historyDrawer.Add(lbl);
                    }

                    foreach (var sp in (igsState.spoilerBonuses ?? new List<IgsSpoilerRecord>()).OrderByDescending(x => x.year).ThenByDescending(x => x.month).Take(6))
                    {
                        var lbl = new UiLabel(
                            $"Spoiler (S{sp.seasonNumber}): {sp.spoilerTeamName} stopped {sp.stoppedTeamName} at {sp.tournamentName} ({sp.year}) — ${sp.bonusAwarded.ToString("N0", CultureInfo.InvariantCulture)}");
                        lbl.style.fontSize = 11;
                        lbl.style.color = TextMint;
                        lbl.style.marginBottom = 2;
                        historyDrawer.Add(lbl);
                    }

                    banner.Add(historyDrawer);
                }

                listView.style.flexGrow = 1;
                listView.style.flexShrink = 1;
                listView.style.minHeight = 200;

                // Place banner at top of the table container (above column headers)
                listView.parent.Insert(0, banner);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[IGS] Failed updating Tournaments Home banner: {ex}");
            }
        }

        [HarmonyPatch(typeof(Email), nameof(Email.GetTopicString))]
        [HarmonyPrefix]
        public static bool Email_GetTopicString_Raw_Prefix(Email __instance, ref string __result)
        {
            if (__instance?.topicKey != null && __instance.topicKey.StartsWith(RawEmailPrefix, StringComparison.Ordinal))
            {
                __result = __instance.topicKey.Substring(RawEmailPrefix.Length);
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(EmailText), nameof(EmailText.GetText))]
        [HarmonyPrefix]
        public static bool EmailText_GetText_Raw_Prefix(EmailText __instance, ref string __result)
        {
            if (__instance?.textKey != null && __instance.textKey.StartsWith(RawEmailPrefix, StringComparison.Ordinal))
            {
                __result = __instance.textKey.Substring(RawEmailPrefix.Length);
                return false;
            }
            return true;
        }

        private static void SendIgsEmail(string subject, List<string> paragraphs, Tournament tournament, int teamId)
        {
            try
            {
                if (DataHandler.emails?.emails == null || DataHandler.datetime == null)
                {
                    return;
                }

                var email = new Email
                {
                    id = DataHandler.FindIdForEmail(),
                    isNew = true,
                    read = false,
                    mustRespond = false,
                    type = EmailFunctions.EmailType.welcome,
                    category = EmailFunctions.EmailCategory.tournament,
                    senderLogoType = Email.LogoType.tournament,
                    senderName = "Intel Grand Slam",
                    senderAddress = "Intel Grand Slam",
                    senderDomainNumber = tournament?.id ?? 0,
                    tournamentId = tournament?.id ?? 0,
                    tournamentTemplate = tournament?.template ?? 0,
                    teamId = teamId,
                    datetime = DataHandler.datetime.Clone(),
                    topicKey = RawEmailPrefix + (subject ?? "Intel Grand Slam Update"),
                    emailTexts = new List<EmailText>()
                };

                if (paragraphs != null)
                {
                    for (int i = 0; i < paragraphs.Count; i++)
                    {
                        email.emailTexts.Add(new EmailText
                        {
                            textKey = RawEmailPrefix + paragraphs[i],
                            margins = true,
                            sorting = i + 1
                        });
                    }
                }

                DataHandler.emails.emails.Add(email);

                var dm = UnityEngine.Object.FindFirstObjectByType<DashboardManager>();
                if (dm != null)
                {
                    (AccessTools.Method(typeof(DashboardManager), "UpdateInboxCounter")
                     ?? AccessTools.Method(typeof(DashboardManager), "UpdateTopBarEmails"))
                        ?.Invoke(dm, null);
                }

                Plugin.Log?.LogInfo($"[IGS] Sent inbox email: '{subject}'.");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[IGS] Failed sending IGS inbox email: {ex}");
            }
        }

        private static string FormatCompactMoney(int amount)
        {
            if (amount >= 1000000)
            {
                return $"${(amount / 1000000f):0.#}M";
            }
            if (amount >= 1000)
            {
                return $"${(amount / 1000f):0.#}k";
            }
            return $"${amount}";
        }
    }
}
