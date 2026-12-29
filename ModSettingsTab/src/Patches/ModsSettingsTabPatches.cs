using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using ModSettingsTab.Core;
using UnityEngine;
using UnityEngine.UIElements;
using UiLabel = UnityEngine.UIElements.Label;

namespace ModSettingsTab.Patches
{
    [HarmonyPatch]
    public static class ModsSettingsTabPatches
    {
        private const string ModsTabButtonName = "SettingsMods";
        private const string ModsRightContainerName = "SettingsRightSideModsContainer";

        private static readonly string[] VanillaLeftTabs =
        {
            "SettingsGeneral",
            "SettingsVideo",
            "SettingsAudio",
            "SettingsControls",
            "SettingsMatchEngine",
            "SettingsGameBalance",
            "SettingsWeapons"
        };

        private static readonly string[] VanillaRightContainers =
        {
            "SettingsRightSideGeneralContainer",
            "SettingsRightSideVideoContainer",
            "SettingsRightSideAudioContainer",
            "SettingsRightSideControlsContainer",
            "SettingsRightSideMatchEngineContainer",
            "SettingsRightSideGameBalanceContainer",
            "SettingsRightSideWeaponsContainer"
        };

        private static readonly HashSet<string> CollapsedPluginGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static string _searchText = "";
        private static bool _showDebug;
        private static bool _allCollapsed;
        private static ScrollView _modsScroll;
        private static PauseFunctions _activePause;

        private static readonly Color CardBg = new Color(0.09f, 0.12f, 0.17f, 0.96f);
        private static readonly Color CardHeaderBg = new Color(0.13f, 0.17f, 0.24f, 1f);
        private static readonly Color CardBorder = new Color(0.22f, 0.29f, 0.40f, 0.95f);
        private static readonly Color OnBg = new Color(0.12f, 0.40f, 0.26f, 1f);
        private static readonly Color OnBorder = new Color(0.30f, 0.80f, 0.54f, 1f);
        private static readonly Color OffBg = new Color(0.20f, 0.22f, 0.27f, 1f);
        private static readonly Color OffBorder = new Color(0.38f, 0.42f, 0.48f, 1f);
        private static readonly Color AccentGold = new Color(0.95f, 0.78f, 0.30f, 1f);
        private static readonly Color TextPrimary = new Color(0.92f, 0.95f, 0.98f, 1f);
        private static readonly Color TextMuted = new Color(0.64f, 0.72f, 0.82f, 1f);

        [HarmonyPatch(typeof(PauseFunctions), nameof(PauseFunctions.ShowSettings))]
        [HarmonyPostfix]
        public static void ShowSettings_Postfix(PauseFunctions __instance)
        {
            try
            {
                if (Plugin.EnableMod != null && !Plugin.EnableMod.Value) return;
                if (__instance == null || __instance.root == null) return;

                _activePause = __instance;
                EnsureModsTabAndContainer(__instance);

                // Whenever vanilla ShowSettings displays a vanilla tab, hide our Mods tab
                var modsContainer = __instance.root.Q<VisualElement>(ModsRightContainerName);
                var modsBtn = __instance.root.Q<VisualElement>(ModsTabButtonName);
                modsContainer?.AddToClassList("hidden");
                modsBtn?.RemoveFromClassList("selected");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"ModSettingsTab ShowSettings_Postfix error: {ex}");
            }
        }

