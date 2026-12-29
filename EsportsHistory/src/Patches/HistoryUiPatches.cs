using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EsportsHistory.Core;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;

namespace EsportsHistory.Patches
{
    [HarmonyPatch]
    public static class HistoryUiPatches
    {
        private const string TopBarBtnName = "esports-history-topbar-btn";
        private const string ModalOverlayName = "esports-history-modal-overlay";
        private const string H2HBannerName = "esports-history-h2h-banner";

        private static readonly FieldInfo UiTopBarRootField = AccessTools.Field(typeof(DashboardManager), "uiTopBarRoot");
        private static readonly FieldInfo UiMatchPrepRootField = AccessTools.Field(typeof(DashboardManager), "uiMatchPrepRoot");
        private static readonly MethodInfo ShowPlayerMethod = AccessTools.Method(typeof(DashboardManager), "ShowPlayer", new[] { typeof(int), typeof(bool) });

        private enum HistoryTab
        {
            HallOfFame,
            AllTimeLeaders,
            Eras,
            RetiredArchive
        }

        private static HistoryTab _activeTab = HistoryTab.HallOfFame;
        private static LeaderboardCategory _activeCategory = LeaderboardCategory.HallOfFame;
        private static string _searchText = "";

        private static VisualElement _overlay;
        private static Label _summaryLabel;
        private static VisualElement _subControlsBar;
        private static ScrollView _bodyScroll;
        private static readonly Dictionary<HistoryTab, Button> _tabButtons = new Dictionary<HistoryTab, Button>();
        private static DashboardManager _activeDashboard;

        private static List<PlayerHistoryEntry> _cachedPlayers = new List<PlayerHistoryEntry>();
        private static List<EraRecord> _cachedEras = new List<EraRecord>();

        [HarmonyPatch(typeof(DashboardManager), "Start")]
        [HarmonyPostfix]
        public static void DashboardStart_Postfix(DashboardManager __instance)
        {
            try
            {
                if (Plugin.EnableMod != null && !Plugin.EnableMod.Value) return;
                if (Plugin.ShowTopBarHistoryButton != null && !Plugin.ShowTopBarHistoryButton.Value) return;

                _activeDashboard = __instance;
                var topBar = UiTopBarRootField?.GetValue(__instance) as VisualElement;
                if (topBar == null) return;

                if (topBar.Q<VisualElement>(TopBarBtnName) != null) return;

                var newsBtn = topBar.Q<VisualElement>("NewsButton");
                var host = newsBtn?.parent ?? topBar;

                var btn = new Button(() => ToggleModal(__instance))
                {
                    name = TopBarBtnName,
                    text = "History"
                };
                btn.style.marginLeft = 6;
                btn.style.marginRight = 4;
                btn.style.paddingLeft = 10;
                btn.style.paddingRight = 10;
                btn.style.paddingTop = 4;
                btn.style.paddingBottom = 4;
                btn.style.fontSize = 12;
                btn.style.unityFontStyleAndWeight = FontStyle.Bold;
                btn.style.color = new Color(0.95f, 0.85f, 0.45f, 1f);
                btn.style.backgroundColor = new Color(0.14f, 0.18f, 0.25f, 0.95f);
                btn.style.borderTopWidth = 1;
                btn.style.borderBottomWidth = 1;
                btn.style.borderLeftWidth = 1;
                btn.style.borderRightWidth = 1;
                SetBorderColor(btn, new Color(0.75f, 0.60f, 0.22f, 0.85f));
                SetBorderRadius(btn, 4);
                btn.tooltip = "Open Esports History, Hall of Fame, All-Time Leaderboards & Eras";

                if (newsBtn != null && newsBtn.parent != null)
                {
                    int idx = newsBtn.parent.IndexOf(newsBtn);
                    host.Insert(Math.Min(idx + 1, host.childCount), btn);
                }
                else
                {
                    host.Add(btn);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"EsportsHistory DashboardStart_Postfix error: {ex}");
            }
        }

