using System;
using System.Linq;
using HarmonyLib;
using TournamentExpansion.Core;
using TournamentExpansion.Models;
using UnityEngine.UIElements;
using UiLabel = UnityEngine.UIElements.Label;

namespace TournamentExpansion.Patches
{
    /// <summary>
    /// Synchronizes Expansion tab visibility when switching DB Editor tabs/tournaments
    /// and injects native-styled expansion rows into Stages tab cards (with listener deduplication).
    /// </summary>
    [HarmonyPatch]
    public static class DatabaseEditorStagesPatches
    {
        private const string StagePanelName = "TModStagePanel";
        private const string Cap64Sentinel = "TModCap64";

        private static readonly string[] StageModeOrder =
        {
            StageModes.Default,
            StageModes.LeagueWithByes,
            StageModes.SingleElimWithByes,
            StageModes.FullDoubleElim,
            StageModes.GslDoubleElim
        };

        [HarmonyPatch(typeof(DatabaseEditorManager), "ShowTournament")]
        [HarmonyPostfix]
        public static void ShowTournament_InjectExpansionPanels_Postfix(
            DatabaseEditorManager __instance,
            int templateNumber,
            object tournamentMenu)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            if (Plugin.EnableDatabaseEditorUnlocks != null && !Plugin.EnableDatabaseEditorUnlocks.Value)
            {
                return;
            }

            try
            {
                var trav = Traverse.Create(__instance);
                var uiTournamentRoot = trav.Field("uiTournamentRoot").GetValue<VisualElement>();
                var uiTopBarRoot = trav.Field("uiTopBarRoot").GetValue<VisualElement>();
                if (uiTournamentRoot == null)
                {
                    return;
                }

                // Always hide Expansion view & deselect its tab whenever vanilla ShowTournament runs
                uiTournamentRoot.Q<VisualElement>(DatabaseEditorExpansionTabPatches.ExpansionViewName)?.AddToClassList("hidden");
                uiTopBarRoot?.Q<VisualElement>(DatabaseEditorExpansionTabPatches.ExpansionSubMenuName)?.RemoveFromClassList("selected");

                var tournament = DataHandler.FindTournamentByTemplate(templateNumber);
                if (tournament == null)
                {
                    return;
                }

                int menu = 0;
                if (tournamentMenu != null)
                {
                    menu = Convert.ToInt32(tournamentMenu);
                }
                if (menu == 0)
                {
                    var curMenu = trav.Field("activeTournamentMenu").GetValue();
                    if (curMenu != null)
                    {
                        menu = Convert.ToInt32(curMenu);
                    }
                }

                if (menu == 3)
                {
                    BuildStagesPanels(uiTournamentRoot, tournament);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[DatabaseEditor] Failed in ShowTournament postfix: {ex}");
            }
        }

