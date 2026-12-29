using System;
using System.Collections.Generic;
using System.Linq;
using TournamentExpansion.Core;
using TournamentExpansion.Models;
using UnityEngine;
using UnityEngine.UIElements;
using UiLabel = UnityEngine.UIElements.Label;

namespace TournamentExpansion.Patches
{
    /// <summary>
    /// Native "Expansion" sub-menu tab inside the DB Editor (locations, naming, qualifiers,
    /// Major overrides, Awards Prestige / IGS status, validation harness) and shared native UI helpers.
    /// </summary>
    internal static class DatabaseEditorExpansionTabPatches
    {
        internal const string ExpansionSubMenuName = "DataEditorTournamentSubMenuExpansion";
        internal const string ExpansionViewName = "DataEditorTournamentExpansionInstance";
        private const string PickerOverlayName = "TModSearchPickerOverlay";

        internal static readonly Color BgCard = new Color(0.106f, 0.133f, 0.173f, 1f);        // #1b222c
        internal static readonly Color BgSubCard = new Color(0.129f, 0.165f, 0.212f, 1f);     // #212a36
        internal static readonly Color BgInput = new Color(0.16f, 0.21f, 0.27f, 1f);          // #293645
        internal static readonly Color BgPreview = new Color(0.078f, 0.110f, 0.141f, 1f);     // #141c24
        internal static readonly Color BgButtonPrimary = new Color(0.184f, 0.431f, 0.647f, 1f);// #2f6ea5
        internal static readonly Color BgButtonSecondary = new Color(0.141f, 0.192f, 0.247f, 1f);// #24313f
        internal static readonly Color BgButtonDanger = new Color(0.490f, 0.161f, 0.196f, 1f);// #7d2932
        internal static readonly Color BgButtonSuccess = new Color(0.137f, 0.396f, 0.259f, 1f);// #236542
        internal static readonly Color BorderSubtle = new Color(0.157f, 0.200f, 0.259f, 1f);  // #283342
        internal static readonly Color BorderModal = new Color(0.180f, 0.231f, 0.306f, 1f);   // #2e3b4e
        internal static readonly Color AccentBlue = new Color(0.353f, 0.663f, 0.902f, 1f);    // #5aa9e6
        internal static readonly Color AccentMint = new Color(0.361f, 0.878f, 0.722f, 1f);    // #5ce0b8
        internal static readonly Color AccentMintBorder = new Color(0.176f, 0.541f, 0.431f, 1f);// #2d8a6e
        internal static readonly Color TextPrimary = new Color(0.93f, 0.95f, 0.98f, 1f);      // #eef2f7
        internal static readonly Color TextBody = new Color(0.851f, 0.886f, 0.925f, 1f);      // #d9e2ec
        internal static readonly Color TextLabel = new Color(0.58f, 0.65f, 0.74f, 1f);        // #94a6bd
        internal static readonly Color TextMuted = new Color(0.494f, 0.545f, 0.608f, 1f);     // #7e8b9b
        internal static readonly Color TextCaret = new Color(0.627f, 0.682f, 0.753f, 1f);     // #a0aec0
        internal static readonly Color BadgeOkBg = new Color(0.114f, 0.302f, 0.220f, 1f);     // #1d4d38
        internal static readonly Color BadgeWarnBg = new Color(0.361f, 0.263f, 0.078f, 1f);   // #5c4314
        internal static readonly Color BadgeErrBg = new Color(0.369f, 0.114f, 0.141f, 1f);    // #5e1d24

        internal static void InjectExpansionSubMenuAndView(
            DatabaseEditorManager manager,
            VisualElement uiTopBarRoot,
            VisualElement uiTournamentRoot)
        {
            // 1. Create sibling view container inside uiTournamentRoot
            var basicsInstance = uiTournamentRoot.Q<VisualElement>("DataEditorTournamentBasicsInstance");
            if (uiTournamentRoot.Q<VisualElement>(ExpansionViewName) == null && basicsInstance?.parent != null)
            {
                var expansionView = new VisualElement { name = ExpansionViewName };
                foreach (var cls in basicsInstance.GetClasses())
                {
                    if (cls != "hidden")
                    {
                        expansionView.AddToClassList(cls);
                    }
                }
                expansionView.AddToClassList("hidden");
                expansionView.style.flexGrow = 1;
                expansionView.style.width = Length.Percent(100);
                expansionView.style.height = Length.Percent(100);
                expansionView.style.position = Position.Relative;
                basicsInstance.parent.Add(expansionView);
            }

            // 2. Inject native "Expansion" tab right before Delete inside DataEditorTournamentsSubMenuInstance
            if (uiTopBarRoot == null)
            {
                return;
            }

            var subMenu = uiTopBarRoot.Q<VisualElement>("DataEditorTournamentsSubMenuInstance");
            if (subMenu == null || subMenu.Q<VisualElement>(ExpansionSubMenuName) != null)
            {
                return;
            }

            var stagesTab = subMenu.Q<VisualElement>("DataEditorTournamentSubMenuStages");
            var deleteTab = subMenu.Q<VisualElement>("DataEditorTournamentSubMenuDelete");
            if (stagesTab == null || deleteTab?.parent == null)
            {
                return;
            }

            var expansionTab = new VisualElement { name = ExpansionSubMenuName };
            foreach (var cls in stagesTab.GetClasses())
            {
                if (cls != "selected")
                {
                    expansionTab.AddToClassList(cls);
                }
            }
            if (!expansionTab.ClassListContains("database-editor-sub-top-button"))
            {
                expansionTab.AddToClassList("database-editor-sub-top-button");
            }

            var tabLabel = new UiLabel("Expansion");
            var stagesLabel = stagesTab.Q<UiLabel>();
            if (stagesLabel != null)
            {
                foreach (var cls in stagesLabel.GetClasses())
                {
                    tabLabel.AddToClassList(cls);
                }
            }
            expansionTab.Add(tabLabel);

            int insertIdx = deleteTab.parent.IndexOf(deleteTab);
            if (insertIdx >= 0)
            {
                deleteTab.parent.Insert(insertIdx, expansionTab);
            }
            else
            {
                deleteTab.parent.Add(expansionTab);
            }

            expansionTab.RegisterCallback<MouseUpEvent>(_ =>
            {
                int templateNum = uiTournamentRoot.userData is int t ? t : -1;
                ShowExpansionTab(uiTopBarRoot, uiTournamentRoot, templateNum);
            });

            Plugin.Log?.LogInfo("[DatabaseEditor] Added native 'Expansion' tournament sub-menu tab.");
        }

        private static void ShowExpansionTab(
            VisualElement uiTopBarRoot,
            VisualElement uiTournamentRoot,
            int templateNumber)
        {
            try
            {
                var tournament = DataHandler.FindTournamentByTemplate(templateNumber);
                var expansionView = uiTournamentRoot.Q<VisualElement>(ExpansionViewName);
                if (tournament == null || expansionView == null)
                {
                    return;
                }

                // Update sub-menu tab selection
                var subMenu = uiTopBarRoot?.Q<VisualElement>("DataEditorTournamentsSubMenuInstance");
                if (subMenu != null)
                {
                    foreach (var btn in subMenu.Query<VisualElement>(null, "database-editor-sub-top-button").ToList())
                    {
                        btn.RemoveFromClassList("selected");
                    }
                    subMenu.Q<VisualElement>(ExpansionSubMenuName)?.AddToClassList("selected");
                }

                // Hide vanilla views, show Expansion view
                uiTournamentRoot.Q<VisualElement>("DataEditorTournamentBasicsInstance")?.AddToClassList("hidden");
                uiTournamentRoot.Q<VisualElement>("DataEditorTournamentLogoInstance")?.AddToClassList("hidden");
                uiTournamentRoot.Q<VisualElement>("DataEditorTournamentStagesInstance")?.AddToClassList("hidden");
                expansionView.RemoveFromClassList("hidden");

                BuildExpansionTabView(uiTournamentRoot, expansionView, tournament);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[DatabaseEditor] Failed showing Expansion tab: {ex}");
            }
        }

