using System;
using System.Collections.Generic;
using System.Reflection;
using DynamicRivalries.Core;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;
using UiLabel = UnityEngine.UIElements.Label;

namespace DynamicRivalries.Patches
{
    [HarmonyPatch]
    public static class RivalryPatches
    {
        private const string BannerName = "dynamic-rivalry-banner";
        private static readonly FieldInfo UiMatchPrepRootField = AccessTools.Field(typeof(DashboardManager), "uiMatchPrepRoot");

        private static int _cachedMatchId = -1;
        private static RivalryTier _cachedTier = RivalryTier.None;

        [HarmonyPatch(typeof(DashboardManager), "Start")]
        [HarmonyPostfix]
        public static void DashboardStart_ResetCache_Postfix()
        {
            _cachedMatchId = -1;
            _cachedTier = RivalryTier.None;
        }

        [HarmonyPatch(typeof(DashboardManager), "ShowMatchPrep")]
        [HarmonyPostfix]
        public static void ShowMatchPrep_Postfix(DashboardManager __instance)
        {
            try
            {
                var root = UiMatchPrepRootField?.GetValue(__instance) as VisualElement;
                if (root == null) return;
                root.Q<VisualElement>(BannerName)?.RemoveFromHierarchy();

                if (Plugin.EnableMod == null || !Plugin.EnableMod.Value) return;
                if (Plugin.EnableDynamicRivalries == null || !Plugin.EnableDynamicRivalries.Value) return;
                if (Plugin.ShowMatchPrepDerbyBanner == null || !Plugin.ShowMatchPrepDerbyBanner.Value) return;

                Match match = null;
                if (root.userData is int mid && mid > 0) match = DataHandler.FindMatchById(mid);
                if (match == null && DataHandler.profile != null)
                {
                    match = DataHandler.FindMatchToPlayByTeam(DataHandler.profile.team, DataHandler.datetime);
                }
                if (match == null) return;

                var report = BuildReportForPair(match.team1Id, match.team2Id);
                if (report.Tier == RivalryTier.None) return;

                var banner = new VisualElement { name = BannerName };
                banner.style.flexDirection = FlexDirection.Row;
                banner.style.alignItems = Align.Center;
                banner.style.flexWrap = Wrap.Wrap;
                banner.style.flexShrink = 0;
                banner.style.marginLeft = 8;
                banner.style.marginRight = 8;
                banner.style.marginTop = 4;
                banner.style.marginBottom = 4;
                banner.style.paddingLeft = 10;
                banner.style.paddingRight = 10;
                banner.style.paddingTop = 5;
                banner.style.paddingBottom = 5;

                Color accent = report.Tier == RivalryTier.BloodFeud
                    ? new Color(0.95f, 0.28f, 0.28f, 1f)
                    : (report.Tier == RivalryTier.FierceDerby ? new Color(0.98f, 0.56f, 0.22f, 1f) : new Color(0.96f, 0.78f, 0.30f, 1f));
                banner.style.backgroundColor = new Color(0.18f, 0.08f, 0.09f, 0.94f);
                banner.style.borderLeftWidth = 3;
                banner.style.borderLeftColor = accent;
                banner.style.borderTopLeftRadius = 4;
                banner.style.borderTopRightRadius = 4;
                banner.style.borderBottomLeftRadius = 4;
                banner.style.borderBottomRightRadius = 4;

                var badge = new UiLabel($"🔥 {report.TierLabel}  •  HEAT {report.HeatScore}");
                badge.style.fontSize = 11;
                badge.style.unityFontStyleAndWeight = FontStyle.Bold;
                badge.style.color = accent;
                badge.style.marginRight = 10;
                banner.Add(badge);

                if (!string.IsNullOrWhiteSpace(report.StorylineSummary))
                {
                    var story = new UiLabel(report.StorylineSummary);
                    story.style.fontSize = 11;
                    story.style.color = new Color(0.90f, 0.88f, 0.88f, 1f);
                    banner.Add(story);
                }

                var headerAnchor = root.Q<VisualElement>("MatchPrepTournamentName")?.parent?.parent;
                if (headerAnchor != null && headerAnchor.parent != null && headerAnchor.parent != root)
                {
                    int idx = headerAnchor.parent.IndexOf(headerAnchor);
                    headerAnchor.parent.Insert(Math.Min(idx + 1, headerAnchor.parent.childCount), banner);
                }
                else
                {
                    root.Insert(Math.Min(1, root.childCount), banner);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"DynamicRivalries ShowMatchPrep error: {ex}");
            }
        }