        [HarmonyPatch(typeof(DashboardManager), "ShowMatchPrep")]
        [HarmonyPostfix]
        public static void ShowMatchPrep_Postfix(DashboardManager __instance)
        {
            try
            {
                if (Plugin.EnableMod != null && !Plugin.EnableMod.Value) return;
                if (Plugin.ShowMatchPrepH2H != null && !Plugin.ShowMatchPrepH2H.Value) return;

                var root = UiMatchPrepRootField?.GetValue(__instance) as VisualElement;
                if (root == null) return;

                var existing = root.Q<VisualElement>(H2HBannerName);
                existing?.RemoveFromHierarchy();

                Match match = null;
                try
                {
                    if (root.userData is int mid && mid > 0)
                    {
                        match = DataHandler.FindMatchById(mid);
                    }
                    if (match == null && DataHandler.profile != null)
                    {
                        match = DataHandler.FindMatchToPlayByTeam(DataHandler.profile.team, DataHandler.datetime);
                    }
                }
                catch
                {
                    match = null;
                }

                if (match == null) return;

                int myTeamId = DataHandler.profile?.team ?? match.team1Id;
                int oppTeamId = match.team1Id == myTeamId ? match.team2Id : match.team1Id;
                if (myTeamId <= 0 || oppTeamId <= 0) return;

                string myName = DataHandler.FindTeamById(myTeamId)?.name ?? "You";
                string oppName = DataHandler.FindTeamById(oppTeamId)?.name ?? "Opponent";

                var finished = HistorySnapshotBuilder.BuildFinishedMatches();
                var h2h = HistoryLogic.ComputeHeadToHead(myTeamId, oppTeamId, finished);

                var banner = BuildH2HBanner(h2h, myName, oppName);

                var headerAnchor = root.Q<VisualElement>("MatchPrepTournamentName")?.parent?.parent;
                if (headerAnchor != null && headerAnchor.parent != null && headerAnchor.parent != root)
                {
                    var container = headerAnchor.parent;
                    int idx = container.IndexOf(headerAnchor);
                    container.Insert(Math.Min(idx + 1, container.childCount), banner);
                }
                else
                {
                    root.Insert(Math.Min(1, root.childCount), banner);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"EsportsHistory ShowMatchPrep_Postfix error: {ex}");
            }
        }

        private static VisualElement BuildH2HBanner(H2HSummary h2h, string myName, string oppName)
        {
            var banner = new VisualElement { name = H2HBannerName };
            banner.style.flexDirection = FlexDirection.Column;
            banner.style.flexShrink = 0;
            banner.style.marginTop = 6;
            banner.style.marginBottom = 6;
            banner.style.marginLeft = 8;
            banner.style.marginRight = 8;
            banner.style.paddingTop = 6;
            banner.style.paddingBottom = 6;
            banner.style.paddingLeft = 10;
            banner.style.paddingRight = 10;
            banner.style.backgroundColor = new Color(0.08f, 0.11f, 0.16f, 0.94f);
            banner.style.borderTopWidth = 1;
            banner.style.borderBottomWidth = 1;
            banner.style.borderLeftWidth = 3;
            banner.style.borderRightWidth = 1;
            SetBorderColor(banner, new Color(0.24f, 0.34f, 0.48f, 0.9f));
            banner.style.borderLeftColor = new Color(0.95f, 0.78f, 0.30f, 1f);
            SetBorderRadius(banner, 4);

            // Row 1: Series summary + form dots
            var row1 = new VisualElement();
            row1.style.flexDirection = FlexDirection.Row;
            row1.style.alignItems = Align.Center;
            row1.style.flexWrap = Wrap.Wrap;
            row1.style.justifyContent = Justify.SpaceBetween;

            var left = new VisualElement();
            left.style.flexDirection = FlexDirection.Row;
            left.style.alignItems = Align.Center;
            left.style.flexWrap = Wrap.Wrap;

            var badge = MakePill("H2H", new Color(0.95f, 0.78f, 0.30f, 1f), new Color(0.18f, 0.15f, 0.06f, 1f));
            badge.style.marginRight = 8;
            left.Add(badge);

            if (h2h.SeriesPlayed == 0)
            {
                var firstLbl = MakeLabel("First Official Meeting", 11, new Color(0.75f, 0.80f, 0.88f, 1f), true);
                left.Add(firstLbl);
            }
            else
            {
                Color seriesCol = h2h.SeriesWins > h2h.SeriesLosses
                    ? new Color(0.35f, 0.90f, 0.55f, 1f)
                    : (h2h.SeriesWins < h2h.SeriesLosses ? new Color(0.95f, 0.42f, 0.42f, 1f) : new Color(0.90f, 0.85f, 0.55f, 1f));

                left.Add(MakeLabel($"Series {h2h.SeriesWins}-{h2h.SeriesLosses}", 12, seriesCol, true, rightMargin: 10));
                left.Add(MakeLabel($"Maps {h2h.MapsWon}-{h2h.MapsLost}", 11, new Color(0.80f, 0.85f, 0.92f, 1f), false, rightMargin: 10));

                string streakText = h2h.CurrentStreakCount > 0
                    ? $"Streak: W{h2h.CurrentStreakCount}"
                    : (h2h.CurrentStreakCount < 0 ? $"Streak: L{Math.Abs(h2h.CurrentStreakCount)}" : "Streak: Even");
                Color streakCol = h2h.CurrentStreakCount > 0
                    ? new Color(0.35f, 0.90f, 0.55f, 1f)
                    : (h2h.CurrentStreakCount < 0 ? new Color(0.95f, 0.42f, 0.42f, 1f) : new Color(0.75f, 0.80f, 0.88f, 1f));
                left.Add(MakeLabel(streakText, 11, streakCol, true, rightMargin: 10));

                if (!string.IsNullOrWhiteSpace(h2h.LastMeetingLabel))
                {
                    left.Add(MakeLabel($"Last: {h2h.LastMeetingLabel}", 10, new Color(0.65f, 0.72f, 0.82f, 1f), false));
                }
            }

            row1.Add(left);

            // Right: Last 5 form for both teams
            var right = new VisualElement();
            right.style.flexDirection = FlexDirection.Row;
            right.style.alignItems = Align.Center;
            right.style.flexWrap = Wrap.Wrap;

            right.Add(BuildFormGroup($"{ShortTeam(myName)}:", h2h.MyRecentForm));
            var spacer = new VisualElement();
            spacer.style.width = 10;
            right.Add(spacer);
            right.Add(BuildFormGroup($"{ShortTeam(oppName)}:", h2h.OpponentRecentForm));

            row1.Add(right);
            banner.Add(row1);

            // Row 2: Per-map chips
            if (h2h.MapBreakdown != null && h2h.MapBreakdown.Count > 0)
            {
                var row2 = new VisualElement();
                row2.style.flexDirection = FlexDirection.Row;
                row2.style.flexWrap = Wrap.Wrap;
                row2.style.marginTop = 5;
                row2.style.alignItems = Align.Center;

                foreach (var mr in h2h.MapBreakdown.Take(7))
                {
                    Color fg = mr.Wins > mr.Losses
                        ? new Color(0.45f, 0.95f, 0.60f, 1f)
                        : (mr.Wins < mr.Losses ? new Color(0.98f, 0.50f, 0.50f, 1f) : new Color(0.84f, 0.86f, 0.90f, 1f));
                    Color bg = mr.Wins > mr.Losses
                        ? new Color(0.10f, 0.24f, 0.16f, 0.95f)
                        : (mr.Wins < mr.Losses ? new Color(0.28f, 0.12f, 0.14f, 0.95f) : new Color(0.16f, 0.20f, 0.27f, 0.95f));
                    var chip = MakePill($"{mr.MapName} {mr.Wins}-{mr.Losses}", fg, bg);
                    chip.style.marginRight = 5;
                    chip.style.marginBottom = 2;
                    row2.Add(chip);
                }
                banner.Add(row2);
            }

            return banner;
        }

