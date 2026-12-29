using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GodModeObserver.Core;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;
using UiLabel = UnityEngine.UIElements.Label;

namespace GodModeObserver.Patches
{
    [HarmonyPatch]
    public static class GodModeUiPatches
    {
        private const string TopBarBtnName = "godmode-observer-topbar-btn";
        private const string StatusStripName = "godmode-observer-status-strip";
        private const string ModalOverlayName = "godmode-observer-modal-overlay";

        private static readonly FieldInfo UiTopBarRootField = AccessTools.Field(typeof(DashboardManager), "uiTopBarRoot");
        private static readonly MethodInfo UpdateTopBarFinanceMethod = AccessTools.Method(typeof(DashboardManager), "UpdateTopBarFinance", Type.EmptyTypes);
        private static readonly MethodInfo UpdateTournamentsMethod = AccessTools.Method(typeof(DashboardManager), "UpdateTournaments", Type.EmptyTypes);
        private static readonly MethodInfo UpdateWorldRankingButtonMethod = AccessTools.Method(typeof(DashboardManager), "UpdateWorldRankingButton", Type.EmptyTypes);
        private static readonly MethodInfo ShowPlayerMethod = AccessTools.Method(typeof(DashboardManager), "ShowPlayer", new[] { typeof(int), typeof(bool) });

        private static readonly Color BgModal = new Color(0.08f, 0.10f, 0.14f, 0.98f);
        private static readonly Color BgCard = new Color(0.11f, 0.14f, 0.19f, 0.96f);
        private static readonly Color BgBtn = new Color(0.16f, 0.20f, 0.28f, 0.98f);
        private static readonly Color BgAccent = new Color(0.30f, 0.18f, 0.45f, 0.98f);
        private static readonly Color BgGold = new Color(0.42f, 0.31f, 0.09f, 0.98f);
        private static readonly Color BgDanger = new Color(0.48f, 0.13f, 0.16f, 0.98f);
        private static readonly Color BgMint = new Color(0.11f, 0.35f, 0.27f, 0.98f);
        private static readonly Color BorderPurple = new Color(0.76f, 0.56f, 1.0f, 0.9f);
        private static readonly Color BorderGold = new Color(0.90f, 0.72f, 0.29f, 0.9f);
        private static readonly Color TextPrimary = new Color(0.93f, 0.95f, 0.98f, 1f);
        private static readonly Color TextMuted = new Color(0.60f, 0.67f, 0.76f, 1f);
        private static readonly Color TextGold = new Color(0.96f, 0.81f, 0.37f, 1f);
        private static readonly Color TextPurple = new Color(0.90f, 0.78f, 1.0f, 1f);
        private static readonly Color TextMint = new Color(0.40f, 0.90f, 0.72f, 1f);

        private enum GodTab
        {
            ObserverAndSim,
            Broadcast,
            GodVision,
            Commissioner
        }

        private static GodTab _activeTab = GodTab.ObserverAndSim;
        private static string _teamSearch = "";
        private static string _playerSearch = "";
        private static int _selectedCommTeamId;
        private static int _selectedCommPlayerId;
        private static string _commFeedback = "";

        private static DashboardManager _activeDashboard;
        private static VisualElement _overlay;
        private static ScrollView _bodyScroll;
        private static readonly Dictionary<GodTab, Button> _tabButtons = new Dictionary<GodTab, Button>();

        [HarmonyPatch(typeof(DashboardManager), "Start")]
        [HarmonyPostfix]
        public static void DashboardStart_Postfix(DashboardManager __instance)
        {
            try
            {
                if (Plugin.EnableMod != null && !Plugin.EnableMod.Value) return;
                if (Plugin.ShowTopBarButton != null && !Plugin.ShowTopBarButton.Value) return;

                _activeDashboard = __instance;
                var topBar = UiTopBarRootField?.GetValue(__instance) as VisualElement;
                if (topBar == null || topBar.Q<VisualElement>(TopBarBtnName) != null) return;

                var histBtn = topBar.Q<VisualElement>("esports-history-topbar-btn");
                var newsBtn = topBar.Q<VisualElement>("NewsButton");
                var anchor = histBtn ?? newsBtn;
                var host = anchor?.parent ?? topBar;

                var btn = MakeButton("God Mode", () => ToggleModal(__instance), BgAccent, BorderPurple, TextPurple);
                btn.name = TopBarBtnName;
                btn.style.marginLeft = 6;
                btn.style.marginRight = 4;
                btn.tooltip = "Open God Mode, World Observer, Turbo Auto-Sim, GOTV 2D Broadcast & Commissioner Tools";

                if (anchor != null && anchor.parent != null)
                {
                    int idx = anchor.parent.IndexOf(anchor);
                    host.Insert(Math.Min(idx + 1, host.childCount), btn);
                }
                else
                {
                    host.Add(btn);
                }

                RefreshStatusStrip(__instance);

                var tree = topBar.panel?.visualTree;
                if (tree != null)
                {
                    tree.UnregisterCallback<KeyDownEvent>(OnGlobalKeyDown);
                    tree.RegisterCallback<KeyDownEvent>(OnGlobalKeyDown);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[GodMode] Failed adding top bar button: {ex}");
            }
        }

        private static void OnGlobalKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Escape) return;
            if (ObserverRuntimeState.IsTurboSimActive)
            {
                AutoSimAndObserverPatches.StopAndSyncUi(_activeDashboard, "Stopped by user.");
            }
            else if (_overlay != null && _overlay.panel != null)
            {
                CloseModal();
            }
        }