        private static void BuildExpansionTabView(
            VisualElement uiTournamentRoot,
            VisualElement expansionView,
            Tournament tournament)
        {
            expansionView.Clear();

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.paddingTop = 16;
            scroll.style.paddingBottom = 32;
            scroll.style.paddingLeft = 24;
            scroll.style.paddingRight = 24;
            expansionView.Add(scroll);

            var locRule = ExtensionRegistry.GetOrCreateDatabaseLocationRule(tournament.template);
            var namingRule = ExtensionRegistry.GetOrCreateDatabaseNamingRule(tournament.template);
            var nations = DataHandler.nations?.nations?
                .Where(n => n != null)
                .OrderBy(n => n.GetName())
                .ToList() ?? new List<Nation>();
            var allTournaments = DataHandler.tournaments?.tournaments?
                .Where(t => t != null)
                .OrderBy(t => t.name)
                .ThenBy(t => t.template)
                .ToList() ?? new List<Tournament>();

            Action refreshPreview = () => { };
            Action refreshLocationDisplays = () => { };
            Action refreshValidation = () => { };

            // ===== TOP HEADER BAR =====
            var headerBar = new VisualElement();
            headerBar.style.flexDirection = FlexDirection.Row;
            headerBar.style.justifyContent = Justify.SpaceBetween;
            headerBar.style.alignItems = Align.Center;
            headerBar.style.marginBottom = 16;

            var titleCol = new VisualElement();
            var mainTitle = new UiLabel($"{(tournament.name ?? "Tournament").ToUpperInvariant()}  •  TEMPLATE #{tournament.template}");
            mainTitle.style.fontSize = 15;
            mainTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            mainTitle.style.color = TextPrimary;
            titleCol.Add(mainTitle);

            var subtitle = new UiLabel("Tournament System Expansion — saved to tournament_extensions.json");
            subtitle.style.fontSize = 11;
            subtitle.style.color = TextMuted;
            subtitle.style.marginTop = 2;
            titleCol.Add(subtitle);
            headerBar.Add(titleCol);

            var headerActions = new VisualElement();
            headerActions.style.flexDirection = FlexDirection.Row;
            headerActions.style.alignItems = Align.Center;

            var (validateBtn, _) = CreateNativeButton(uiTournamentRoot, "Validate Setup", primary: true);
            validateBtn.style.marginRight = 8;
            validateBtn.RegisterCallback<MouseUpEvent>(_ => refreshValidation());
            headerActions.Add(validateBtn);

            var (saveBtn, saveBtnLabel) = CreateNativeButton(uiTournamentRoot, "Save Extensions", primary: false, success: true);
            saveBtn.RegisterCallback<MouseUpEvent>(_ =>
            {
                string dbName = DataHandler.customDataBaseToUse;
                if (!string.IsNullOrEmpty(dbName))
                {
                    ExtensionRegistry.SaveDatabaseConfig(dbName, DataHandler.useWorkshopDatabase);
                    saveBtnLabel.text = "Saved!";
                }
                else
                {
                    saveBtnLabel.text = "No Custom DB";
                }
            });
            headerActions.Add(saveBtn);
            headerBar.Add(headerActions);
            scroll.Add(headerBar);

            // ===== TWO-COLUMN BODY =====
            var columns = new VisualElement();
            columns.style.flexDirection = FlexDirection.Row;
            columns.style.alignItems = Align.FlexStart;
            scroll.Add(columns);

            var leftCol = new VisualElement();
            leftCol.style.width = Length.Percent(52);
            leftCol.style.marginRight = 18;
            columns.Add(leftCol);

            var rightCol = new VisualElement();
            rightCol.style.width = Length.Percent(46);
            rightCol.style.flexGrow = 1;
            columns.Add(rightCol);

            // ----- LEFT CARD 1: SCHEDULE & FIXED SPRING / FALL LOCATIONS -----
            var locCard = CreateCard("Schedule & Fixed Spring / Fall Locations");
            leftCol.Add(locCard);

            var (schedDd, schedDdLabel) = CreateNativeDropdown(uiTournamentRoot, GetScheduleLabel(locRule.annualSchedule), 280);
            schedDd.tooltip = "Choose whether this tournament runs in both Spring and Fall, Spring only, or Fall only.";
            schedDd.RegisterCallback<MouseUpEvent>(_ =>
            {
                locRule.annualSchedule = TournamentHarnessLogic.CycleAnnualSchedule(locRule.annualSchedule);
                schedDdLabel.text = GetScheduleLabel(locRule.annualSchedule);
            });
            locCard.Add(CreateNativeRow("Annual Schedule", schedDd, 190f, null, "Controls whether this tournament spawns in Spring, Fall, or both halves of the year."));

            Action BuildSeasonLocationControls(string seasonLabel, SeasonLocationPin pin)
            {
                var (nationDd, nationLabel) = CreateNativeDropdown(uiTournamentRoot, "Dynamic (Auto)", 280);
                var (cityDd, cityLabel) = CreateNativeDropdown(uiTournamentRoot, "—", 160);
                var customCityTf = CreateNativeTextField(uiTournamentRoot, pin.customCityName ?? "", "Custom city override", 140);

                void RefreshThisPin()
                {
                    if (pin.nationId <= 0)
                    {
                        nationLabel.text = "Dynamic (Auto)";
                        cityLabel.text = "—";
                    }
                    else
                    {
                        var nat = nations.FirstOrDefault(n => n.id == pin.nationId);
                        if (nat == null)
                        {
                            nationLabel.text = $"Nation #{pin.nationId}";
                            cityLabel.text = $"City #{pin.cityIndex + 1}";
                        }
                        else
                        {
                            nationLabel.text = nat.GetName();
                            pin.cityIndex = Math.Clamp(pin.cityIndex, 0, Math.Max(0, nat.maxIndexOfCities));
                            cityLabel.text = nat.GetCityName(pin.cityIndex);
                        }
                    }
                    customCityTf.SetValueWithoutNotify(pin.customCityName ?? "");
                }

                nationDd.RegisterCallback<MouseUpEvent>(_ =>
                {
                    var options = new List<(string label, object value)> { ("Dynamic (Auto)", 0) };
                    foreach (var nat in nations)
                    {
                        options.Add((nat.GetName(), nat.id));
                    }

                    ShowNativeSearchPicker(expansionView, uiTournamentRoot, $"Select {seasonLabel} Nation", options, selected =>
                    {
                        pin.nationId = selected is int id ? id : 0;
                        pin.cityIndex = 0;
                        RefreshThisPin();
                        refreshPreview();
                    });
                });

                cityDd.RegisterCallback<MouseUpEvent>(_ =>
                {
                    var nat = nations.FirstOrDefault(n => n.id == pin.nationId);
                    if (nat == null) return;

                    var cityOptions = new List<(string label, object value)>();
                    int maxIdx = Math.Max(0, nat.maxIndexOfCities);
                    for (int ci = 0; ci <= maxIdx; ci++)
                    {
                        cityOptions.Add((nat.GetCityName(ci), ci));
                    }

                    ShowNativeSearchPicker(expansionView, uiTournamentRoot, $"Select {seasonLabel} City ({nat.GetName()})", cityOptions, selected =>
                    {
                        if (selected is int idx)
                        {
                            pin.cityIndex = idx;
                            RefreshThisPin();
                            refreshPreview();
                        }
                    });
                });

                customCityTf.RegisterValueChangedCallback(e =>
                {
                    pin.customCityName = e.newValue;
                    refreshPreview();
                });

                RefreshThisPin();
                locCard.Add(CreateNativeRow($"{seasonLabel} Nation", nationDd, 190f, null, $"Pin a fixed host country for {seasonLabel} editions, or leave Dynamic (Auto) to roll from the host pool."));
                locCard.Add(CreateNativeRow($"{seasonLabel} City", cityDd, 190f, customCityTf, $"Pick the nation's built-in city index, or type a custom city name override (e.g. Katowice, Cologne)."));
                return RefreshThisPin;
            }

            var refreshSpring = BuildSeasonLocationControls("Spring", locRule.springLocation);
            var refreshFall = BuildSeasonLocationControls("Fall", locRule.fallLocation);
            refreshLocationDisplays = () =>
            {
                refreshSpring();
                refreshFall();
            };

            // Optional per-tournament custom host pool (CSV of NationId:CityName or curated city names)
            locRule.customHostPool ??= new List<string>();
            var poolTf = CreateNativeTextField(
                uiTournamentRoot,
                MajorAndHostPoolLogic.FormatHostCityPoolCsv(locRule.customHostPool),
                "Blank = curated CS LAN pool (blocks RU/BY/etc.)",
                308);
            poolTf.RegisterValueChangedCallback(e =>
            {
                locRule.customHostPool = (e.newValue ?? "")
                    .Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => s.Length > 0)
                    .ToList();
            });
            locCard.Add(CreateNativeRow("Custom Host Pool", poolTf, 190f, null,
                "Comma-separated list of 'NationId:CityName' entries (e.g. 27:Copenhagen, 34:Paris, 102:Austin). Leave blank to use the curated 48-city CS LAN pool (blocks Russia/Belarus/etc.)."));

            void AppendHostCityEntry(string entry)
            {
                if (string.IsNullOrWhiteSpace(entry)) return;
                var existing = (poolTf.value ?? "")
                    .Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => s.Length > 0)
                    .ToList();
                if (!existing.Any(x => string.Equals(x, entry.Trim(), StringComparison.OrdinalIgnoreCase)))
                {
                    existing.Add(entry.Trim());
                    poolTf.value = string.Join(", ", existing);
                }
            }

            var poolPresets = new VisualElement();
            poolPresets.style.flexDirection = FlexDirection.Row;
            poolPresets.style.flexWrap = Wrap.Wrap;
            poolPresets.style.alignItems = Align.Center;
            void AddPoolPreset(string label, string csv, string tip = null)
            {
                var (btn, _) = CreateNativeButton(uiTournamentRoot, label, primary: false);
                if (!string.IsNullOrEmpty(tip)) btn.tooltip = tip;
                btn.style.marginRight = 6;
                btn.style.marginBottom = 4;
                btn.style.paddingLeft = 10;
                btn.style.paddingRight = 10;
                btn.style.paddingTop = 4;
                btn.style.paddingBottom = 4;
                btn.RegisterCallback<MouseUpEvent>(_ => poolTf.value = csv);
                poolPresets.Add(btn);
            }
            AddPoolPreset("Major Pool", "27:Copenhagen, 34:Paris, 36:Cologne, 78:Katowice, 93:Stockholm, 13:Antwerp, 101:London, 40:Budapest, 102:Austin, 16:Rio de Janeiro, 20:Shanghai, 7:Melbourne", "12 iconic global CS Major host cities.");
            AddPoolPreset("EU LANs", "27:Copenhagen, 34:Paris, 36:Cologne, 36:Berlin, 78:Katowice, 93:Stockholm, 13:Antwerp, 101:London, 81:Bucharest, 84:Belgrade, 79:Lisbon", "11 realistic European LAN arena cities.");
            AddPoolPreset("Clear", "", "Clear custom pool and revert to default curated CS LAN pool.");
            locCard.Add(CreateNativeRow("Pool Presets", poolPresets, 190f, null, "Quickly fill or clear the Custom Host Pool CSV."));

            // Searchable City & Nation ID Reference Browsers
            var browserRow = new VisualElement();
            browserRow.style.flexDirection = FlexDirection.Row;
            browserRow.style.flexWrap = Wrap.Wrap;
            browserRow.style.alignItems = Align.Center;

            var (browseCitiesBtn, _) = CreateNativeButton(uiTournamentRoot, "Browse Cities (+Add)", primary: true);
            browseCitiesBtn.tooltip = "Search all curated CS LAN/Major cities with NationId:CityName format and click one to append it to Custom Host Pool.";
            browseCitiesBtn.style.marginRight = 6;
            browseCitiesBtn.style.marginBottom = 4;
            browseCitiesBtn.style.paddingLeft = 10;
            browseCitiesBtn.style.paddingRight = 10;
            browseCitiesBtn.style.paddingTop = 4;
            browseCitiesBtn.style.paddingBottom = 4;
            browseCitiesBtn.RegisterCallback<MouseUpEvent>(_ =>
            {
                var options = MajorAndHostPoolLogic.DefaultHostCities
                    .Select(c =>
                    {
                        var nat = nations.FirstOrDefault(n => n.id == c.NationId);
                        string label = MajorAndHostPoolLogic.FormatCityReferenceLabel(c, nat?.GetName());
                        return (label, (object)$"{c.NationId}:{c.CityName}");
                    })
                    .ToList();
                ShowNativeSearchPicker(expansionView, uiTournamentRoot, "City ID Reference (Click to Add)", options, selected =>
                {
                    if (selected is string entry) AppendHostCityEntry(entry);
                });
            });
            browserRow.Add(browseCitiesBtn);

