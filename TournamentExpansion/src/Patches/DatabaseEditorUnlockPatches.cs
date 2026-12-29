using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;
using UiLabel = UnityEngine.UIElements.Label;

namespace TournamentExpansion.Patches
{
    /// <summary>
    /// Unlocks editing Major (template 9) and League (templates 1-3) in the DB Editor,
    /// injects the "Double Elimination" stage format option, and triggers Expansion tab setup.
    /// </summary>
    [HarmonyPatch]
    public static class DatabaseEditorUnlockPatches
    {
        public static bool IsTemplateLocked(int template)
        {
            if (Plugin.EnableMod != null && Plugin.EnableMod.Value &&
                Plugin.EnableDatabaseEditorUnlocks != null && Plugin.EnableDatabaseEditorUnlocks.Value)
            {
                return false;
            }
            return template <= 3 || template == 9;
        }

        private static readonly FieldInfo TemplateField = AccessTools.Field(typeof(Tournament), nameof(Tournament.template));
        private static readonly MethodInfo IsLockedMethod = AccessTools.Method(typeof(DatabaseEditorUnlockPatches), nameof(IsTemplateLocked));

        /// <summary>
        /// Unlocks editing Major (template 9) and League (templates 1-3) basics &amp; stages in DatabaseEditorManager.ShowTournament.
        /// Preserves every branch label and stack invariant identically.
        /// </summary>
        [HarmonyPatch(typeof(DatabaseEditorManager), "ShowTournament")]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> ShowTournament_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            int patched = 0;

            for (int i = 0; i < codes.Count - 2; i++)
            {
                if (codes[i].LoadsField(TemplateField) &&
                    codes[i + 1].opcode == OpCodes.Ldc_I4_3 &&
                    (codes[i + 2].opcode == OpCodes.Ble || codes[i + 2].opcode == OpCodes.Ble_S))
                {
                    codes[i + 1].opcode = OpCodes.Call;
                    codes[i + 1].operand = IsLockedMethod;
                    codes[i + 2].opcode = codes[i + 2].opcode == OpCodes.Ble_S ? OpCodes.Brtrue_S : OpCodes.Brtrue;
                    patched++;
                }
                else if (codes[i].LoadsField(TemplateField) &&
                    codes[i + 1].opcode == OpCodes.Ldc_I4_S &&
                    codes[i + 1].operand is sbyte sb && sb == 9 &&
                    (codes[i + 2].opcode == OpCodes.Bne_Un || codes[i + 2].opcode == OpCodes.Bne_Un_S))
                {
                    codes[i + 1].opcode = OpCodes.Call;
                    codes[i + 1].operand = IsLockedMethod;
                    codes[i + 2].opcode = codes[i + 2].opcode == OpCodes.Bne_Un_S ? OpCodes.Brfalse_S : OpCodes.Brfalse;
                    patched++;
                }
            }

            if (patched == 0)
            {
                Plugin.Log?.LogWarning(
                    "[DatabaseEditor] ShowTournament_Transpiler matched 0 template lock checks! " +
                    "CS Manager may have updated ShowTournament IL — Major/League DB Editor unlocks may not apply.");
            }
            else
            {
                Plugin.Log?.LogInfo($"[DatabaseEditor] Patched {patched} template lock checks in ShowTournament.");
            }
            return codes;
        }

        /// <summary>
        /// Injects the "Double Elimination" stage format option into the overlay selector AND
        /// installs the native "Expansion" top sub-menu tab and sibling view container.
        /// </summary>
        [HarmonyPatch(typeof(DatabaseEditorManager), "Start")]
        [HarmonyPostfix]
        public static void Start_AddDoubleElimOption_Postfix(DatabaseEditorManager __instance)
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
                var uiOverlayRoot = trav.Field("uiOverlayRoot").GetValue<VisualElement>();
                var uiTournamentRoot = trav.Field("uiTournamentRoot").GetValue<VisualElement>();
                var uiTopBarRoot = trav.Field("uiTopBarRoot").GetValue<VisualElement>();
                if (uiOverlayRoot == null || uiTournamentRoot == null)
                {
                    return;
                }

                InjectDoubleElimFormatOption(__instance, trav, uiOverlayRoot, uiTournamentRoot);
                DatabaseEditorExpansionTabPatches.InjectExpansionSubMenuAndView(__instance, uiTopBarRoot, uiTournamentRoot);

                // Ensure vanilla sticker money TextFields never cap digit length
                var lowTf = uiTournamentRoot.Q<TextField>("DataEditorTournamentStickerMoneyLow");
                var highTf = uiTournamentRoot.Q<TextField>("DataEditorTournamentStickerMoneyHigh");
                if (lowTf != null) lowTf.maxLength = -1;
                if (highTf != null) highTf.maxLength = -1;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[DatabaseEditor] Failed in Start postfix: {ex}");
            }
        }

        private static void InjectDoubleElimFormatOption(
            DatabaseEditorManager manager,
            Traverse trav,
            VisualElement uiOverlayRoot,
            VisualElement uiTournamentRoot)
        {
            if (uiOverlayRoot.Q<VisualElement>("DataEditorOverlayStageDoubleBracket") != null)
            {
                return;
            }

            var leagueBtn = uiOverlayRoot.Q<VisualElement>("DataEditorOverlayStageLeague");
            if (leagueBtn?.parent == null)
            {
                return;
            }

            var doubleBtn = new VisualElement
            {
                name = "DataEditorOverlayStageDoubleBracket"
            };
            foreach (var cls in leagueBtn.GetClasses())
            {
                doubleBtn.AddToClassList(cls);
            }

            var label = new UiLabel("Double Elimination");
            var leagueLabel = leagueBtn.Q<UiLabel>();
            if (leagueLabel != null)
            {
                foreach (var cls in leagueLabel.GetClasses())
                {
                    label.AddToClassList(cls);
                }
            }
            else
            {
                label.style.color = Color.white;
            }
            doubleBtn.Add(label);

            var showTournamentMethod = AccessTools.Method(typeof(DatabaseEditorManager), "ShowTournament");
            doubleBtn.RegisterCallback<MouseUpEvent>(_ =>
            {
                var overlayStage = trav.Field("overlayStage").GetValue<TournamentStage>();
                if (overlayStage != null)
                {
                    overlayStage.formatType = TournamentStage.Format.doubleBracket;
                    int templateNum = uiTournamentRoot.userData is int t ? t : overlayStage.parentTemplate;
                    showTournamentMethod?.Invoke(manager, new object[] { templateNum, Enum.ToObject(showTournamentMethod.GetParameters()[1].ParameterType, 3) });
                }
            });

            leagueBtn.parent.Add(doubleBtn);
            Plugin.Log?.LogInfo("[DatabaseEditor] Added Double Elimination option to stage format overlay.");
        }
    }
}