        public static void RefreshStatusStrip(DashboardManager dm)
        {
            if (dm == null) return;
            var topBar = UiTopBarRootField?.GetValue(dm) as VisualElement;
            var root = topBar?.panel?.visualTree ?? topBar?.parent ?? topBar;
            if (root == null) return;

            var old = root.Q<VisualElement>(StatusStripName);
            bool show = ObserverRuntimeState.IsTurboSimActive || !string.IsNullOrEmpty(ObserverRuntimeState.LastPauseBanner);
            if (!show)
            {
                old?.RemoveFromHierarchy();
                return;
            }

            if (old == null)
            {
                old = new VisualElement { name = StatusStripName };
                old.style.position = Position.Absolute;
                old.style.top = 54;
                old.style.left = Length.Percent(50);
                old.style.translate = new Translate(Length.Percent(-50), 0);
                old.style.flexDirection = FlexDirection.Row;
                old.style.alignItems = Align.Center;
                old.style.backgroundColor = new Color(0.11f, 0.08f, 0.17f, 0.96f);
                old.style.paddingLeft = 14;
                old.style.paddingRight = 10;
                old.style.paddingTop = 6;
                old.style.paddingBottom = 6;
                SetBorder(old, 1, BorderPurple, 6);
                root.Add(old);
            }

            old.Clear();

            string dateStr = DataHandler.datetime != null
                ? $"{DataHandler.datetime.year}-{DataHandler.datetime.month:D2}-{DataHandler.datetime.day:D2}"
                : "";

            if (ObserverRuntimeState.IsTurboSimActive)
            {
                var lbl = new UiLabel($"TURBO SIM  •  {dateStr}  →  {ObserverRuntimeState.TargetLabel}");
                lbl.style.fontSize = 12;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.color = TextPurple;
                lbl.style.marginRight = 12;
                old.Add(lbl);

                var stopBtn = MakeButton("STOP (Esc)", () => AutoSimAndObserverPatches.StopAndSyncUi(dm, "Stopped by user."), BgDanger, new Color(0.95f, 0.35f, 0.35f), TextPrimary);
                stopBtn.style.paddingTop = 2;
                stopBtn.style.paddingBottom = 2;
                old.Add(stopBtn);
            }
            else
            {
                var lbl = new UiLabel(ObserverRuntimeState.LastPauseBanner);
                lbl.style.fontSize = 12;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.color = TextGold;
                lbl.style.marginRight = 10;
                old.Add(lbl);

                if (ObserverRuntimeState.PausedMatchId > 0)
                {
                    int mid = ObserverRuntimeState.PausedMatchId;
                    var watchBtn = MakeButton("Watch 2D", () =>
                    {
                        var m = DataHandler.FindMatchById(mid);
                        if (m != null)
                        {
                            CloseModal();
                            SpectatorMatchPatches.LaunchSpectatorMatch(dm, m);
                        }
                    }, BgGold, BorderGold, TextGold);
                    watchBtn.style.marginRight = 6;
                    watchBtn.style.paddingTop = 2;
                    watchBtn.style.paddingBottom = 2;
                    old.Add(watchBtn);
                }

                var dismissBtn = MakeButton("×", () =>
                {
                    ObserverRuntimeState.ClearPauseBanner();
                    RefreshStatusStrip(dm);
                }, BgBtn, TextMuted, TextPrimary);
                dismissBtn.style.paddingLeft = 7;
                dismissBtn.style.paddingRight = 7;
                dismissBtn.style.paddingTop = 1;
                dismissBtn.style.paddingBottom = 1;
                old.Add(dismissBtn);
            }
        }

        private static void ToggleModal(DashboardManager dm)
        {
            _activeDashboard = dm;
            if (_overlay != null && _overlay.panel != null && _overlay.style.display == DisplayStyle.Flex)
            {
                CloseModal();
                return;
            }
            OpenModal(dm);
        }

        private static void OpenModal(DashboardManager dm)
        {
            var topBar = UiTopBarRootField?.GetValue(dm) as VisualElement;
            var host = topBar?.panel?.visualTree ?? topBar?.parent ?? topBar;
            if (host == null) return;

            host.Q<VisualElement>(ModalOverlayName)?.RemoveFromHierarchy();

            _overlay = BuildModalShell();
            host.Add(_overlay);
            _overlay.style.display = DisplayStyle.Flex;

            if (_selectedCommTeamId <= 0 && DataHandler.profile != null && DataHandler.profile.team > 0)
            {
                _selectedCommTeamId = DataHandler.profile.team;
            }
            if (_selectedCommTeamId <= 0 && DataHandler.teams?.teams != null && DataHandler.teams.teams.Count > 0)
            {
                _selectedCommTeamId = DataHandler.teams.teams[0].id;
            }

            RenderActiveTab();
        }

