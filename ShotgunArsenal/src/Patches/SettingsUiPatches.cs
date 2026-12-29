using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;
using UiLabel = UnityEngine.UIElements.Label;

namespace ShotgunArsenal.Patches
{
    [HarmonyPatch]
    internal static class SettingsUiPatches
    {
        private const string SectionName = "ShotgunArsenalSettingsSection";
        private const string EnableRowName = "ShotgunArsenalEnableRow";
        private const string EnableButtonName = "ShotgunArsenalEnableButton";
        private const string EnableValueName = "ShotgunArsenalEnableValue";
        private const string RateRowName = "ShotgunArsenalRateRow";
        private const string RateButtonName = "ShotgunArsenalRateButton";
        private const string RateValueName = "ShotgunArsenalRateValue";
        private const string HintName = "ShotgunArsenalSettingsHint";

        private static readonly Color SeparatorColor = new Color(1f, 1f, 1f, 0.12f);
        private static readonly Color HintColor = new Color(0.62f, 0.68f, 0.76f, 0.9f);

        private static readonly Color ActiveBg = new Color(0.12f, 0.36f, 0.24f, 0.95f);
        private static readonly Color ActiveBorder = new Color(0.30f, 0.78f, 0.52f, 1f);
        private static readonly Color ActiveText = new Color(0.90f, 0.98f, 0.93f, 1f);

        private static readonly Color RateActiveBg = new Color(0.16f, 0.22f, 0.30f, 0.95f);
        private static readonly Color RateActiveBorder = new Color(0.38f, 0.52f, 0.68f, 1f);
        private static readonly Color RateActiveText = new Color(0.92f, 0.95f, 0.98f, 1f);

        private static readonly Color InactiveBg = new Color(0.18f, 0.20f, 0.24f, 0.95f);
        private static readonly Color InactiveBorder = new Color(0.36f, 0.40f, 0.46f, 1f);
        private static readonly Color InactiveText = new Color(0.76f, 0.80f, 0.86f, 1f);

        [HarmonyPostfix]
        [HarmonyPatch(typeof(PauseFunctions), nameof(PauseFunctions.ShowSettings))]
        private static void ShowSettings_Postfix(PauseFunctions __instance)
        {
            if (__instance == null || __instance.root == null)
            {
                return;
            }

            VisualElement container = __instance.root.Q<VisualElement>("SettingsRightSideMatchEngineContainer");
            if (container == null)
            {
                return;
            }

            VisualElement parent = container.Q<VisualElement>("MatchEngineSettingsParent") ?? container;
            VisualElement section = parent.Q<VisualElement>(SectionName);
            if (section == null)
            {
                section = BuildSection();
                parent.Add(section);
            }

            RefreshUi(section);
        }

        private static VisualElement BuildSection()
        {
            var section = new VisualElement { name = SectionName };
            section.style.marginTop = 10;
            section.style.paddingTop = 10;
            section.style.borderTopWidth = 1;
            section.style.borderTopColor = SeparatorColor;

            // Row 1: Use Shotguns toggle
            var enableRow = new VisualElement { name = EnableRowName };
            enableRow.AddToClassList("row");
            enableRow.AddToClassList("mb-inside");

            var enableTitle = new UiLabel("Use Shotguns")
            {
                pickingMode = PickingMode.Ignore
            };
            enableTitle.AddToClassList("text-standard");
            enableTitle.AddToClassList("mtb-auto");
            enableTitle.AddToClassList("settings-title");
            enableRow.Add(enableTitle);

            var enableBtn = CreatePillButton(EnableButtonName, EnableValueName);
            enableBtn.RegisterCallback<ClickEvent>(_ =>
            {
                if (Plugin.EnableMod == null)
                {
                    return;
                }

                bool next = !Plugin.EnableMod.Value;
                Plugin.EnableMod.Value = next;
                Plugin.Instance?.Config.Save();
                RefreshUi(section);

                Plugin.Log?.LogInfo(next
                    ? "[Shotguns] Use Shotguns ENABLED via Settings."
                    : "[Shotguns] Use Shotguns DISABLED via Settings (vanilla buys).");
            });
            enableRow.Add(enableBtn);
            section.Add(enableRow);

            // Row 2: Shotgun Buy Rate selector
            var rateRow = new VisualElement { name = RateRowName };
            rateRow.AddToClassList("row");
            rateRow.AddToClassList("mb-inside");

            var rateTitle = new UiLabel("Shotgun Buy Rate")
            {
                pickingMode = PickingMode.Ignore
            };
            rateTitle.AddToClassList("text-standard");
            rateTitle.AddToClassList("mtb-auto");
            rateTitle.AddToClassList("settings-title");
            rateRow.Add(rateTitle);

            var rateBtn = CreatePillButton(RateButtonName, RateValueName);
            rateBtn.RegisterCallback<ClickEvent>(_ =>
            {
                if (Plugin.BuyFrequencyMultiplier == null)
                {
                    return;
                }

                float current = Plugin.BuyFrequencyMultiplier.Value;
                float next = current < 0.75f ? 1.0f : (current < 1.25f ? 1.5f : 0.5f);
                Plugin.BuyFrequencyMultiplier.Value = next;
                Plugin.Instance?.Config.Save();
                RefreshUi(section);

                Plugin.Log?.LogInfo($"[Shotguns] Shotgun Buy Rate set to {next:F1}x via Settings.");
            });
            rateRow.Add(rateBtn);
            section.Add(rateRow);

            // Hint label
            var hint = new UiLabel("Changes apply to the next round/match. Saved to com.csmanager.shotgunarsenal.cfg.")
            {
                name = HintName,
                pickingMode = PickingMode.Ignore
            };
            hint.style.fontSize = 11;
            hint.style.color = HintColor;
            hint.style.marginTop = 2;
            section.Add(hint);

            return section;
        }