            var (browseNationsBtn, _) = CreateNativeButton(uiTournamentRoot, "Nation IDs", primary: false);
            browseNationsBtn.tooltip = "Browse every nation's numeric ID, region, and whether it is blocked by default. Click to append NationId:FirstCity to Custom Host Pool.";
            browseNationsBtn.style.marginRight = 6;
            browseNationsBtn.style.marginBottom = 4;
            browseNationsBtn.style.paddingLeft = 10;
            browseNationsBtn.style.paddingRight = 10;
            browseNationsBtn.style.paddingTop = 4;
            browseNationsBtn.style.paddingBottom = 4;
            browseNationsBtn.RegisterCallback<MouseUpEvent>(_ =>
            {
                var blocked = MajorAndHostPoolLogic.ParseExcludedNationIds(Plugin.ExcludedHostNationIds?.Value);
                var options = nations
                    .OrderBy(n => n.id)
                    .Select(n =>
                    {
                        string city = "";
                        try { city = n.GetCityName(0); } catch { }
                        string reg = MajorAndHostPoolLogic.GetRegionLabel((int)n.region);
                        string flag = blocked.Contains(n.id) ? " [BLOCKED]" : "";
                        string sample = !string.IsNullOrWhiteSpace(city) ? $" • e.g. {city}" : "";
                        string label = $"#{n.id}  {n.GetName()} ({reg}){sample}{flag}";
                        return (label, (object)$"{n.id}:{(string.IsNullOrWhiteSpace(city) ? n.GetName() : city)}");
                    })
                    .ToList();
                ShowNativeSearchPicker(expansionView, uiTournamentRoot, "Nation IDs (Click to Add)", options, selected =>
                {
                    if (selected is string entry) AppendHostCityEntry(entry);
                });
            });
            browserRow.Add(browseNationsBtn);

            locCard.Add(CreateNativeRow("ID Reference", browserRow, 190f, null, "Look up Nation IDs and curated CS host city codes without leaving the DB Editor."));

            // ----- LEFT CARD 2: DYNAMIC EDITION NAMING -----
            var nameCard = CreateCard("Dynamic Edition Naming");
            leftCol.Add(nameCard);

            var tokenGuide = new UiLabel("Tokens: {organizer}  {name}  {city}  {country}  {year}  {season}  {edition}  {roman}");
            tokenGuide.style.fontSize = 11;
            tokenGuide.style.color = TextMuted;
            tokenGuide.style.marginBottom = 10;
            nameCard.Add(tokenGuide);

            var baseNameTf = CreateNativeTextField(uiTournamentRoot, namingRule.baseName ?? "", "Blank = DB name", 308);
            var patternTf = CreateNativeTextField(uiTournamentRoot, namingRule.pattern ?? "", "e.g. {name} {city} {year}", 308);
            var springPatTf = CreateNativeTextField(uiTournamentRoot, namingRule.springPattern ?? "", "Optional Spring override", 308);
            var fallPatTf = CreateNativeTextField(uiTournamentRoot, namingRule.fallPattern ?? "", "Optional Fall override", 308);
            var edStartTf = CreateNativeTextField(uiTournamentRoot, namingRule.editionStart.ToString(), "1", 90);
            var onlineCityTf = CreateNativeTextField(uiTournamentRoot, namingRule.onlineCityLabel ?? "", "Online", 130);

            baseNameTf.RegisterValueChangedCallback(e => { namingRule.baseName = e.newValue; refreshPreview(); });
            patternTf.RegisterValueChangedCallback(e => { namingRule.pattern = e.newValue; refreshPreview(); });
            springPatTf.RegisterValueChangedCallback(e => { namingRule.springPattern = e.newValue; refreshPreview(); });
            fallPatTf.RegisterValueChangedCallback(e => { namingRule.fallPattern = e.newValue; refreshPreview(); });
            edStartTf.RegisterValueChangedCallback(e =>
            {
                if (int.TryParse(e.newValue, out int v) && v >= 0) namingRule.editionStart = v;
                refreshPreview();
            });
            onlineCityTf.RegisterValueChangedCallback(e => { namingRule.onlineCityLabel = e.newValue; refreshPreview(); });

            nameCard.Add(CreateNativeRow("Base Name", baseNameTf, 190f, null, "Overrides {name} token. Leave blank to reuse the tournament's original database name."));
            nameCard.Add(CreateNativeRow("Default Pattern", patternTf, 190f, null, "Format template for tournament editions. Tokens: {organizer}, {name}, {city}, {country}, {year}, {season}, {edition}, {roman}."));
            nameCard.Add(CreateNativeRow("Spring Pattern", springPatTf, 190f, null, "Optional format override used only for Jan–Jun editions (e.g. '{name} Katowice {year}')."));
            nameCard.Add(CreateNativeRow("Fall Pattern", fallPatTf, 190f, null, "Optional format override used only for Jul–Dec editions (e.g. '{name} Cologne {year}')."));

            var onlineWrap = new VisualElement();
            onlineWrap.style.flexDirection = FlexDirection.Row;
            onlineWrap.style.alignItems = Align.Center;
            onlineWrap.style.marginLeft = 10;
            var onlineLbl = new UiLabel("ONLINE CITY");
            onlineLbl.style.fontSize = 11;
            onlineLbl.style.color = TextLabel;
            onlineLbl.style.marginRight = 8;
            onlineWrap.Add(onlineLbl);
            onlineWrap.Add(onlineCityTf);
            nameCard.Add(CreateNativeRow("Edition Start", edStartTf, 190f, onlineWrap, "Starting counter for {edition} / {roman} (e.g. 23 makes the first edition Season 23)."));

            // Optional dynamic Spring / Fall logos (e.g. swap Katowice vs Cologne logo automatically)
            var availableLogoNames = DataHandler.tournamentLogos?
                .Where(x => x != null && !string.IsNullOrEmpty(x.name))
                .Select(x => x.name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x)
                .ToList() ?? new List<string>();

            string FormatLogoChoice(string logo) => string.IsNullOrWhiteSpace(logo) || string.Equals(logo, "default", StringComparison.OrdinalIgnoreCase)
                ? "Template Default"
                : logo;

            var (springLogoDd, springLogoLbl) = CreateNativeDropdown(uiTournamentRoot, FormatLogoChoice(namingRule.springLogo), 220);
            springLogoDd.tooltip = "Optional custom logo texture applied automatically to Spring editions (e.g. Katowice logo).";
            springLogoDd.RegisterCallback<MouseUpEvent>(_ =>
            {
                var opts = new List<(string label, object value)> { ("Template Default", "") };
                opts.AddRange(availableLogoNames.Select(n => (n, (object)n)));
                ShowNativeSearchPicker(expansionView, uiTournamentRoot, "Select Spring Edition Logo", opts, selected =>
                {
                    if (selected is string val)
                    {
                        namingRule.springLogo = val;
                        springLogoLbl.text = FormatLogoChoice(val);
                    }
                });
            });
            nameCard.Add(CreateNativeRow("Spring Logo", springLogoDd, 190f, null, "Dynamically swaps tournament.logo on Spring editions without modifying the template."));

            var (fallLogoDd, fallLogoLbl) = CreateNativeDropdown(uiTournamentRoot, FormatLogoChoice(namingRule.fallLogo), 220);
            fallLogoDd.tooltip = "Optional custom logo texture applied automatically to Fall editions (e.g. Cologne logo).";
            fallLogoDd.RegisterCallback<MouseUpEvent>(_ =>
            {
                var opts = new List<(string label, object value)> { ("Template Default", "") };
                opts.AddRange(availableLogoNames.Select(n => (n, (object)n)));
                ShowNativeSearchPicker(expansionView, uiTournamentRoot, "Select Fall Edition Logo", opts, selected =>
                {
                    if (selected is string val)
                    {
                        namingRule.fallLogo = val;
                        fallLogoLbl.text = FormatLogoChoice(val);
                    }
                });
            });
            nameCard.Add(CreateNativeRow("Fall Logo", fallLogoDd, 190f, null, "Dynamically swaps tournament.logo on Fall editions without modifying the template."));

            var presetsWrap = new VisualElement();
            presetsWrap.style.flexDirection = FlexDirection.Row;
            presetsWrap.style.flexWrap = Wrap.Wrap;
            presetsWrap.style.alignItems = Align.Center;

            void AddPreset(string text, Action apply)
            {
                var (btn, _) = CreateNativeButton(uiTournamentRoot, text, primary: false);
                btn.style.marginRight = 6;
                btn.style.marginBottom = 4;
                btn.style.paddingLeft = 10;
                btn.style.paddingRight = 10;
                btn.style.paddingTop = 4;
                btn.style.paddingBottom = 4;
                btn.RegisterCallback<MouseUpEvent>(_ =>
                {
                    apply();
                    refreshLocationDisplays();
                    refreshPreview();
                });
                presetsWrap.Add(btn);
            }

            AddPreset("City + Year", () =>
            {
                patternTf.value = "{name} {city} {year}";
                springPatTf.value = "";
                fallPatTf.value = "";
            });
            AddPreset("Season #", () =>
            {
                patternTf.value = "{name} Season {edition}";
                springPatTf.value = "";
                fallPatTf.value = "";
            });
            AddPreset("Kato / Cologne", () =>
            {
                patternTf.value = "{name} {city} {year}";
                springPatTf.value = "{name} Katowice {year}";
                fallPatTf.value = "{name} Cologne {year}";
                locRule.springLocation.customCityName = "Katowice";
                locRule.fallLocation.customCityName = "Cologne";
                var pl = nations.FirstOrDefault(n => string.Equals(n.GetName(), "Poland", StringComparison.OrdinalIgnoreCase));
                var de = nations.FirstOrDefault(n => string.Equals(n.GetName(), "Germany", StringComparison.OrdinalIgnoreCase));
                if (pl != null) { locRule.springLocation.nationId = pl.id; locRule.springLocation.cityIndex = 0; }
                if (de != null) { locRule.fallLocation.nationId = de.id; locRule.fallLocation.cityIndex = 0; }
            });
            AddPreset("Major", () =>
            {
                patternTf.value = "{city} Major {year}";
                springPatTf.value = "";
                fallPatTf.value = "";
            });
            AddPreset("Dynamic Major TOs", () =>
            {
                patternTf.value = "{organizer} {city} Major {year}";
                springPatTf.value = "";
                fallPatTf.value = "";
            });
            nameCard.Add(CreateNativeRow("Presets", presetsWrap));

