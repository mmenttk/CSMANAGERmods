using System;
using System.Collections;
using System.Reflection;
using GodModeObserver.Core;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;
using UiLabel = UnityEngine.UIElements.Label;

namespace GodModeObserver.Patches
{
    [HarmonyPatch]
    public static class SpectatorMatchPatches
    {
        private const string GotvBadgeName = "GodModeGotvBadge";

        private static readonly MethodInfo MakeAiMapPicksMethod =
            AccessTools.Method(typeof(DashboardManager), "MakeAiMapPicks", new[] { typeof(Match) });
        private static readonly MethodInfo LoadMatchEngineMethod =
            AccessTools.Method(typeof(DashboardManager), "LoadMatchEngine", Type.EmptyTypes);

        private static readonly FieldInfo MatchField =
            AccessTools.Field(typeof(MatchEngineManager), "match");
        private static readonly FieldInfo UiRootField =
            AccessTools.Field(typeof(MatchEngineManager), "uiRoot");
        private static readonly MethodInfo GetMapPauseStatusMethod =
            AccessTools.Method(typeof(MatchEngineManager), "GetMapPauseStatus", Type.EmptyTypes);

        public static bool IsSpectating(MatchEngineManager mgr)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return false;
            }
            if (ObserverRuntimeState.ActiveSpectateMatchId > 0)
            {
                return true;
            }
            var m = mgr != null ? MatchField?.GetValue(mgr) as Match : null;
            return m != null && (DataHandler.profile == null || !m.ContainsTeam(DataHandler.profile.team));
        }

        public static bool LaunchSpectatorMatch(DashboardManager dm, Match match)
        {
            if (dm == null || match == null || match.IsFinished() || match.team1Id <= 0 || match.team2Id <= 0)
            {
                return false;
            }
            if (LoadMatchEngineMethod == null)
            {
                Plugin.Log?.LogError("[GOTV] Could not locate DashboardManager.LoadMatchEngine.");
                return false;
            }

            try
            {
                AutoSimAndObserverPatches.StopAndSyncUi(dm);

                if (match.mapPicks == null || match.mapPicks.Count < 7)
                {
                    MakeAiMapPicksMethod?.Invoke(dm, new object[] { match });
                    Team t1 = DataHandler.FindTeamById(match.team1Id);
                    Team t2 = DataHandler.FindTeamById(match.team2Id);
                    if (t1 != null && t2 != null)
                    {
                        match.PrepareMatchForSimulation(t1, t2);
                    }
                }

                if (match.mapPicks == null || match.mapPicks.Find(x => x.picked) == null)
                {
                    Plugin.Log?.LogWarning($"[GOTV] Match #{match.id} has no picked maps after MakeAiMapPicks.");
                    return false;
                }

                ObserverRuntimeState.PendingSpectateMatchId = match.id;
                ObserverRuntimeState.ClearPauseBanner();

                var routine = LoadMatchEngineMethod.Invoke(dm, null) as IEnumerator;
                if (routine != null)
                {
                    Plugin.Log?.LogInfo($"[GOTV] Launching 2D spectator broadcast for match #{match.id}.");
                    dm.StartCoroutine(routine);
                    return true;
                }
            }
            catch (Exception ex)
            {
                ObserverRuntimeState.PendingSpectateMatchId = 0;
                Plugin.Log?.LogError($"[GOTV] Failed launching spectator match #{match?.id}: {ex}");
            }

            return false;
        }

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.FindMatchToPlayByTeam))]
        [HarmonyPrefix]
        public static bool FindMatchToPlayByTeam_Prefix(int teamId, ref Match __result)
        {
            if (ObserverRuntimeState.PendingSpectateMatchId > 0)
            {
                var target = DataHandler.FindMatchById(ObserverRuntimeState.PendingSpectateMatchId);
                if (target != null)
                {
                    __result = target;
                    return false;
                }
                ObserverRuntimeState.PendingSpectateMatchId = 0;
            }

            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }

            // Vanilla bug: teamId == 0 matches any unpopulated TBD bracket slot (team1Id == 0 || team2Id == 0)
            if (teamId <= 0)
            {
                __result = null;
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.FindMatchesToPlayByTeamOnDay))]
        [HarmonyPrefix]
        public static bool FindMatchesToPlayByTeamOnDay_Prefix(int teamId, ref System.Collections.Generic.List<Match> __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (teamId <= 0)
            {
                __result = new System.Collections.Generic.List<Match>();
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(TournamentStage), nameof(TournamentStage.IsTeamInTournamentStage))]
        [HarmonyPrefix]
        public static bool IsTeamInTournamentStage_Prefix(int __0, ref bool __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (__0 <= 0)
            {
                __result = false;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.FindStaffByTeamAndRole))]
        [HarmonyPrefix]
        public static bool FindStaffByTeamAndRole_Prefix(int teamId, ref Staff __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (teamId <= 0)
            {
                __result = null;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(MatchEngineManager), "ResetRound")]
        [HarmonyPrefix]
        public static void ResetRound_Prefix(MatchEngineManager __instance, out bool __state)
        {
            __state = false;
            if (!IsSpectating(__instance) || DataHandler.profileTeam != null)
            {
                return;
            }

            int fallbackTeamId = MatchEngineUtil.team1 != null
                ? MatchEngineUtil.team1.id
                : ((MatchField?.GetValue(__instance) as Match)?.team1Id ?? 0);
            Team fallbackTeam = (fallbackTeamId > 0 ? DataHandler.FindTeamById(fallbackTeamId) : null)
                ?? (Team)MatchEngineUtil.team1
                ?? (Team)MatchEngineUtil.team2;
            if (fallbackTeam != null)
            {
                // Vanilla MatchEngineManager.ResetRound dereferences DataHandler.profileTeam.colorData
                DataHandler.profileTeam = fallbackTeam;
                __state = true;
            }
        }

        [HarmonyPatch(typeof(MatchEngineManager), "ResetRound")]
        [HarmonyFinalizer]
        public static Exception ResetRound_Finalizer(Exception __exception, bool __state)
        {
            if (__state)
            {
                DataHandler.profileTeam = null;
            }
            return __exception;
        }

        [HarmonyPatch(typeof(MatchEngineManager), "InitializeMatch")]
        [HarmonyPostfix]
        public static void InitializeMatch_Postfix(MatchEngineManager __instance)
        {
            ObserverRuntimeState.PendingSpectateMatchId = 0;
            var match = MatchField?.GetValue(__instance) as Match;
            if (match != null && (DataHandler.profile == null || !match.ContainsTeam(DataHandler.profile.team)))
            {
                ObserverRuntimeState.ActiveSpectateMatchId = match.id;
                Plugin.LogVerbose($"[GOTV] Entered 2D Spectator Mode for match #{match.id}.");
            }
            else
            {
                ObserverRuntimeState.ActiveSpectateMatchId = 0;
            }
        }

        [HarmonyPatch(typeof(MatchEngineManager), "Start")]
        [HarmonyPostfix]
        public static void MatchEngineStart_Postfix(MatchEngineManager __instance)
        {
            if (!IsSpectating(__instance))
            {
                return;
            }

            MatchEngineUtil.callMade = false;

            var uiRoot = UiRootField?.GetValue(__instance) as VisualElement;
            if (uiRoot == null)
            {
                return;
            }

            uiRoot.Q<VisualElement>("MatchEngineTimeoutButton")?.AddToClassList("hidden");
            uiRoot.Q<VisualElement>("MatchEngineQuickInstructionsButton")?.AddToClassList("hidden");
            uiRoot.Q<VisualElement>("MatchEngineInstructionsDropdown")?.AddToClassList("hidden");

            var topBar = uiRoot.Q<VisualElement>("MatchEngineTopBarInstance") ?? uiRoot.Q<VisualElement>("MatchEngineTopBar");
            if (topBar != null && topBar.Q<VisualElement>(GotvBadgeName) == null)
            {
                var badge = new VisualElement { name = GotvBadgeName };
                badge.style.flexDirection = FlexDirection.Row;
                badge.style.alignItems = Align.Center;
                badge.style.backgroundColor = new Color(0.28f, 0.14f, 0.42f, 0.92f);
                badge.style.borderTopWidth = 1;
                badge.style.borderBottomWidth = 1;
                badge.style.borderLeftWidth = 1;
                badge.style.borderRightWidth = 1;
                var border = new Color(0.85f, 0.65f, 1.0f, 0.9f);
                badge.style.borderTopColor = border;
                badge.style.borderBottomColor = border;
                badge.style.borderLeftColor = border;
                badge.style.borderRightColor = border;
                badge.style.borderTopLeftRadius = 4;
                badge.style.borderTopRightRadius = 4;
                badge.style.borderBottomLeftRadius = 4;
                badge.style.borderBottomRightRadius = 4;
                badge.style.paddingLeft = 8;
                badge.style.paddingRight = 8;
                badge.style.paddingTop = 2;
                badge.style.paddingBottom = 2;
                badge.style.marginLeft = 8;
                badge.style.marginRight = 8;
                badge.pickingMode = PickingMode.Ignore;

                var lbl = new UiLabel("GOTV SPECTATOR");
                lbl.style.fontSize = 11;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.color = new Color(0.95f, 0.88f, 1f, 1f);
                lbl.pickingMode = PickingMode.Ignore;
                badge.Add(lbl);

                topBar.Add(badge);
            }
        }

        [HarmonyPatch(typeof(MatchEngineManager), "PopulateForthAndBackButtonStatus")]
        [HarmonyPostfix]
        public static void PopulateForthAndBackButtonStatus_Postfix(MatchEngineManager __instance, MatchEngineManager.ButtonFrom buttomFrom)
        {
            if (!IsSpectating(__instance))
            {
                return;
            }

            MatchEngineUtil.callMade = false;

            var uiRoot = UiRootField?.GetValue(__instance) as VisualElement;
            var topBar = uiRoot?.Q<VisualElement>("MatchEngineTopBarInstance");
            var forth = topBar?.Q<VisualElement>("MatchEngineTopBarForth");
            var back = topBar?.Q<VisualElement>("MatchEngineTopBarBack");
            if (forth == null)
            {
                return;
            }

            var rawPause = GetMapPauseStatusMethod?.Invoke(__instance, null);
            var pauseKind = MapPauseStatus(rawPause is MatchEngineManager.PauseStatus ps ? ps : MatchEngineManager.PauseStatus.none);
            var screen = MapScreen(buttomFrom);
            var lead = ObserverLogic.ResolveSpectatorNextLead(pauseKind, screen);

            var targetLead = MatchEngineManager.ButtonLead.toMatch;
            string labelText = "WATCH";
            switch (lead)
            {
                case SpectatorLead.ToDashboard:
                    targetLead = MatchEngineManager.ButtonLead.toDashboard;
                    labelText = "END MATCH";
                    break;
                case SpectatorLead.ToNewMap:
                    targetLead = MatchEngineManager.ButtonLead.toNewMap;
                    labelText = "NEXT MAP";
                    break;
                case SpectatorLead.ToOverview:
                    targetLead = MatchEngineManager.ButtonLead.toOverview;
                    labelText = "TO OVERVIEW";
                    break;
                default:
                    targetLead = MatchEngineManager.ButtonLead.toMatch;
                    labelText = pauseKind == SpectatorPauseKind.AwaitingMapStart ? "WATCH LIVE" : "CONTINUE";
                    break;
            }

            forth.userData = targetLead;
            forth.RemoveFromClassList("hidden");
            var forthLbl = forth.Q<UiLabel>(null, "text-standard");
            if (forthLbl != null)
            {
                forthLbl.text = labelText;
            }

            if (back != null)
            {
                back.userData = MatchEngineManager.ButtonLead.none;
                back.AddToClassList("hidden");
            }
        }

        [HarmonyPatch(typeof(MatchEngineManager), "HandleAITimeoutChanges")]
        [HarmonyPrefix]
        public static bool HandleAITimeoutChanges_Prefix(MatchEngineManager __instance)
        {
            if (!IsSpectating(__instance))
            {
                return true;
            }

            // Both teams are AI-controlled in GOTV Spectator Mode
            ApplyAiTimeoutAdaptation(MatchEngineUtil.team1, MatchEngineUtil.team2);
            ApplyAiTimeoutAdaptation(MatchEngineUtil.team2, MatchEngineUtil.team1);
            return false;
        }

        private static void ApplyAiTimeoutAdaptation(MatchEngineTeam team, MatchEngineTeam opponent)
        {
            if (team == null || opponent == null || team.players == null || team.players.Count == 0)
            {
                return;
            }

            team.HandleAIPeptalk();

            float totalMood = 0f;
            foreach (BaseMatchPlayer p in team.players)
            {
                if (p != null) totalMood += p.GetTotalMood();
            }
            float avgMood = totalMood / team.players.Count;

            float adaptScore = 0.2f;
            if (avgMood >= 70f)
            {
                adaptScore -= 0.25f;
            }

            if (MatchEngineUtil.matchEngineMap != null &&
                MatchEngineUtil.matchEngineMap.GetRoundsWonByTeam(opponent.id) >=
                MatchEngineUtil.matchEngineMap.GetRoundsWonByTeam(team.id))
            {
                var prev = MatchEngineUtil.matchEngineMap.GetPreviousBaseMatchRound();
                if (prev != null && prev.winner != team.id)
                {
                    adaptScore += 0.65f;
                }
            }

            var tactic = team.GetActiveGeneralTactic();
            if (adaptScore >= 0f && tactic != null)
            {
                int knob = UnityEngine.Random.value <= 0.5f ? 0 : 1;
                float mult = UnityEngine.Random.value <= 0.5f ? 1.5f : 0.5f;
                if (team.isAttacking)
                {
                    if (knob == 0) tactic.attackPace = Mathf.Clamp(tactic.attackPace * mult, 0f, 1f);
                    else tactic.attackPack = Mathf.Clamp(tactic.attackPack * mult, 0f, 1f);
                }
                else
                {
                    if (knob == 0) tactic.defensePush = Mathf.Clamp(tactic.defensePush * mult, 0f, 1f);
                    else tactic.defenseStack = Mathf.Clamp(tactic.defenseStack * mult, 0f, 1f);
                }
            }
        }

        [HarmonyPatch(typeof(MatchEngineManager), "LoadDashboard")]
        [HarmonyPrefix]
        public static void LoadDashboard_Prefix()
        {
            ObserverRuntimeState.ActiveSpectateMatchId = 0;
            ObserverRuntimeState.PendingSpectateMatchId = 0;
        }

        private static SpectatorPauseKind MapPauseStatus(MatchEngineManager.PauseStatus ps)
        {
            switch (ps)
            {
                case MatchEngineManager.PauseStatus.awaitingMapStart: return SpectatorPauseKind.AwaitingMapStart;
                case MatchEngineManager.PauseStatus.roundInProgress: return SpectatorPauseKind.RoundInProgress;
                case MatchEngineManager.PauseStatus.halftime: return SpectatorPauseKind.Halftime;
                case MatchEngineManager.PauseStatus.timeout: return SpectatorPauseKind.Timeout;
                case MatchEngineManager.PauseStatus.mapOver: return SpectatorPauseKind.MapOver;
                case MatchEngineManager.PauseStatus.matchOver: return SpectatorPauseKind.MatchOver;
                default: return SpectatorPauseKind.None;
            }
        }

        private static SpectatorScreen MapScreen(MatchEngineManager.ButtonFrom bf)
        {
            switch (bf)
            {
                case MatchEngineManager.ButtonFrom.intro: return SpectatorScreen.Intro;
                case MatchEngineManager.ButtonFrom.overview: return SpectatorScreen.Overview;
                case MatchEngineManager.ButtonFrom.speech: return SpectatorScreen.Speech;
                case MatchEngineManager.ButtonFrom.tactics: return SpectatorScreen.Tactics;
                case MatchEngineManager.ButtonFrom.call: return SpectatorScreen.Call;
                default: return SpectatorScreen.Overview;
            }
        }
    }
}
