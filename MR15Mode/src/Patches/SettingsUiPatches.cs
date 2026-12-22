using System.Globalization;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;
using UiLabel = UnityEngine.UIElements.Label;

namespace MR15Mode.Patches
{
    [HarmonyPatch]
    internal static class SettingsUiPatches
    {
        private const string SectionName = "Mr15ModeSettingsSection";
        private const string FormatRowName = "Mr15ModeFormatRow";
        private const string FormatButtonName = "Mr15ModeFormatButton";
        private const string FormatValueName = "Mr15ModeFormatValue";
        private const string OtMoneyRowName = "Mr15ModeOtMoneyRow";
        private const string OtMoneyButtonName = "Mr15ModeOtMoneyButton";
        private const string OtMoneyValueName = "Mr15ModeOtMoneyValue";
        private const string HintName = "Mr15ModeSettingsHint";

        private static readonly Color SeparatorColor = new Color(1f, 1f, 1f, 0.12f);
        private static readonly Color HintColor = new Color(0.62f, 0.68f, 0.76f, 0.9f);

        private static readonly Color ActiveBg = new Color(0.12f, 0.36f, 0.24f, 0.95f);
        private static readonly Color ActiveBorder = new Color(0.30f, 0.78f, 0.52f, 1f);
        private static readonly Color ActiveText = new Color(0.90f, 0.98f, 0.93f, 1f);

        private static readonly Color CashActiveBg = new Color(0.16f, 0.22f, 0.30f, 0.95f);
        private static readonly Color CashActiveBorder = new Color(0.38f, 0.52f, 0.68f, 1f);
        private static readonly Color CashActiveText = new Color(0.92f, 0.95f, 0.98f, 1f);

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

            // Row 1: MR15 Classic Mode toggle
            var formatRow = new VisualElement { name = FormatRowName };
            formatRow.AddToClassList("row");
            formatRow.AddToClassList("mb-inside");

            var formatTitle = new UiLabel("MR15 Classic Mode")
            {
                pickingMode = PickingMode.Ignore
            };
            formatTitle.AddToClassList("text-standard");
            formatTitle.AddToClassList("mtb-auto");
            formatTitle.AddToClassList("settings-title");
            formatRow.Add(formatTitle);

            var formatBtn = CreatePillButton(FormatButtonName, FormatValueName);
            formatBtn.RegisterCallback<ClickEvent>(_ =>
            {
                if (Plugin.EnableMod == null)
                {
                    return;
                }

                bool next = !Plugin.EnableMod.Value;
                Plugin.EnableMod.Value = next;
                if (next && Plugin.RoundsPerHalf != null && Plugin.RoundsPerHalf.Value == 12)
                {
                    Plugin.RoundsPerHalf.Value = 15;
                }

                Plugin.Instance?.Config.Save();
                RefreshUi(section);

                int rph = Plugin.RoundsPerHalf?.Value ?? 15;
                Plugin.Log?.LogInfo(next
                    ? $"MR15 Classic Mode ENABLED via Settings (MR{rph}, first to {rph + 1})."
                    : "MR15 Classic Mode DISABLED via Settings (vanilla MR12).");
            });
            formatRow.Add(formatBtn);
            section.Add(formatRow);

            // Row 2: Overtime Start Cash toggle
            var otRow = new VisualElement { name = OtMoneyRowName };
            otRow.AddToClassList("row");
            otRow.AddToClassList("mb-inside");

            var otTitle = new UiLabel("MR15 Overtime Start Cash")
            {
                pickingMode = PickingMode.Ignore
            };
            otTitle.AddToClassList("text-standard");
            otTitle.AddToClassList("mtb-auto");
            otTitle.AddToClassList("settings-title");
            otRow.Add(otTitle);

            var otBtn = CreatePillButton(OtMoneyButtonName, OtMoneyValueName);
            otBtn.RegisterCallback<ClickEvent>(_ =>
            {
                if (Plugin.OvertimeStartMoney == null)
                {
                    return;
                }

                int next = Plugin.OvertimeStartMoney.Value == 10000 ? 16000 : 10000;
                Plugin.OvertimeStartMoney.Value = next;
                Plugin.Instance?.Config.Save();
                RefreshUi(section);

                Plugin.Log?.LogInfo($"MR15 Overtime Start Cash set to ${next.ToString("N0", CultureInfo.InvariantCulture)} via Settings.");
            });
            otRow.Add(otBtn);
            section.Add(otRow);

            // Hint label
            var hint = new UiLabel("Changes apply to newly started maps. Saved to com.csmanager.mr15mode.cfg.")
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
            int rph = Plugin.RoundsPerHalf?.Value ?? 15;
            int otMoney = Plugin.OvertimeStartMoney?.Value ?? 10000;

            var formatBtn = section.Q<VisualElement>(FormatButtonName);
            var formatValue = section.Q<UiLabel>(FormatValueName);
            var otRow = section.Q<VisualElement>(OtMoneyRowName);
            var otBtn = section.Q<VisualElement>(OtMoneyButtonName);
            var otValue = section.Q<UiLabel>(OtMoneyValueName);

            if (active)
            {
                ApplyPillStyle(formatBtn, formatValue, ActiveBg, ActiveBorder, ActiveText);
                if (formatValue != null)
                {
                    formatValue.text = $"MR{rph} (First to {rph + 1})";
                }

                if (otRow != null)
                {
                    otRow.style.opacity = 1f;
                }

                ApplyPillStyle(otBtn, otValue, CashActiveBg, CashActiveBorder, CashActiveText);
                if (otValue != null)
                {
                    otValue.text = $"${otMoney.ToString("N0", CultureInfo.InvariantCulture)}";
                }
            }
            else
            {
                ApplyPillStyle(formatBtn, formatValue, InactiveBg, InactiveBorder, InactiveText);
                if (formatValue != null)
                {
                    formatValue.text = "MR12 (Vanilla)";
                }

                if (otRow != null)
                {
                    otRow.style.opacity = 0.45f;
                }

                ApplyPillStyle(otBtn, otValue, InactiveBg, InactiveBorder, InactiveText);
                if (otValue != null)
                {
                    otValue.text = "$16,000 (Vanilla)";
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
