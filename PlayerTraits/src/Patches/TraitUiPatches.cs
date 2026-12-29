using System;
using HarmonyLib;
using PlayerTraits.Core;
using UnityEngine;
using UnityEngine.UIElements;
using UiLabel = UnityEngine.UIElements.Label;

namespace PlayerTraits.Patches
{
    [HarmonyPatch]
    public static class TraitUiPatches
    {
        private const string TraitsRowName = "PlayerTraitsRow";

        [HarmonyPatch(typeof(UIFunctions), nameof(UIFunctions.PopulatePlayerPage))]
        [HarmonyPostfix]
        public static void PopulatePlayerPage_Postfix(VisualElement root, Player player, bool matchEngine, bool tooltip)
        {
            if ((Plugin.EnableMod != null && !Plugin.EnableMod.Value) ||
                (Plugin.ShowProfileBadges != null && !Plugin.ShowProfileBadges.Value) ||
                root == null || player == null || tooltip || matchEngine)
            {
                return;
            }

            try
            {
                var existing = root.Q<VisualElement>(TraitsRowName);
                existing?.RemoveFromHierarchy();

                if (Plugin.RespectScoutingFogOfWar != null && Plugin.RespectScoutingFogOfWar.Value)
                {
                    int knowledge = 10;
                    try
                    {
                        knowledge = player.GetCurrentKnowledge();
                    }
                    catch
                    {
                        knowledge = 10;
                    }
                    if (knowledge < 6)
                    {
                        return;
                    }
                }

                var traits = TraitSnapshotBuilder.GetTraitsForPlayer(player);
                if (traits == null || traits.Count == 0)
                {
                    return;
                }

                var anchor = root.Q<VisualElement>("PlayerBioMediaTagline")
                             ?? root.Q<VisualElement>("PlayerAge")
                             ?? root.Q<VisualElement>("PlayerName");
                var parent = anchor?.parent;
                if (parent == null)
                {
                    return;
                }

                var row = new VisualElement { name = TraitsRowName };
                row.style.flexDirection = FlexDirection.Row;
                row.style.flexWrap = Wrap.Wrap;
                row.style.alignItems = Align.Center;
                row.style.marginTop = 2;
                row.style.marginBottom = 2;
                row.style.flexShrink = 0;

                foreach (var tid in traits)
                {
                    var def = TraitLogic.GetDefinition(tid);
                    var (fg, bg, border) = GetPolarityColors(def.Polarity);

                    var pill = new UiLabel(def.ShortBadge);
                    pill.style.fontSize = 9;
                    pill.style.unityFontStyleAndWeight = FontStyle.Bold;
                    pill.style.color = fg;
                    pill.style.backgroundColor = bg;
                    pill.style.paddingLeft = 5;
                    pill.style.paddingRight = 5;
                    pill.style.paddingTop = 1;
                    pill.style.paddingBottom = 1;
                    pill.style.marginRight = 4;
                    pill.style.marginBottom = 2;
                    pill.style.borderTopWidth = 1;
                    pill.style.borderBottomWidth = 1;
                    pill.style.borderLeftWidth = 1;
                    pill.style.borderRightWidth = 1;
                    pill.style.borderTopColor = border;
                    pill.style.borderBottomColor = border;
                    pill.style.borderLeftColor = border;
                    pill.style.borderRightColor = border;
                    pill.style.borderTopLeftRadius = 3;
                    pill.style.borderTopRightRadius = 3;
                    pill.style.borderBottomLeftRadius = 3;
                    pill.style.borderBottomRightRadius = 3;
                    pill.tooltip = $"{def.Name} ({def.Polarity})\n{def.Description}\nEffect: {def.EffectSummary}";
                    row.Add(pill);
                }

                int idx = parent.IndexOf(anchor);
                parent.Insert(Math.Min(idx + 1, parent.childCount), row);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"PlayerTraits UI error for player {player.id}: {ex}");
            }
        }

        private static (Color fg, Color bg, Color border) GetPolarityColors(TraitPolarity polarity)
        {
            switch (polarity)
            {
                case TraitPolarity.Elite:
                    return (
                        new Color(0.10f, 0.08f, 0.02f, 1f),
                        new Color(0.96f, 0.78f, 0.28f, 1f),
                        new Color(1.00f, 0.88f, 0.50f, 1f)
                    );
                case TraitPolarity.Positive:
                    return (
                        new Color(0.72f, 0.96f, 0.90f, 1f),
                        new Color(0.10f, 0.28f, 0.26f, 0.96f),
                        new Color(0.24f, 0.64f, 0.58f, 0.95f)
                    );
                case TraitPolarity.Mixed:
                    return (
                        new Color(1.00f, 0.86f, 0.62f, 1f),
                        new Color(0.32f, 0.20f, 0.08f, 0.96f),
                        new Color(0.72f, 0.48f, 0.18f, 0.95f)
                    );
                case TraitPolarity.Negative:
                default:
                    return (
                        new Color(1.00f, 0.72f, 0.72f, 1f),
                        new Color(0.34f, 0.11f, 0.12f, 0.96f),
                        new Color(0.72f, 0.24f, 0.26f, 0.95f)
                    );
            }
        }
    }
}
