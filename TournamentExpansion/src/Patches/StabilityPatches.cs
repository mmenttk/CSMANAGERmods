using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using TournamentExpansion.Core;
using UnityEngine.UIElements;

namespace TournamentExpansion.Patches
{
    [HarmonyPatch]
    public static class StabilityPatches
    {
        private static void SetLabelText(VisualElement root, string name, string text)
        {
            var lbl = root?.Q<Label>(name);
            if (lbl != null)
            {
                lbl.text = text;
            }
        }

        private static void ToggleClass(VisualElement el, string className, bool add)
        {
            if (el == null) return;
            if (add) el.AddToClassList(className);
            else el.RemoveFromClassList(className);
        }

        private static void SafeFillStars(VisualElement el, int count, int extra, int empty, UIFunctions.StarsTooltipType tooltip = UIFunctions.StarsTooltipType.none)
        {
            if (el != null)
            {
                UIFunctions.FillStars(el, count, extra, empty, tooltip);
            }
        }

        /// <summary>
        /// Fixes CS Manager crash when opening Finance -> Sponsors after PruneTournaments
        /// (or when sponsor.bonusTournamentId == 0 / pruned).
        /// Returns true to run vanilla unchanged when every sponsor's tournament exists.
        /// </summary>
        [HarmonyPatch(typeof(DashboardManager), "ShowFinanceSponsors")]
        [HarmonyPrefix]
        public static bool ShowFinanceSponsors_Prefix(DashboardManager __instance, bool includeWaitingOffers)
        {
            if (!ExtensionRegistry.ShouldGuardSponsors())
            {
                return true;
            }

            Team team = DataHandler.FindTeamById(DataHandler.profile.team);
            if (team?.sponsors == null)
            {
                return true;
            }

            bool hasMissingTournament = false;
            foreach (var sp in team.sponsors)
            {
                if (sp != null && DataHandler.FindTournamentById(sp.bonusTournamentId) == null)
                {
                    hasMissingTournament = true;
                    break;
                }
            }

            if (!hasMissingTournament)
            {
                return true;
            }

            var uiFinanceRoot = Traverse.Create(__instance).Field("uiFinanceRoot").GetValue<VisualElement>();
            if (uiFinanceRoot == null)
            {
                return true;
            }

            Plugin.Log?.LogWarning("ShowFinanceSponsors: detected sponsor referencing missing/pruned tournament; rendering safely.");

            SafeFillStars(uiFinanceRoot.Q<VisualElement>("FinanceTeamReputationStars"), team.GetReputationStars(), 0, 0, UIFunctions.StarsTooltipType.reputation);
            SafeFillStars(uiFinanceRoot.Q<VisualElement>("FinanceBrandingCenterStars"), team.branding + 1, 0, 0, UIFunctions.StarsTooltipType.none);
            int maxSponsorReputation = team.GetMaxSponsorReputation();
            SafeFillStars(uiFinanceRoot.Q<VisualElement>("FinanceMaxSponsorStars"), maxSponsorReputation, 0, 0, UIFunctions.StarsTooltipType.none);
            SetLabelText(uiFinanceRoot, "SponsorShirtTeamName", team.name);

            var shirt = uiFinanceRoot.Q<VisualElement>(null, "sponsor-shirt");
            if (shirt != null && team.colorData != null)
            {
                shirt.style.unityBackgroundImageTintColor = team.colorData.GetColor();
            }
            var shirtBack = uiFinanceRoot.Q<VisualElement>(null, "sponsor-shirt-back");
            if (shirtBack != null && team.colorData != null)
            {
                shirtBack.style.unityBackgroundImageTintColor = team.colorData.GetColor();
            }
            var shirtTeamLogo = uiFinanceRoot.Q<VisualElement>(null, "sponsor-shirt-team-logo");
            if (shirtTeamLogo != null)
            {
                team.FillLogo(shirtTeamLogo);
            }

            List<Sponsor> waitingOffers = team.sponsors.FindAll(x => x != null && !x.accepted);
            List<VisualElement> slotElements = uiFinanceRoot.Query<VisualElement>(null, "sponsor-slot").ToList();
            var usCulture = new CultureInfo("en-US");

            for (int slot = 1; slot <= 3 && slot - 1 < slotElements.Count; slot++)
            {
                string className = "sponsor-shirt-corp-logo-" + slot;
                VisualElement e = slotElements[slot - 1];
                if (e == null) continue;
                int currentSlot = slot;
                Sponsor sponsor = team.sponsors.Find(x => x != null && x.accepted && x.slot == currentSlot);
                if (sponsor != null)
                {
                    Tournament tournament = DataHandler.FindTournamentById(sponsor.bonusTournamentId);
                    ToggleClass(e.Q<VisualElement>(null, "sponsor-slot-offer-button"), "hidden", true);
                    ToggleClass(e.Q<VisualElement>(null, "sponsor-slot-info"), "hidden", false);
                    var corpLogo = uiFinanceRoot.Q<VisualElement>(null, className);
                    if (corpLogo != null)
                    {
                        corpLogo.RemoveFromClassList("hidden");
                        corpLogo.style.backgroundImage = sponsor.GetLogo();
                    }
                    var slotLogo = e.Q<VisualElement>(null, "sponsor-slot-logo");
                    if (slotLogo != null)
                    {
                        slotLogo.style.backgroundImage = sponsor.GetLogo();
                    }
                    SetLabelText(e, "SponsorSlotName", sponsor.name);
                    SafeFillStars(e.Q<VisualElement>("SponsorSlotStars"), sponsor.reputation, 0, 0);
                    SetLabelText(e, "SponsorSlotLength", sponsor.dealLength?.GetDateName(abbreviated: false, includeYear: true) ?? "");
                    SetLabelText(e, "SponsorSlotMonthlyPayment", string.Format(usCulture, "{0:C0}", sponsor.fixedMonthlyContribution));
                    SetLabelText(e, "SponsorSlotBonusPayment", string.Format(usCulture, "{0:C0}", sponsor.bonusPayout));

                    var placementLabel = e.Q<Label>("SponsorSlotBonusConditionPlacement");
                    var tournamentLabel = e.Q<Label>("SponsorSlotBonusConditionTournament");
                    if (tournament != null)
                    {
                        if (placementLabel != null) placementLabel.text = tournament.GetSponsorObjectiveStringForPosition(sponsor.bonusPositionRequirement, shortened: false);
                        if (tournamentLabel != null)
                        {
                            tournamentLabel.text = tournament.name;
                            tournamentLabel.userData = tournament.id;
                            tournamentLabel.pickingMode = PickingMode.Position;
                        }
                    }
                    else
                    {
                        if (placementLabel != null) placementLabel.text = "—";
                        if (tournamentLabel != null)
                        {
                            tournamentLabel.text = "Concluded Event";
                            tournamentLabel.userData = 0;
                            tournamentLabel.pickingMode = PickingMode.Ignore;
                        }
                    }
                }
                else
                {
                    ToggleClass(uiFinanceRoot.Q<VisualElement>(null, className), "hidden", true);
                    var offerBtn = e.Q<VisualElement>(null, "sponsor-slot-offer-button");
                    ToggleClass(offerBtn, "hidden", false);
                    ToggleClass(e.Q<VisualElement>(null, "sponsor-slot-info"), "hidden", true);
                    var alertContainer = e.Q<VisualElement>(null, "sponsor-offer-alert-container");
                    if (waitingOffers.Count > 0)
                    {
                        ToggleClass(alertContainer, "hidden", false);
                        SetLabelText(e, "SponsorOfferAlert", waitingOffers.Count.ToString());
                        ToggleClass(offerBtn, "disabled", false);
                    }
                    else
                    {
                        ToggleClass(offerBtn, "disabled", true);
                        ToggleClass(alertContainer, "hidden", true);
                    }
                }
            }

            if (waitingOffers.Count <= 0 || !includeWaitingOffers)
            {
                return false;
            }

            List<VisualElement> offerColumns = uiFinanceRoot.Query<VisualElement>(null, "sponsor-offer-column").ToList();
            for (int i = 0; i <= 2 && i < offerColumns.Count; i++)
            {
                VisualElement col = offerColumns[i];
                if (col == null) continue;
                Sponsor offer = waitingOffers.Count > i ? waitingOffers[i] : null;
                if (offer != null)
                {
                    col.RemoveFromClassList("hidden");
                    var colLogo = col.Q<VisualElement>(null, "sponsor-offer-column-logo");
                    if (colLogo != null)
                    {
                        colLogo.style.backgroundImage = offer.GetLogo();
                    }
                    SetLabelText(col, "SponsorOfferName", offer.name);
                    SafeFillStars(col, offer.reputation, 0, 0);
                    SetLabelText(col, "SponsorOfferLength", offer.dealLength?.GetDateName(abbreviated: false, includeYear: true) ?? "");
                    SetLabelText(col, "SponsorOfferMonthlyPayment", string.Format(usCulture, "{0:C0}", offer.fixedMonthlyContribution));
                    SetLabelText(col, "SponsorOfferBonusPayment", string.Format(usCulture, "{0:C0}", offer.bonusPayout));

                    Tournament tournament2 = DataHandler.FindTournamentById(offer.bonusTournamentId);
                    var placementLabel2 = col.Q<Label>("SponsorOfferBonusConditionPlacement");
                    var tournamentLabel2 = col.Q<Label>("SponsorOfferBonusConditionTournament");
                    if (tournament2 != null)
                    {
                        if (placementLabel2 != null) placementLabel2.text = tournament2.GetSponsorObjectiveStringForPosition(offer.bonusPositionRequirement, shortened: false);
                        if (tournamentLabel2 != null)
                        {
                            tournamentLabel2.text = tournament2.name;
                            tournamentLabel2.userData = tournament2.id;
                            tournamentLabel2.pickingMode = PickingMode.Position;
                        }
                    }
                    else
                    {
                        if (placementLabel2 != null) placementLabel2.text = "—";
                        if (tournamentLabel2 != null)
                        {
                            tournamentLabel2.text = "Concluded Event";
                            tournamentLabel2.userData = 0;
                            tournamentLabel2.pickingMode = PickingMode.Ignore;
                        }
                    }

                    SetLabelText(col, "SponsorOfferExpiry", offer.expiry?.GetDateName(abbreviated: false, includeYear: true) ?? "");
                    var acceptEl = col.Q<VisualElement>("SponsorOfferAccept");
                    if (acceptEl != null) acceptEl.userData = offer.id;
                    var declineEl = col.Q<VisualElement>("SponsorOfferDecline");
                    if (declineEl != null) declineEl.userData = offer.id;
                }
                else
                {
                    col.AddToClassList("hidden");
                }
            }

            return false;
        }