            var previewBox = new VisualElement();
            previewBox.style.backgroundColor = BgPreview;
            previewBox.style.borderTopLeftRadius = 4;
            previewBox.style.borderTopRightRadius = 4;
            previewBox.style.borderBottomLeftRadius = 4;
            previewBox.style.borderBottomRightRadius = 4;
            previewBox.style.borderLeftWidth = 3;
            previewBox.style.borderLeftColor = AccentMintBorder;
            previewBox.style.paddingTop = 10;
            previewBox.style.paddingBottom = 10;
            previewBox.style.paddingLeft = 12;
            previewBox.style.paddingRight = 12;
            previewBox.style.marginTop = 8;

            var springPreviewLbl = new UiLabel();
            springPreviewLbl.style.color = AccentMint;
            springPreviewLbl.style.fontSize = 12;
            springPreviewLbl.style.marginBottom = 3;
            springPreviewLbl.style.whiteSpace = WhiteSpace.Normal;

            var fallPreviewLbl = new UiLabel();
            fallPreviewLbl.style.color = AccentMint;
            fallPreviewLbl.style.fontSize = 12;
            fallPreviewLbl.style.whiteSpace = WhiteSpace.Normal;

            previewBox.Add(springPreviewLbl);
            previewBox.Add(fallPreviewLbl);
            nameCard.Add(previewBox);

            refreshPreview = () =>
            {
                string springCity = ResolvePreviewCity(locRule.springLocation, "Katowice");
                string fallCity = ResolvePreviewCity(locRule.fallLocation, "Cologne");
                string springCountry = ResolvePreviewCountry(locRule.springLocation);
                string fallCountry = ResolvePreviewCountry(locRule.fallLocation);
                string sp = TournamentNameFormatter.FormatTournamentName(
                    namingRule, tournament.name, springCity, springCountry, 2026, true, namingRule.editionStart, "PGL");
                string fl = TournamentNameFormatter.FormatTournamentName(
                    namingRule, tournament.name, fallCity, fallCountry, 2026, false, namingRule.editionStart + 1, "BLAST.tv");
                springPreviewLbl.text = $"Spring 2026:  {sp}";
                fallPreviewLbl.text = $"Fall 2026:  {fl}";
            };
            refreshPreview();

            // ----- RIGHT CARD 3: OUTGOING QUALIFIER LINKS -----
            var qualCard = new VisualElement();
            ApplyCardChrome(qualCard);
            rightCol.Add(qualCard);

            var qualHeaderRow = new VisualElement();
            qualHeaderRow.style.flexDirection = FlexDirection.Row;
            qualHeaderRow.style.justifyContent = Justify.SpaceBetween;
            qualHeaderRow.style.alignItems = Align.Center;
            qualHeaderRow.style.marginBottom = 10;

            var qualTitle = new UiLabel("OUTGOING QUALIFIER LINKS");
            qualTitle.style.fontSize = 12;
            qualTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            qualTitle.style.color = AccentBlue;
            qualHeaderRow.Add(qualTitle);

            var qualList = new VisualElement();
            void RebuildQualifierRows()
            {
                qualList.Clear();
                var links = ExtensionRegistry.DatabaseConfig.qualifierLinks
                    .Where(q => q != null && q.sourceTemplate == tournament.template)
                    .ToList();

                if (links.Count == 0)
                {
                    var none = new UiLabel("No outgoing qualifier links configured for this tournament.");
                    none.style.fontSize = 12;
                    none.style.color = TextMuted;
                    qualList.Add(none);
                    return;
                }

                foreach (var link in links)
                {
                    var localLink = link;
                    var sub = new VisualElement();
                    sub.style.backgroundColor = BgSubCard;
                    sub.style.borderTopLeftRadius = 4;
                    sub.style.borderTopRightRadius = 4;
                    sub.style.borderBottomLeftRadius = 4;
                    sub.style.borderBottomRightRadius = 4;
                    sub.style.paddingTop = 10;
                    sub.style.paddingBottom = 10;
                    sub.style.paddingLeft = 10;
                    sub.style.paddingRight = 10;
                    sub.style.marginBottom = 8;

                    var topRow = new VisualElement();
                    topRow.style.flexDirection = FlexDirection.Row;
                    topRow.style.alignItems = Align.Center;
                    topRow.style.marginBottom = 8;

                    topRow.Add(MakeInlineLabel("From St"));
                    topRow.Add(CreateNativeIntField(uiTournamentRoot, localLink.sourceStage, 44, v => localLink.sourceStage = Math.Max(1, v)));

                    topRow.Add(MakeInlineLabel("Pos", 10));
                    topRow.Add(CreateNativeIntField(uiTournamentRoot, localLink.minPosition, 40, v => localLink.minPosition = Math.Max(1, v)));
                    topRow.Add(MakeInlineLabel("–", 4, 4));
                    topRow.Add(CreateNativeIntField(uiTournamentRoot, localLink.maxPosition, 40, v => localLink.maxPosition = Math.Max(1, v)));

                    topRow.Add(MakeInlineLabel("Prio", 10));
                    topRow.Add(CreateNativeIntField(uiTournamentRoot, localLink.priority, 40, v => localLink.priority = v));

                    var spacer = new VisualElement();
                    spacer.style.flexGrow = 1;
                    topRow.Add(spacer);

                    var (delBtn, _) = CreateNativeButton(uiTournamentRoot, "×", primary: false, danger: true);
                    delBtn.style.width = 26;
                    delBtn.style.height = 26;
                    delBtn.style.paddingLeft = 0;
                    delBtn.style.paddingRight = 0;
                    delBtn.style.paddingTop = 0;
                    delBtn.style.paddingBottom = 0;
                    delBtn.RegisterCallback<MouseUpEvent>(_ =>
                    {
                        ExtensionRegistry.DatabaseConfig.qualifierLinks.Remove(localLink);
                        RebuildQualifierRows();
                        refreshValidation();
                    });
                    topRow.Add(delBtn);
                    sub.Add(topRow);

                    var botRow = new VisualElement();
                    botRow.style.flexDirection = FlexDirection.Row;
                    botRow.style.alignItems = Align.Center;

                    botRow.Add(MakeInlineLabel("To:"));
                    string FormatTargetLabel(int tplId)
                    {
                        var t = allTournaments.FirstOrDefault(x => x.template == tplId);
                        return t != null ? $"{t.name} (#{t.template})" : $"Template #{tplId}";
                    }
                    var (dstDd, dstLabel) = CreateNativeDropdown(uiTournamentRoot, FormatTargetLabel(localLink.targetTemplate), 220);
                    dstDd.RegisterCallback<MouseUpEvent>(_ =>
                    {
                        var options = allTournaments
                            .Select(t => ($"{t.name} (#{t.template})", (object)t.template))
                            .ToList();
                        ShowNativeSearchPicker(expansionView, uiTournamentRoot, "Select Target Tournament", options, selected =>
                        {
                            if (selected is int tplId)
                            {
                                localLink.targetTemplate = tplId;
                                dstLabel.text = FormatTargetLabel(tplId);
                                refreshValidation();
                            }
                        });
                    });
                    botRow.Add(dstDd);

                    botRow.Add(MakeInlineLabel("Stage", 10));
                    botRow.Add(CreateNativeIntField(uiTournamentRoot, localLink.targetStage, 44, v => localLink.targetStage = Math.Max(1, v)));
                    sub.Add(botRow);

                    var dupRow = new VisualElement();
                    dupRow.style.flexDirection = FlexDirection.Row;
                    dupRow.style.alignItems = Align.Center;
                    dupRow.style.marginTop = 8;

                    dupRow.Add(MakeInlineLabel("If Dup:"));
                    string FormatDupLabel(string policy) =>
                        string.Equals(policy, QualifierDuplicatePolicies.NextEligible, StringComparison.OrdinalIgnoreCase)
                            ? "Next Best"
                            : "VRS Invite";
                    var (dupDd, dupLabel) = CreateNativeDropdown(uiTournamentRoot, FormatDupLabel(localLink.duplicatePolicy), 115);
                    dupDd.style.height = 28;
                    dupDd.style.minHeight = 28;
                    dupDd.RegisterCallback<MouseUpEvent>(_ =>
                    {
                        bool isNext = string.Equals(localLink.duplicatePolicy, QualifierDuplicatePolicies.NextEligible, StringComparison.OrdinalIgnoreCase);
                        localLink.duplicatePolicy = isNext
                            ? QualifierDuplicatePolicies.WorldRanking
                            : QualifierDuplicatePolicies.NextEligible;
                        dupLabel.text = FormatDupLabel(localLink.duplicatePolicy);
                    });
                    dupRow.Add(dupDd);
                    sub.Add(dupRow);

                    qualList.Add(sub);
                }
            }

            var (addLinkBtn, _) = CreateNativeButton(uiTournamentRoot, "+ Add Link", primary: true);
            addLinkBtn.style.paddingLeft = 10;
            addLinkBtn.style.paddingRight = 10;
            addLinkBtn.style.paddingTop = 4;
            addLinkBtn.style.paddingBottom = 4;
            addLinkBtn.RegisterCallback<MouseUpEvent>(_ =>
            {
                int maxStage = DataHandler.tournamentStages?.tournamentStages?
                    .Where(s => s != null && s.parentTemplate == tournament.template && s.stage > 0)
                    .Select(s => s.stage)
                    .DefaultIfEmpty(1)
                    .Max() ?? 1;

                ExtensionRegistry.DatabaseConfig.qualifierLinks.Add(new QualifierLinkRule
                {
                    sourceTemplate = tournament.template,
                    sourceStage = maxStage,
                    sourceRegion = null,
                    minPosition = 1,
                    maxPosition = 1,
                    targetTemplate = 9,
                    targetStage = 1,
                    targetRegion = 3,
                    priority = 1,
                    duplicatePolicy = QualifierDuplicatePolicies.WorldRanking
                });
                RebuildQualifierRows();
                refreshValidation();
            });
            qualHeaderRow.Add(addLinkBtn);
            qualCard.Add(qualHeaderRow);
            RebuildQualifierRows();
            qualCard.Add(qualList);