        private static void EnsureModsTabAndContainer(PauseFunctions pf)
        {
            var root = pf.root;
            if (root == null) return;

            // Left tab button
            var existingBtn = root.Q<VisualElement>(ModsTabButtonName);
            if (existingBtn == null)
            {
                var weaponsTab = root.Q<VisualElement>("SettingsWeapons");
                var tabParent = weaponsTab?.parent;
                if (tabParent != null)
                {
                    var modsBtn = new VisualElement { name = ModsTabButtonName };
                    foreach (var cls in weaponsTab.GetClasses())
                    {
                        if (!string.Equals(cls, "selected", StringComparison.Ordinal))
                        {
                            modsBtn.AddToClassList(cls);
                        }
                    }

                    var srcLbl = weaponsTab.Q<UiLabel>();
                    var lbl = new UiLabel("Mods") { pickingMode = PickingMode.Ignore };
                    if (srcLbl != null)
                    {
                        foreach (var cls in srcLbl.GetClasses())
                        {
                            lbl.AddToClassList(cls);
                        }
                    }
                    else
                    {
                        lbl.style.fontSize = 14;
                        lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    }
                    lbl.style.color = AccentGold;
                    modsBtn.Add(lbl);

                    modsBtn.RegisterCallback<MouseUpEvent>(_ => OpenModsSettingsTab(pf));
                    int idx = tabParent.IndexOf(weaponsTab);
                    tabParent.Insert(Math.Min(idx + 1, tabParent.childCount), modsBtn);
                }
            }

            // Right container panel
            var existingContainer = root.Q<VisualElement>(ModsRightContainerName);
            if (existingContainer == null)
            {
                var refContainer = root.Q<VisualElement>("SettingsRightSideMatchEngineContainer")
                                   ?? root.Q<VisualElement>("SettingsRightSideWeaponsContainer");
                var host = refContainer?.parent;
                if (host != null)
                {
                    var container = new VisualElement { name = ModsRightContainerName };
                    foreach (var cls in refContainer.GetClasses())
                    {
                        container.AddToClassList(cls);
                    }
                    container.AddToClassList("hidden");
                    container.style.flexDirection = FlexDirection.Column;
                    container.style.flexGrow = 1;
                    container.style.minHeight = 0;
                    host.Add(container);
                }
            }
        }

        private static void OpenModsSettingsTab(PauseFunctions pf)
        {
            if (pf?.root == null) return;
            _activePause = pf;
            var root = pf.root;

            foreach (var name in VanillaRightContainers)
            {
                root.Q<VisualElement>(name)?.AddToClassList("hidden");
            }
            foreach (var name in VanillaLeftTabs)
            {
                root.Q<VisualElement>(name)?.RemoveFromClassList("selected");
            }

            var container = root.Q<VisualElement>(ModsRightContainerName);
            var tabBtn = root.Q<VisualElement>(ModsTabButtonName);
            if (container == null) return;

            tabBtn?.AddToClassList("selected");
            container.RemoveFromClassList("hidden");

            BuildModsPanel(container);
        }

        private static void BuildModsPanel(VisualElement container)
        {
            container.Clear();
            container.style.paddingLeft = 12;
            container.style.paddingRight = 12;
            container.style.paddingTop = 10;
            container.style.paddingBottom = 10;

            var plugins = GetLoadedTargetPlugins();

            // Header bar
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.flexWrap = Wrap.Wrap;
            header.style.alignItems = Align.Center;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.flexShrink = 0;
            header.style.marginBottom = 6;

            var titleRow = new VisualElement();
            titleRow.style.flexDirection = FlexDirection.Row;
            titleRow.style.alignItems = Align.Center;

            var title = new UiLabel("MOD SETTINGS");
            title.style.fontSize = 18;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = AccentGold;
            title.style.marginRight = 8;
            titleRow.Add(title);

            var countPill = MakePill($"{plugins.Count} Mods Loaded", new Color(0.86f, 0.92f, 0.98f, 1f), new Color(0.16f, 0.24f, 0.34f, 1f));
            titleRow.Add(countPill);
            header.Add(titleRow);

            var controls = new VisualElement();
            controls.style.flexDirection = FlexDirection.Row;
            controls.style.alignItems = Align.Center;

            var search = new TextField { value = _searchText };
            search.style.width = 180;
            search.style.marginRight = 6;
            search.tooltip = "Filter mods or settings by name or description";
            search.RegisterValueChangedCallback(evt =>
            {
                _searchText = evt.newValue ?? "";
                RenderModCards();
            });
            controls.Add(search);

            var debugBtn = MakeSmallToggleButton(_showDebug ? "Debug: ON" : "Debug: OFF", _showDebug, () =>
            {
                _showDebug = !_showDebug;
                BuildModsPanel(container);
            });
            debugBtn.style.marginRight = 6;
            controls.Add(debugBtn);

            var collapseBtn = MakeActionButton(_allCollapsed ? "Expand All" : "Collapse All", () =>
            {
                _allCollapsed = !_allCollapsed;
                CollapsedPluginGuids.Clear();
                if (_allCollapsed)
                {
                    foreach (var p in plugins)
                    {
                        CollapsedPluginGuids.Add(p.Metadata.GUID);
                    }
                }
                BuildModsPanel(container);
            });
            controls.Add(collapseBtn);

            header.Add(controls);
            container.Add(header);

            // Info strip
            var info = new UiLabel("Changes save instantly to BepInEx/config/*.cfg. Feature toggles apply live; master plugin EnableMod switches apply after restart.");
            info.style.fontSize = 11;
            info.style.color = TextMuted;
            info.style.flexShrink = 0;
            info.style.marginBottom = 8;
            container.Add(info);

            // Scroll body
            _modsScroll = new ScrollView(ScrollViewMode.Vertical);
            _modsScroll.style.flexGrow = 1;
            _modsScroll.style.minHeight = 0;
            _modsScroll.style.overflow = Overflow.Hidden;
            _modsScroll.style.paddingRight = 4;
            container.Add(_modsScroll);

            RenderModCards();
        }