        private static VisualElement BuildFormGroup(string prefix, List<bool> form)
        {
            var group = new VisualElement();
            group.style.flexDirection = FlexDirection.Row;
            group.style.alignItems = Align.Center;
            group.Add(MakeLabel(prefix, 10, new Color(0.72f, 0.78f, 0.86f, 1f), true, rightMargin: 4));

            if (form == null || form.Count == 0)
            {
                group.Add(MakeLabel("—", 10, new Color(0.55f, 0.62f, 0.70f, 1f), false));
                return group;
            }

            foreach (bool won in form)
            {
                var dot = new Label(won ? "W" : "L");
                dot.style.fontSize = 9;
                dot.style.unityFontStyleAndWeight = FontStyle.Bold;
                dot.style.unityTextAlign = TextAnchor.MiddleCenter;
                dot.style.width = 16;
                dot.style.height = 16;
                dot.style.marginRight = 2;
                dot.style.color = Color.white;
                dot.style.backgroundColor = won
                    ? new Color(0.16f, 0.56f, 0.30f, 1f)
                    : new Color(0.65f, 0.20f, 0.22f, 1f);
                SetBorderRadius(dot, 3);
                group.Add(dot);
            }
            return group;
        }

        private static void ToggleModal(DashboardManager dm)
        {
            if (_overlay != null && _overlay.parent != null && _overlay.style.display == DisplayStyle.Flex)
            {
                CloseModal();
                return;
            }
            OpenModal(dm);
        }

        private static void OpenModal(DashboardManager dm)
        {
            _activeDashboard = dm;
            var topBar = UiTopBarRootField?.GetValue(dm) as VisualElement;
            var host = topBar?.panel?.visualTree ?? topBar?.parent ?? topBar;
            if (host == null) return;

            var old = host.Q<VisualElement>(ModalOverlayName);
            old?.RemoveFromHierarchy();

            _overlay = BuildModalShell();
            host.Add(_overlay);
            _overlay.style.display = DisplayStyle.Flex;

            RefreshDataAndRender();
        }

        private static void CloseModal()
        {
            if (_overlay != null)
            {
                _overlay.RemoveFromHierarchy();
                _overlay = null;
            }
            _tabButtons.Clear();
        }