            // ----- RIGHT CARD 4: MAJOR OVERRIDES (CONDITIONAL) -----
            int majorTpl = ExtensionRegistry.DatabaseConfig.majorOverrides?.template ?? 9;
            if (tournament.template == majorTpl || tournament.stickerMoneyHigh > 0)
            {
                var majCard = CreateCard("Major Overrides");
                rightCol.Add(majCard);

                var majCfg = ExtensionRegistry.DatabaseConfig.majorOverrides ??= new MajorOverrideConfig();
                var stickerTf = CreateNativeTextField(uiTournamentRoot, TournamentHarnessLogic.FormatIntCsv(majCfg.stickerStageIndices), "e.g. 2, 3, 4", 200);
                var playoffTf = CreateNativeTextField(uiTournamentRoot, majCfg.playoffStageIndex > 0 ? majCfg.playoffStageIndex.ToString() : "", "0 = auto", 90);

                stickerTf.RegisterValueChangedCallback(e => majCfg.stickerStageIndices = TournamentHarnessLogic.ParseIntCsv(e.newValue));
                playoffTf.RegisterValueChangedCallback(e =>
                {
                    if (int.TryParse(e.newValue, out int pv) && pv >= 0) majCfg.playoffStageIndex = pv;
                    else if (string.IsNullOrWhiteSpace(e.newValue)) majCfg.playoffStageIndex = 0;
                });

                majCard.Add(CreateNativeRow("Sticker Stages CSV", stickerTf, 160f, null, "Stage numbers that trigger Major sticker money payouts (blank = auto)."));
                majCard.Add(CreateNativeRow("Playoff Stage #", playoffTf, 160f, null, "Explicit playoff stage number for Major MVP/championship logic (0 = auto-detect final stage)."));

                // Uncapped Sticker Pool Low / High (bypasses vanilla focus-out snap-back order bug)
                var stickLowTf = CreateNativeTextField(uiTournamentRoot, tournament.stickerMoneyLow.ToString(), "0", 120);
                var stickHighTf = CreateNativeTextField(uiTournamentRoot, tournament.stickerMoneyHigh.ToString(), "0", 120);
                stickLowTf.maxLength = -1;
                stickHighTf.maxLength = -1;

                stickLowTf.RegisterValueChangedCallback(e =>
                {
                    if (long.TryParse((e.newValue ?? "").Replace(",", "").Trim(), out long val))
                    {
                        int clamped = (int)Math.Clamp(val, 0L, MajorAndHostPoolLogic.MaxSafeStickerMoney);
                        tournament.stickerMoneyLow = clamped;
                        if (tournament.stickerMoneyHigh < clamped)
                        {
                            tournament.stickerMoneyHigh = clamped;
                            stickHighTf.SetValueWithoutNotify(clamped.ToString());
                        }
                    }
                });
                stickHighTf.RegisterValueChangedCallback(e =>
                {
                    if (long.TryParse((e.newValue ?? "").Replace(",", "").Trim(), out long val))
                    {
                        int clamped = (int)Math.Clamp(val, 0L, MajorAndHostPoolLogic.MaxSafeStickerMoney);
                        tournament.stickerMoneyHigh = clamped;
                        if (tournament.stickerMoneyLow > clamped)
                        {
                            tournament.stickerMoneyLow = clamped;
                            stickLowTf.SetValueWithoutNotify(clamped.ToString());
                        }
                    }
                });

                majCard.Add(CreateNativeRow("Sticker Low ($)", stickLowTf, 160f, MakeInlineLabel("up to $2B"), "Minimum total Major sticker money pool distributed to participating teams (up to $2B)."));
                majCard.Add(CreateNativeRow("Sticker High ($)", stickHighTf, 160f, null, "Maximum total Major sticker money pool distributed to participating teams (up to $2B)."));

                var stickerPresets = new VisualElement();
                stickerPresets.style.flexDirection = FlexDirection.Row;
                stickerPresets.style.flexWrap = Wrap.Wrap;
                stickerPresets.style.alignItems = Align.Center;
                void AddStickerPreset(string label, int lo, int hi)
                {
                    var (btn, _) = CreateNativeButton(uiTournamentRoot, label, primary: false);
                    btn.style.marginRight = 6;
                    btn.style.marginBottom = 4;
                    btn.style.paddingLeft = 8;
                    btn.style.paddingRight = 8;
                    btn.style.paddingTop = 4;
                    btn.style.paddingBottom = 4;
                    btn.RegisterCallback<MouseUpEvent>(_ =>
                    {
                        tournament.stickerMoneyLow = lo;
                        tournament.stickerMoneyHigh = hi;
                        stickLowTf.SetValueWithoutNotify(lo.ToString());
                        stickHighTf.SetValueWithoutNotify(hi.ToString());
                    });
                    stickerPresets.Add(btn);
                }
                AddStickerPreset("Vanilla ($7M)", 6_500_000, 7_000_000);
                AddStickerPreset("Rio ($40M)", 25_000_000, 40_000_000);
                AddStickerPreset("Stockholm ($70M)", 45_000_000, 70_000_000);
                AddStickerPreset("Paris ($110M)", 70_000_000, 110_000_000);
                AddStickerPreset("Gambling ($250M)", 150_000_000, 250_000_000);
                majCard.Add(CreateNativeRow("Glory Days", stickerPresets, 160f, null, "Quick presets for historical Major sticker money eras."));

                // ===== DYNAMIC MAJOR ORGANIZERS (TOs): Name, Weight, Region, Pattern, Logo, Per-TO IGS =====
                majCfg.organizerRules ??= new List<MajorOrganizerRule>();
                var toDivider = new VisualElement();
                toDivider.style.borderTopWidth = 1;
                toDivider.style.borderTopColor = BorderSubtle;
                toDivider.style.marginTop = 10;
                toDivider.style.paddingTop = 10;
                majCard.Add(toDivider);

                var toHeader = new VisualElement();
                toHeader.style.flexDirection = FlexDirection.Row;
                toHeader.style.justifyContent = Justify.SpaceBetween;
                toHeader.style.alignItems = Align.Center;
                toHeader.style.marginBottom = 8;

                var toTitle = new UiLabel("DYNAMIC MAJOR ORGANIZERS (TOs)");
                toTitle.style.fontSize = 11;
                toTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                toTitle.style.color = AccentBlue;
                toTitle.tooltip = "Configure each Major TO's spawn weight, region, name pattern, dynamic logo, and whether Majors run by that TO count toward the Intel Grand Slam (e.g. IEM/ESL One = IGS Champ ★, PGL/BLAST = Not IGS).";
                toHeader.Add(toTitle);

                var toBtns = new VisualElement();
                toBtns.style.flexDirection = FlexDirection.Row;
                toBtns.style.alignItems = Align.Center;

                var toList = new VisualElement();

                string FormatToRegion(List<int> regs)
                {
                    if (regs == null || regs.Count == 0) return "Global";
                    if (regs.Count == 1) return MajorAndHostPoolLogic.GetRegionLabel(regs[0]);
                    if (regs.Contains(0) && regs.Contains(1) && !regs.Contains(2)) return "EU+AM";
                    return string.Join("+", regs.Select(MajorAndHostPoolLogic.GetRegionLabel));
                }

                List<int> CycleToRegion(List<int> cur)
                {
                    string key = FormatToRegion(cur);
                    return key switch
                    {
                        "Global" => new List<int> { 0 },
                        "EU" => new List<int> { 1 },
                        "Americas" => new List<int> { 2 },
                        "Asia/MENA" => new List<int> { 0, 1 },
                        _ => new List<int>()
                    };
                }

                string[] toIgsCycle = { "default", IgsTiers.Championship, IgsTiers.Eligible, IgsTiers.None };
                string FormatToIgs(string tier) => tier switch
                {
                    IgsTiers.Championship => "IGS Champ ★",
                    IgsTiers.Eligible => "IGS Eligible",
                    IgsTiers.None => "Not IGS",
                    _ => "Template Default"
                };

                string FormatToLogo(string logo) => logo switch
                {
                    "" or null or "auto" => "Auto (Match DB)",
                    "default" => "Keep Default",
                    _ => logo
                };

                void RebuildOrganizerRows()
                {
                    toList.Clear();
                    if (majCfg.organizerRules.Count == 0)
                    {
                        var emptyLbl = new UiLabel("Using built-in TO pool (IEM & ESL One default to IGS Champ ★). Click 'Load Pro TOs' to customize.");
                        emptyLbl.style.fontSize = 11;
                        emptyLbl.style.color = TextMuted;
                        emptyLbl.style.whiteSpace = WhiteSpace.Normal;
                        toList.Add(emptyLbl);
                        return;
                    }

                    foreach (var orgRule in majCfg.organizerRules)
                    {
                        var localOrg = orgRule;
                        var sub = new VisualElement();
                        sub.style.backgroundColor = BgSubCard;
                        sub.style.borderTopLeftRadius = 4;
                        sub.style.borderTopRightRadius = 4;
                        sub.style.borderBottomLeftRadius = 4;
                        sub.style.borderBottomRightRadius = 4;
                        sub.style.paddingTop = 8;
                        sub.style.paddingBottom = 8;
                        sub.style.paddingLeft = 8;
                        sub.style.paddingRight = 8;
                        sub.style.marginBottom = 6;

                        // Row 1: ON/OFF, Name, Weight, Region, Delete
                        var r1 = new VisualElement();
                        r1.style.flexDirection = FlexDirection.Row;
                        r1.style.alignItems = Align.Center;
                        r1.style.marginBottom = 6;

                        var (enBtn, enLbl) = CreateNativeButton(uiTournamentRoot, localOrg.enabled ? "ON" : "OFF", primary: false, success: localOrg.enabled);
                        enBtn.tooltip = "Toggle whether this TO can be rolled for future Majors.";
                        enBtn.style.width = 40;
                        enBtn.style.height = 26;
                        enBtn.style.paddingLeft = 4;
                        enBtn.style.paddingRight = 4;
                        enBtn.style.paddingTop = 2;
                        enBtn.style.paddingBottom = 2;
                        enBtn.style.marginRight = 6;
                        enBtn.RegisterCallback<MouseUpEvent>(_ =>
                        {
                            localOrg.enabled = !localOrg.enabled;
                            enLbl.text = localOrg.enabled ? "ON" : "OFF";
                            enBtn.style.backgroundColor = localOrg.enabled ? BgButtonSuccess : BgButtonSecondary;
                        });
                        r1.Add(enBtn);

                        var nameTf = CreateNativeTextField(uiTournamentRoot, localOrg.name, "Organizer name (e.g. IEM, PGL, BLAST.tv)", 120, 26);
                        nameTf.RegisterValueChangedCallback(e => localOrg.name = e.newValue ?? "");
                        nameTf.style.marginRight = 6;
                        r1.Add(nameTf);

                        r1.Add(MakeInlineLabel("Wt", 2, 4));
                        var wtTf = CreateNativeIntField(uiTournamentRoot, localOrg.weight, 42, v => localOrg.weight = Math.Max(0, v));
                        wtTf.style.height = 26;
                        wtTf.style.minHeight = 26;
                        wtTf.tooltip = "Relative probability weight when rolling a random Major organizer.";
                        wtTf.style.marginRight = 6;
                        r1.Add(wtTf);

                        var (regDd, regLbl) = CreateNativeDropdown(uiTournamentRoot, FormatToRegion(localOrg.allowedRegions), 94);
                        regDd.style.height = 26;
                        regDd.style.minHeight = 26;
                        regDd.tooltip = "Restrict which host regions this TO can operate in (Global, EU, Americas, Asia/MENA, EU+AM).";
                        regDd.RegisterCallback<MouseUpEvent>(_ =>
                        {
                            localOrg.allowedRegions = CycleToRegion(localOrg.allowedRegions);
                            regLbl.text = FormatToRegion(localOrg.allowedRegions);
                        });
                        r1.Add(regDd);

                        var sp = new VisualElement();
                        sp.style.flexGrow = 1;
                        r1.Add(sp);

                        var (delBtn, _) = CreateNativeButton(uiTournamentRoot, "×", primary: false, danger: true);
                        delBtn.tooltip = "Remove this Major organizer rule.";
                        delBtn.style.width = 24;
                        delBtn.style.height = 26;
                        delBtn.style.paddingLeft = 0;
                        delBtn.style.paddingRight = 0;
                        delBtn.style.paddingTop = 0;
                        delBtn.style.paddingBottom = 0;
                        delBtn.RegisterCallback<MouseUpEvent>(_ =>
                        {
                            majCfg.organizerRules.Remove(localOrg);
                            RebuildOrganizerRows();
                        });
                        r1.Add(delBtn);
                        sub.Add(r1);

                        // Row 2: Pattern
                        var r2 = new VisualElement();
                        r2.style.flexDirection = FlexDirection.Row;
                        r2.style.alignItems = Align.Center;
                        r2.style.marginBottom = 6;
                        r2.Add(MakeInlineLabel("Pat", 0, 6));
                        var patTf = CreateNativeTextField(uiTournamentRoot, localOrg.pattern, "Name format pattern. Tokens: {organizer}, {city}, {year}.", 336, 26);
                        patTf.style.flexGrow = 1;
                        patTf.RegisterValueChangedCallback(e => localOrg.pattern = e.newValue ?? "");
                        r2.Add(patTf);
                        sub.Add(r2);

                        // Row 3: Dynamic Logo picker + Per-TO IGS status
                        var r3 = new VisualElement();
                        r3.style.flexDirection = FlexDirection.Row;
                        r3.style.alignItems = Align.Center;

                        r3.Add(MakeInlineLabel("Logo", 0, 6));
                        var (logoDd, logoLbl) = CreateNativeDropdown(uiTournamentRoot, FormatToLogo(localOrg.logo), 170);
                        logoDd.style.height = 26;
                        logoDd.style.minHeight = 26;
                        logoDd.tooltip = "Dynamic logo for Majors run by this TO. 'Auto (Match DB)' borrows matching textures or DB tournament logos automatically (e.g. IEM Katowice's logo).";
                        logoDd.RegisterCallback<MouseUpEvent>(_ =>
                        {
                            var opts = new List<(string label, object value)>
                            {
                                ("Auto (Match DB)", "auto"),
                                ("Keep Default", "default")
                            };
                            opts.AddRange(availableLogoNames.Select(n => (n, (object)n)));
                            ShowNativeSearchPicker(expansionView, uiTournamentRoot, $"Logo for {localOrg.name} Major", opts, selected =>
                            {
                                if (selected is string val)
                                {
                                    localOrg.logo = val;
                                    logoLbl.text = FormatToLogo(val);
                                }
                            });
                        });
                        logoDd.style.marginRight = 8;
                        r3.Add(logoDd);

                        r3.Add(MakeInlineLabel("IGS", 0, 6));
                        var (toIgsDd, toIgsLbl) = CreateNativeDropdown(uiTournamentRoot, FormatToIgs(localOrg.igsTier), 124);
                        toIgsDd.style.height = 26;
                        toIgsDd.style.minHeight = 26;
                        toIgsDd.tooltip = "Controls whether Majors hosted by this TO count toward the Intel Grand Slam (e.g. IEM & ESL One = IGS Champ ★; PGL/BLAST = Not IGS).";
                        toIgsDd.RegisterCallback<MouseUpEvent>(_ =>
                        {
                            int curIdx = Array.IndexOf(toIgsCycle, string.IsNullOrEmpty(localOrg.igsTier) ? "default" : localOrg.igsTier);
                            localOrg.igsTier = toIgsCycle[(curIdx + 1) % toIgsCycle.Length];
                            toIgsLbl.text = FormatToIgs(localOrg.igsTier);
                        });
                        r3.Add(toIgsDd);
                        sub.Add(r3);

                        toList.Add(sub);
                    }
                }

                var (loadProBtn, _) = CreateNativeButton(uiTournamentRoot, "Load Pro TOs", primary: false);
                loadProBtn.tooltip = "Populate the 10 curated CS Major TOs (IEM & ESL One set to IGS Champ ★ by default).";
                loadProBtn.style.marginRight = 6;
                loadProBtn.style.paddingLeft = 8;
                loadProBtn.style.paddingRight = 8;
                loadProBtn.style.paddingTop = 4;
                loadProBtn.style.paddingBottom = 4;
                loadProBtn.RegisterCallback<MouseUpEvent>(_ =>
                {
                    majCfg.organizerRules = MajorAndHostPoolLogic.CreateDefaultOrganizerRules();
                    RebuildOrganizerRows();
                });
                toBtns.Add(loadProBtn);

                var (addToBtn, _) = CreateNativeButton(uiTournamentRoot, "+ Add TO", primary: true);
                addToBtn.tooltip = "Add a custom Major organizer rule.";
                addToBtn.style.paddingLeft = 8;
                addToBtn.style.paddingRight = 8;
                addToBtn.style.paddingTop = 4;
                addToBtn.style.paddingBottom = 4;
                addToBtn.RegisterCallback<MouseUpEvent>(_ =>
                {
                    majCfg.organizerRules.Add(new MajorOrganizerRule
                    {
                        name = "Custom TO",
                        pattern = "{organizer} {city} Major {year}",
                        logo = "auto",
                        igsTier = "default",
                        weight = 10,
                        enabled = true
                    });
                    RebuildOrganizerRows();
                });
                toBtns.Add(addToBtn);

                toHeader.Add(toBtns);
                majCard.Add(toHeader);
                RebuildOrganizerRows();
                majCard.Add(toList);
            }