        private static void CloseModal()
        {
            if (_overlay != null)
            {
                _overlay.style.display = DisplayStyle.None;
                _overlay.RemoveFromHierarchy();
                _overlay = null;
            }
        }

        private static VisualElement BuildModalShell()
        {
            var backdrop = new VisualElement { name = ModalOverlayName };
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0;
            backdrop.style.right = 0;
            backdrop.style.top = 0;
            backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0f, 0f, 0f, 0.65f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.RegisterCallback<MouseUpEvent>(evt =>
            {
                if (evt.target == backdrop) CloseModal();
            });

            var modal = new VisualElement();
            modal.style.width = 900;
            modal.style.maxWidth = Length.Percent(92);
            modal.style.height = 640;
            modal.style.maxHeight = Length.Percent(88);
            modal.style.backgroundColor = BgModal;
            modal.style.flexDirection = FlexDirection.Column;
            modal.style.paddingLeft = 18;
            modal.style.paddingRight = 18;
            modal.style.paddingTop = 14;
            modal.style.paddingBottom = 14;
            SetBorder(modal, 1, BorderPurple, 8);

            // Header
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.alignItems = Align.Center;
            header.style.marginBottom = 10;

            var title = new UiLabel("GOD MODE  •  WORLD OBSERVER");
            title.style.fontSize = 18;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = TextPurple;
            header.Add(title);

            var closeBtn = MakeButton("Close", CloseModal, BgBtn, TextMuted, TextPrimary);
            header.Add(closeBtn);
            modal.Add(header);

            // Tabs
            var tabsRow = new VisualElement();
            tabsRow.style.flexDirection = FlexDirection.Row;
            tabsRow.style.marginBottom = 12;
            _tabButtons.Clear();

            AddTabButton(tabsRow, GodTab.ObserverAndSim, "Observer & Sim");
            AddTabButton(tabsRow, GodTab.Broadcast, "GOTV 2D Broadcast");
            AddTabButton(tabsRow, GodTab.GodVision, "God Vision");
            AddTabButton(tabsRow, GodTab.Commissioner, "Commissioner");
            modal.Add(tabsRow);

            // Scroll body
            _bodyScroll = new ScrollView(ScrollViewMode.Vertical);
            _bodyScroll.style.flexGrow = 1;
            _bodyScroll.style.paddingRight = 6;
            modal.Add(_bodyScroll);

            backdrop.Add(modal);
            return backdrop;
        }

        private static void AddTabButton(VisualElement row, GodTab tab, string label)
        {
            var btn = MakeButton(label, () =>
            {
                _activeTab = tab;
                RenderActiveTab();
            }, BgBtn, TextMuted, TextPrimary);
            btn.style.marginRight = 8;
            btn.style.paddingLeft = 14;
            btn.style.paddingRight = 14;
            _tabButtons[tab] = btn;
            row.Add(btn);
        }

        private static void UpdateTabStyles()
        {
            foreach (var kv in _tabButtons)
            {
                bool active = kv.Key == _activeTab;
                kv.Value.style.backgroundColor = active ? BgAccent : BgBtn;
                kv.Value.style.color = active ? TextPurple : TextMuted;
                SetBorderColor(kv.Value, active ? BorderPurple : new Color(0.28f, 0.34f, 0.44f));
            }
        }

        private static void RenderActiveTab()
        {
            if (_bodyScroll == null) return;
            UpdateTabStyles();
            _bodyScroll.Clear();

            switch (_activeTab)
            {
                case GodTab.ObserverAndSim:
                    RenderObserverAndSimTab(_bodyScroll);
                    break;
                case GodTab.Broadcast:
                    RenderBroadcastTab(_bodyScroll);
                    break;
                case GodTab.GodVision:
                    RenderGodVisionTab(_bodyScroll);
                    break;
                case GodTab.Commissioner:
                    RenderCommissionerTab(_bodyScroll);
                    break;
            }
        }