        private static VisualElement CreatePillButton(string buttonName, string valueLabelName)
        {
            var btn = new VisualElement { name = buttonName };
            btn.AddToClassList("row");
            btn.AddToClassList("hover-effect");
            btn.AddToClassList("standard-click");
            btn.AddToClassList("ml-auto");
            btn.AddToClassList("mtb-auto");

            btn.style.minWidth = 148;
            btn.style.height = 28;
            btn.style.paddingLeft = 10;
            btn.style.paddingRight = 10;
            btn.style.borderTopLeftRadius = 4;
            btn.style.borderTopRightRadius = 4;
            btn.style.borderBottomLeftRadius = 4;
            btn.style.borderBottomRightRadius = 4;
            btn.style.borderTopWidth = 1;
            btn.style.borderBottomWidth = 1;
            btn.style.borderLeftWidth = 1;
            btn.style.borderRightWidth = 1;
            btn.style.justifyContent = Justify.Center;
            btn.style.alignItems = Align.Center;

            var valueLabel = new UiLabel
            {
                name = valueLabelName,
                pickingMode = PickingMode.Ignore
            };
            valueLabel.style.fontSize = 13;
            valueLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            valueLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.Add(valueLabel);

            return btn;
        }

        private static void RefreshUi(VisualElement section)
        {
            if (section == null)
            {
                return;
            }

            bool active = Plugin.IsActive;
            float rate = Plugin.BuyFrequencyMultiplier?.Value ?? 1.0f;

            var enableBtn = section.Q<VisualElement>(EnableButtonName);
            var enableValue = section.Q<UiLabel>(EnableValueName);
            var rateRow = section.Q<VisualElement>(RateRowName);
            var rateBtn = section.Q<VisualElement>(RateButtonName);
            var rateValue = section.Q<UiLabel>(RateValueName);

            string rateLabel = rate < 0.75f
                ? $"Low ({rate:F1}x)"
                : (rate < 1.25f ? $"Pro ({rate:F1}x)" : $"High ({rate:F1}x)");

            if (active)
            {
                ApplyPillStyle(enableBtn, enableValue, ActiveBg, ActiveBorder, ActiveText);
                if (enableValue != null)
                {
                    enableValue.text = "ON (Shotguns)";
                }

                if (rateRow != null)
                {
                    rateRow.style.opacity = 1f;
                }

                ApplyPillStyle(rateBtn, rateValue, RateActiveBg, RateActiveBorder, RateActiveText);
                if (rateValue != null)
                {
                    rateValue.text = rateLabel;
                }
            }
            else
            {
                ApplyPillStyle(enableBtn, enableValue, InactiveBg, InactiveBorder, InactiveText);
                if (enableValue != null)
                {
                    enableValue.text = "OFF (Vanilla)";
                }

                if (rateRow != null)
                {
                    rateRow.style.opacity = 0.45f;
                }

                ApplyPillStyle(rateBtn, rateValue, InactiveBg, InactiveBorder, InactiveText);
                if (rateValue != null)
                {
                    rateValue.text = rateLabel;
                }
            }
        }

        private static void ApplyPillStyle(VisualElement btn, UiLabel label, Color bg, Color border, Color text)
        {
            if (btn != null)
            {
                btn.style.backgroundColor = bg;
                btn.style.borderTopColor = border;
                btn.style.borderBottomColor = border;
                btn.style.borderLeftColor = border;
                btn.style.borderRightColor = border;
            }

            if (label != null)
            {
                label.style.color = text;
            }
        }
    }
}