            // ----- RIGHT CARD 4b: AWARDS PRESTIGE & INTEL GRAND SLAM -----
            var igsAwardCard = CreateCard("Awards Prestige & Intel Grand Slam");
            rightCol.Add(igsAwardCard);

            var awardRule = ExtensionRegistry.GetOrCreateDatabaseAwardRule(tournament.template);
            string[] awardTierOrder =
            {
                AwardTiers.Auto,
                AwardTiers.Major,
                AwardTiers.SuperElite,
                AwardTiers.BigEvent,
                AwardTiers.Medium,
                AwardTiers.Minor,
                AwardTiers.None
            };
            string FormatAwardTierLabel(string tier) => tier switch
            {
                AwardTiers.Major => "Major (1.00)",
                AwardTiers.SuperElite => "Super-Elite (0.85)",
                AwardTiers.BigEvent => "Big Event (0.65)",
                AwardTiers.Medium => "Medium (0.40)",
                AwardTiers.Minor => "Minor (0.20)",
                AwardTiers.None => "None (0.00)",
                _ => "Auto (by Rep)"
            };

            var (awardDd, awardDdLabel) = CreateNativeDropdown(uiTournamentRoot, FormatAwardTierLabel(awardRule.awardTier), 210);
            awardDd.RegisterCallback<MouseUpEvent>(_ =>
            {
                int idx = Array.IndexOf(awardTierOrder, awardRule.awardTier);
                awardRule.awardTier = awardTierOrder[(idx + 1) % awardTierOrder.Length];
                awardDdLabel.text = FormatAwardTierLabel(awardRule.awardTier);
            });
            igsAwardCard.Add(CreateNativeRow("Award Tier", awardDd, 160f, null, "Prestige multiplier used by BetterRatingsAndAwards for dynamic MVP/EVP budgets and HLTV Top 20 weighting."));

            var weightTf = CreateNativeTextField(
                uiTournamentRoot,
                awardRule.weightOverride > 0f ? awardRule.weightOverride.ToString("0.00") : "0",
                "0 = auto from tier",
                80);
            weightTf.RegisterValueChangedCallback(e =>
            {
                if (float.TryParse(e.newValue, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float w) && w >= 0f)
                {
                    awardRule.weightOverride = w;
                }
                else if (string.IsNullOrWhiteSpace(e.newValue))
                {
                    awardRule.weightOverride = 0f;
                }
            });
            igsAwardCard.Add(CreateNativeRow("Weight Override", weightTf, 160f, MakeInlineLabel("0 = auto"), "Override event prestige weight directly (0 uses Award Tier default)."));

            string[] igsTierOrder = { IgsTiers.None, IgsTiers.Eligible, IgsTiers.Championship };
            string FormatIgsTierLabel(string tier) => tier switch
            {
                IgsTiers.Eligible => "IGS Eligible",
                IgsTiers.Championship => "IGS Championship ★",
                _ => "Not Eligible"
            };
            string currentIgsTier = ExtensionRegistry.GetIgsEventTier(tournament.template);
            var (igsDd, igsDdLabel) = CreateNativeDropdown(uiTournamentRoot, FormatIgsTierLabel(currentIgsTier), 210);
            igsDd.RegisterCallback<MouseUpEvent>(_ =>
            {
                string cur = ExtensionRegistry.GetIgsEventTier(tournament.template);
                int idx = Array.IndexOf(igsTierOrder, cur);
                string next = igsTierOrder[(idx + 1) % igsTierOrder.Length];
                ExtensionRegistry.SetDatabaseIgsEventTier(tournament.template, next);
                igsDdLabel.text = FormatIgsTierLabel(next);
            });
            igsAwardCard.Add(CreateNativeRow("IGS Status", igsDd, 160f, null, "Template-level Intel Grand Slam status. For Majors with Dynamic TOs, per-TO IGS rules (e.g. IEM/ESL One = IGS Champ ★) take priority per edition."));

