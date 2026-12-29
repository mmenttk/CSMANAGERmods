using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GodModeObserver.Core;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodModeObserver.Patches
{
    [HarmonyPatch]
    public static class AutoSimAndObserverPatches
    {
        private static readonly MethodInfo AddTimeMethod =
            AccessTools.Method(typeof(DashboardManager), "AddTime", Type.EmptyTypes);
        private static readonly MethodInfo UpdateTimePanelsMethod =
            AccessTools.Method(typeof(DashboardManager), "UpdateTimePanels", Type.EmptyTypes);
        private static readonly MethodInfo UpdateEmailListMethod =
            AccessTools.Method(typeof(DashboardManager), "UpdateEmailList", new[] { typeof(bool) });
        private static readonly MethodInfo UpdateWorldRankingButtonMethod =
            AccessTools.Method(typeof(DashboardManager), "UpdateWorldRankingButton", Type.EmptyTypes);
        private static readonly MethodInfo UpdateTopBarDateMethod =
            AccessTools.Method(typeof(DashboardManager), "UpdateTopBarDate", Type.EmptyTypes);
        private static readonly MethodInfo UpdateTopBarFinanceMethod =
            AccessTools.Method(typeof(DashboardManager), "UpdateTopBarFinance", Type.EmptyTypes);
        private static readonly MethodInfo UpdateTopBarNextEventMethod =
            AccessTools.Method(typeof(DashboardManager), "UpdateTopBarNextEvent", Type.EmptyTypes);
        private static readonly MethodInfo UpdateBottomBarButtonsMethod =
            AccessTools.Method(typeof(DashboardManager), "UpdateBottomBarButtons", Type.EmptyTypes);
        private static readonly MethodInfo UpdateJobSecurityButtonMethod =
            AccessTools.Method(typeof(DashboardManager), "UpdateJobSecurityButton", Type.EmptyTypes);
        private static readonly MethodInfo UpdateNavigationVisualsMethod =
            AccessTools.Method(typeof(DashboardManager), "UpdateNavigationVisuals", Type.EmptyTypes);
        private static readonly MethodInfo RemoveProfileStaffMethod =
            AccessTools.Method(typeof(DashboardManager), "RemoveProfileStaffFromTeam", new[] { typeof(bool) });
        private static readonly MethodInfo CheckIfCanProgressMethod =
            AccessTools.Method(typeof(DashboardManager), "CheckIfCanProgress", new[] { typeof(VisualElement) });
        private static readonly FieldInfo PanelsMovingField =
            AccessTools.Field(typeof(DashboardManager), "panelsMoving");
        private static readonly FieldInfo DashboardNavField =
            AccessTools.Field(typeof(DashboardManager), "dashboardNavigation");

        private static int CurrentDayKey =>
            DataHandler.datetime != null
                ? DataHandler.datetime.year * 10000 + DataHandler.datetime.month * 100 + DataHandler.datetime.day
                : 0;

        private static IEnumerator EmptyEnumerator()
        {
            yield break;
        }

        [HarmonyPatch(typeof(DashboardManager), "MoveTimePanels")]
        [HarmonyPrefix]
        public static bool MoveTimePanels_Prefix(DashboardManager __instance, ref IEnumerator __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (ObserverRuntimeState.IsTurboSimActive &&
                (Plugin.SkipTimePanelAnimationInTurboSim == null || Plugin.SkipTimePanelAnimationInTurboSim.Value))
            {
                PanelsMovingField?.SetValue(__instance, false);
                __result = EmptyEnumerator();
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(DashboardManager), "PassTime")]
        [HarmonyPrefix]
        public static bool PassTime_Prefix(DashboardManager __instance)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (!ObserverRuntimeState.IsTurboSimActive)
            {
                return true;
            }

            if (!DataHandler.dataFullyLoaded || DataHandler.datetime == null)
            {
                return false;
            }

            int hoursPerFrame = ObserverLogic.ClampTurboHoursPerFrame(
                Plugin.TurboHoursPerFrame != null ? Plugin.TurboHoursPerFrame.Value : 24);

            for (int step = 0; step < hoursPerFrame; step++)
            {
                if (!ObserverRuntimeState.IsTurboSimActive)
                {
                    break;
                }

                if (Plugin.AutoDismissObserverEmails == null || Plugin.AutoDismissObserverEmails.Value)
                {
                    AutoClearObserverEmails();
                }

                var (pauseReason, pauseMatchId) = EvaluateTodayPause();
                if (!string.IsNullOrEmpty(pauseReason))
                {
                    StopAndSyncUi(__instance, pauseReason, pauseMatchId);
                    break;
                }

                // Check progression guards so Turbo Sim stops cleanly instead of spinning silently
                if (CheckIfCanProgressMethod != null)
                {
                    bool canProgress = (bool)CheckIfCanProgressMethod.Invoke(__instance, new object[] { null });
                    if (!canProgress)
                    {
                        bool isUnemployed = DataHandler.profile == null || DataHandler.profile.team == 0;
                        if (isUnemployed && (Plugin.AutoDismissObserverEmails == null || Plugin.AutoDismissObserverEmails.Value))
                        {
                            AutoClearObserverEmails();
                            canProgress = (bool)CheckIfCanProgressMethod.Invoke(__instance, new object[] { null });
                        }

                        if (!canProgress)
                        {
                            StopAndSyncUi(__instance, isUnemployed
                                ? "Paused: Action required (check Inbox)."
                                : "Paused: Manager action required.");
                            break;
                        }
                    }
                }

                AddTimeMethod?.Invoke(__instance, null);
            }

            GodModeUiPatches.RefreshStatusStrip(__instance);
            return false;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.GetCurrentKnowledge))]
        [HarmonyPostfix]
        public static void GetCurrentKnowledge_Postfix(ref int __result)
        {
            if (Plugin.IsGodVisionActive())
            {
                __result = 10; // KNOWLEDGE_NO_OFFSET
            }
        }

        private static void AutoClearObserverEmails()
        {
            if (DataHandler.emails?.emails == null)
            {
                return;
            }

            bool isUnemployed = DataHandler.profile == null || DataHandler.profile.team == 0;
            var apps = DataHandler.profile?.teamApplications;

            foreach (Email email in DataHandler.emails.emails)
            {
                if (email == null) continue;
                if (!email.read)
                {
                    email.read = true;
                }
                if (email.mustRespond)
                {
                    bool isJobOffer = email.type == EmailFunctions.EmailType.jobOffer;
                    bool hasApplied = apps != null && apps.Contains(email.teamId);
                    if (ObserverLogic.ShouldAutoDismissEmailInObserver(isUnemployed, isJobOffer, hasApplied))
                    {
                        email.mustRespond = false;
                    }
                }
            }
        }

        private static (string Reason, int MatchId) EvaluateTodayPause()
        {
            if (DataHandler.datetime == null)
            {
                return (null, 0);
            }

            int dayKey = CurrentDayKey;
            bool skipMatchTriggersForAckedDay = dayKey == ObserverRuntimeState.AcknowledgedDayKey;

            bool hasMajorMatch = false;
            bool hasMajorFinal = false;
            bool hasBigEventFinal = false;
            bool hasFollowedMatch = false;
            bool hasTargetMatch = false;
            int featuredMatchId = 0;
            string featuredLabel = "";

            if (!skipMatchTriggersForAckedDay && DataHandler.matches?.matches != null)
            {
                var todayMatches = DataHandler.FindMatchesByDate(DataHandler.datetime, includeHour: false);
                if (todayMatches != null)
                {
                    foreach (Match m in todayMatches)
                    {
                        if (m == null || m.IsFinished() || m.team1Id <= 0 || m.team2Id <= 0)
                        {
                            continue;
                        }

                        var stage = m.GetTournamentStage();
                        var tour = stage?.GetParentTournament();
                        bool isMajor = tour != null && tour.template == 9;
                        bool isBigEvent = tour != null && tour.reputation >= 17;
                        bool isFinalStage = stage != null && tour != null &&
                                            (tour.tournamentStageNames == null || stage.stage >= tour.tournamentStageNames.Count);
                        bool isFinalRound = isFinalStage && stage != null && m.round >= stage.CountRounds();

                        string label = FormatMatchLabel(m, tour);

                        if (ObserverRuntimeState.ActiveTargetKind == SimTargetKind.SpecificMatch &&
                            m.id == ObserverRuntimeState.TargetMatchId)
                        {
                            hasTargetMatch = true;
                            featuredMatchId = m.id;
                            featuredLabel = label;
                        }
                        if (isMajor)
                        {
                            hasMajorMatch = true;
                            if (featuredMatchId == 0)
                            {
                                featuredMatchId = m.id;
                                featuredLabel = label;
                            }
                        }
                        if (isMajor && isFinalRound)
                        {
                            hasMajorFinal = true;
                            featuredMatchId = m.id;
                            featuredLabel = label;
                        }
                        if (isBigEvent && isFinalRound && !hasMajorFinal)
                        {
                            hasBigEventFinal = true;
                            if (!hasTargetMatch)
                            {
                                featuredMatchId = m.id;
                                featuredLabel = label;
                            }
                        }
                        if (ObserverRuntimeState.FollowedTeamIds.Contains(m.team1Id) ||
                            ObserverRuntimeState.FollowedTeamIds.Contains(m.team2Id))
                        {
                            hasFollowedMatch = true;
                            if (!hasTargetMatch && !hasMajorFinal && !hasBigEventFinal)
                            {
                                featuredMatchId = m.id;
                                featuredLabel = label;
                            }
                        }
                    }
                }
            }

            var ctx = new PauseCheckContext
            {
                CurrentYear = DataHandler.datetime.year,
                CurrentMonth = DataHandler.datetime.month,
                CurrentDay = DataHandler.datetime.day,
                TargetYear = ObserverRuntimeState.TargetYear,
                TargetMonth = ObserverRuntimeState.TargetMonth,
                TargetDay = ObserverRuntimeState.TargetDay,
                TargetKind = ObserverRuntimeState.ActiveTargetKind,
                HasMajorMatchToday = hasMajorMatch,
                HasMajorFinalToday = hasMajorFinal,
                HasBigEventFinalToday = hasBigEventFinal,
                HasFollowedTeamMatchToday = hasFollowedMatch,
                HasTargetMatchToday = hasTargetMatch,
                PauseOnMajorFinal = !skipMatchTriggersForAckedDay && (Plugin.PauseOnMajorFinal == null || Plugin.PauseOnMajorFinal.Value),
                PauseOnBigEventFinal = !skipMatchTriggersForAckedDay && (Plugin.PauseOnBigEventFinal != null && Plugin.PauseOnBigEventFinal.Value),
                PauseOnFollowedTeamMatch = !skipMatchTriggersForAckedDay && (Plugin.PauseOnFollowedTeamMatch == null || Plugin.PauseOnFollowedTeamMatch.Value),
                PauseOnTop20Reveal = !skipMatchTriggersForAckedDay && (Plugin.PauseOnTop20Reveal == null || Plugin.PauseOnTop20Reveal.Value),
                FeaturedMatchLabel = featuredLabel
            };

            string reason = ObserverLogic.EvaluatePauseReason(ctx);
            if (reason == null)
            {
                return (null, 0);
            }

            int matchToOffer = (hasTargetMatch || hasMajorFinal || hasBigEventFinal || hasFollowedMatch || hasMajorMatch)
                ? featuredMatchId
                : 0;
            return (reason, matchToOffer);
        }

        private static string FormatMatchLabel(Match m, Tournament tour)
        {
            string t1 = DataHandler.FindTeamById(m.team1Id)?.name ?? $"#{m.team1Id}";
            string t2 = DataHandler.FindTeamById(m.team2Id)?.name ?? $"#{m.team2Id}";
            string tName = tour != null ? tour.name : "";
            return string.IsNullOrEmpty(tName) ? $"{t1} vs {t2}" : $"{t1} vs {t2} ({tName})";
        }

        public static void StopAndSyncUi(DashboardManager dm, string reason = null, int pausedMatchId = 0)
        {
            ObserverRuntimeState.StopTurboSim(reason, pausedMatchId);
            if (dm != null)
            {
                PanelsMovingField?.SetValue(dm, false);
                UpdateTopBarDateMethod?.Invoke(dm, null);
                UpdateTopBarFinanceMethod?.Invoke(dm, null);
                UpdateTopBarNextEventMethod?.Invoke(dm, null);
                UpdateWorldRankingButtonMethod?.Invoke(dm, null);
                UpdateBottomBarButtonsMethod?.Invoke(dm, null);
                UpdateEmailListMethod?.Invoke(dm, new object[] { true });
                UpdateTimePanelsMethod?.Invoke(dm, null);
                GodModeUiPatches.RefreshStatusStrip(dm);
            }
            Plugin.LogVerbose($"Turbo Sim stopped: {reason}");
        }

        public static void EnterObserverMode(DashboardManager dm)
        {
            if (dm == null || DataHandler.profile == null)
            {
                return;
            }
            if (DataHandler.profile.team > 0)
            {
                int oldTeamId = DataHandler.profile.team;
                ObserverRuntimeState.FollowedTeamIds.Add(oldTeamId);
                RemoveProfileStaffMethod?.Invoke(dm, new object[] { false });
                Plugin.Log?.LogInfo($"[Observer] Stepped down from team #{oldTeamId} into World Observer Mode (team auto-followed).");
            }
            SyncAllDashboardUi(dm);
        }

        public static void TakeOverTeam(DashboardManager dm, int targetTeamId)
        {
            if (dm == null || DataHandler.profile == null || targetTeamId <= 0)
            {
                return;
            }
            Team target = DataHandler.FindTeamById(targetTeamId);
            if (target == null)
            {
                return;
            }

            StopAndSyncUi(dm);

            if (DataHandler.profileTeam != null)
            {
                TransferFunctions.FireStaff(DataHandler.profile.staffId, severance: false);
            }

            Staff existingHc = DataHandler.FindStaffByTeamAndRole(targetTeamId, StaffContract.StaffRole.headCoach);
            if (existingHc != null && existingHc.id != DataHandler.profile.staffId)
            {
                TransferFunctions.FireStaff(existingHc.id, severance: false);
            }

            TransferFunctions.StartJob(targetTeamId);
            if (target.jobSecurity != null)
            {
                target.jobSecurity.gracePeriod = Math.Max(target.jobSecurity.gracePeriod, 90);
            }

            var nav = DashboardNavField?.GetValue(dm) as DashboardNavigation;
            nav?.ResetPagesReady();
            nav?.ResetNavigation();
            SyncAllDashboardUi(dm);
            Plugin.Log?.LogInfo($"[Observer] Took over {target.name} (#{targetTeamId}) with 90-day grace period.");
        }

        private static void SyncAllDashboardUi(DashboardManager dm)
        {
            UpdateNavigationVisualsMethod?.Invoke(dm, null);
            UpdateTopBarNextEventMethod?.Invoke(dm, null);
            UpdateJobSecurityButtonMethod?.Invoke(dm, null);
            UpdateWorldRankingButtonMethod?.Invoke(dm, null);
            UpdateBottomBarButtonsMethod?.Invoke(dm, null);
            UpdateTopBarFinanceMethod?.Invoke(dm, null);
            UpdateTimePanelsMethod?.Invoke(dm, null);
            UpdateEmailListMethod?.Invoke(dm, new object[] { true });
            GodModeUiPatches.RefreshStatusStrip(dm);
        }
    }
}