        private static VisualElement BuildModalShell()
        {
            var backdrop = new VisualElement { name = ModalOverlayName };
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0;
            backdrop.style.top = 0;
            backdrop.style.right = 0;
            backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0.03f, 0.05f, 0.08f, 0.84f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.RegisterCallback<MouseUpEvent>(evt =>
            {
                if (evt.target == backdrop) CloseModal();
            });

            var card = new VisualElement();
            card.style.width = Length.Percent(92);
            card.style.maxWidth = 1180;
            card.style.height = Length.Percent(86);
            card.style.flexDirection = FlexDirection.Column;
            card.style.backgroundColor = new Color(0.08f, 0.10f, 0.14f, 0.99f);
            card.style.borderTopWidth = 1;
            card.style.borderBottomWidth = 1;
            card.style.borderLeftWidth = 1;
            card.style.borderRightWidth = 1;
            SetBorderColor(card, new Color(0.22f, 0.29f, 0.40f, 1f));
            SetBorderRadius(card, 8);
            card.style.paddingLeft = 16;
            card.style.paddingRight = 16;
            card.style.paddingTop = 14;
            card.style.paddingBottom = 14;

            // Header row
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.flexShrink = 0;
            header.style.marginBottom = 10;

            var titleWrap = new VisualElement();
            titleWrap.style.flexDirection = FlexDirection.Column;
            titleWrap.Add(MakeLabel("ESPORTS HISTORY & HALL OF FAME", 18, new Color(0.96f, 0.82f, 0.36f, 1f), true));
            _summaryLabel = MakeLabel("Loading history...", 11, new Color(0.66f, 0.74f, 0.84f, 1f), false);
            titleWrap.Add(_summaryLabel);
            header.Add(titleWrap);

            var closeBtn = new Button(CloseModal) { text = "✕ Close" };
            closeBtn.style.paddingLeft = 12;
            closeBtn.style.paddingRight = 12;
            closeBtn.style.paddingTop = 5;
            closeBtn.style.paddingBottom = 5;
            closeBtn.style.fontSize = 12;
            closeBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            closeBtn.style.color = Color.white;
            closeBtn.style.backgroundColor = new Color(0.45f, 0.16f, 0.18f, 1f);
            SetBorderRadius(closeBtn, 4);
            header.Add(closeBtn);
            card.Add(header);

            // Tab bar
            var tabBar = new VisualElement();
            tabBar.style.flexDirection = FlexDirection.Row;
            tabBar.style.flexShrink = 0;
            tabBar.style.marginBottom = 8;
            _tabButtons.Clear();

            AddTabButton(tabBar, HistoryTab.HallOfFame, "Hall of Fame");
            AddTabButton(tabBar, HistoryTab.AllTimeLeaders, "All-Time Leaders");
            AddTabButton(tabBar, HistoryTab.Eras, "Eras & Dynasties");
            AddTabButton(tabBar, HistoryTab.RetiredArchive, "Retired Archive");
            card.Add(tabBar);

            // Sub-controls bar
            _subControlsBar = new VisualElement();
            _subControlsBar.style.flexDirection = FlexDirection.Row;
            _subControlsBar.style.flexWrap = Wrap.Wrap;
            _subControlsBar.style.alignItems = Align.Center;
            _subControlsBar.style.flexShrink = 0;
            _subControlsBar.style.marginBottom = 8;
            card.Add(_subControlsBar);

            // ScrollView body
            _bodyScroll = new ScrollView(ScrollViewMode.Vertical);
            _bodyScroll.style.flexGrow = 1;
            _bodyScroll.style.minHeight = 0;
            _bodyScroll.style.overflow = Overflow.Hidden;
            _bodyScroll.style.backgroundColor = new Color(0.06f, 0.08f, 0.11f, 0.9f);
            _bodyScroll.style.borderTopWidth = 1;
            _bodyScroll.style.borderBottomWidth = 1;
            _bodyScroll.style.borderLeftWidth = 1;
            _bodyScroll.style.borderRightWidth = 1;
            SetBorderColor(_bodyScroll, new Color(0.16f, 0.21f, 0.30f, 1f));
            SetBorderRadius(_bodyScroll, 6);
            _bodyScroll.style.paddingLeft = 8;
            _bodyScroll.style.paddingRight = 8;
            _bodyScroll.style.paddingTop = 6;
            _bodyScroll.style.paddingBottom = 6;
            card.Add(_bodyScroll);

            backdrop.Add(card);
            return backdrop;
        }

        private static void AddTabButton(VisualElement bar, HistoryTab tab, string label)
        {
            var btn = new Button(() =>
            {
                _activeTab = tab;
                UpdateTabStyles();
                RenderCurrentTab();
            })
            { text = label };
            btn.style.marginRight = 6;
            btn.style.paddingLeft = 12;
            btn.style.paddingRight = 12;
            btn.style.paddingTop = 6;
            btn.style.paddingBottom = 6;
            btn.style.fontSize = 12;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            SetBorderRadius(btn, 4);
            _tabButtons[tab] = btn;
            bar.Add(btn);
        }

        private static void UpdateTabStyles()
        {
            foreach (var kv in _tabButtons)
            {
                bool active = kv.Key == _activeTab;
                kv.Value.style.backgroundColor = active
                    ? new Color(0.92f, 0.74f, 0.28f, 1f)
                    : new Color(0.13f, 0.17f, 0.24f, 1f);
                kv.Value.style.color = active
                    ? new Color(0.08f, 0.08f, 0.08f, 1f)
                    : new Color(0.82f, 0.87f, 0.94f, 1f);
            }
        }