            // ----- RIGHT CARD 5: VALIDATION HARNESS -----
            var valCard = new VisualElement();
            ApplyCardChrome(valCard);
            rightCol.Add(valCard);

            var valHeaderRow = new VisualElement();
            valHeaderRow.style.flexDirection = FlexDirection.Row;
            valHeaderRow.style.justifyContent = Justify.SpaceBetween;
            valHeaderRow.style.alignItems = Align.Center;
            valHeaderRow.style.marginBottom = 10;

            var valTitle = new UiLabel("VALIDATION HARNESS");
            valTitle.style.fontSize = 12;
            valTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            valTitle.style.color = AccentBlue;
            valHeaderRow.Add(valTitle);

            var valSummary = new UiLabel();
            valSummary.style.fontSize = 11;
            valSummary.style.color = TextMuted;
            valHeaderRow.Add(valSummary);
            valCard.Add(valHeaderRow);

            var resultsBox = new VisualElement();
            valCard.Add(resultsBox);

            refreshValidation = () =>
            {
                resultsBox.Clear();
                var stageInputs = DataHandler.tournamentStages.tournamentStages
                    .Where(s => s != null && s.parentTemplate == tournament.template)
                    .OrderBy(s => s.stage)
                    .Select(s => new StageValidationInput
                    {
                        Stage = s.stage,
                        Name = s.GetName(),
                        FormatType = (int)s.formatType,
                        Participants = s.numberOfParticipants,
                        Groups = s.groups,
                        DaysOfWeekCount = s.daysOfWeekPlayed?.Count ?? 0,
                        RequiredWins = s.requiredWins,
                        MaxLosses = s.maxLosses,
                        NextStagePrizeCount = s.prizes?.Count(p => p.progressType == TournamentPrize.ProgressType.nextStage) ?? 0,
                        Region = (int)s.regionEligibility,
                        Config = ExtensionRegistry.FindDatabaseStageConfig(s.parentTemplate, s.stage, (int)s.regionEligibility)
                    })
                    .ToList();

                var incoming = ExtensionRegistry.DatabaseConfig.qualifierLinks
                    .Where(q => q != null && q.targetTemplate == tournament.template)
                    .ToList();

                var issues = TournamentHarnessLogic.ValidateTournamentSetup(tournament.name, stageInputs, incoming);
                int errors = issues.Count(x => x.Severity == "ERROR");
                int warnings = issues.Count(x => x.Severity == "WARN");
                valSummary.text = $"{errors} error{(errors == 1 ? "" : "s")}, {warnings} warning{(warnings == 1 ? "" : "s")}";
                valSummary.style.color = errors > 0
                    ? new Color(1f, 0.50f, 0.50f)
                    : warnings > 0
                        ? new Color(1f, 0.82f, 0.40f)
                        : AccentMint;

                foreach (var issue in issues)
                {
                    var row = new VisualElement();
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.alignItems = Align.FlexStart;
                    row.style.marginBottom = 6;

                    var badge = new UiLabel(issue.Severity);
                    badge.style.minWidth = 48;
                    badge.style.unityTextAlign = TextAnchor.MiddleCenter;
                    badge.style.fontSize = 10;
                    badge.style.unityFontStyleAndWeight = FontStyle.Bold;
                    badge.style.color = Color.white;
                    badge.style.backgroundColor = issue.Severity == "ERROR"
                        ? BadgeErrBg
                        : issue.Severity == "WARN"
                            ? BadgeWarnBg
                            : BadgeOkBg;
                    badge.style.borderTopLeftRadius = 3;
                    badge.style.borderTopRightRadius = 3;
                    badge.style.borderBottomLeftRadius = 3;
                    badge.style.borderBottomRightRadius = 3;
                    badge.style.paddingTop = 2;
                    badge.style.paddingBottom = 2;
                    badge.style.paddingLeft = 5;
                    badge.style.paddingRight = 5;
                    badge.style.marginRight = 8;
                    badge.style.marginTop = 1;
                    row.Add(badge);

                    var msg = new UiLabel(issue.Message);
                    msg.style.fontSize = 12;
                    msg.style.color = TextBody;
                    msg.style.whiteSpace = WhiteSpace.Normal;
                    msg.style.flexShrink = 1;
                    row.Add(msg);

                    resultsBox.Add(row);
                }
            };