        private static void BuildStagesPanels(VisualElement uiTournamentRoot, Tournament tournament)
        {
            var parent = uiTournamentRoot.Q<VisualElement>("DataEditorTournamentStagesParent");
            if (parent == null)
            {
                return;
            }

            var stages = DataHandler.tournamentStages.tournamentStages
                .Where(x => x != null && x.parentTemplate == tournament.template)
                .OrderBy(ts => ts.stage)
                .ToList();

            var cards = parent.Children().ToList();
            int count = Math.Min(stages.Count, cards.Count);

            for (int i = 0; i < count; i++)
            {
                var localStage = stages[i];
                var card = cards[i];

                var old = card.Q<VisualElement>(StagePanelName);
                old?.RemoveFromHierarchy();

                // Allow participant counts up to 64 (vanilla clamps 1..32) — sentinel prevents duplicate listeners
                var partField = card.Q<TextField>("DataEditorStageParticipants");
                if (partField != null && !(partField.userData is string tag && tag == Cap64Sentinel))
                {
                    partField.userData = Cap64Sentinel;
                    partField.RegisterCallback<FocusOutEvent>(_ =>
                    {
                        if (int.TryParse(partField.value, out int pv))
                        {
                            pv = Math.Clamp(pv, 2, 64);
                            localStage.numberOfParticipants = pv;
                            partField.value = pv.ToString();
                        }
                    });
                }

                if (localStage.stage <= 0)
                {
                    continue;
                }

                var cfg = ExtensionRegistry.GetOrCreateDatabaseStageConfig(localStage.parentTemplate, localStage.stage, (int)localStage.regionEligibility);

                var section = new VisualElement { name = StagePanelName };
                section.style.marginTop = 10;
                section.style.marginBottom = 4;

                var divider = new VisualElement();
                divider.style.height = 1;
                divider.style.backgroundColor = DatabaseEditorExpansionTabPatches.BorderSubtle;
                divider.style.marginBottom = 8;
                section.Add(divider);

                var header = new UiLabel("EXPANSION OPTIONS");
                header.AddToClassList("small-text-title");
                header.style.color = DatabaseEditorExpansionTabPatches.AccentBlue;
                header.style.marginBottom = 6;
                section.Add(header);

                var customNameTf = DatabaseEditorExpansionTabPatches.CreateNativeTextField(
                    uiTournamentRoot, cfg.customName ?? "", "e.g. Stage 3, Closed Qualifier", 260);
                customNameTf.RegisterValueChangedCallback(e => cfg.customName = e.newValue);
                section.Add(DatabaseEditorExpansionTabPatches.CreateStageRow("Custom Stage Name", customNameTf));

                var (modeDd, modeLabel) = DatabaseEditorExpansionTabPatches.CreateNativeDropdown(
                    uiTournamentRoot, GetModeLabel(cfg.mode), 260);
                modeDd.RegisterCallback<MouseUpEvent>(_ =>
                {
                    int idx = Array.IndexOf(StageModeOrder, cfg.mode);
                    cfg.mode = StageModeOrder[(idx + 1) % StageModeOrder.Length];
                    modeLabel.text = GetModeLabel(cfg.mode);
                });
                section.Add(DatabaseEditorExpansionTabPatches.CreateStageRow("Expansion Mode", modeDd));

                var advTf = DatabaseEditorExpansionTabPatches.CreateNativeIntField(
                    uiTournamentRoot, cfg.advanceCountPerGroup, 80, v => cfg.advanceCountPerGroup = Math.Max(1, v));
                var gfWrap = new VisualElement();
                gfWrap.style.flexDirection = FlexDirection.Row;
                gfWrap.style.alignItems = Align.Center;
                gfWrap.style.marginLeft = 20;

                var gfLabel = new UiLabel("GRAND FINAL");
                gfLabel.AddToClassList("small-text-title");
                gfLabel.AddToClassList("mtb-auto");
                gfLabel.style.fontSize = 12;
                gfLabel.style.color = DatabaseEditorExpansionTabPatches.TextLabel;
                gfLabel.style.marginRight = 10;
                gfWrap.Add(gfLabel);

                var gfSwitch = DatabaseEditorExpansionTabPatches.CreateNativeToggleSwitch(
                    cfg.playGrandFinal, val => cfg.playGrandFinal = val);
                gfWrap.Add(gfSwitch);

                section.Add(DatabaseEditorExpansionTabPatches.CreateStageRow("Advance / Group", advTf, gfWrap));

                var roundNamesTf = DatabaseEditorExpansionTabPatches.CreateNativeTextField(
                    uiTournamentRoot,
                    TournamentHarnessLogic.FormatCustomRoundNames(cfg.customRoundNames),
                    "1=Round of 12, 2=Quarter Finals",
                    260);
                roundNamesTf.RegisterValueChangedCallback(e =>
                    cfg.customRoundNames = TournamentHarnessLogic.ParseCustomRoundNames(e.newValue));
                section.Add(DatabaseEditorExpansionTabPatches.CreateStageRow("Custom Rounds", roundNamesTf));

                card.Add(section);
            }
        }

        private static string GetModeLabel(string m) => m switch
        {
            StageModes.LeagueWithByes => "League w/ Byes",
            StageModes.SingleElimWithByes => "Single Elim w/ Byes",
            StageModes.FullDoubleElim => "Full Double Elim",
            StageModes.GslDoubleElim => "GSL Double Elim",
            _ => "Default"
        };
    }
}