        /// <summary>
        /// Auto-heals existing saves (like pontere.json / ponterebroke.json) where a sponsor references
        /// a pruned/missing tournament ID, and installs a TrickleDown click guard on sponsor tournament
        /// labels so vanilla's MouseUpEvent callback can never NRE on missing tournament IDs.
        /// </summary>
        [HarmonyPatch(typeof(DashboardManager), "Start")]
        [HarmonyPostfix]
        public static void DashboardManager_Start_RepairAndGuardSponsors_Postfix(DashboardManager __instance)
        {
            if (Plugin.EnableMod == null || Plugin.EnableMod.Value)
            {
                try
                {
                    RepairOrphanedNextStagePrizesInActiveSave();
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[StageRepair] Error repairing orphaned nextStage prizes: {ex}");
                }
            }

            if (!ExtensionRegistry.ShouldGuardSponsors())
            {
                return;
            }

            try
            {
                RepairDanglingSponsorsInActiveSave();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[SponsorRepair] Error repairing dangling sponsors: {ex}");
            }

            try
            {
                var uiFinanceRoot = Traverse.Create(__instance).Field("uiFinanceRoot").GetValue<VisualElement>();
                if (uiFinanceRoot == null)
                {
                    return;
                }

                foreach (var lbl in uiFinanceRoot.Query<Label>("SponsorOfferBonusConditionTournament").ToList())
                {
                    if (lbl != null)
                    {
                        lbl.UnregisterCallback<MouseUpEvent>(GuardSponsorTournamentClick, TrickleDown.TrickleDown);
                        lbl.RegisterCallback<MouseUpEvent>(GuardSponsorTournamentClick, TrickleDown.TrickleDown);
                    }
                }
                foreach (var lbl in uiFinanceRoot.Query<Label>("SponsorSlotBonusConditionTournament").ToList())
                {
                    if (lbl != null)
                    {
                        lbl.UnregisterCallback<MouseUpEvent>(GuardSponsorTournamentClick, TrickleDown.TrickleDown);
                        lbl.RegisterCallback<MouseUpEvent>(GuardSponsorTournamentClick, TrickleDown.TrickleDown);
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[SponsorRepair] Error installing sponsor click guard: {ex}");
            }
        }

        private static void GuardSponsorTournamentClick(MouseUpEvent evt)
        {
            if (!(evt?.currentTarget is Label lbl))
            {
                return;
            }

            if (!(lbl.userData is int tid) || tid <= 0)
            {
                evt.StopImmediatePropagation();
                evt.StopPropagation();
                return;
            }

            Tournament t = DataHandler.FindTournamentById(tid);
            if (t == null)
            {
                evt.StopImmediatePropagation();
                evt.StopPropagation();
                return;
            }

            var stages = t.GetAllStages();
            if (stages == null || stages.Count == 0)
            {
                evt.StopImmediatePropagation();
                evt.StopPropagation();
            }
        }

        private static int ClearOrphanedNextStagePrizes(TournamentStage stage)
        {
            if (stage?.prizes == null || stage.prizes.Count == 0)
            {
                return 0;
            }

            Tournament parent = null;
            try { parent = stage.GetParentTournament(); } catch { }
            List<TournamentStage> allStages = null;
            try { allStages = parent?.GetAllStages(); } catch { }

            bool hasNextStage = allStages != null && allStages.Any(x =>
                x != null && x.stage == stage.stage + 1 && x.IsRegionEligible(stage.regionEligibility));
            if (hasNextStage)
            {
                return 0;
            }

            int cleared = 0;
            foreach (var prize in stage.prizes)
            {
                if (prize != null && prize.progressType == TournamentPrize.ProgressType.nextStage)
                {
                    prize.progressType = TournamentPrize.ProgressType.none;
                    cleared++;
                }
            }

            return cleared;
        }

        private static void RepairOrphanedNextStagePrizesInActiveSave()
        {
            var stages = DataHandler.tournamentStages?.tournamentStages;
            if (stages == null || stages.Count == 0)
            {
                return;
            }

            int totalCleared = 0;
            int touchedStages = 0;
            foreach (var stage in stages)
            {
                if (stage == null) continue;
                int c = ClearOrphanedNextStagePrizes(stage);
                if (c > 0)
                {
                    totalCleared += c;
                    touchedStages++;
                }
            }

            if (totalCleared > 0)
            {
                Plugin.Log?.LogInfo($"[StageRepair] Cleared {totalCleared} orphaned nextStage prize(s) on {touchedStages} final stage(s).");
            }
        }

        [HarmonyPatch(typeof(DashboardManager), "ShowTournamentPage")]
        [HarmonyPrefix]
        public static void ShowTournamentPage_OrphanNextStageGuard_Prefix(int tournamentStageId)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }

            try
            {
                var stage = DataHandler.FindTournamentStageById(tournamentStageId);
                if (stage == null) return;
                int cleared = ClearOrphanedNextStagePrizes(stage);
                if (cleared > 0)
                {
                    Plugin.Log?.LogInfo($"[StageRepair] Cleared {cleared} orphaned nextStage prize(s) on stage {tournamentStageId} before rendering ShowTournamentPage.");
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[StageRepair] ShowTournamentPage prefix guard failed: {ex.Message}");
            }
        }

        [HarmonyPatch(typeof(DashboardManager), "ShowTournamentPage")]
        [HarmonyPostfix]
        public static void ShowTournamentPage_ExternalQualifierLabels_Postfix(DashboardManager __instance, int tournamentStageId)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }

            try
            {
                var srcStage = DataHandler.FindTournamentStageById(tournamentStageId);
                if (srcStage == null) return;

                var matchingRules = ExtensionRegistry.GetActiveQualifierLinks()
                    .Where(r => r != null && r.MatchesSource(srcStage.parentTemplate, srcStage.stage, (int)srcStage.regionEligibility))
                    .OrderBy(r => r.priority)
                    .ToList();
                if (matchingRules.Count == 0) return;

                var uiRoot = Traverse.Create(__instance).Field("uiTournamentPageRoot").GetValue<VisualElement>();
                if (uiRoot == null) return;

                List<VisualElement> rows = uiRoot.Query<VisualElement>(null, "tournament-page-prize-row").ToList();
                if (rows.Count == 0) return;

                var allStages = DataHandler.tournamentStages?.tournamentStages;
                if (allStages == null) return;

                long srcStartKey = srcStage.startDatetime != null
                    ? srcStage.startDatetime.year * 10000L + srcStage.startDatetime.month * 100L + srcStage.startDatetime.day
                    : 0L;

                foreach (var rule in matchingRules)
                {
                    var targetCandidates = allStages
                        .Where(s => s != null && rule.MatchesTarget(s.parentTemplate, s.stage, (int)s.regionEligibility))
                        .OrderBy(s =>
                        {
                            var d = s.startDatetime;
                            return d != null ? d.year * 10000L + d.month * 100L + d.day : long.MaxValue;
                        })
                        .ThenBy(s => s.id)
                        .ToList();

                    if (targetCandidates.Count == 0) continue;

                    var targetStage = targetCandidates.FirstOrDefault(s =>
                        s.startDatetime != null &&
                        (s.startDatetime.year * 10000L + s.startDatetime.month * 100L + s.startDatetime.day) >= srcStartKey)
                        ?? targetCandidates[0];

                    var targetTourn = targetStage.GetParentTournament();
                    if (targetTourn == null) continue;

                    string labelText = targetTourn.GetNumberOfStages() > 1
                        ? $"{targetTourn.name} — {targetStage.GetName()}"
                        : (targetTourn.name ?? targetStage.GetName());

                    for (int pos = rule.minPosition; pos <= rule.maxPosition; pos++)
                    {
                        int rowIdx = pos - 1;
                        if (rowIdx < 0 || rowIdx >= rows.Count) continue;

                        var advLabel = rows[rowIdx]?.Q<Label>("TournamentPrizeAdvance");
                        if (advLabel == null) continue;

                        bool isHiddenOrEmpty = advLabel.ClassListContains("hidden") || string.IsNullOrWhiteSpace(advLabel.text);
                        if (!isHiddenOrEmpty) continue;

                        advLabel.text = labelText;
                        advLabel.userData = targetStage.id;
                        advLabel.tooltip = "!tournamentStagePopup";
                        UIFunctions.RemoveColorClasses(advLabel);
                        advLabel.AddToClassList("color-white");
                        advLabel.RemoveFromClassList("hidden");
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[StageRepair] ShowTournamentPage qualifier label postfix failed: {ex.Message}");
            }
        }

        private static void RepairDanglingSponsorsInActiveSave()
        {
            var teams = DataHandler.teams?.teams;
            var tournaments = DataHandler.tournaments?.tournaments;
            if (teams == null || tournaments == null)
            {
                return;
            }

            List<Tournament> liveWithStages = null;
            int repairedCount = 0;

            foreach (var team in teams)
            {
                if (team?.sponsors == null || team.sponsors.Count == 0)
                {
                    continue;
                }

                foreach (var sponsor in team.sponsors)
                {
                    if (sponsor == null || sponsor.bonusTournamentId <= 0)
                    {
                        continue;
                    }
                    if (DataHandler.FindTournamentById(sponsor.bonusTournamentId) != null)
                    {
                        continue;
                    }

                    if (liveWithStages == null)
                    {
                        liveWithStages = tournaments
                            .Where(t =>
                            {
                                if (t == null || t.outdated) return false;
                                try
                                {
                                    var st = t.GetAllStages();
                                    return st != null && st.Count > 0;
                                }
                                catch
                                {
                                    return false;
                                }
                            })
                            .ToList();
                    }

                    if (liveWithStages.Count == 0)
                    {
                        break;
                    }

                    var usedIds = new HashSet<int>(
                        team.sponsors
                            .Where(s => s != null && s != sponsor && s.bonusTournamentId > 0)
                            .Select(s => s.bonusTournamentId));

                    Tournament replacement = null;
                    if (sponsor.potentialBonusTournamentTemplate > 0)
                    {
                        replacement = liveWithStages.FirstOrDefault(t =>
                            t.template == sponsor.potentialBonusTournamentTemplate && !usedIds.Contains(t.id));
                    }
                    if (replacement == null)
                    {
                        List<int> repRange = null;
                        try { repRange = sponsor.GetTournamentReputationRange(); } catch { }
                        int targetRep = sponsor.reputation * 2;
                        replacement = liveWithStages
                            .Where(t => !usedIds.Contains(t.id))
                            .OrderBy(t => repRange != null && repRange.Contains(t.reputation) ? 0 : 1)
                            .ThenBy(t => Math.Abs(t.reputation - targetRep))
                            .FirstOrDefault();
                    }
                    if (replacement == null)
                    {
                        replacement = liveWithStages[0];
                    }

                    sponsor.bonusTournamentId = replacement.id;
                    sponsor.potentialBonusTournamentTemplate = replacement.template;
                    try
                    {
                        var endDt = replacement.GetEndDatetime();
                        if (endDt != null)
                        {
                            var newDealEnd = endDt.Clone();
                            newDealEnd.AddMonth();
                            sponsor.dealLength = newDealEnd;
                        }
                    }
                    catch
                    {
                        // Leave existing dealLength untouched if tournament end date cannot be resolved.
                    }
                    repairedCount++;
                }
            }

            if (repairedCount > 0)
            {
                Plugin.Log?.LogInfo($"[SponsorRepair] Retargeted {repairedCount} sponsor(s) referencing missing/pruned tournaments to live events.");
            }
        }

        /// <summary>
        /// When RelaxQualifierOverlapHardStop is enabled, do not let a tournament's
        /// own linked qualifier/target tournament trigger a LAN hard-stop overlap block.
        /// </summary>
        [HarmonyPatch(typeof(Team), nameof(Team.HasOverlappingHardStopTournament))]
        [HarmonyPrefix]
        public static void HasOverlappingHardStopTournament_Prefix(
            TournamentStage baseTournamentStage,
            ref List<Tournament> potentialOverlaps)
        {
            if (!ExtensionRegistry.ShouldRelaxOverlap() || baseTournamentStage == null || potentialOverlaps == null || potentialOverlaps.Count == 0)
            {
                return;
            }

            int baseTemplate = baseTournamentStage.parentTemplate;
            List<Tournament> filtered = null;
            for (int i = 0; i < potentialOverlaps.Count; i++)
            {
                var other = potentialOverlaps[i];
                if (other != null && ExtensionRegistry.AreLinkedQualifierAndTarget(baseTemplate, other.template))
                {
                    if (filtered == null)
                    {
                        filtered = new List<Tournament>(potentialOverlaps.Count);
                        for (int j = 0; j < i; j++)
                        {
                            filtered.Add(potentialOverlaps[j]);
                        }
                    }
                    Plugin.LogVerbose($"Relaxing hard-stop overlap between linked templates {baseTemplate} <-> {other.template}.");
                }
                else if (filtered != null)
                {
                    filtered.Add(other);
                }
            }

            if (filtered != null)
            {
                potentialOverlaps = filtered;
            }
        }

        /// <summary>
        /// Guards EmailFunctions.PopulateAndSendMail against NullReferenceExceptions when a team
        /// receives a bye or advances into a bracket match whose opponent is still TBD (teamId == 0),
        /// or when CheckForMatchLinksToHandle emits an unset email.type for doubleBracket stages.
        /// </summary>
        [HarmonyPatch(typeof(EmailFunctions), nameof(EmailFunctions.PopulateAndSendMail))]
        [HarmonyPrefix]
        public static bool PopulateAndSendMail_Prefix(Email email)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (email == null)
            {
                return false;
            }

            if (email.type == EmailFunctions.EmailType.tournamentStageMatchupsSet)
            {
                var match = DataHandler.FindMatchById(email.matchId);
                if (match == null || match.team1Id <= 0 || match.team2Id <= 0)
                {
                    Plugin.LogVerbose($"[EmailGuard] Skipping tournamentStageMatchupsSet for match {email.matchId} (opponent still TBD).");
                    return false;
                }
                return true;
            }

            if (email.type == EmailFunctions.EmailType.tournamentProgressSingleBracket ||
                email.type == EmailFunctions.EmailType.tournamentProgressLeague ||
                email.type == EmailFunctions.EmailType.tournamentProgressSwiss)
            {
                var m1 = DataHandler.FindMatchById(email.matchId);
                var m2 = DataHandler.FindMatchById(email.match2Id);
                if (m1 == null || m2 == null || m1.team1Id <= 0 || m1.team2Id <= 0 || m2.team1Id <= 0 || m2.team2Id <= 0)
                {
                    Plugin.LogVerbose($"[EmailGuard] Skipping {email.type} (match1={email.matchId}, match2={email.match2Id}; TBD opponent).");
                    return false;
                }
                return true;
            }

            if (email.type == (EmailFunctions.EmailType)0 && email.tournamentStageId > 0 && email.matchId > 0)
            {
                var m2 = DataHandler.FindMatchById(email.match2Id);
                if (m2 != null && m2.team1Id > 0 && m2.team2Id > 0)
                {
                    email.type = EmailFunctions.EmailType.tournamentProgressSingleBracket;
                    return true;
                }
                Plugin.LogVerbose($"[EmailGuard] Skipping unset email.type for doubleBracket stage {email.tournamentStageId} (match2={email.match2Id} TBD).");
                return false;
            }

            return true;
        }