        [HarmonyPatch(typeof(BaseMatchPlayer), nameof(BaseMatchPlayer.UpdateCurrentSkills))]
        [HarmonyPostfix]
        public static void UpdateCurrentSkills_DerbyBoost_Postfix(BaseMatchPlayer __instance)
        {
            if (Plugin.EnableMod == null || !Plugin.EnableMod.Value) return;
            if (Plugin.EnableDynamicRivalries == null || !Plugin.EnableDynamicRivalries.Value) return;
            if (Plugin.EnableDerbyGameplayStakes == null || !Plugin.EnableDerbyGameplayStakes.Value) return;
            if (__instance?.currentSkills == null) return;

            try
            {
                var match = DataHandler.matchFromEngine ?? SimulationManager.activeMatch;
                if (match == null || match.id <= 0) return;

                if (match.id != _cachedMatchId)
                {
                    _cachedMatchId = match.id;
                    _cachedTier = BuildReportForPair(match.team1Id, match.team2Id).Tier;
                }

                float boost = RivalryLogic.ComputeDerbySkillBoost(_cachedTier, Plugin.DerbyIntensityMultiplier?.Value ?? 1.0f);
                if (boost <= 1.0001f) return;

                var cs = __instance.currentSkills;
                cs.aggression = Mathf.Clamp(cs.aggression * boost, 1f, 20.5f);
                cs.composure = Mathf.Clamp(cs.composure * boost, 1f, 20.5f);
                cs.reactions = Mathf.Clamp(cs.reactions * boost, 1f, 20.5f);
            }
            catch
            {
                // safe no-op
            }
        }

        private static RivalryReport BuildReportForPair(int teamA, int teamB)
        {
            var matchSamples = new List<RivalryMatchSample>();
            if (DataHandler.matches?.matches != null)
            {
                foreach (var m in DataHandler.matches.matches)
                {
                    if (m == null || !(m.played || m.IsFinished())) continue;
                    bool pair = (m.team1Id == teamA && m.team2Id == teamB) ||
                                (m.team1Id == teamB && m.team2Id == teamA);
                    if (!pair) continue;

                    bool isPlayoff = false;
                    bool isMajor = false;
                    bool isFinal = false;
                    string tName = "";
                    try
                    {
                        var st = m.GetTournamentStage();
                        var parent = st?.GetParentTournament();
                        tName = parent?.name ?? "";
                        if (st != null)
                        {
                            isPlayoff = st.formatType == TournamentStage.Format.singleBracket ||
                                        st.formatType == TournamentStage.Format.doubleBracket;
                            bool hasSticker = false;
                            try { hasSticker = parent != null && parent.HasStickerMoney(); } catch { }
                            isMajor = hasSticker || (parent != null && parent.stickerMoneyHigh > 0);
                            isFinal = parent != null && st.stage == parent.GetNumberOfStages() && isPlayoff && m.round >= 3;
                        }
                    }
                    catch { }

                    matchSamples.Add(new RivalryMatchSample
                    {
                        Team1Id = m.team1Id,
                        Team2Id = m.team2Id,
                        WinnerTeamId = m.GetWinner(),
                        IsPlayoff = isPlayoff,
                        IsMajor = isMajor,
                        IsFinal = isFinal,
                        TournamentName = tName,
                        Year = m.datetime?.year ?? 0
                    });
                }
            }

            var transferSamples = new List<RivalryTransferSample>();
            if (DataHandler.transferHistories?.transferHistories != null)
            {
                foreach (var th in DataHandler.transferHistories.transferHistories)
                {
                    if (th == null || th.personType != TransferHistory.PersonType.player) continue;
                    if (th.transferType != TransferHistory.TransferType.sale) continue;
                    bool pair = (th.fromTeamId == teamA && th.otherTeamId == teamB) ||
                                (th.fromTeamId == teamB && th.otherTeamId == teamA);
                    if (!pair) continue;

                    string pName = "";
                    try { pName = DataHandler.FindPlayerById(th.personId)?.name ?? ""; } catch { }
                    transferSamples.Add(new RivalryTransferSample
                    {
                        FromTeamId = th.fromTeamId,
                        ToTeamId = th.otherTeamId,
                        PlayerName = pName,
                        Fee = th.purchasePrice,
                        Year = th.datetime?.year ?? 0
                    });
                }
            }

            return RivalryLogic.EvaluateRivalry(teamA, teamB, matchSamples, transferSamples);
        }
    }
}