        private static void RenderModCards()
        {
            if (_modsScroll == null) return;
            _modsScroll.Clear();

            var plugins = GetLoadedTargetPlugins();
            int renderedCards = 0;

            foreach (var info in plugins)
            {
                var config = info.Instance?.Config;
                if (config == null) continue;

                var allEntries = config.ToList();
                ConfigEntryBase masterEntry = null;
                var visibleEntries = new List<(ConfigEntryBase Entry, ModSettingDescriptor Desc)>();

                foreach (var kv in allEntries)
                {
                    var def = kv.Key;
                    var entry = kv.Value;
                    if (def == null || entry == null) continue;

                    var desc = new ModSettingDescriptor
                    {
                        PluginGuid = info.Metadata.GUID,
                        PluginName = info.Metadata.Name,
                        PluginVersion = info.Metadata.Version?.ToString() ?? "",
                        Section = def.Section ?? "General",
                        Key = def.Key ?? "",
                        DisplayLabel = ModSettingsLogic.FormatSettingLabel(def.Key),
                        Description = entry.Description?.Description ?? "",
                        ValueTypeName = entry.SettingType?.Name ?? "",
                        IsMasterEnable = ModSettingsLogic.IsMasterEnableKey(def.Key) && entry.SettingType == typeof(bool),
                        IsDebug = ModSettingsLogic.IsDebugSectionOrKey(def.Section, def.Key)
                    };

                    if (desc.IsMasterEnable)
                    {
                        masterEntry = entry;
                        continue;
                    }

                    if (ModSettingsLogic.MatchesFilter(desc, _searchText, _showDebug))
                    {
                        visibleEntries.Add((entry, desc));
                    }
                }

                bool headerMatchesSearch = string.IsNullOrWhiteSpace(_searchText) ||
                                           info.Metadata.Name.IndexOf(_searchText.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
                if (visibleEntries.Count == 0 && !headerMatchesSearch)
                {
                    continue;
                }
                if (visibleEntries.Count == 0 && masterEntry == null)
                {
                    continue;
                }

                renderedCards++;
                _modsScroll.Add(BuildModCard(info, config, masterEntry, visibleEntries));
            }

            if (renderedCards == 0)
            {
                var empty = new UiLabel("No matching mods or settings found.");
                empty.style.fontSize = 12;
                empty.style.color = TextMuted;
                empty.style.marginTop = 12;
                _modsScroll.Add(empty);
            }
        }

        private static VisualElement BuildModCard(
            PluginInfo info,
            ConfigFile config,
            ConfigEntryBase masterEntry,
            List<(ConfigEntryBase Entry, ModSettingDescriptor Desc)> entries)
        {
            string guid = info.Metadata.GUID;
            bool isCollapsed = CollapsedPluginGuids.Contains(guid) && string.IsNullOrWhiteSpace(_searchText);

            var card = new VisualElement();
            card.style.flexDirection = FlexDirection.Column;
            card.style.marginBottom = 8;
            card.style.backgroundColor = CardBg;
            card.style.borderTopWidth = 1;
            card.style.borderBottomWidth = 1;
            card.style.borderLeftWidth = 1;
            card.style.borderRightWidth = 1;
            SetBorderColor(card, CardBorder);
            SetBorderRadius(card, 5);
            card.style.overflow = Overflow.Hidden;

            // Card Header
            var hdr = new VisualElement();
            hdr.style.flexDirection = FlexDirection.Row;
            hdr.style.alignItems = Align.Center;
            hdr.style.justifyContent = Justify.SpaceBetween;
            hdr.style.backgroundColor = CardHeaderBg;
            hdr.style.paddingLeft = 10;
            hdr.style.paddingRight = 10;
            hdr.style.paddingTop = 7;
            hdr.style.paddingBottom = 7;

            var leftHdr = new VisualElement();
            leftHdr.style.flexDirection = FlexDirection.Row;
            leftHdr.style.alignItems = Align.Center;
            leftHdr.style.flexGrow = 1;

            var chevron = new UiLabel(isCollapsed ? "▸" : "▾");
            chevron.style.fontSize = 13;
            chevron.style.color = AccentGold;
            chevron.style.marginRight = 6;
            chevron.style.width = 14;
            leftHdr.Add(chevron);

            var nameLbl = new UiLabel(info.Metadata.Name);
            nameLbl.style.fontSize = 13;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = TextPrimary;
            nameLbl.style.marginRight = 8;
            leftHdr.Add(nameLbl);

            var verLbl = new UiLabel($"v{info.Metadata.Version}  •  {entries.Count} setting{(entries.Count == 1 ? "" : "s")}");
            verLbl.style.fontSize = 10;
            verLbl.style.color = TextMuted;
            leftHdr.Add(verLbl);

            leftHdr.RegisterCallback<MouseUpEvent>(_ =>
            {
                if (CollapsedPluginGuids.Contains(guid)) CollapsedPluginGuids.Remove(guid);
                else CollapsedPluginGuids.Add(guid);
                RenderModCards();
            });
            hdr.Add(leftHdr);

            var rightHdr = new VisualElement();
            rightHdr.style.flexDirection = FlexDirection.Row;
            rightHdr.style.alignItems = Align.Center;

            if (masterEntry != null && masterEntry.SettingType == typeof(bool))
            {
                bool enabled = (bool)masterEntry.BoxedValue;
                var masterBtn = MakeSmallToggleButton(enabled ? "ENABLED" : "DISABLED", enabled, () =>
                {
                    try
                    {
                        bool next = !(bool)masterEntry.BoxedValue;
                        masterEntry.BoxedValue = next;
                        config.Save();
                        RenderModCards();
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log?.LogError($"Failed toggling EnableMod for {guid}: {ex}");
                    }
                });
                masterBtn.tooltip = $"{masterEntry.Description?.Description}\n(Restart game to load/unload Harmony patches.)";
                masterBtn.style.marginRight = 6;
                rightHdr.Add(masterBtn);
            }

            var resetBtn = MakeActionButton("↺ Reset", () =>
            {
                try
                {
                    foreach (var kv in config)
                    {
                        kv.Value.BoxedValue = kv.Value.DefaultValue;
                    }
                    config.Save();
                    RenderModCards();
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"Failed resetting config for {guid}: {ex}");
                }
            });
            resetBtn.tooltip = "Reset all settings for this mod to their defaults.";
            rightHdr.Add(resetBtn);

            hdr.Add(rightHdr);
            card.Add(hdr);

            if (isCollapsed || entries.Count == 0)
            {
                return card;
            }

            var body = new VisualElement();
            body.style.paddingLeft = 12;
            body.style.paddingRight = 12;
            body.style.paddingTop = 6;
            body.style.paddingBottom = 8;

            var sections = entries.GroupBy(e => e.Desc.Section).ToList();
            bool showSectionHeaders = sections.Count > 1;

            foreach (var sec in sections)
            {
                if (showSectionHeaders)
                {
                    var secLbl = new UiLabel(sec.Key.ToUpperInvariant());
                    secLbl.style.fontSize = 9;
                    secLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    secLbl.style.color = new Color(0.56f, 0.72f, 0.90f, 1f);
                    secLbl.style.marginTop = 4;
                    secLbl.style.marginBottom = 3;
                    body.Add(secLbl);
                }

                foreach (var item in sec)
                {
                    body.Add(BuildSettingRow(config, item.Entry, item.Desc));
                }
            }

            card.Add(body);
            return card;
        }