        /// <summary>
        /// Prevents Team.GetNextMatch from returning a bye match whose opponent slot is still TBD (0),
        /// which crashes DashboardManager.UpdateTopBarNextEvent on save load and during play.
        /// </summary>
        [HarmonyPatch(typeof(Team), nameof(Team.GetNextMatch))]
        [HarmonyPostfix]
        public static void GetNextMatch_ExcludeTbdOpponent_Postfix(Team __instance, ref Match __result)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            if (__instance == null || __result == null)
            {
                return;
            }
            if (__result.team1Id > 0 && __result.team2Id > 0 &&
                DataHandler.FindTeamById(__result.team1Id) != null &&
                DataHandler.FindTeamById(__result.team2Id) != null)
            {
                return;
            }

            var readyMatches = DataHandler.matches?.matches?.FindAll(x =>
                x != null &&
                x.ContainsTeam(__instance.id) &&
                !x.IsFinished() &&
                x.team1Id > 0 &&
                x.team2Id > 0 &&
                DataHandler.FindTeamById(x.team1Id) != null &&
                DataHandler.FindTeamById(x.team2Id) != null);

            if (readyMatches != null && readyMatches.Count > 1)
            {
                readyMatches.Sort((m1, m2) =>
                {
                    var d1 = m1.datetime;
                    var d2 = m2.datetime;
                    if (d1 == null && d2 == null) return 0;
                    if (d1 == null) return 1;
                    if (d2 == null) return -1;
                    int cmp = d1.year.CompareTo(d2.year);
                    if (cmp != 0) return cmp;
                    cmp = d1.month.CompareTo(d2.month);
                    if (cmp != 0) return cmp;
                    cmp = d1.day.CompareTo(d2.day);
                    return cmp != 0 ? cmp : d1.hour.CompareTo(d2.hour);
                });
            }