        private static void RefreshDataAndRender()
        {
            _cachedPlayers = HistorySnapshotBuilder.BuildAllPlayerEntries();
            var trophies = HistorySnapshotBuilder.BuildTeamTrophies();
            _cachedEras = HistoryLogic.DetectTeamEras(trophies);

            int activeCount = _cachedPlayers.Count(p => !p.IsRetired);
            int retiredCount = _cachedPlayers.Count(p => p.IsRetired);
            if (_summaryLabel != null)
            {
                _summaryLabel.text = $"{activeCount} Active Players  •  {retiredCount} Archived Retired Legends  •  {_cachedEras.Count} Detected Eras / Dynasties";
            }

            UpdateTabStyles();
            RenderCurrentTab();
        }

        private static void RenderCurrentTab()
        {
            if (_bodyScroll == null || _subControlsBar == null) return;
            _subControlsBar.Clear();
            _bodyScroll.Clear();

            switch (_activeTab)
            {
                case HistoryTab.HallOfFame:
                    AddSearchBox("Search player, team, or nation...");
                    RenderPlayerTable(FilterBySearch(HistoryLogic.RankLeaderboard(_cachedPlayers, LeaderboardCategory.HallOfFame, 60)), showTierBadge: true);
                    break;

                case HistoryTab.AllTimeLeaders:
                    AddCategoryButtons();
                    RenderPlayerTable(HistoryLogic.RankLeaderboard(_cachedPlayers, _activeCategory, 60, minTop10Maps: 30), showTierBadge: false);
                    break;

                case HistoryTab.Eras:
                    RenderErasTab();
                    break;

                case HistoryTab.RetiredArchive:
                    AddSearchBox("Search retired legend, team, or nation...");
                    var retired = _cachedPlayers.Where(p => p.IsRetired).ToList();
                    RenderPlayerTable(FilterBySearch(HistoryLogic.RankLeaderboard(retired, LeaderboardCategory.HallOfFame, 200)), showTierBadge: true, emptyText: "No retired players archived yet. Legends are captured automatically when they retire.");
                    break;
            }
        }

        private static void AddSearchBox(string placeholder)
        {
            var lbl = MakeLabel("Search:", 11, new Color(0.75f, 0.82f, 0.90f, 1f), true, rightMargin: 6);
            _subControlsBar.Add(lbl);

            var field = new TextField { value = _searchText };
            field.style.width = 260;
            field.style.fontSize = 12;
            field.tooltip = placeholder;
            field.RegisterValueChangedCallback(evt =>
            {
                _searchText = evt.newValue ?? "";
                _bodyScroll.Clear();
                if (_activeTab == HistoryTab.HallOfFame)
                {
                    RenderPlayerTable(FilterBySearch(HistoryLogic.RankLeaderboard(_cachedPlayers, LeaderboardCategory.HallOfFame, 60)), showTierBadge: true);
                }
                else if (_activeTab == HistoryTab.RetiredArchive)
                {
                    var retired = _cachedPlayers.Where(p => p.IsRetired).ToList();
                    RenderPlayerTable(FilterBySearch(HistoryLogic.RankLeaderboard(retired, LeaderboardCategory.HallOfFame, 200)), showTierBadge: true, emptyText: "No matching retired legends.");
                }
            });
            _subControlsBar.Add(field);
        }

        private static void AddCategoryButtons()
        {
            var cats = new (LeaderboardCategory cat, string label)[]
            {
                (LeaderboardCategory.HallOfFame, "HOF Score"),
                (LeaderboardCategory.Majors, "Majors"),
                (LeaderboardCategory.Mvps, "MVPs"),
                (LeaderboardCategory.Trophies, "Trophies"),
                (LeaderboardCategory.Top10Rating, "Top-10 Rating"),
                (LeaderboardCategory.Top20Count, "Top 20s"),
                (LeaderboardCategory.MapsPlayed, "Maps Played")
            };

            foreach (var (cat, label) in cats)
            {
                bool active = cat == _activeCategory;
                var btn = new Button(() =>
                {
                    _activeCategory = cat;
                    RenderCurrentTab();
                })
                { text = label };
                btn.style.marginRight = 5;
                btn.style.marginBottom = 3;
                btn.style.paddingLeft = 10;
                btn.style.paddingRight = 10;
                btn.style.paddingTop = 4;
                btn.style.paddingBottom = 4;
                btn.style.fontSize = 11;
                btn.style.unityFontStyleAndWeight = FontStyle.Bold;
                btn.style.backgroundColor = active
                    ? new Color(0.22f, 0.56f, 0.85f, 1f)
                    : new Color(0.14f, 0.19f, 0.27f, 1f);
                btn.style.color = Color.white;
                SetBorderRadius(btn, 4);
                _subControlsBar.Add(btn);
            }
        }

