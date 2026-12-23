using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BetterRatingsAndAwards.Core;
using HarmonyLib;
using UnityEngine.UIElements;

namespace BetterRatingsAndAwards.Patches
{
    [HarmonyPatch]
    public static class RatingAndAwardsPatches
    {
        private const int MaxDynamicEvpLabels = 13;

        private static readonly FieldInfo UiTournamentPageRootField =
            AccessTools.Field(typeof(DashboardManager), "uiTournamentPageRoot");

        private static readonly FieldInfo UiDashboardRootField =
            AccessTools.Field(typeof(DashboardManager), "uiDashboardRoot");

        private static readonly MethodInfo ShowPlayerMethod =
            AccessTools.Method(typeof(DashboardManager), "ShowPlayer", new[] { typeof(int), typeof(bool) });

        private static readonly MethodInfo ShowOrganisationMethod =
            AccessTools.Method(typeof(DashboardManager), "ShowOrganisation", new[] { typeof(int) });

        private static readonly Dictionary<int, (int mvp, int evp)> ResolvedDynamicAwardCounts =
            new Dictionary<int, (int, int)>();

        private static int _givingAwardsTournamentId;

        [HarmonyPatch(typeof(Tournament), nameof(Tournament.GiveAwards))]
        [HarmonyPrefix]
        public static void GiveAwards_TrackStart_Prefix(Tournament __instance)
        {
            if (__instance != null)
            {
                _givingAwardsTournamentId = __instance.id;
            }
        }

        [HarmonyPatch(typeof(Tournament), nameof(Tournament.GiveAwards))]
        [HarmonyFinalizer]
        public static Exception GiveAwards_TrackEnd_Finalizer(Exception __exception)
        {
            _givingAwardsTournamentId = 0;
            return __exception;
        }