        private static void RenderObserverAndSimTab(VisualElement root)
        {
            bool isObserver = DataHandler.profile == null || DataHandler.profile.team == 0;
            string curTeam = (!isObserver && DataHandler.profileTeam != null)
                ? DataHandler.profileTeam.name
                : "None (World Observer — All Teams AI-Managed)";

            var statusCard = MakeCard();
            statusCard.style.flexDirection = FlexDirection.Row;
            statusCard.style.justifyContent = Justify.SpaceBetween;
            statusCard.style.alignItems = Align.Center;

            var statusInfo = new VisualElement();
            statusInfo.Add(MakeLabel($"Mode: {(isObserver ? "OBSERVER (Teamless)" : "MANAGER")}", 12, FontStyle.Bold, isObserver ? TextMint : TextGold));
            statusInfo.Add(MakeLabel($"Active Team: {curTeam}", 13, FontStyle.Bold, TextPrimary));
            statusCard.Add(statusInfo);

            if (!isObserver)
            {
                var stepDownBtn = MakeButton("Step Down → Observer Mode", () =>
                {
                    AutoSimAndObserverPatches.EnterObserverMode(_activeDashboard);
                    RenderActiveTab();
                }, BgMint, TextMint, TextPrimary);
                statusCard.Add(stepDownBtn);
            }
            root.Add(statusCard);

            // Turbo Auto-Sim
            var simCard = MakeCard();
            simCard.Add(MakeLabel("TURBO AUTO-SIM  (Skips day-slide animations & routine emails)", 12, FontStyle.Bold, TextPurple));

            var simBtns = new VisualElement();
            simBtns.style.flexDirection = FlexDirection.Row;
            simBtns.style.flexWrap = Wrap.Wrap;
            simBtns.style.marginTop = 8;

            AddSimBtn(simBtns, "+1 Day", SimTargetKind.Days, 1);
            AddSimBtn(simBtns, "+1 Week", SimTargetKind.Days, 7);
            AddSimBtn(simBtns, "+1 Month", SimTargetKind.EndOfMonth, 0);
            AddSimBtn(simBtns, "End of Season", SimTargetKind.EndOfSeason, 0);
            AddSimBtn(simBtns, "Next Major", SimTargetKind.NextMajor, 0);
            AddSimBtn(simBtns, "+1 Year", SimTargetKind.NextYear, 0);
            AddSimBtn(simBtns, "Continuous", SimTargetKind.Continuous, 0);

            var stopBtn = MakeButton("STOP", () =>
            {
                AutoSimAndObserverPatches.StopAndSyncUi(_activeDashboard, "Stopped by user.");
                RenderActiveTab();
            }, BgDanger, new Color(0.95f, 0.35f, 0.35f), TextPrimary);
            stopBtn.style.marginRight = 6;
            stopBtn.style.marginBottom = 6;
            simBtns.Add(stopBtn);
            simCard.Add(simBtns);

            // Pause trigger toggles
            var triggersRow = new VisualElement();
            triggersRow.style.flexDirection = FlexDirection.Row;
            triggersRow.style.flexWrap = Wrap.Wrap;
            triggersRow.style.marginTop = 8;
            AddConfigToggle(triggersRow, "Major Finals", Plugin.PauseOnMajorFinal);
            AddConfigToggle(triggersRow, "Big Event Finals (17+)", Plugin.PauseOnBigEventFinal);
            AddConfigToggle(triggersRow, "Followed Team Matches", Plugin.PauseOnFollowedTeamMatch);
            AddConfigToggle(triggersRow, "Top 20 Reveal (Dec 30)", Plugin.PauseOnTop20Reveal);
            simCard.Add(triggersRow);
            root.Add(simCard);

            // Followed Teams
            if (ObserverRuntimeState.FollowedTeamIds.Count > 0)
            {
                var fCard = MakeCard();
                fCard.Add(MakeLabel("FOLLOWED TEAMS", 12, FontStyle.Bold, TextGold));
                foreach (int tid in ObserverRuntimeState.FollowedTeamIds.ToList())
                {
                    var tm = DataHandler.FindTeamById(tid);
                    if (tm == null) continue;
                    var row = new VisualElement();
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.justifyContent = Justify.SpaceBetween;
                    row.style.alignItems = Align.Center;
                    row.style.marginTop = 5;

                    row.Add(MakeLabel($"#{tm.GetWorldRanking()}  {tm.name}  (Rep {tm.reputation})", 12, FontStyle.Bold, TextPrimary));

                    var btns = new VisualElement();
                    btns.style.flexDirection = FlexDirection.Row;
                    var takeBtn = MakeButton("Take Over", () =>
                    {
                        AutoSimAndObserverPatches.TakeOverTeam(_activeDashboard, tm.id);
                        RenderActiveTab();
                    }, BgGold, BorderGold, TextGold);
                    takeBtn.style.marginRight = 6;
                    btns.Add(takeBtn);

                    var unfollowBtn = MakeButton("Unfollow", () =>
                    {
                        ObserverRuntimeState.FollowedTeamIds.Remove(tm.id);
                        RenderActiveTab();
                    }, BgBtn, TextMuted, TextPrimary);
                    btns.Add(unfollowBtn);

                    row.Add(btns);
                    fCard.Add(row);
                }
                root.Add(fCard);
            }

            // Team switcher & follow browser
            var browseCard = MakeCard();
            browseCard.Add(MakeLabel("TAKE OVER OR FOLLOW ANY TEAM", 12, FontStyle.Bold, TextPrimary));

            var searchField = new TextField { value = _teamSearch };
            searchField.style.marginTop = 6;
            searchField.style.marginBottom = 8;
            searchField.RegisterValueChangedCallback(evt =>
            {
                _teamSearch = evt.newValue ?? "";
                RenderActiveTab();
            });
            browseCard.Add(searchField);

            var teams = (DataHandler.teams?.teams ?? new List<Team>())
                .Where(t => t != null && (string.IsNullOrWhiteSpace(_teamSearch) ||
                    (t.name != null && t.name.IndexOf(_teamSearch, StringComparison.OrdinalIgnoreCase) >= 0)))
                .OrderBy(t => t.GetWorldRanking())
                .Take(25)
                .ToList();

            foreach (var tm in teams)
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.alignItems = Align.Center;
                row.style.paddingTop = 3;
                row.style.paddingBottom = 3;

                string hcName = DataHandler.FindStaffByTeamAndRole(tm.id, StaffContract.StaffRole.headCoach)?.name ?? "Vacant";
                row.Add(MakeLabel($"#{tm.GetWorldRanking(),-3}  {tm.name}  •  Coach: {hcName}", 12, FontStyle.Normal, TextPrimary));

                var actions = new VisualElement();
                actions.style.flexDirection = FlexDirection.Row;
                bool isFollowed = ObserverRuntimeState.FollowedTeamIds.Contains(tm.id);
                var followBtn = MakeButton(isFollowed ? "Unfollow" : "Follow", () =>
                {
                    if (isFollowed) ObserverRuntimeState.FollowedTeamIds.Remove(tm.id);
                    else ObserverRuntimeState.FollowedTeamIds.Add(tm.id);
                    RenderActiveTab();
                }, isFollowed ? BgMint : BgBtn, isFollowed ? TextMint : TextMuted, TextPrimary);
                followBtn.style.marginRight = 6;
                actions.Add(followBtn);

                var takeBtn = MakeButton("Take Over", () =>
                {
                    AutoSimAndObserverPatches.TakeOverTeam(_activeDashboard, tm.id);
                    RenderActiveTab();
                }, BgGold, BorderGold, TextGold);
                actions.Add(takeBtn);

                row.Add(actions);
                browseCard.Add(row);
            }
            root.Add(browseCard);
        }

        private static void AddSimBtn(VisualElement parent, string label, SimTargetKind kind, int days)
        {
            var btn = MakeButton(label, () =>
            {
                if (DataHandler.datetime == null) return;
                var (ty, tm, td) = ObserverLogic.ComputeTargetDate(
                    DataHandler.datetime.year, DataHandler.datetime.month, DataHandler.datetime.day, kind, days);
                int dayKey = DataHandler.datetime.year * 10000 + DataHandler.datetime.month * 100 + DataHandler.datetime.day;
                ObserverRuntimeState.StartTurboSim(kind, ty, tm, td, label, 0, dayKey);
                CloseModal();
                RefreshStatusStrip(_activeDashboard);
            }, BgAccent, BorderPurple, TextPurple);
            btn.style.marginRight = 6;
            btn.style.marginBottom = 6;
            parent.Add(btn);
        }

        private static void AddConfigToggle(VisualElement parent, string label, BepInEx.Configuration.ConfigEntry<bool> entry)
        {
            if (entry == null) return;
            var toggle = new Toggle(label) { value = entry.Value };
            toggle.style.color = TextPrimary;
            toggle.style.marginRight = 16;
            toggle.style.marginBottom = 4;
            toggle.RegisterValueChangedCallback(evt => entry.Value = evt.newValue);
            parent.Add(toggle);
        }

        private static void RenderBroadcastTab(VisualElement root)
        {
            var todayCard = MakeCard();
            todayCard.Add(MakeLabel("TODAY'S UNPLAYED MATCHES  (Launch Live 2D GOTV)", 12, FontStyle.Bold, TextGold));

            var todayMatches = DataHandler.datetime != null
                ? (DataHandler.FindMatchesByDate(DataHandler.datetime, includeHour: false) ?? new List<Match>())
                    .Where(m => m != null && !m.IsFinished() && m.team1Id > 0 && m.team2Id > 0)
                    .Take(20)
                    .ToList()
                : new List<Match>();

            if (todayMatches.Count == 0)
            {
                todayCard.Add(MakeLabel("No unplayed matches scheduled today. Use 'Sim To Match' below or Turbo Sim!", 11, FontStyle.Italic, TextMuted));
            }
            else
            {
                foreach (var m in todayMatches)
                {
                    todayCard.Add(BuildMatchRow(m, isToday: true));
                }
            }
            root.Add(todayCard);

            // Upcoming big / followed matches
            var upCard = MakeCard();
            upCard.Add(MakeLabel("UPCOMING FEATURED MATCHES  (Majors, Rep ≥ 17, or Followed Teams)", 12, FontStyle.Bold, TextPurple));

            var upcoming = new List<Match>();
            if (DataHandler.datetime != null && DataHandler.matches?.matches != null)
            {
                foreach (var m in DataHandler.matches.matches)
                {
                    if (m == null || m.IsFinished() || m.team1Id <= 0 || m.team2Id <= 0 || m.datetime == null) continue;
                    if (m.datetime.IsDatetimeLesserThanOrEqualTo(DataHandler.datetime)) continue;
                    int daysOut = m.datetime.FindDaysBetween(DataHandler.datetime);
                    if (daysOut > 45 || daysOut < 0) continue;

                    var tour = m.GetTournamentStage()?.GetParentTournament();
                    bool isFeatured = (tour != null && (tour.template == 9 || tour.reputation >= 17))
                        || ObserverRuntimeState.FollowedTeamIds.Contains(m.team1Id)
                        || ObserverRuntimeState.FollowedTeamIds.Contains(m.team2Id);
                    if (isFeatured)
                    {
                        upcoming.Add(m);
                    }
                }
                upcoming = upcoming
                    .OrderBy(m => m.datetime.year * 10000 + m.datetime.month * 100 + m.datetime.day)
                    .Take(25)
                    .ToList();
            }

            if (upcoming.Count == 0)
            {
                upCard.Add(MakeLabel("No featured matches found in the next 45 days.", 11, FontStyle.Italic, TextMuted));
            }
            else
            {
                foreach (var m in upcoming)
                {
                    upCard.Add(BuildMatchRow(m, isToday: false));
                }
            }
            root.Add(upCard);
        }

        private static VisualElement BuildMatchRow(Match m, bool isToday)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.alignItems = Align.Center;
            row.style.paddingTop = 4;
            row.style.paddingBottom = 4;

            string t1 = DataHandler.FindTeamById(m.team1Id)?.name ?? $"#{m.team1Id}";
            string t2 = DataHandler.FindTeamById(m.team2Id)?.name ?? $"#{m.team2Id}";
            var stage = m.GetTournamentStage();
            var tour = stage?.GetParentTournament();
            string dateStr = m.datetime != null ? $"{m.datetime.month:D2}/{m.datetime.day:D2}" : "";
            string info = $"{dateStr}  •  {t1} vs {t2}  •  {tour?.name ?? ""} ({stage?.GetNameOfRound(m.round) ?? $"R{m.round}"})";

            row.Add(MakeLabel(info, 11, FontStyle.Normal, TextPrimary));

            var btns = new VisualElement();
            btns.style.flexDirection = FlexDirection.Row;
            if (isToday)
            {
                var watchBtn = MakeButton("Watch 2D", () =>
                {
                    CloseModal();
                    SpectatorMatchPatches.LaunchSpectatorMatch(_activeDashboard, m);
                }, BgGold, BorderGold, TextGold);
                watchBtn.style.marginRight = 6;
                btns.Add(watchBtn);

                var simOneBtn = MakeButton("Quick Sim", () =>
                {
                    _activeDashboard.SimulateMatch(m, aiMatch: true);
                    UpdateTournamentsMethod?.Invoke(_activeDashboard, null);
                    UpdateWorldRankingButtonMethod?.Invoke(_activeDashboard, null);
                    RenderActiveTab();
                }, BgBtn, TextMuted, TextPrimary);
                btns.Add(simOneBtn);
            }
            else
            {
                var simToBtn = MakeButton("Sim To Match", () =>
                {
                    int dayKey = DataHandler.datetime != null
                        ? DataHandler.datetime.year * 10000 + DataHandler.datetime.month * 100 + DataHandler.datetime.day
                        : 0;
                    ObserverRuntimeState.StartTurboSim(
                        SimTargetKind.SpecificMatch, 0, 0, 0, $"{t1} vs {t2}", m.id, dayKey);
                    CloseModal();
                    RefreshStatusStrip(_activeDashboard);
                }, BgAccent, BorderPurple, TextPurple);
                btns.Add(simToBtn);
            }
            row.Add(btns);
            return row;
        }

        private static void RenderGodVisionTab(VisualElement root)
        {
            var card = MakeCard();
            card.Add(MakeLabel("GOD VISION  (OMNISCIENT SCOUTING REVEAL)", 13, FontStyle.Bold, TextPurple));
            card.Add(MakeLabel("Overrides Player.GetCurrentKnowledge() to 10 (max), revealing exact skills, Potential (PA), hidden personality, mood, burnout, and position comfort everywhere.", 11, FontStyle.Normal, TextMuted));

            var row = new VisualElement();
            row.style.marginTop = 10;
            AddConfigToggle(row, "Always Reveal All Players (Manual God Vision)", Plugin.RevealAllPlayerKnowledge);
            AddConfigToggle(row, "Auto-Enable While in Observer Mode", Plugin.AutoGodVisionInObserver);
            card.Add(row);

            bool active = Plugin.IsGodVisionActive();
            var stateLbl = MakeLabel($"Current Status: {(active ? "ACTIVE — Full Omniscient Vision" : "OFF — Normal Scouting Fog-of-War")}", 12, FontStyle.Bold, active ? TextMint : TextMuted);
            stateLbl.style.marginTop = 8;
            card.Add(stateLbl);
            root.Add(card);
        }

        private static void RenderCommissionerTab(VisualElement root)
        {
            if (!string.IsNullOrEmpty(_commFeedback))
            {
                var fb = MakeCard();
                fb.Add(MakeLabel(_commFeedback, 12, FontStyle.Bold, TextMint));
                root.Add(fb);
            }

            // Selected Team Controls
            var team = DataHandler.FindTeamById(_selectedCommTeamId);
            var teamCard = MakeCard();
            teamCard.Add(MakeLabel("TEAM SANDBOX  (Finances, Burnout & Morale)", 12, FontStyle.Bold, TextGold));

            if (team != null)
            {
                int bal = team.teamFinances?.currentBalance ?? 0;
                teamCard.Add(MakeLabel($"Selected: #{team.GetWorldRanking()} {team.name}  •  Balance: ${bal:N0}", 13, FontStyle.Bold, TextPrimary));

                var finRow = new VisualElement();
                finRow.style.flexDirection = FlexDirection.Row;
                finRow.style.flexWrap = Wrap.Wrap;
                finRow.style.marginTop = 8;

                AddMoneyBtn(finRow, "+$500k", team, 500000);
                AddMoneyBtn(finRow, "+$2M", team, 2000000);
                AddMoneyBtn(finRow, "+$10M", team, 10000000);
                AddMoneyBtn(finRow, "-$500k", team, -500000);

                var healBtn = MakeButton("Heal Burnout", () =>
                {
                    foreach (var p in team.GetAllPlayers() ?? new List<Player>())
                    {
                        if (p?.burnout == null) continue;
                        p.burnout.burnoutFromPractice = 0f;
                        p.burnout.burnoutFromMatches = 0f;
                    }
                    _commFeedback = $"Healed burnout for {team.name}.";
                    RenderActiveTab();
                }, BgMint, TextMint, TextPrimary);
                healBtn.style.marginRight = 6;
                healBtn.style.marginBottom = 6;
                finRow.Add(healBtn);

                var moodBtn = MakeButton("Reset Bad Mood", () =>
                {
                    foreach (var p in team.GetAllPlayers() ?? new List<Player>())
                    {
                        if (p?.mood == null) continue;
                        if (p.mood.moodFromBurnout < 0f) p.mood.moodFromBurnout = 0f;
                        p.mood.moodsFromTournaments?.RemoveAll(x => x.moodEffect < 0f);
                        if (p.mood.moodsFromMatches != null)
                        {
                            foreach (var mm in p.mood.moodsFromMatches)
                            {
                                if (mm == null) continue;
                                if (mm.moodFromResult < 0f) mm.moodFromResult = 0f;
                                if (mm.moodFromMaps < 0f) mm.moodFromMaps = 0f;
                                if (mm.moodFromPositions < 0f) mm.moodFromPositions = 0f;
                                if (mm.moodFromRoles < 0f) mm.moodFromRoles = 0f;
                            }
                        }
                    }
                    _commFeedback = $"Cleared negative burnout/match mood for {team.name}.";
                    RenderActiveTab();
                }, BgMint, TextMint, TextPrimary);
                moodBtn.style.marginRight = 6;
                moodBtn.style.marginBottom = 6;
                finRow.Add(moodBtn);
                teamCard.Add(finRow);
            }

            var tSearch = new TextField("Select Team") { value = _teamSearch };
            tSearch.style.marginTop = 8;
            tSearch.RegisterValueChangedCallback(evt =>
            {
                _teamSearch = evt.newValue ?? "";
                RenderActiveTab();
            });
            teamCard.Add(tSearch);

            var teamList = (DataHandler.teams?.teams ?? new List<Team>())
                .Where(t => t != null && (string.IsNullOrWhiteSpace(_teamSearch) ||
                    (t.name != null && t.name.IndexOf(_teamSearch, StringComparison.OrdinalIgnoreCase) >= 0)))
                .OrderBy(t => t.GetWorldRanking())
                .Take(8)
                .ToList();
            var teamPicks = new VisualElement();
            teamPicks.style.flexDirection = FlexDirection.Row;
            teamPicks.style.flexWrap = Wrap.Wrap;
            teamPicks.style.marginTop = 6;
            foreach (var tm in teamList)
            {
                bool sel = tm.id == _selectedCommTeamId;
                var b = MakeButton(tm.name, () =>
                {
                    _selectedCommTeamId = tm.id;
                    RenderActiveTab();
                }, sel ? BgAccent : BgBtn, sel ? BorderPurple : TextMuted, TextPrimary);
                b.style.marginRight = 5;
                b.style.marginBottom = 5;
                teamPicks.Add(b);
            }
            teamCard.Add(teamPicks);
            root.Add(teamCard);

            // Player Actions
            var playerCard = MakeCard();
            playerCard.Add(MakeLabel("PLAYER SANDBOX  (Force Release / Move to Selected Team)", 12, FontStyle.Bold, TextPurple));

            var pSearch = new TextField("Search Player") { value = _playerSearch };
            pSearch.style.marginTop = 6;
            pSearch.RegisterValueChangedCallback(evt =>
            {
                _playerSearch = evt.newValue ?? "";
                RenderActiveTab();
            });
            playerCard.Add(pSearch);

            var players = (DataHandler.players?.players ?? new List<Player>())
                .Where(p => p != null && (string.IsNullOrWhiteSpace(_playerSearch)
                    ? p.id == _selectedCommPlayerId
                    : (p.name != null && p.name.IndexOf(_playerSearch, StringComparison.OrdinalIgnoreCase) >= 0)))
                .Take(10)
                .ToList();

            if (players.Count == 0)
            {
                playerCard.Add(MakeLabel("Type a player name to search...", 11, FontStyle.Italic, TextMuted));
            }
            else
            {
                foreach (var p in players)
                {
                    var row = new VisualElement();
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.justifyContent = Justify.SpaceBetween;
                    row.style.alignItems = Align.Center;
                    row.style.paddingTop = 3;
                    row.style.paddingBottom = 3;

                    string pTeam = p.GetTeam()?.name ?? "Free Agent";
                    row.Add(MakeLabel($"{p.name} ({p.age})  •  {pTeam}", 12, FontStyle.Normal, TextPrimary));

                    var btns = new VisualElement();
                    btns.style.flexDirection = FlexDirection.Row;

                    if (team != null && p.GetTeam()?.id != team.id)
                    {
                        var moveBtn = MakeButton($"Move → {team.name}", () =>
                        {
                            _selectedCommPlayerId = p.id;
                            ForceMovePlayer(p, team);
                            RenderActiveTab();
                        }, BgGold, BorderGold, TextGold);
                        moveBtn.style.marginRight = 6;
                        btns.Add(moveBtn);
                    }

                    if (p.GetTeam() != null)
                    {
                        var relBtn = MakeButton("Release FA", () =>
                        {
                            _selectedCommPlayerId = p.id;
                            TransferFunctions.FirePlayer(p.id, severance: false);
                            _commFeedback = $"Released {p.name} to Free Agency.";
                            RenderActiveTab();
                        }, BgDanger, new Color(0.95f, 0.35f, 0.35f), TextPrimary);
                        relBtn.style.marginRight = 6;
                        btns.Add(relBtn);
                    }

                    var openBtn = MakeButton("Profile", () =>
                    {
                        CloseModal();
                        ShowPlayerMethod?.Invoke(_activeDashboard, new object[] { p.id, true });
                    }, BgBtn, TextMuted, TextPrimary);
                    btns.Add(openBtn);

                    row.Add(btns);
                    playerCard.Add(row);
                }
            }
            root.Add(playerCard);
        }

        private static void AddMoneyBtn(VisualElement parent, string label, Team team, int delta)
        {
            var btn = MakeButton(label, () =>
            {
                if (team?.teamFinances == null) return;
                long updated = (long)team.teamFinances.currentBalance + delta;
                team.teamFinances.currentBalance = (int)Math.Max(-2000000000L, Math.Min(2000000000L, updated));
                if (DataHandler.profile != null && team.id == DataHandler.profile.team)
                {
                    UpdateTopBarFinanceMethod?.Invoke(_activeDashboard, null);
                }
                _commFeedback = $"{team.name} balance updated to ${team.teamFinances.currentBalance:N0}.";
                RenderActiveTab();
            }, delta >= 0 ? BgGold : BgDanger, delta >= 0 ? BorderGold : new Color(0.95f, 0.35f, 0.35f), TextPrimary);
            btn.style.marginRight = 6;
            btn.style.marginBottom = 6;
            parent.Add(btn);
        }

        private static void ForceMovePlayer(Player p, Team dest)
        {
            try
            {
                var oldTeam = p.GetTeam();
                if (oldTeam != null)
                {
                    TransferFunctions.FirePlayer(p.id, severance: false);
                }
                var offer = RegenFunctions.CreateContractForPlayer(p, dest);
                var pi = new PersonInterest
                {
                    playerId = p.id,
                    playerContractOffer = offer,
                    bidStatus = PersonInterest.InterestBidStatus.contractOfferAccepted
                };
                TransferFunctions.SignPlayer(p.id, dest.id, pi);
                oldTeam?.UpdatePlayers();
                dest.UpdatePlayers();
                _commFeedback = $"Moved {p.name} to {dest.name}.";
            }
            catch (Exception ex)
            {
                _commFeedback = $"Move failed: {ex.Message}";
                Plugin.Log?.LogError($"[Commissioner] ForceMovePlayer failed: {ex}");
            }
        }

        private static VisualElement MakeCard()
        {
            var card = new VisualElement();
            card.style.backgroundColor = BgCard;
            card.style.paddingLeft = 12;
            card.style.paddingRight = 12;
            card.style.paddingTop = 10;
            card.style.paddingBottom = 10;
            card.style.marginBottom = 10;
            SetBorder(card, 1, new Color(0.22f, 0.27f, 0.36f, 0.9f), 6);
            return card;
        }

        private static UiLabel MakeLabel(string text, int size, FontStyle style, Color color)
        {
            var lbl = new UiLabel(text);
            lbl.style.fontSize = size;
            lbl.style.unityFontStyleAndWeight = style;
            lbl.style.color = color;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            return lbl;
        }

        private static Button MakeButton(string text, Action onClick, Color bg, Color border, Color fg)
        {
            var btn = new Button(onClick) { text = text };
            btn.style.backgroundColor = bg;
            btn.style.color = fg;
            btn.style.fontSize = 11;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.paddingLeft = 10;
            btn.style.paddingRight = 10;
            btn.style.paddingTop = 4;
            btn.style.paddingBottom = 4;
            SetBorder(btn, 1, border, 4);
            return btn;
        }

        private static void SetBorder(VisualElement el, float width, Color color, float radius)
        {
            el.style.borderTopWidth = width;
            el.style.borderBottomWidth = width;
            el.style.borderLeftWidth = width;
            el.style.borderRightWidth = width;
            SetBorderColor(el, color);
            el.style.borderTopLeftRadius = radius;
            el.style.borderTopRightRadius = radius;
            el.style.borderBottomLeftRadius = radius;
            el.style.borderBottomRightRadius = radius;
        }

        private static void SetBorderColor(VisualElement el, Color color)
        {
            el.style.borderTopColor = color;
            el.style.borderBottomColor = color;
            el.style.borderLeftColor = color;
            el.style.borderRightColor = color;
        }
    }
}
