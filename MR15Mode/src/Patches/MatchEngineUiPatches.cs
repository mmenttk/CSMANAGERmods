using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;
using UiLabel = UnityEngine.UIElements.Label;

namespace MR15Mode.Patches
{
    [HarmonyPatch]
    internal static class MatchEngineUiPatches
    {
        /// <summary>
        /// Prevents 2-digit wide OT round scores (e.g. 20+) from wrapping vertically
        /// inside the narrow vanilla top scoreboard labels.
        /// </summary>
        [HarmonyPostfix]
        [HarmonyPatch(typeof(MatchEngineManager), "UpdateScoreBoard")]
        private static void UpdateScoreBoard_Postfix(VisualElement ___uiRoot)
        {
            if ((Plugin.EnableMod != null && !Plugin.EnableMod.Value) || ___uiRoot == null)
            {
                return;
            }

            StyleScoreLabel(___uiRoot.Q<UiLabel>("AttackingTeamScore"));
            StyleScoreLabel(___uiRoot.Q<UiLabel>("DefendingTeamScore"));
        }

        private static void StyleScoreLabel(UiLabel lbl)
        {
            if (lbl == null)
            {
                return;
            }

            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            lbl.style.flexShrink = 0;
            lbl.style.width = StyleKeyword.Auto;
            lbl.style.minWidth = 34;
            lbl.style.paddingLeft = 2;
            lbl.style.paddingRight = 2;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
        }
    }
}