            __result = (readyMatches != null && readyMatches.Count > 0) ? readyMatches[0] : null;
            if (DataHandler.profile != null && __instance.id == DataHandler.profile.team)
            {
                DataHandler.profile.nextMatchId = __result != null ? __result.id : 0;
            }

            Plugin.LogVerbose($"[GetNextMatchGuard] Filtered TBD-opponent bye match for team {__instance.id}; next ready match id={__result?.id ?? 0}.");
        }

        [ThreadStatic]
        private static bool _inShowCalendar;

        [HarmonyPatch(typeof(DashboardManager), "ShowCalendar")]
        [HarmonyPrefix]
        public static void ShowCalendar_EnterGuard_Prefix()
        {
            _inShowCalendar = true;
        }

        [HarmonyPatch(typeof(DashboardManager), "ShowCalendar")]
        [HarmonyFinalizer]
        public static void ShowCalendar_ExitGuard_Finalizer()
        {
            _inShowCalendar = false;
        }

        /// <summary>
        /// Prevents NullReferenceException in DashboardManager.ShowCalendar when the user's team
        /// holds a Round-1 bye slot (team1Id == 0 or team2Id == 0, opponent TBD). Vanilla then
        /// cleanly falls through to its built-in "vs TBD" calendar renderer.
        /// </summary>
        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.FindMatchesByTeamAndDate))]
        [HarmonyPostfix]
        public static void FindMatchesByTeamAndDate_CalendarByeGuard_Postfix(ref List<Match> __result)
        {
            if (!_inShowCalendar || __result == null || __result.Count == 0)
            {
                return;
            }
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }

            __result.RemoveAll(m =>
                m == null ||
                m.team1Id <= 0 ||
                m.team2Id <= 0 ||
                DataHandler.FindTeamById(m.team1Id) == null ||
                DataHandler.FindTeamById(m.team2Id) == null);
        }

        /// <summary>
        /// Prevents DashboardManager.SimulateMatch -> MakeAiPick from freezing the entire game
        /// with a NullReferenceException if an unpopulated TBD match (team1Id == 0 or team2Id == 0)
        /// reaches simulation (e.g. a save copied without its .tmod.json sidecar).
        /// </summary>
        [HarmonyPatch(typeof(DashboardManager), nameof(DashboardManager.SimulateMatch))]
        [HarmonyPrefix]
        public static bool SimulateMatch_ZeroTeamGuard_Prefix(Match match)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return true;
            }
            if (match != null && (match.team1Id <= 0 || match.team2Id <= 0))
            {
                Plugin.Log?.LogWarning(
                    $"[Stability] Skipping SimulateMatch on match #{match.id} (stage #{match.tournamentId}, r={match.round}) " +
                    $"because a team slot is empty ({match.team1Id} vs {match.team2Id}).");
                return false;
            }
            return true;
        }
    }
}