        private static List<PlayerHistoryEntry> FilterBySearch(List<PlayerHistoryEntry> list)
        {
            if (string.IsNullOrWhiteSpace(_searchText))
            {
                return list;
            }
            string q = _searchText.Trim();
            return list.Where(e =>
                (e.Name != null && e.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                (e.CurrentOrLastTeamName != null && e.CurrentOrLastTeamName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                (e.NationName != null && e.NationName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                (e.TeamsPlayed != null && e.TeamsPlayed.Any(t => t != null && t.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)))
                .ToList();
        }

        private static void RenderPlayerTable(List<PlayerHistoryEntry> rows, bool showTierBadge, string emptyText = "No qualifying players yet.")
        {
            if (rows == null || rows.Count == 0)
            {
                var empty = MakeLabel(emptyText, 12, new Color(0.65f, 0.72f, 0.80f, 1f), false);
                empty.style.marginTop = 18;
                empty.style.marginLeft = 10;
                _bodyScroll.Add(empty);
                return;
            }

            // Column headers
            var hdr = MakeTableRowContainer(isHeader: true);
            hdr.Add(MakeCell("#", 38, TextAnchor.MiddleCenter, true));
            hdr.Add(MakeCell("PLAYER", 155, TextAnchor.MiddleLeft, true));
            hdr.Add(MakeCell(showTierBadge ? "STATUS / TIER" : "STATUS", 210, TextAnchor.MiddleLeft, true));
            hdr.Add(MakeCell("TEAM(S)", 150, TextAnchor.MiddleLeft, true));
            hdr.Add(MakeCell("MAJ", 48, TextAnchor.MiddleCenter, true));
            hdr.Add(MakeCell("MVP/EVP", 82, TextAnchor.MiddleCenter, true));
            hdr.Add(MakeCell("TROPH", 58, TextAnchor.MiddleCenter, true));
            hdr.Add(MakeCell("TOP 20", 72, TextAnchor.MiddleCenter, true));
            hdr.Add(MakeCell("TOP-10 RTG", 86, TextAnchor.MiddleCenter, true));
            hdr.Add(MakeCell("MAPS", 64, TextAnchor.MiddleCenter, true));
            hdr.Add(MakeCell("HOF PTS", 78, TextAnchor.MiddleRight, true));
            _bodyScroll.Add(hdr);

            for (int i = 0; i < rows.Count; i++)
            {
                var e = rows[i];
                var row = MakeTableRowContainer(isHeader: false, even: i % 2 == 0);

                var rankColor = i == 0 ? new Color(1f, 0.82f, 0.30f, 1f)
                    : i == 1 ? new Color(0.84f, 0.88f, 0.94f, 1f)
                    : i == 2 ? new Color(0.86f, 0.56f, 0.34f, 1f)
                    : new Color(0.68f, 0.75f, 0.84f, 1f);
                row.Add(MakeCell((i + 1).ToString(), 38, TextAnchor.MiddleCenter, true, rankColor));

                var nameLbl = MakeCell(e.Name, 155, TextAnchor.MiddleLeft, true,
                    e.IsRetired ? new Color(0.95f, 0.86f, 0.58f, 1f) : Color.white);
                row.Add(nameLbl);

                // Tier/Status pill container
                var statusWrap = new VisualElement();
                statusWrap.style.width = 210;
                statusWrap.style.flexDirection = FlexDirection.Row;
                statusWrap.style.alignItems = Align.Center;
                statusWrap.style.flexWrap = Wrap.Wrap;
                statusWrap.style.flexShrink = 0;
                if (e.IsRetired)
                {
                    var ret = MakePill(e.RetirementYear > 0 ? $"RET {e.RetirementYear}" : "RETIRED",
                        new Color(0.10f, 0.08f, 0.04f, 1f), new Color(0.92f, 0.74f, 0.28f, 1f));
                    ret.style.marginRight = 4;
                    statusWrap.Add(ret);
                }
                if (e.IsRetired && e.BecameStaff && !string.IsNullOrEmpty(e.StaffRoleLabel))
                {
                    var staffPill = MakePill(e.StaffRoleLabel,
                        new Color(0.06f, 0.12f, 0.16f, 1f), new Color(0.32f, 0.82f, 0.96f, 1f));
                    staffPill.style.marginRight = 4;
                    statusWrap.Add(staffPill);
                }
                if (showTierBadge)
                {
                    var (fg, bg) = GetTierColors(e.HallOfFameTier);
                    statusWrap.Add(MakePill(e.HallOfFameTier, fg, bg));
                }
                else if (!e.IsRetired)
                {
                    statusWrap.Add(MakePill("ACTIVE", new Color(0.55f, 0.92f, 0.68f, 1f), new Color(0.10f, 0.24f, 0.16f, 1f)));
                }
                row.Add(statusWrap);

                string teamStr = !string.IsNullOrWhiteSpace(e.CurrentOrLastTeamName)
                    ? e.CurrentOrLastTeamName
                    : (e.TeamsPlayed != null && e.TeamsPlayed.Count > 0 ? e.TeamsPlayed[0] : "Free Agent");
                if (e.TeamsPlayed != null && e.TeamsPlayed.Count > 1)
                {
                    teamStr += $" (+{e.TeamsPlayed.Count - 1})";
                }
                row.Add(MakeCell(teamStr, 150, TextAnchor.MiddleLeft, false, new Color(0.74f, 0.80f, 0.88f, 1f)));

                row.Add(MakeCell(e.MajorsWon > 0 ? e.MajorsWon.ToString() : "-", 48, TextAnchor.MiddleCenter,
                    e.MajorsWon > 0, e.MajorsWon > 0 ? new Color(0.98f, 0.82f, 0.34f, 1f) : new Color(0.50f, 0.56f, 0.64f, 1f)));

                row.Add(MakeCell($"{e.TotalMvps} / {e.TotalEvps}", 82, TextAnchor.MiddleCenter, e.TotalMvps > 0,
                    e.TotalMvps > 0 ? new Color(0.98f, 0.72f, 0.30f, 1f) : new Color(0.72f, 0.78f, 0.86f, 1f)));

                row.Add(MakeCell(e.TotalTrophies.ToString(), 58, TextAnchor.MiddleCenter, false, new Color(0.84f, 0.88f, 0.94f, 1f)));

                string top20Text = e.Top20Count > 0
                    ? (e.BestTop20Rank > 0 ? $"{e.Top20Count} (#{e.BestTop20Rank})" : e.Top20Count.ToString())
                    : "-";
                row.Add(MakeCell(top20Text, 72, TextAnchor.MiddleCenter, e.Top1Count > 0,
                    e.Top1Count > 0 ? new Color(0.50f, 0.92f, 1f, 1f) : new Color(0.75f, 0.82f, 0.90f, 1f)));

                string rtgText = e.Top10Maps > 0 ? e.Top10Rating.ToString("F2") : "-";
                Color rtgColor = e.Top10Rating >= 1.20f ? new Color(0.35f, 0.95f, 0.55f, 1f)
                    : e.Top10Rating >= 1.10f ? new Color(0.72f, 0.92f, 0.60f, 1f)
                    : new Color(0.78f, 0.83f, 0.90f, 1f);
                row.Add(MakeCell(rtgText, 86, TextAnchor.MiddleCenter, e.Top10Rating >= 1.15f, rtgColor));

                row.Add(MakeCell(e.CareerMaps.ToString(), 64, TextAnchor.MiddleCenter, false, new Color(0.70f, 0.76f, 0.84f, 1f)));
                row.Add(MakeCell(e.HallOfFameScore.ToString("F1"), 78, TextAnchor.MiddleRight, true, new Color(0.96f, 0.82f, 0.36f, 1f)));

                if (!e.IsRetired && e.PlayerId > 0 && _activeDashboard != null && ShowPlayerMethod != null)
                {
                    int pid = e.PlayerId;
                    row.tooltip = $"Click to view {e.Name}'s profile";
                    row.RegisterCallback<MouseUpEvent>(_ =>
                    {
                        try
                        {
                            CloseModal();
                            ShowPlayerMethod.Invoke(_activeDashboard, new object[] { pid, false });
                        }
                        catch (Exception ex)
                        {
                            Plugin.Log?.LogError($"Failed to open player profile {pid}: {ex}");
                        }
                    });
                }

                _bodyScroll.Add(row);
            }
        }

        private static void RenderErasTab()
        {
            if (_cachedEras == null || _cachedEras.Count == 0)
            {
                var empty = MakeLabel("No eras or dynasties detected yet. A team needs 2+ Majors or 3-4+ Big Events within 18 months to qualify.", 12, new Color(0.68f, 0.75f, 0.84f, 1f), false);
                empty.style.marginTop = 18;
                empty.style.marginLeft = 10;
                _bodyScroll.Add(empty);
                return;
            }

            foreach (var era in _cachedEras)
            {
                var card = new VisualElement();
                card.style.flexDirection = FlexDirection.Column;
                card.style.paddingLeft = 14;
                card.style.paddingRight = 14;
                card.style.paddingTop = 10;
                card.style.paddingBottom = 10;
                card.style.marginBottom = 8;
                card.style.backgroundColor = new Color(0.10f, 0.13f, 0.19f, 0.98f);
                card.style.borderTopWidth = 1;
                card.style.borderBottomWidth = 1;
                card.style.borderLeftWidth = 4;
                card.style.borderRightWidth = 1;

                Color accent = era.TierLabel == "DYNASTY" ? new Color(0.96f, 0.78f, 0.28f, 1f)
                    : era.TierLabel == "ERA" ? new Color(0.32f, 0.78f, 0.96f, 1f)
                    : new Color(0.36f, 0.88f, 0.56f, 1f);
                SetBorderColor(card, new Color(0.20f, 0.26f, 0.36f, 1f));
                card.style.borderLeftColor = accent;
                SetBorderRadius(card, 6);

                var topRow = new VisualElement();
                topRow.style.flexDirection = FlexDirection.Row;
                topRow.style.alignItems = Align.Center;
                topRow.style.justifyContent = Justify.SpaceBetween;
                topRow.style.marginBottom = 4;

                var left = new VisualElement();
                left.style.flexDirection = FlexDirection.Row;
                left.style.alignItems = Align.Center;
                var tierPill = MakePill(era.TierLabel, new Color(0.06f, 0.08f, 0.10f, 1f), accent);
                tierPill.style.marginRight = 8;
                left.Add(tierPill);
                left.Add(MakeLabel(era.TeamName, 15, Color.white, true, rightMargin: 10));
                left.Add(MakeLabel($"{era.StartYear}-{era.StartMonth:D2} to {era.EndYear}-{era.EndMonth:D2}", 11, new Color(0.68f, 0.76f, 0.86f, 1f), false));
                topRow.Add(left);

                topRow.Add(MakeLabel($"Era Score: {era.EraScore:F0}", 12, accent, true));
                card.Add(topRow);

                var statsRow = MakeLabel(
                    $"Majors Won: {era.MajorsWon}   •   Big Events Won: {era.BigEventsWon}   •   Total Qualifying Trophies: {era.TotalTrophiesInSpan}",
                    11, new Color(0.84f, 0.88f, 0.94f, 1f), false);
                statsRow.style.marginBottom = 4;
                card.Add(statsRow);

                if (era.CorePlayers != null && era.CorePlayers.Count > 0)
                {
                    card.Add(MakeLabel("Core Roster: " + string.Join(", ", era.CorePlayers), 11, new Color(0.70f, 0.86f, 0.98f, 1f), false));
                }

                if (era.NotableEvents != null && era.NotableEvents.Count > 0)
                {
                    var evLbl = MakeLabel("Key Titles: " + string.Join("  •  ", era.NotableEvents), 10, new Color(0.64f, 0.70f, 0.80f, 1f), false);
                    evLbl.style.marginTop = 2;
                    card.Add(evLbl);
                }

                _bodyScroll.Add(card);
            }
        }

        private static (Color fg, Color bg) GetTierColors(string tier)
        {
            switch (tier)
            {
                case "IMMORTAL": return (new Color(0.10f, 0.08f, 0.02f, 1f), new Color(1.00f, 0.82f, 0.28f, 1f));
                case "HALL OF FAME": return (Color.white, new Color(0.62f, 0.34f, 0.88f, 1f));
                case "LEGEND": return (Color.white, new Color(0.18f, 0.50f, 0.80f, 1f));
                case "NOTABLE PRO": return (new Color(0.78f, 0.94f, 0.82f, 1f), new Color(0.14f, 0.30f, 0.22f, 1f));
                default: return (new Color(0.70f, 0.76f, 0.84f, 1f), new Color(0.16f, 0.20f, 0.27f, 1f));
            }
        }

        private static VisualElement MakeTableRowContainer(bool isHeader, bool even = false)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 6;
            row.style.paddingRight = 6;
            row.style.paddingTop = isHeader ? 6 : 5;
            row.style.paddingBottom = isHeader ? 6 : 5;
            row.style.marginBottom = isHeader ? 4 : 1;
            row.style.backgroundColor = isHeader
                ? new Color(0.13f, 0.17f, 0.24f, 1f)
                : (even ? new Color(0.09f, 0.12f, 0.17f, 0.92f) : new Color(0.07f, 0.10f, 0.14f, 0.92f));
            SetBorderRadius(row, 3);
            return row;
        }

        private static Label MakeCell(string text, float width, TextAnchor align, bool bold, Color? color = null)
        {
            var lbl = new Label(text ?? "");
            lbl.style.width = width;
            lbl.style.flexShrink = 0;
            lbl.style.fontSize = 11;
            lbl.style.unityTextAlign = align;
            lbl.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            lbl.style.color = color ?? new Color(0.84f, 0.88f, 0.94f, 1f);
            lbl.style.overflow = Overflow.Hidden;
            lbl.style.textOverflow = TextOverflow.Ellipsis;
            lbl.style.paddingRight = 4;
            return lbl;
        }

        private static Label MakeLabel(string text, float size, Color color, bool bold, float rightMargin = 0)
        {
            var lbl = new Label(text ?? "");
            lbl.style.fontSize = size;
            lbl.style.color = color;
            lbl.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            if (rightMargin > 0) lbl.style.marginRight = rightMargin;
            return lbl;
        }

        private static Label MakePill(string text, Color fg, Color bg)
        {
            var lbl = new Label(text ?? "");
            lbl.style.fontSize = 9;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = fg;
            lbl.style.backgroundColor = bg;
            lbl.style.paddingLeft = 5;
            lbl.style.paddingRight = 5;
            lbl.style.paddingTop = 2;
            lbl.style.paddingBottom = 2;
            SetBorderRadius(lbl, 3);
            return lbl;
        }

        private static string ShortTeam(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            return name.Length <= 10 ? name : name.Substring(0, 9) + "…";
        }

        private static void SetBorderColor(VisualElement el, Color col)
        {
            el.style.borderTopColor = col;
            el.style.borderBottomColor = col;
            el.style.borderLeftColor = col;
            el.style.borderRightColor = col;
        }

        private static void SetBorderRadius(VisualElement el, float r)
        {
            el.style.borderTopLeftRadius = r;
            el.style.borderTopRightRadius = r;
            el.style.borderBottomLeftRadius = r;
            el.style.borderBottomRightRadius = r;
        }
    }
}