        private static VisualElement BuildSettingRow(ConfigFile config, ConfigEntryBase entry, ModSettingDescriptor desc)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.paddingTop = 3;
            row.style.paddingBottom = 3;
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = new Color(1f, 1f, 1f, 0.05f);

            string tip = string.IsNullOrWhiteSpace(desc.Description)
                ? $"[{desc.Section}] {desc.Key}\nDefault: {entry.DefaultValue}"
                : $"{desc.Description}\nDefault: {entry.DefaultValue}";
            row.tooltip = tip;

            var label = new UiLabel(desc.DisplayLabel);
            label.style.fontSize = 11;
            label.style.color = desc.IsDebug ? TextMuted : TextPrimary;
            label.style.flexGrow = 1;
            label.style.marginRight = 10;
            row.Add(label);

            var controlWrap = new VisualElement();
            controlWrap.style.flexDirection = FlexDirection.Row;
            controlWrap.style.alignItems = Align.Center;
            controlWrap.style.flexShrink = 0;

            var type = entry.SettingType;
            if (type == typeof(bool))
            {
                bool cur = (bool)entry.BoxedValue;
                var btn = MakeSmallToggleButton(cur ? "ON" : "OFF", cur, () =>
                {
                    entry.BoxedValue = !(bool)entry.BoxedValue;
                    config.Save();
                    RenderModCards();
                });
                btn.style.minWidth = 56;
                controlWrap.Add(btn);
            }
            else if (type == typeof(int))
            {
                int cur = (int)entry.BoxedValue;
                var tf = new TextField { value = cur.ToString(CultureInfo.InvariantCulture) };
                tf.style.width = 72;
                tf.style.marginLeft = 4;
                tf.style.marginRight = 4;
                tf.RegisterValueChangedCallback(evt =>
                {
                    if (int.TryParse(evt.newValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                    {
                        entry.BoxedValue = parsed;
                        config.Save();
                    }
                });

                controlWrap.Add(MakeActionButton("-", () =>
                {
                    int next = ModSettingsLogic.StepIntValue((int)entry.BoxedValue, -1);
                    entry.BoxedValue = next;
                    config.Save();
                    tf.SetValueWithoutNotify(next.ToString(CultureInfo.InvariantCulture));
                }));
                controlWrap.Add(tf);
                controlWrap.Add(MakeActionButton("+", () =>
                {
                    int next = ModSettingsLogic.StepIntValue((int)entry.BoxedValue, 1);
                    entry.BoxedValue = next;
                    config.Save();
                    tf.SetValueWithoutNotify(next.ToString(CultureInfo.InvariantCulture));
                }));
            }
            else if (type == typeof(float))
            {
                float cur = (float)entry.BoxedValue;
                var tf = new TextField { value = cur.ToString("0.##", CultureInfo.InvariantCulture) };
                tf.style.width = 72;
                tf.style.marginLeft = 4;
                tf.style.marginRight = 4;
                tf.RegisterValueChangedCallback(evt =>
                {
                    if (float.TryParse(evt.newValue, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
                    {
                        entry.BoxedValue = parsed;
                        config.Save();
                    }
                });

                controlWrap.Add(MakeActionButton("-", () =>
                {
                    float c = (float)entry.BoxedValue;
                    float next = ModSettingsLogic.StepFloatValue(c, -ModSettingsLogic.ChooseFloatStep(c));
                    entry.BoxedValue = next;
                    config.Save();
                    tf.SetValueWithoutNotify(next.ToString("0.##", CultureInfo.InvariantCulture));
                }));
                controlWrap.Add(tf);
                controlWrap.Add(MakeActionButton("+", () =>
                {
                    float c = (float)entry.BoxedValue;
                    float next = ModSettingsLogic.StepFloatValue(c, ModSettingsLogic.ChooseFloatStep(c));
                    entry.BoxedValue = next;
                    config.Save();
                    tf.SetValueWithoutNotify(next.ToString("0.##", CultureInfo.InvariantCulture));
                }));
            }
            else if (type == typeof(string) && string.Equals(desc.Key, "ComedyTone", StringComparison.OrdinalIgnoreCase))
            {
                string cur = (string)entry.BoxedValue ?? "Roast";
                bool isRoast = string.Equals(cur, "Roast", StringComparison.OrdinalIgnoreCase);
                var btn = MakeSmallToggleButton(isRoast ? "Roast" : "CleanFm", isRoast, () =>
                {
                    string next = string.Equals((string)entry.BoxedValue, "Roast", StringComparison.OrdinalIgnoreCase)
                        ? "CleanFm"
                        : "Roast";
                    entry.BoxedValue = next;
                    config.Save();
                    RenderModCards();
                });
                btn.style.minWidth = 76;
                controlWrap.Add(btn);
            }
            else
            {
                string cur = entry.BoxedValue?.ToString() ?? "";
                var tf = new TextField { value = cur };
                tf.style.width = 180;
                tf.RegisterValueChangedCallback(evt =>
                {
                    try
                    {
                        entry.SetSerializedValue(evt.newValue ?? "");
                        config.Save();
                    }
                    catch
                    {
                        // ignore invalid intermediate typing
                    }
                });
                controlWrap.Add(tf);
            }

            row.Add(controlWrap);
            return row;
        }

        private static List<PluginInfo> GetLoadedTargetPlugins()
        {
            bool showAll = Plugin.ShowAllBepInExPlugins != null && Plugin.ShowAllBepInExPlugins.Value;
            return Chainloader.PluginInfos.Values
                .Where(p => p != null && p.Metadata != null && p.Instance != null)
                .Where(p => showAll || p.Metadata.GUID.StartsWith("com.csmanager.", StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => ModSettingsLogic.GetPluginDisplayOrder(p.Metadata.GUID))
                .ThenBy(p => p.Metadata.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static Button MakeSmallToggleButton(string text, bool active, Action onClick)
        {
            var btn = new Button(onClick) { text = text };
            btn.style.fontSize = 10;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.paddingLeft = 8;
            btn.style.paddingRight = 8;
            btn.style.paddingTop = 3;
            btn.style.paddingBottom = 3;
            btn.style.color = active ? new Color(0.92f, 0.99f, 0.94f, 1f) : new Color(0.76f, 0.80f, 0.86f, 1f);
            btn.style.backgroundColor = active ? OnBg : OffBg;
            btn.style.borderTopWidth = 1;
            btn.style.borderBottomWidth = 1;
            btn.style.borderLeftWidth = 1;
            btn.style.borderRightWidth = 1;
            SetBorderColor(btn, active ? OnBorder : OffBorder);
            SetBorderRadius(btn, 3);
            return btn;
        }

        private static Button MakeActionButton(string text, Action onClick)
        {
            var btn = new Button(onClick) { text = text };
            btn.style.fontSize = 10;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.paddingLeft = 7;
            btn.style.paddingRight = 7;
            btn.style.paddingTop = 3;
            btn.style.paddingBottom = 3;
            btn.style.color = TextPrimary;
            btn.style.backgroundColor = new Color(0.16f, 0.21f, 0.29f, 1f);
            btn.style.borderTopWidth = 1;
            btn.style.borderBottomWidth = 1;
            btn.style.borderLeftWidth = 1;
            btn.style.borderRightWidth = 1;
            SetBorderColor(btn, new Color(0.30f, 0.38f, 0.50f, 1f));
            SetBorderRadius(btn, 3);
            return btn;
        }

        private static UiLabel MakePill(string text, Color fg, Color bg)
        {
            var lbl = new UiLabel(text);
            lbl.style.fontSize = 10;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = fg;
            lbl.style.backgroundColor = bg;
            lbl.style.paddingLeft = 6;
            lbl.style.paddingRight = 6;
            lbl.style.paddingTop = 2;
            lbl.style.paddingBottom = 2;
            SetBorderRadius(lbl, 3);
            return lbl;
        }

        private static void SetBorderColor(VisualElement el, Color col)
        {
            el.style.borderTopColor = col;
            el.style.borderBottomColor = col;
            el.style.borderLeftColor = col;
            el.style.borderRightColor = col;
        }

        private static void SetBorderRadius(VisualElement el, float r)
        {
            el.style.borderTopLeftRadius = r;
            el.style.borderTopRightRadius = r;
            el.style.borderBottomLeftRadius = r;
            el.style.borderBottomRightRadius = r;
        }
    }
}