        /// <summary>
        /// Clears runtime award-count cache on save load and auto-heals any already-concluded
        /// tournament whose EVPs were dropped by the previous GiveAwards re-entrancy bug.
        /// </summary>
        [HarmonyPatch(typeof(DashboardManager), "Start")]
        [HarmonyPostfix]
        public static void DashboardManager_Start_RepairDroppedEvps_Postfix()
        {
            ResolvedDynamicAwardCounts.Clear();
            _givingAwardsTournamentId = 0;

            if ((Plugin.EnableMod != null && !Plugin.EnableMod.Value) ||
                (Plugin.EnableWeightedMvpAndTop20 != null && !Plugin.EnableWeightedMvpAndTop20.Value) ||
                !UseDynamicAwards ||
                DataHandler.tournaments?.tournaments == null)
            {
                return;
            }

            try
            {
                foreach (var t in DataHandler.tournaments.tournaments)
                {
                    if (t == null || !t.outdated || t.mvpId <= 0)
                    {
                        continue;
                    }
                    if (t.evpIds != null && t.evpIds.Count > 0)
                    {
                        continue;
                    }
                    if (t.playersAwarded == null || t.playersAwarded.Count <= 1)
                    {
                        continue;
                    }

                    t.evpIds ??= new List<int>();
                    Datetime startDt = null;
                    Datetime endDt = null;
                    try
                    {
                        startDt = t.GetStartDatetime();
                        endDt = t.GetEndDatetime();
                    }
                    catch
                    {
                        // Fall back to current datetime below if stages are missing
                    }

                    int year = startDt?.year ?? DataHandler.datetime?.year ?? 2026;
                    int month = endDt?.month ?? startDt?.month ?? 1;
                    bool isSpring = t.IsSpring();

                    foreach (int pid in t.playersAwarded)
                    {
                        if (pid <= 0 || pid == t.mvpId || t.evpIds.Contains(pid))
                        {
                            continue;
                        }

                        t.evpIds.Add(pid);
                        var p = DataHandler.FindPlayerById(pid);
                        if (p == null)
                        {
                            continue;
                        }

                        p.playerAwards ??= new List<PlayerAward>();
                        bool alreadyHas = p.playerAwards.Any(a =>
                            a != null &&
                            a.type == PlayerAward.Type.evp &&
                            a.tournamentTemplate == t.template &&
                            a.year == year &&
                            a.IsSpring() == isSpring);

                        if (!alreadyHas)
                        {
                            p.playerAwards.Add(new PlayerAward
                            {
                                type = PlayerAward.Type.evp,
                                tournamentTemplate = t.template,
                                year = year,
                                month = month,
                                teamId = p.GetTeam()?.id ?? 0
                            });
                        }
                    }

                    if (t.evpIds.Count > 0)
                    {
                        Plugin.Log?.LogInfo($"[DynamicAwards] Repaired {t.evpIds.Count} missing EVP(s) on concluded tournament '{t.name}'.");
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[DynamicAwards] Failed repairing dropped EVPs on save load: {ex}");
            }
        }

        /// <summary>
        /// Vanilla DashboardManager.ShowEmail only fills rows 0..7 in email_tournament_awards.
        /// Clone and populate extra rows when a tournament awards more than 8 players (1 MVP + 8..13 EVPs).
        /// </summary>
        [HarmonyPatch(typeof(DashboardManager), "ShowEmail", new[] { typeof(int) })]
        [HarmonyPostfix]
        public static void ShowEmail_ExpandAwardRows_Postfix(DashboardManager __instance, int emailId)
        {
            if ((Plugin.EnableMod != null && !Plugin.EnableMod.Value) ||
                (Plugin.EnableWeightedMvpAndTop20 != null && !Plugin.EnableWeightedMvpAndTop20.Value) ||
                __instance == null)
            {
                return;
            }

            try
            {
                var email = DataHandler.FindEmailById(emailId);
                if (email == null || email.type != EmailFunctions.EmailType.tournamentAwards)
                {
                    return;
                }

                var t = DataHandler.FindTournamentById(email.tournamentId);
                if (t?.playersAwarded == null || t.playersAwarded.Count <= 8)
                {
                    return;
                }

                var dashRoot = UiDashboardRootField?.GetValue(__instance) as VisualElement;
                var body = dashRoot?.Q<VisualElement>("EmailContentBody");
                var rows = body?.Query<VisualElement>(null, "tournament-awards-player-row").ToList();
                if (rows == null || rows.Count == 0 || rows.Count >= t.playersAwarded.Count)
                {
                    return;
                }

                var rowParent = rows[0].parent;
                if (rowParent == null)
                {
                    return;
                }

                var vta = UnityEngine.Resources.Load<VisualTreeAsset>("UxmlPartials/email_tournament_awards");
                if (vta == null)
                {
                    return;
                }

                int mvpCount = t.GetNumberOfAwards(Tournament.Award.mvp);
                int mvpPlusEvp = mvpCount + t.GetNumberOfAwards(Tournament.Award.evp);
                int year = t.GetStartDatetime().year;
                bool isSpring = t.IsSpring();
                DashboardManager mgr = __instance;

                int insertIndex = rowParent.IndexOf(rows[rows.Count - 1]) + 1;

                for (int idx = rows.Count; idx < t.playersAwarded.Count; idx++)
                {
                    int pid = t.playersAwarded[idx];
                    var p = DataHandler.FindPlayerById(pid);
                    if (p == null)
                    {
                        continue;
                    }

                    var clonedTree = vta.CloneTree();
                    var row = clonedTree.Q<VisualElement>(null, "tournament-awards-player-row");
                    if (row == null)
                    {
                        break;
                    }

                    row.RemoveFromHierarchy();
                    row.RemoveFromClassList("hidden");
                    rowParent.Insert(insertIndex++, row);

                    var nameLbl = row.Q<Label>("TournamentAwardsPlayerRowPlayerName");
                    if (nameLbl != null)
                    {
                        nameLbl.text = p.name;
                        nameLbl.userData = p.id;
                        int capturedPid = p.id;
                        nameLbl.RegisterCallback<MouseUpEvent>(_ =>
                        {
                            ShowPlayerMethod?.Invoke(mgr, new object[] { capturedPid, false });
                        });
                    }

                    var flagVe = row.Q<VisualElement>("SquadPlayerRowFlag");
                    if (flagVe != null)
                    {
                        UIFunctions.FillFlag(flagVe, p.nation);
                    }

                    var ageLbl = row.Q<Label>("SquadPlayerRowAge");
                    if (ageLbl != null)
                    {
                        ageLbl.text = p.age.ToString();
                    }

                    var playerTeam = p.GetTeam();
                    var teamContainer = row.Q<VisualElement>("TournamentAwardsPlayerRowTeamContainer");
                    var teamLogo = row.Q<VisualElement>("TournamentAwardsPlayerRowTeamLogo");
                    var teamName = row.Q<Label>("TournamentAwardsPlayerRowTeamName");
                    if (playerTeam == null)
                    {
                        teamLogo?.AddToClassList("hidden");
                        teamName?.AddToClassList("hidden");
                        if (teamContainer != null)
                        {
                            UIFunctions.RemoveHoverClasses(teamContainer);
                            teamContainer.userData = 0;
                        }
                    }
                    else
                    {
                        if (teamLogo != null)
                        {
                            teamLogo.RemoveFromClassList("hidden");
                            playerTeam.FillLogo(teamLogo);
                        }
                        if (teamName != null)
                        {
                            teamName.RemoveFromClassList("hidden");
                            teamName.text = playerTeam.name;
                        }
                        if (teamContainer != null)
                        {
                            int capturedTid = playerTeam.id;
                            teamContainer.userData = capturedTid;
                            teamContainer.RegisterCallback<MouseUpEvent>(_ =>
                            {
                                ShowOrganisationMethod?.Invoke(mgr, new object[] { capturedTid });
                            });
                        }
                    }

                    var kprLbl = row.Q<Label>("TournamentAwardsPlayerRowKpr");
                    if (kprLbl != null) kprLbl.text = p.GetKpr(year, t.template, isSpring).ToString("F1");

                    var dprLbl = row.Q<Label>("TournamentAwardsPlayerRowDpr");
                    if (dprLbl != null) dprLbl.text = p.GetDpr(year, t.template, isSpring).ToString("F1");

                    var adrLbl = row.Q<Label>("TournamentAwardsPlayerRowAdr");
                    if (adrLbl != null) adrLbl.text = p.GetAdr(year, t.template, isSpring).ToString();

                    var orLbl = row.Q<Label>("TournamentAwardsPlayerRowOr");
                    if (orLbl != null) orLbl.text = p.GetOpeningAttemptsRate(year, t.template, isSpring).ToString("F1") + "%";

                    var osLbl = row.Q<Label>("TournamentAwardsPlayerRowOs");
                    if (osLbl != null) osLbl.text = p.GetOpeningSuccessRate(year, t.template, isSpring).ToString("F1") + "%";

                    float avgRating = p.GetAverageRating(year, t.template, isSpring);
                    var ratingLbl = row.Q<Label>("TournamentAwardsPlayerRowRating");
                    if (ratingLbl != null)
                    {
                        ratingLbl.text = avgRating.ToString("F2");
                        UIFunctions.AddColorClasses(ratingLbl, avgRating, UIFunctions.ColorType.text, UIFunctions.ColorScheme.rating);
                    }

                    var awardContainer = row.Q<VisualElement>("TournamentAwardsPlayerRowAwardContainer");
                    var awardLabel = row.Q<Label>("AwardLabel");
                    if (awardContainer != null)
                    {
                        UIFunctions.RemoveAwardClasses(awardContainer);
                        if (idx < mvpCount)
                        {
                            awardContainer.AddToClassList("mvp");
                            if (awardLabel != null) awardLabel.text = DataHandler.GetLocalizedEntry("MVP");
                        }
                        else if (idx < mvpPlusEvp)
                        {
                            awardContainer.AddToClassList("evp");
                            if (awardLabel != null) awardLabel.text = DataHandler.GetLocalizedEntry("EVP_UPPER");
                        }
                        else
                        {
                            awardContainer.AddToClassList("honorableMention");
                            if (awardLabel != null) awardLabel.text = DataHandler.GetLocalizedEntry("MENTION_UPPER");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[DynamicAwards] Failed expanding award email rows: {ex}");
            }
        }

        /// <summary>
        /// Ensures the Tournament Page EVP label container can display up to 13 clickable EVP names
        /// (vanilla UXML only ships 7 labels) and wraps cleanly across lines.
        /// </summary>
        [HarmonyPatch(typeof(DashboardManager), "ShowTournamentPage")]
        [HarmonyPrefix]
        public static void ShowTournamentPage_ExpandEvpLabels_Prefix(DashboardManager __instance)
        {
            if ((Plugin.EnableMod != null && !Plugin.EnableMod.Value) ||
                (Plugin.EnableWeightedMvpAndTop20 != null && !Plugin.EnableWeightedMvpAndTop20.Value) ||
                !UseDynamicAwards ||
                __instance == null)
            {
                return;
            }

            var root = UiTournamentPageRootField?.GetValue(__instance) as VisualElement;
            var evpContainer = root?.Q<VisualElement>("TournamentPageEvpContainer");
            var existing = evpContainer?.Query<Label>(null, "tournament-page-evp-name").ToList();
            if (existing == null || existing.Count == 0 || existing.Count >= MaxDynamicEvpLabels)
            {
                return;
            }

            var template = existing[0];
            var parent = template.parent;
            if (parent == null)
            {
                return;
            }

            parent.style.flexWrap = Wrap.Wrap;
            var templateClasses = template.GetClasses().ToList();
            DashboardManager mgr = __instance;

            while (existing.Count < MaxDynamicEvpLabels)
            {
                var lbl = new Label();
                foreach (var cls in templateClasses)
                {
                    if (!string.IsNullOrEmpty(cls) && !string.Equals(cls, "hidden", StringComparison.Ordinal))
                    {
                        lbl.AddToClassList(cls);
                    }
                }
                lbl.AddToClassList("hidden");
                lbl.RegisterCallback<MouseUpEvent>(_ =>
                {
                    if (lbl.userData is int pid && pid > 0)
                    {
                        ShowPlayerMethod?.Invoke(mgr, new object[] { pid, false });
                    }
                });
                parent.Add(lbl);
                existing.Add(lbl);
            }
        }

        /// <summary>
        /// Prevents large dynamic EVP lists (8-13 players) from expanding the concluded awards block
        /// and crushing the TournamentPageStatus label ("Concluded") into a vertical 1-char column.
        /// </summary>
        [HarmonyPatch(typeof(DashboardManager), "ShowTournamentPage")]
        [HarmonyPostfix]
        public static void ShowTournamentPage_FixHeaderLayout_Postfix(DashboardManager __instance)
        {
            if ((Plugin.EnableMod != null && !Plugin.EnableMod.Value) || __instance == null)
            {
                return;
            }

            var root = UiTournamentPageRootField?.GetValue(__instance) as VisualElement;
            if (root == null)
            {
                return;
            }

            var mainInfo = root.Q<VisualElement>("TournamentPageMainInfo");
            var statusLbl = (mainInfo ?? root).Q<Label>("TournamentPageStatus");
            if (statusLbl != null)
            {
                statusLbl.style.flexShrink = 0;
                bool isSingleWord = !string.IsNullOrEmpty(statusLbl.text) && !statusLbl.text.Trim().Contains(" ");
                statusLbl.style.whiteSpace = isSingleWord ? WhiteSpace.NoWrap : WhiteSpace.Normal;

                var immediateParent = statusLbl.parent;
                if (immediateParent != null && immediateParent != mainInfo)
                {
                    immediateParent.style.minWidth = 96;
                }

                var anc = statusLbl.parent;
                for (int hops = 0; hops < 3 && anc != null && anc != mainInfo; hops++)
                {
                    anc.style.flexShrink = 0;
                    anc = anc.parent;
                }
            }

            var concludedContainer = root.Q<VisualElement>("TournamentPageConcludedContainer");
            if (concludedContainer != null)
            {
                concludedContainer.style.flexShrink = 1;
                concludedContainer.style.maxWidth = 340;
            }

            var evpContainer = root.Q<VisualElement>("TournamentPageEvpContainer");
            if (evpContainer != null)
            {
                evpContainer.style.flexShrink = 1;
                evpContainer.style.maxWidth = 330;
            }

            var evpLabels = evpContainer?.Query<Label>(null, "tournament-page-evp-name").ToList();
            if (evpLabels != null && evpLabels.Count > 0)
            {
                var evpRow = evpLabels[0].parent;
                if (evpRow != null)
                {
                    evpRow.style.flexWrap = Wrap.Wrap;
                    evpRow.style.flexShrink = 1;
                    evpRow.style.maxWidth = 330;
                }

                foreach (var lbl in evpLabels)
                {
                    if (lbl == null) continue;
                    lbl.style.whiteSpace = WhiteSpace.NoWrap;
                    lbl.style.flexShrink = 0;
                }
            }
        }

        private static bool UseDynamicAwards =>
            Plugin.EnableDynamicMvpEvp == null || Plugin.EnableDynamicMvpEvp.Value;

        private static void ComputeFieldAndCalendarContext(
            Tournament t,
            out int teamCount,
            out int top10Count,
            out int top20Count,
            out int annualBigEvents)
        {
            teamCount = 0;
            top10Count = 0;
            top20Count = 0;
            annualBigEvents = 14;

            if (t == null)
            {
                return;
            }

            var allTeams = DataHandler.teams?.teams;
            var attending = t.GetTeamsInTournament();
            teamCount = attending?.Count ?? 0;

            if (allTeams != null && allTeams.Count > 0 && attending != null && attending.Count > 0)
            {
                var rankedIds = allTeams
                    .Where(tm => tm != null)
                    .OrderByDescending(tm => tm.GetTotalRankingPoints().totalPoints)
                    .Take(20)
                    .Select(tm => tm.id)
                    .ToList();

                var top10 = new HashSet<int>(rankedIds.Take(10));
                var top20 = new HashSet<int>(rankedIds);

                foreach (var tm in attending)
                {
                    if (tm == null) continue;
                    if (top10.Contains(tm.id)) top10Count++;
                    if (top20.Contains(tm.id)) top20Count++;
                }
            }

            var allTournaments = DataHandler.tournaments?.tournaments;
            if (allTournaments != null && allTournaments.Count > 0)
            {
                int year = t.GetStartDatetime().year;
                int count = 0;
                foreach (var other in allTournaments)
                {
                    if (other == null) continue;
                    if (other.GetStartDatetime().year != year) continue;
                    string otherTier = ResolveTournamentTier(other, out _, out _);
                    if (string.Equals(otherTier, AwardTiers.Major, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(otherTier, AwardTiers.SuperElite, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(otherTier, AwardTiers.BigEvent, StringComparison.OrdinalIgnoreCase) ||
                        other.reputation >= 13)
                    {
                        count++;
                    }
                }
                if (count > 0)
                {
                    annualBigEvents = count;
                }
            }
        }

        private static string ResolveTournamentTier(Tournament t, out float weight, out AwardRuleConfig rule)
        {
            rule = t != null ? AwardConfigLoader.GetAwardRule(t.template) : null;
            int majorTpl = AwardConfigLoader.GetMajorTemplate();
            bool isMajor = t != null && t.template == majorTpl;
            string tier = RatingAndAwardsLogic.ResolveAwardTier(
                rule,
                t?.template ?? 0,
                t?.reputation ?? 0,
                t?.stickerMoneyHigh ?? 0,
                isMajor);
            weight = RatingAndAwardsLogic.GetTierPrestigeWeight(tier, rule?.weightOverride ?? 0f);
            return tier;
        }

        private static string ResolveTemplateTier(int template, out float weight)
        {
            var rule = AwardConfigLoader.GetAwardRule(template);
            var t = DataHandler.FindTournamentByTemplate(template);
            int majorTpl = AwardConfigLoader.GetMajorTemplate();
            bool isMajor = template == majorTpl;
            string tier = RatingAndAwardsLogic.ResolveAwardTier(
                rule,
                template,
                t?.reputation ?? 0,
                t?.stickerMoneyHigh ?? 0,
                isMajor);
            weight = RatingAndAwardsLogic.GetTierPrestigeWeight(tier, rule?.weightOverride ?? 0f);
            return tier;
        }

        /// <summary>
        /// Replaces vanilla Rating 1.0 with HLTV Rating 2.1-style maths centered at ~1.05.
        /// </summary>
        [HarmonyPatch(typeof(MatchPlayerData), nameof(MatchPlayerData.CalculateAndSetRating))]
        [HarmonyPrefix]
        public static bool CalculateAndSetRating_Prefix(MatchPlayerData __instance)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (Plugin.EnableRating21Maths != null && !Plugin.EnableRating21Maths.Value)
            {
                return true;
            }
            if (__instance == null)
            {
                return true;
            }

            __instance.rating = RatingAndAwardsLogic.ComputeRating21(
                __instance.roundsCompleted,
                __instance.kills,
                __instance.deaths,
                __instance.assists,
                __instance.flashAssists,
                __instance.damage,
                __instance.oneKs,
                __instance.twoKs,
                __instance.threeKs,
                __instance.fourKs,
                __instance.fiveKs,
                __instance.openingKills,
                __instance.openingDeaths);
            return false;
        }

        /// <summary>
        /// Vanilla Match.GetPlayerRating only sums rounds/kills/deaths/multi-kills and omits
        /// damage, assists, flashAssists, openingKills, and openingDeaths when aggregating maps.
        /// Aggregate every field here so "All maps", single-map, and match MVP all compute true Rating 2.1.
        /// </summary>
        [HarmonyPatch(typeof(Match), nameof(Match.GetPlayerRating))]
        [HarmonyPrefix]
        public static bool Match_GetPlayerRating_Prefix(Match __instance, int playerId, ref float __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (Plugin.EnableRating21Maths != null && !Plugin.EnableRating21Maths.Value)
            {
                return true;
            }
            if (__instance?.matchMaps == null)
            {
                return true;
            }

            int rounds = 0, kills = 0, deaths = 0, assists = 0, flashAssists = 0, damage = 0;
            int oneKs = 0, twoKs = 0, threeKs = 0, fourKs = 0, fiveKs = 0;
            int openingKills = 0, openingDeaths = 0;

            foreach (var matchMap in __instance.matchMaps)
            {
                if (matchMap == null || !matchMap.IsFinished(__instance))
                {
                    continue;
                }

                var d = matchMap.GetMatchPlayerData(playerId);
                if (d == null || d.roundsCompleted <= 0)
                {
                    continue;
                }

                rounds += d.roundsCompleted;
                kills += d.kills;
                deaths += d.deaths;
                assists += d.assists;
                flashAssists += d.flashAssists;
                damage += d.damage;
                oneKs += d.oneKs;
                twoKs += d.twoKs;
                threeKs += d.threeKs;
                fourKs += d.fourKs;
                fiveKs += d.fiveKs;
                openingKills += d.openingKills;
                openingDeaths += d.openingDeaths;
            }

            __result = RatingAndAwardsLogic.ComputeRating21(
                rounds, kills, deaths, assists, flashAssists, damage,
                oneKs, twoKs, threeKs, fourKs, fiveKs, openingKills, openingDeaths);
            return false;
        }

        /// <summary>
        /// Dynamic field/calendar/merit-based MVP/EVP counts (with exact persisted sync once awarded),
        /// falling back to fixed prestige-tiered counts when EnableDynamicMvpEvp is disabled.
        /// </summary>
        [HarmonyPatch(typeof(Tournament), nameof(Tournament.GetNumberOfAwards))]
        [HarmonyPrefix]
        public static bool GetNumberOfAwards_Prefix(Tournament __instance, Tournament.Award award, ref int __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (Plugin.EnableWeightedMvpAndTop20 != null && !Plugin.EnableWeightedMvpAndTop20.Value)
            {
                return true;
            }
            if (__instance == null)
            {
                return true;
            }

            if (UseDynamicAwards)
            {
                // 1. Runtime exact count synced between CalculateAndGetAwardsList and GiveAwards.
                // Must run BEFORE persisted check because GiveAwards sets mvpId on iteration 1
                // while evpIds is still empty and re-evaluates GetNumberOfAwards on iteration 2!
                if (ResolvedDynamicAwardCounts.TryGetValue(__instance.id, out var resolved))
                {
                    switch (award)
                    {
                        case Tournament.Award.mvp:
                            __result = resolved.mvp;
                            return false;
                        case Tournament.Award.evp:
                            __result = resolved.evp;
                            return false;
                        default:
                            __result = 0;
                            return false;
                    }
                }

                // 2. Persisted awards (only after GiveAwards finishes) so email header & tournament page match
                bool hasPersistedAwards = __instance.mvpId > 0 || (__instance.evpIds != null && __instance.evpIds.Count > 0);
                if (_givingAwardsTournamentId != __instance.id && hasPersistedAwards)
                {
                    switch (award)
                    {
                        case Tournament.Award.mvp:
                            __result = __instance.mvpId > 0 ? 1 : 0;
                            return false;
                        case Tournament.Award.evp:
                            __result = __instance.evpIds?.Count ?? 0;
                            return false;
                        default:
                            __result = 0;
                            return false;
                    }
                }

                // 3. Pre-completion estimate from dynamic budget
                string dynTier = ResolveTournamentTier(__instance, out _, out var dynRule);
                ComputeFieldAndCalendarContext(__instance, out int teamCount, out int top10, out int top20, out int annualBig);
                var budget = RatingAndAwardsLogic.ComputeDynamicAwardBudget(
                    dynTier,
                    __instance.reputation,
                    teamCount,
                    top10,
                    top20,
                    annualBig,
                    dynRule?.mvpCountOverride ?? -1,
                    dynRule?.evpCountOverride ?? -1);

                switch (award)
                {
                    case Tournament.Award.mvp:
                        __result = budget.MvpCount;
                        return false;
                    case Tournament.Award.evp:
                        __result = budget.TargetEvpCount;
                        return false;
                    default:
                        __result = (budget.MvpCount == 0 && budget.MaxEvpCount > 0) ? 2 : 0;
                        return false;
                }
            }

            var rule = AwardConfigLoader.GetAwardRule(__instance.template);
            bool hasCustomRule = rule != null &&
                ((!string.IsNullOrEmpty(rule.awardTier) && !string.Equals(rule.awardTier, AwardTiers.Auto, StringComparison.OrdinalIgnoreCase))
                 || rule.mvpCountOverride >= 0
                 || rule.evpCountOverride >= 0);

            if (!hasCustomRule)
            {
                return true;
            }

            string tier = ResolveTournamentTier(__instance, out _, out _);
            var (mvpCount, evpCount) = RatingAndAwardsLogic.GetAwardCountsForTier(
                tier,
                rule.mvpCountOverride,
                rule.evpCountOverride);

            switch (award)
            {
                case Tournament.Award.mvp:
                    __result = mvpCount;
                    return false;
                case Tournament.Award.evp:
                    __result = evpCount;
                    return false;
                default:
                    // Keep honorable mentions only for smaller events without MVP
                    __result = (mvpCount == 0 && evpCount == 0) ? 0 : (mvpCount == 0 ? 3 : 0);
                    return false;
            }
        }

        private sealed class PlayerTournamentAgg
        {
            public int PlayerId;
            public int TeamId;
            public int TeamPlacement = 8;
            // Primary: PlayerCareerStat (matches email & profile displayed ratings)
            public float CareerRatingSum;
            public int CareerMatches;
            public float CareerPlayoffRatingSum;
            public int CareerPlayoffMatches;
            public int CareerDamage;
            public int CareerRounds;
            public int CareerOpeningKills;
            public int CareerOpeningDeaths;
            // Map-level: true map counts + round-weighted Grand Final + fallback ratings
            public float MapWeightedRatingSum;
            public int MapRounds;
            public int TotalMaps;
            public float PlayoffWeightedRatingSum;
            public int PlayoffRounds;
            public int PlayoffMaps;
            public float GrandFinalWeightedRatingSum;
            public int GrandFinalRounds;
            public int GrandFinalMaps;
            public int MapDamage;
            public int MapOpeningKills;
            public int MapOpeningDeaths;
        }

        /// <summary>
        /// Replaces vanilla MVP/EVP selection with playoff-weighted, performance-based selection
        /// (zero reputation bias). Primary ratings come from PlayerCareerStat (matching email &amp;
        /// profile UI), combined with round-weighted matchMaps splits for map counts, Grand Final
        /// rating, and fallback when CareerStats are missing.
        /// </summary>
        [HarmonyPatch(typeof(Tournament), nameof(Tournament.CalculateAndGetAwardsList))]
        [HarmonyPrefix]
        public static bool CalculateAndGetAwardsList_Prefix(Tournament __instance, ref List<int> __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (Plugin.EnableWeightedMvpAndTop20 != null && !Plugin.EnableWeightedMvpAndTop20.Value)
            {
                return true;
            }
            if (__instance == null)
            {
                return true;
            }

            try
            {
                bool dynamicMode = UseDynamicAwards;
                DynamicAwardBudget dynamicBudget = null;
                int dynTop10 = 0, dynTop20 = 0, dynAnnualBig = 0;
                int mvpCount = 0, evpCount = 0, hmCount = 0;

                if (dynamicMode)
                {
                    string dynTier = ResolveTournamentTier(__instance, out _, out var dynRule);
                    ComputeFieldAndCalendarContext(__instance, out int dynTeamCount, out dynTop10, out dynTop20, out dynAnnualBig);
                    dynamicBudget = RatingAndAwardsLogic.ComputeDynamicAwardBudget(
                        dynTier,
                        __instance.reputation,
                        dynTeamCount,
                        dynTop10,
                        dynTop20,
                        dynAnnualBig,
                        dynRule?.mvpCountOverride ?? -1,
                        dynRule?.evpCountOverride ?? -1);

                    if (dynamicBudget.MvpCount <= 0 && dynamicBudget.MaxEvpCount <= 0)
                    {
                        ResolvedDynamicAwardCounts[__instance.id] = (0, 0);
                        __result = new List<int>();
                        return false;
                    }
                }
                else
                {
                    mvpCount = __instance.GetNumberOfAwards(Tournament.Award.mvp);
                    evpCount = __instance.GetNumberOfAwards(Tournament.Award.evp);
                    hmCount = __instance.GetNumberOfAwards(Tournament.Award.honorableMention);
                    if (mvpCount + evpCount + hmCount <= 0)
                    {
                        __result = new List<int>();
                        return false;
                    }
                }

                var allStages = __instance.GetAllStages();
                if (allStages == null || allStages.Count == 0)
                {
                    return true;
                }

                var finalStage = __instance.GetFinalStageOfTournament()
                    ?? allStages.OrderByDescending(s => s.stage).FirstOrDefault();
                if (finalStage == null)
                {
                    return true;
                }

                var teams = __instance.GetTeamsInTournament();
                if (teams == null || teams.Count == 0)
                {
                    return true;
                }

                int maxPlacement = dynamicMode ? teams.Count : (teams.Count <= 8 ? teams.Count : 8);
                var placementByTeam = new Dictionary<int, int>();
                var playerToTeam = new Dictionary<int, int>();

                foreach (var team in teams)
                {
                    if (team == null) continue;
                    int pos = __instance.GetFinalTotalPositionOfTeam(team.id);
                    if (pos <= 0 || pos > maxPlacement) continue;
                    placementByTeam[team.id] = pos;

                    var roster = team.GetAllPlayers();
                    if (roster != null)
                    {
                        foreach (var p in roster)
                        {
                            if (p != null) playerToTeam[p.id] = team.id;
                        }
                    }
                }

                if (placementByTeam.Count == 0)
                {
                    return true;
                }

                var aggs = new Dictionary<int, PlayerTournamentAgg>();

                // 1. Primary source: PlayerCareerStat (series-level ratings matching email & profile UI)
                foreach (var stage in allStages)
                {
                    var stats = DataHandler.GetCareerStatsByTournamentStage(stage.id);
                    if (stats == null) continue;
                    bool isPlayoff = stage.id == finalStage.id;

                    foreach (var cs in stats)
                    {
                        if (cs == null || !placementByTeam.TryGetValue(cs.teamId, out int placement)) continue;
                        int mc = cs.matchesWon + cs.matchesLost;
                        if (mc <= 0) continue;

                        if (!aggs.TryGetValue(cs.playerId, out var agg))
                        {
                            agg = new PlayerTournamentAgg
                            {
                                PlayerId = cs.playerId,
                                TeamId = cs.teamId,
                                TeamPlacement = placement
                            };
                            aggs[cs.playerId] = agg;
                        }

                        agg.CareerRatingSum += cs.accumulativeRating;
                        agg.CareerMatches += mc;
                        agg.CareerDamage += cs.accumulatedDamage;
                        agg.CareerRounds += cs.roundsPlayed;
                        agg.CareerOpeningKills += cs.accumulatedOpeningKills;
                        agg.CareerOpeningDeaths += cs.accumulatedOpeningDeaths;

                        if (isPlayoff)
                        {
                            agg.CareerPlayoffRatingSum += cs.accumulativeRating;
                            agg.CareerPlayoffMatches += mc;
                        }
                    }
                }

                // 2. Map-level scan: true map counts, round-weighted Grand Final split, and fallback if CareerStats missing
                var stageIds = new HashSet<int>(allStages.Select(s => s.id));
                var matches = DataHandler.matches?.matches?
                    .Where(m => m != null && stageIds.Contains(m.tournamentId) && m.IsFinished())
                    .ToList() ?? new List<Match>();

                int finalStageMaxRound = matches
                    .Where(m => m.tournamentId == finalStage.id)
                    .Select(m => m.round)
                    .DefaultIfEmpty(0)
                    .Max();

                foreach (var match in matches)
                {
                    if (match.matchMaps == null || match.matchMaps.Count == 0) continue;

                    bool isPlayoff = match.tournamentId == finalStage.id;
                    bool isGrandFinal = isPlayoff && finalStageMaxRound > 0 && match.round == finalStageMaxRound && !match.lowerBracket;

                    foreach (var map in match.matchMaps)
                    {
                        if (map?.playerStats == null || map.playerStats.Count == 0) continue;

                        foreach (var ps in map.playerStats)
                        {
                            if (ps == null) continue;
                            int playerId = ps.GetPlayerId();
                            if (!playerToTeam.TryGetValue(playerId, out int teamId)) continue;
                            if (!placementByTeam.TryGetValue(teamId, out int placement)) continue;

                            var mpd = map.GetMatchPlayerData(playerId);
                            if (mpd == null || mpd.roundsCompleted <= 0) continue;

                            if (!aggs.TryGetValue(playerId, out var agg))
                            {
                                agg = new PlayerTournamentAgg
                                {
                                    PlayerId = playerId,
                                    TeamId = teamId,
                                    TeamPlacement = placement
                                };
                                aggs[playerId] = agg;
                            }

                            int rnds = mpd.roundsCompleted;
                            float wRat = mpd.rating * rnds;
                            agg.MapWeightedRatingSum += wRat;
                            agg.MapRounds += rnds;
                            agg.TotalMaps++;
                            agg.MapDamage += mpd.damage;
                            agg.MapOpeningKills += mpd.openingKills;
                            agg.MapOpeningDeaths += mpd.openingDeaths;

                            if (isPlayoff)
                            {
                                agg.PlayoffWeightedRatingSum += wRat;
                                agg.PlayoffRounds += rnds;
                                agg.PlayoffMaps++;
                            }
                            if (isGrandFinal)
                            {
                                agg.GrandFinalWeightedRatingSum += wRat;
                                agg.GrandFinalRounds += rnds;
                                agg.GrandFinalMaps++;
                            }
                        }
                    }
                }

                if (aggs.Count == 0)
                {
                    return true;
                }

                var candidates = aggs.Values
                    .Where(a => a.CareerMatches > 0 || a.TotalMaps > 0)
                    .Select(a =>
                    {
                        float overallRating = a.CareerMatches > 0
                            ? a.CareerRatingSum / a.CareerMatches
                            : (a.MapRounds > 0 ? a.MapWeightedRatingSum / a.MapRounds : 0f);
                        float playoffRating = a.CareerPlayoffMatches > 0
                            ? a.CareerPlayoffRatingSum / a.CareerPlayoffMatches
                            : (a.PlayoffRounds > 0 ? a.PlayoffWeightedRatingSum / a.PlayoffRounds : overallRating);
                        float grandFinalRating = a.GrandFinalRounds > 0
                            ? a.GrandFinalWeightedRatingSum / a.GrandFinalRounds
                            : 0f;
                        int totalMaps = a.TotalMaps > 0 ? a.TotalMaps : a.CareerMatches * 2;
                        int playoffMaps = a.PlayoffMaps > 0 ? a.PlayoffMaps : a.CareerPlayoffMatches * 2;
                        int rounds = a.CareerRounds > 0 ? a.CareerRounds : a.MapRounds;
                        int damage = a.CareerRounds > 0 ? a.CareerDamage : a.MapDamage;
                        int ok = a.CareerRounds > 0 ? a.CareerOpeningKills : a.MapOpeningKills;
                        int od = a.CareerRounds > 0 ? a.CareerOpeningDeaths : a.MapOpeningDeaths;

                        return new TournamentMvpCandidate
                        {
                            PlayerId = a.PlayerId,
                            TeamId = a.TeamId,
                            TeamPlacement = a.TeamPlacement,
                            OverallRating = overallRating,
                            PlayoffRating = playoffRating,
                            GrandFinalRating = grandFinalRating,
                            TotalMaps = totalMaps,
                            PlayoffMaps = playoffMaps,
                            GrandFinalMaps = a.GrandFinalMaps,
                            Adr = rounds > 0 ? damage / (float)rounds : 0f,
                            OpeningKillDiffPerRound = rounds > 0 ? (ok - od) / (float)rounds : 0f
                        };
                    })
                    .ToList();

                if (dynamicMode && dynamicBudget != null)
                {
                    __result = RatingAndAwardsLogic.SelectDynamicTournamentAwards(
                        candidates, dynamicBudget, out int actualMvp, out int actualEvp);
                    ResolvedDynamicAwardCounts[__instance.id] = (actualMvp, actualEvp);
                    Plugin.LogVerbose(
                        $"[DynamicAwards] '{__instance.name}': field={dynTop10}/{dynTop20}, annualBig={dynAnnualBig} -> " +
                        $"{actualMvp} MVP, {actualEvp} EVPs (budget {dynamicBudget.MinEvpCount}-{dynamicBudget.MaxEvpCount}, floor {dynamicBudget.EvpScoreFloor:F2}).");
                }
                else
                {
                    __result = RatingAndAwardsLogic.SelectTournamentAwards(candidates, mvpCount, evpCount, hmCount);
                }
                return false;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[Awards] Error in CalculateAndGetAwardsList_Prefix for '{__instance.name}': {ex}");
                return true;
            }
        }

        /// <summary>
        /// Updates the mid-year CSTV Award Race score to use prestige-tiered MVP/EVP weights.
        /// </summary>
        [HarmonyPatch(typeof(Player), nameof(Player.GetPlayerAwardsScore))]
        [HarmonyPrefix]
        public static bool GetPlayerAwardsScore_Prefix(Player __instance, ref float __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (Plugin.EnableWeightedMvpAndTop20 != null && !Plugin.EnableWeightedMvpAndTop20.Value)
            {
                return true;
            }
            if (__instance?.playerAwards == null || DataHandler.datetime == null)
            {
                return true;
            }

            float weightedMvp = 0f;
            float weightedEvp = 0f;
            int year = DataHandler.datetime.year;

            foreach (var award in __instance.playerAwards)
            {
                if (award == null || award.year != year) continue;
                if (award.type != PlayerAward.Type.mvp && award.type != PlayerAward.Type.evp) continue;

                ResolveTemplateTier(award.tournamentTemplate, out float weight);
                if (award.type == PlayerAward.Type.mvp) weightedMvp += weight;
                else weightedEvp += weight;
            }

            __result = RatingAndAwardsLogic.ComputeAwardRaceScore(weightedMvp, weightedEvp);
            return false;
        }

        /// <summary>
        /// Replaces vanilla Dec 23 Top 20 Players of the Year calculation with full HLTV-style
        /// balanced weighting (Top-10 / Top-30 / Big-Event / All ratings + prestige-weighted MVP/EVPs),
        /// AND refreshes scores on Dec 30 (preserving the player's CSTV vote) so late-December
        /// Majors/events ending Dec 24-29 are never missed.
        /// </summary>
        [HarmonyPatch(typeof(DashboardManager), "CheckForPlayerOfTheYearEvents")]
        [HarmonyPrefix]
        public static bool CheckForPlayerOfTheYearEvents_Prefix()
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (Plugin.EnableWeightedMvpAndTop20 != null && !Plugin.EnableWeightedMvpAndTop20.Value)
            {
                return true;
            }
            if (DataHandler.datetime == null || DataHandler.datetime.month != 12)
            {
                return true;
            }
            int day = DataHandler.datetime.day;
            if (day != 23 && day != 30)
            {
                return true;
            }
            if (DataHandler.players?.players == null || DataHandler.profile == null)
            {
                return true;
            }

            try
            {
                int year = DataHandler.datetime.year;

                if (day == 23)
                {
                    ComputeAndPopulateTop20Scores(year, votedPlayerId: 0);

                    EmailFunctions.PopulateAndSendMail(new Email
                    {
                        senderName = "CSTV",
                        senderAddress = "CSTV",
                        senderDomainNumber = 0,
                        senderLogoType = Email.LogoType.cstv,
                        type = EmailFunctions.EmailType.cstvAwardsVote,
                        mustRespond = true
                    });

                    Plugin.Log?.LogInfo(
                        $"[Top20] Computed HLTV-style Top {DataHandler.profile.playerOfTheYearScores.Count} Players of {year}.");
                    return false;
                }

                // Dec 30: refresh scores to capture Dec 24-29 Majors/events while preserving CSTV #1 vote,
                // then let vanilla run to send cstvAwardsResult, grant top20 awards, and trigger achievements.
                int votedPlayerId = DataHandler.profile.playerOfTheYearScores?
                    .FirstOrDefault(x => x != null && x.profileVote)?.playerId ?? 0;
                ComputeAndPopulateTop20Scores(year, votedPlayerId);

                Plugin.Log?.LogInfo(
                    $"[Top20] Refreshed HLTV-style Top 20 on Dec 30 for {year} (capturing late-December events; profileVote={votedPlayerId}).");
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[Top20] Error in CheckForPlayerOfTheYearEvents_Prefix: {ex}");
                return true;
            }
        }

        private static void ComputeAndPopulateTop20Scores(int year, int votedPlayerId)
        {
            var scored = new List<PlayerOfTheYearScore>();

            foreach (var player in DataHandler.players.players)
            {
                if (player == null) continue;

                var stats = player.GetCareerStats();
                if (stats == null || stats.Count == 0) continue;

                float top10Sum = 0f, top30Sum = 0f, allSum = 0f, bigSum = 0f;
                int top10Matches = 0, top30Matches = 0, allMatches = 0, bigMatches = 0;

                foreach (var cs in stats)
                {
                    if (cs == null || cs.year != year) continue;
                    int mc = cs.matchesWon + cs.matchesLost;
                    if (mc <= 0) continue;

                    allSum += cs.accumulativeRating;
                    allMatches += mc;

                    if (cs.IsEligible(Profile.StatTopSort.top10))
                    {
                        top10Sum += cs.accumulativeRating;
                        top10Matches += mc;
                    }
                    if (cs.opponentRank == Profile.StatTopSort.top30 || cs.opponentRank == Profile.StatTopSort.top10)
                    {
                        top30Sum += cs.accumulativeRating;
                        top30Matches += mc;
                    }

                    ResolveTemplateTier(cs.tournamentTemplate, out float evWeight);
                    if (evWeight >= 0.65f)
                    {
                        bigSum += cs.accumulativeRating;
                        bigMatches += mc;
                    }
                }

                if (allMatches < 10) continue;

                float weightedMvp = 0f, weightedEvp = 0f, weightedWin = 0f;
                int mvpCount = 0, evpCount = 0;

                if (player.playerAwards != null)
                {
                    foreach (var a in player.playerAwards)
                    {
                        if (a == null || a.year != year) continue;
                        ResolveTemplateTier(a.tournamentTemplate, out float w);

                        if (a.type == PlayerAward.Type.mvp)
                        {
                            weightedMvp += w;
                            mvpCount++;
                        }
                        else if (a.type == PlayerAward.Type.evp)
                        {
                            weightedEvp += w;
                            evpCount++;
                        }
                        else if (a.type == PlayerAward.Type.win)
                        {
                            weightedWin += w;
                        }
                    }
                }

                var candidate = new Top20Candidate
                {
                    PlayerId = player.id,
                    Top10Rating = top10Matches > 0 ? top10Sum / top10Matches : 0f,
                    Top10Matches = top10Matches,
                    Top30Rating = top30Matches > 0 ? top30Sum / top30Matches : 0f,
                    Top30Matches = top30Matches,
                    AllRating = allMatches > 0 ? allSum / allMatches : 0f,
                    AllMatches = allMatches,
                    BigEventRating = bigMatches > 0 ? bigSum / bigMatches : 0f,
                    BigEventMatches = bigMatches,
                    WeightedMvpPoints = weightedMvp,
                    WeightedEvpPoints = weightedEvp,
                    WeightedWinPoints = weightedWin,
                    MvpCount = mvpCount,
                    EvpCount = evpCount
                };

                float score = RatingAndAwardsLogic.ComputeTop20Score(candidate);
                if (score <= 0f) continue;

                float blendedRating = RatingAndAwardsLogic.ComputeBlendedTop20Rating(candidate);
                scored.Add(new PlayerOfTheYearScore
                {
                    playerId = player.id,
                    score = score,
                    rating = blendedRating,
                    profileVote = votedPlayerId > 0 && player.id == votedPlayerId
                });
            }

            DataHandler.profile.playerOfTheYearScores.Clear();
            foreach (var entry in scored.OrderByDescending(x => x.GetScore()).Take(20))
            {
                DataHandler.profile.playerOfTheYearScores.Add(entry);
            }
        }
    }
}