            refreshValidation();
        }

        // ===== SHARED NATIVE UI HELPERS =====

        internal static VisualElement CreateCard(string title)
        {
            var card = new VisualElement();
            ApplyCardChrome(card);

            var lbl = new UiLabel(title.ToUpperInvariant());
            lbl.style.fontSize = 12;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = AccentBlue;
            lbl.style.marginBottom = 10;
            card.Add(lbl);
            return card;
        }

        internal static void ApplyCardChrome(VisualElement card)
        {
            card.style.backgroundColor = BgCard;
            card.style.borderTopWidth = 1;
            card.style.borderBottomWidth = 1;
            card.style.borderLeftWidth = 1;
            card.style.borderRightWidth = 1;
            card.style.borderTopColor = BorderSubtle;
            card.style.borderBottomColor = BorderSubtle;
            card.style.borderLeftColor = BorderSubtle;
            card.style.borderRightColor = BorderSubtle;
            card.style.borderTopLeftRadius = 6;
            card.style.borderTopRightRadius = 6;
            card.style.borderBottomLeftRadius = 6;
            card.style.borderBottomRightRadius = 6;
            card.style.paddingTop = 16;
            card.style.paddingBottom = 16;
            card.style.paddingLeft = 16;
            card.style.paddingRight = 16;
            card.style.marginBottom = 14;
        }

        internal static VisualElement CreateNativeRow(string labelText, VisualElement control, float labelWidth = 190f, VisualElement extra = null, string tooltip = null)
        {
            var row = new VisualElement();
            row.AddToClassList("row");
            row.AddToClassList("mb-inside");
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 34;
            row.style.marginBottom = 8;
            if (!string.IsNullOrEmpty(tooltip))
            {
                row.tooltip = tooltip;
            }

            var lbl = new UiLabel(labelText.ToUpperInvariant());
            lbl.AddToClassList("small-text-title");
            lbl.AddToClassList("mtb-auto");
            lbl.style.width = labelWidth;
            lbl.style.minWidth = labelWidth;
            lbl.style.fontSize = 12;
            lbl.style.color = TextLabel;
            if (!string.IsNullOrEmpty(tooltip))
            {
                lbl.tooltip = tooltip;
            }
            row.Add(lbl);

            row.Add(control);
            if (extra != null)
            {
                extra.style.marginLeft = 8;
                row.Add(extra);
            }
            return row;
        }

        internal static VisualElement CreateStageRow(string labelText, VisualElement control, VisualElement extra = null)
        {
            var row = new VisualElement();
            row.AddToClassList("row");
            row.AddToClassList("data-editor-standard-row");
            row.AddToClassList("mb-inside");
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 34;
            row.style.marginBottom = 6;

            var lbl = new UiLabel(labelText.ToUpperInvariant());
            lbl.AddToClassList("small-text-title");
            lbl.AddToClassList("mtb-auto");
            lbl.style.width = 190;
            lbl.style.minWidth = 190;
            lbl.style.fontSize = 12;
            lbl.style.color = TextLabel;
            row.Add(lbl);

            row.Add(control);
            if (extra != null)
            {
                row.Add(extra);
            }
            return row;
        }

        internal static UiLabel MakeInlineLabel(string text, float marginLeft = 0f, float marginRight = 6f)
        {
            var lbl = new UiLabel(text);
            lbl.style.fontSize = 11;
            lbl.style.color = TextLabel;
            lbl.style.marginLeft = marginLeft;
            lbl.style.marginRight = marginRight;
            return lbl;
        }

        internal static TextField CreateNativeTextField(VisualElement uiTournamentRoot, string value, string tooltip, float width, float height = 32f)
        {
            var tf = new TextField { value = value ?? "", tooltip = tooltip ?? "" };
            StyleTextFieldNative(uiTournamentRoot, tf, width, height);
            return tf;
        }

        internal static TextField CreateNativeIntField(VisualElement uiTournamentRoot, int value, float width, Action<int> onValid)
        {
            var tf = new TextField { value = value.ToString() };
            StyleTextFieldNative(uiTournamentRoot, tf, width, 30f);
            tf.RegisterValueChangedCallback(e =>
            {
                if (int.TryParse(e.newValue, out int parsed))
                {
                    onValid(parsed);
                }
            });
            return tf;
        }

        internal static void StyleTextFieldNative(VisualElement uiTournamentRoot, TextField tf, float width, float height = 32f)
        {
            var template = uiTournamentRoot?.Q<TextField>("DataEditorTournamentBasicsName");
            if (template != null)
            {
                foreach (var cls in template.GetClasses())
                {
                    if (!cls.StartsWith("unity-", StringComparison.Ordinal))
                    {
                        tf.AddToClassList(cls);
                    }
                }
            }

            tf.style.width = width;
            tf.style.height = height;
            tf.style.minHeight = height;
            tf.style.marginLeft = 0;
            tf.style.marginRight = 0;
            tf.style.marginTop = 0;
            tf.style.marginBottom = 0;
            tf.style.fontSize = 13;

            var innerLbl = tf.Q<UiLabel>();
            if (innerLbl != null && string.IsNullOrEmpty(innerLbl.text))
            {
                innerLbl.style.display = DisplayStyle.None;
            }

            var input = tf.Q(className: "unity-text-field__input") ?? tf.Q(className: "unity-base-text-field__input");
            if (input != null)
            {
                var templateInput = template?.Q(className: "unity-text-field__input") ?? template?.Q(className: "unity-base-text-field__input");
                if (templateInput != null)
                {
                    foreach (var cls in templateInput.GetClasses())
                    {
                        if (!cls.StartsWith("unity-", StringComparison.Ordinal))
                        {
                            input.AddToClassList(cls);
                        }
                    }
                }

                input.style.backgroundColor = BgInput;
                input.style.color = TextPrimary;
                input.style.borderTopWidth = 0;
                input.style.borderBottomWidth = 0;
                input.style.borderLeftWidth = 0;
                input.style.borderRightWidth = 0;
                input.style.borderTopLeftRadius = 4;
                input.style.borderTopRightRadius = 4;
                input.style.borderBottomLeftRadius = 4;
                input.style.borderBottomRightRadius = 4;
                input.style.paddingLeft = 10;
                input.style.paddingRight = 10;
                input.style.paddingTop = 4;
                input.style.paddingBottom = 4;
                input.style.unityTextAlign = TextAnchor.MiddleLeft;
                input.style.fontSize = 13;
            }
        }

        internal static (VisualElement container, UiLabel label) CreateNativeButton(
            VisualElement uiTournamentRoot,
            string text,
            bool primary = true,
            bool danger = false,
            bool success = false)
        {
            var container = new VisualElement();
            var label = new UiLabel(text);

            var copyTemplate = primary ? uiTournamentRoot?.Q<VisualElement>("DataEditorCopyTournament") : null;
            if (copyTemplate != null)
            {
                foreach (var cls in copyTemplate.GetClasses())
                {
                    if (cls != "hidden")
                    {
                        container.AddToClassList(cls);
                    }
                }
                var copyLbl = copyTemplate.Q<UiLabel>();
                if (copyLbl != null)
                {
                    foreach (var cls in copyLbl.GetClasses())
                    {
                        label.AddToClassList(cls);
                    }
                }
            }
            else
            {
                container.AddToClassList("hover-effect");
                container.AddToClassList("standard-click");
                container.style.backgroundColor = danger
                    ? BgButtonDanger
                    : success
                        ? BgButtonSuccess
                        : primary
                            ? BgButtonPrimary
                            : BgButtonSecondary;
            }

            if (!container.ClassListContains("hover-effect"))
            {
                container.AddToClassList("hover-effect");
            }
            if (!container.ClassListContains("standard-click"))
            {
                container.AddToClassList("standard-click");
            }

            container.style.borderTopLeftRadius = 4;
            container.style.borderTopRightRadius = 4;
            container.style.borderBottomLeftRadius = 4;
            container.style.borderBottomRightRadius = 4;
            container.style.paddingLeft = 12;
            container.style.paddingRight = 12;
            container.style.paddingTop = 6;
            container.style.paddingBottom = 6;
            container.style.alignItems = Align.Center;
            container.style.justifyContent = Justify.Center;
            container.style.alignSelf = Align.FlexStart;
            container.style.marginTop = 0;
            container.style.marginBottom = 0;

            label.style.color = TextPrimary;
            label.style.fontSize = 12;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.pickingMode = PickingMode.Ignore;
            container.Add(label);

            return (container, label);
        }

        internal static (VisualElement container, UiLabel textLabel) CreateNativeDropdown(
            VisualElement uiTournamentRoot,
            string text,
            float width)
        {
            var container = new VisualElement();
            var template = uiTournamentRoot?.Q<VisualElement>("DataEditorTournamentDynamicLocationDropdown");
            if (template != null)
            {
                foreach (var cls in template.GetClasses())
                {
                    if (cls != "hidden")
                    {
                        container.AddToClassList(cls);
                    }
                }
            }

            container.AddToClassList("hover-effect");
            container.AddToClassList("standard-click");
            container.style.flexDirection = FlexDirection.Row;
            container.style.justifyContent = Justify.SpaceBetween;
            container.style.alignItems = Align.Center;
            container.style.width = width;
            container.style.height = 32;
            container.style.minHeight = 32;
            container.style.paddingLeft = 10;
            container.style.paddingRight = 10;
            container.style.backgroundColor = BgInput;
            container.style.borderTopLeftRadius = 4;
            container.style.borderTopRightRadius = 4;
            container.style.borderBottomLeftRadius = 4;
            container.style.borderBottomRightRadius = 4;

            var textLabel = new UiLabel(text ?? "");
            textLabel.style.color = TextPrimary;
            textLabel.style.fontSize = 13;
            textLabel.style.overflow = Overflow.Hidden;
            textLabel.style.textOverflow = TextOverflow.Ellipsis;
            textLabel.style.whiteSpace = WhiteSpace.NoWrap;
            textLabel.style.flexShrink = 1;
            textLabel.pickingMode = PickingMode.Ignore;
            container.Add(textLabel);

            var caret = new UiLabel("▾");
            caret.style.color = TextCaret;
            caret.style.fontSize = 12;
            caret.style.marginLeft = 8;
            caret.pickingMode = PickingMode.Ignore;
            container.Add(caret);

            return (container, textLabel);
        }

        internal static VisualElement CreateNativeToggleSwitch(bool initialValue, Action<bool> onChanged)
        {
            bool state = initialValue;
            var sw = new VisualElement();
            sw.AddToClassList("toggle-switch");
            sw.AddToClassList("hover-effect");
            sw.AddToClassList("standard-click");
            if (state)
            {
                sw.AddToClassList("on");
            }

            var knob = new VisualElement();
            knob.AddToClassList("toggle-knob");
            knob.pickingMode = PickingMode.Ignore;
            sw.Add(knob);

            sw.RegisterCallback<MouseUpEvent>(_ =>
            {
                state = !state;
                if (state) sw.AddToClassList("on");
                else sw.RemoveFromClassList("on");
                onChanged?.Invoke(state);
            });

            return sw;
        }

        private static void ShowNativeSearchPicker(
            VisualElement overlayHost,
            VisualElement uiTournamentRoot,
            string title,
            List<(string label, object value)> items,
            Action<object> onSelect)
        {
            overlayHost.Q<VisualElement>(PickerOverlayName)?.RemoveFromHierarchy();

            var backdrop = new VisualElement { name = PickerOverlayName };
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0;
            backdrop.style.right = 0;
            backdrop.style.top = 0;
            backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0.031f, 0.047f, 0.071f, 0.72f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.RegisterCallback<MouseUpEvent>(e =>
            {
                if (e.target == backdrop)
                {
                    backdrop.RemoveFromHierarchy();
                }
            });

            var modal = new VisualElement();
            modal.style.width = 420;
            modal.style.maxHeight = 520;
            modal.style.backgroundColor = new Color(0.102f, 0.129f, 0.169f, 1f); // #1a212b
            modal.style.borderTopWidth = 1;
            modal.style.borderBottomWidth = 1;
            modal.style.borderLeftWidth = 1;
            modal.style.borderRightWidth = 1;
            modal.style.borderTopColor = BorderModal;
            modal.style.borderBottomColor = BorderModal;
            modal.style.borderLeftColor = BorderModal;
            modal.style.borderRightColor = BorderModal;
            modal.style.borderTopLeftRadius = 6;
            modal.style.borderTopRightRadius = 6;
            modal.style.borderBottomLeftRadius = 6;
            modal.style.borderBottomRightRadius = 6;
            modal.style.paddingTop = 16;
            modal.style.paddingBottom = 16;
            modal.style.paddingLeft = 16;
            modal.style.paddingRight = 16;
            backdrop.Add(modal);

            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.alignItems = Align.Center;
            header.style.marginBottom = 10;

            var titleLbl = new UiLabel(title);
            titleLbl.style.fontSize = 14;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = TextPrimary;
            header.Add(titleLbl);

            var (closeBtn, _) = CreateNativeButton(uiTournamentRoot, "Close", primary: false);
            closeBtn.style.paddingLeft = 10;
            closeBtn.style.paddingRight = 10;
            closeBtn.style.paddingTop = 4;
            closeBtn.style.paddingBottom = 4;
            closeBtn.RegisterCallback<MouseUpEvent>(_ => backdrop.RemoveFromHierarchy());
            header.Add(closeBtn);
            modal.Add(header);

            var searchTf = CreateNativeTextField(uiTournamentRoot, "", "Type to filter...", 388);
            modal.Add(searchTf);

            var listScroll = new ScrollView(ScrollViewMode.Vertical);
            listScroll.style.flexGrow = 1;
            listScroll.style.marginTop = 8;
            listScroll.style.maxHeight = 380;
            modal.Add(listScroll);

            void Populate(string filter)
            {
                listScroll.Clear();
                string needle = (filter ?? "").Trim();
                var matches = string.IsNullOrEmpty(needle)
                    ? items
                    : items.Where(it => it.label != null && it.label.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0).ToList();

                if (matches.Count == 0)
                {
                    var empty = new UiLabel("No matches found.");
                    empty.style.fontSize = 12;
                    empty.style.color = TextMuted;
                    empty.style.paddingTop = 8;
                    listScroll.Add(empty);
                    return;
                }

                foreach (var item in matches)
                {
                    var localItem = item;
                    var row = new VisualElement();
                    row.AddToClassList("hover-effect");
                    row.AddToClassList("standard-click");
                    row.style.backgroundColor = new Color(0.137f, 0.176f, 0.231f, 1f); // #232d3b
                    row.style.borderTopLeftRadius = 4;
                    row.style.borderTopRightRadius = 4;
                    row.style.borderBottomLeftRadius = 4;
                    row.style.borderBottomRightRadius = 4;
                    row.style.paddingTop = 8;
                    row.style.paddingBottom = 8;
                    row.style.paddingLeft = 10;
                    row.style.paddingRight = 10;
                    row.style.marginBottom = 4;

                    var lbl = new UiLabel(localItem.label ?? "");
                    lbl.style.fontSize = 13;
                    lbl.style.color = TextPrimary;
                    lbl.pickingMode = PickingMode.Ignore;
                    row.Add(lbl);

                    row.RegisterCallback<MouseUpEvent>(_ =>
                    {
                        backdrop.RemoveFromHierarchy();
                        onSelect?.Invoke(localItem.value);
                    });
                    listScroll.Add(row);
                }
            }

            Populate("");
            searchTf.RegisterValueChangedCallback(e => Populate(e.newValue));
            overlayHost.Add(backdrop);
        }

        private static string ResolvePreviewCity(SeasonLocationPin pin, string fallback)
        {
            if (pin != null && !string.IsNullOrWhiteSpace(pin.customCityName))
            {
                return pin.customCityName.Trim();
            }
            if (pin != null && pin.nationId > 0)
            {
                var nat = DataHandler.FindNationById(pin.nationId);
                if (nat != null)
                {
                    return nat.GetCityName(Math.Clamp(pin.cityIndex, 0, Math.Max(0, nat.maxIndexOfCities)));
                }
            }
            return fallback;
        }

        private static string ResolvePreviewCountry(SeasonLocationPin pin)
        {
            if (pin != null && pin.nationId > 0)
            {
                var nat = DataHandler.FindNationById(pin.nationId);
                if (nat != null)
                {
                    return nat.GetName() ?? "";
                }
            }
            return "";
        }

        private static string GetScheduleLabel(string s) => s switch
        {
            TournamentHarnessLogic.ScheduleSpringOnly => "Spring Only",
            TournamentHarnessLogic.ScheduleFallOnly => "Fall Only",
            _ => "Both (Spring + Fall)"
        };
    }
}
