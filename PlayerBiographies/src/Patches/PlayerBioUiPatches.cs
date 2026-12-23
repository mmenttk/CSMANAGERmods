using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using PlayerBiographies.Core;
using UnityEngine;
using UnityEngine.UIElements;
using UiLabel = UnityEngine.UIElements.Label;

namespace PlayerBiographies.Patches
{
    [HarmonyPatch]
    public static class PlayerBioUiPatches
    {
        private const string TaglineBadgeName = "PlayerBioMediaTagline";
        private const string BioButtonName = "PlayerBiographyButton";
        private const string OverlayName = "PlayerBiographyOverlay";
        private const string CardPlayerName = "PlayerBioCardName";
        private const string CardTaglinePill = "PlayerBioCardTaglinePill";
        private const string CardTaglineText = "PlayerBioCardTaglineText";
        private const string CardHeaderSummary = "PlayerBioCardSummary";
        private const string CardScrollName = "PlayerBioCardScroll";
        private const string ToneButtonName = "PlayerBioToneButton";
        private const string ToneButtonLabel = "PlayerBioToneButtonLabel";
        private const string RerollButtonName = "PlayerBioRerollButton";
        private const string CopyButtonName = "PlayerBioCopyButton";
        private const string CopyButtonLabel = "PlayerBioCopyButtonLabel";
        private const string CloseButtonName = "PlayerBioCloseButton";

        private static readonly Dictionary<int, int> RerollOffsets = new Dictionary<int, int>();
        private static BioTone? _sessionToneOverride;
        private static string _lastClipboardText = string.Empty;

        private static readonly PropertyInfo ClipboardProp =
            AccessTools.Property(AccessTools.TypeByName("UnityEngine.GUIUtility"), "systemCopyBuffer");

        private static readonly Color BackdropColor = new Color(0.03f, 0.05f, 0.08f, 0.78f);
        private static readonly Color CardBg = new Color(0.10f, 0.13f, 0.16f, 0.99f);
        private static readonly Color CardBorder = new Color(0.22f, 0.28f, 0.35f, 1f);
        private static readonly Color SectionTitleColor = new Color(0.86f, 0.68f, 0.30f, 1f);
        private static readonly Color BodyTextColor = new Color(0.86f, 0.89f, 0.93f, 1f);
        private static readonly Color SubheaderColor = new Color(0.62f, 0.69f, 0.77f, 1f);
        private static readonly Color TriviaBg = new Color(0.08f, 0.10f, 0.13f, 0.95f);
        private static readonly Color TriviaAccent = new Color(0.85f, 0.64f, 0.25f, 1f);
        private static readonly Color ActionBg = new Color(0.16f, 0.20f, 0.25f, 0.96f);
        private static readonly Color ActionBorder = new Color(0.28f, 0.35f, 0.43f, 1f);
        private static readonly Color ActionText = new Color(0.89f, 0.92f, 0.96f, 1f);

        private static BioTone CurrentTone => _sessionToneOverride ?? Plugin.GetConfiguredTone();

        [HarmonyPatch(typeof(DashboardManager), "Start")]
        [HarmonyPostfix]
        public static void DashboardManager_Start_ResetCache_Postfix()
        {
            RerollOffsets.Clear();
            _sessionToneOverride = null;
        }

        [HarmonyPatch(typeof(UIFunctions), nameof(UIFunctions.PopulatePlayerPage))]
        [HarmonyPostfix]
        public static void PopulatePlayerPage_Postfix(VisualElement root, Player player, bool matchEngine, bool tooltip)
        {
            if ((Plugin.EnableMod != null && !Plugin.EnableMod.Value) ||
                root == null || player == null || tooltip || matchEngine)
            {
                return;
            }

            try
            {
                var snapshot = PlayerBioSnapshotBuilder.Build(player);
                int reroll = RerollOffsets.TryGetValue(player.id, out int off) ? off : 0;
                bool respectFog = Plugin.RespectScoutingFogOfWar != null && Plugin.RespectScoutingFogOfWar.Value;
                var result = BiographyGenerator.Generate(snapshot, CurrentTone, respectFog, reroll);

                EnsureAndHideOverlay(root);
                EnsureAndUpdateTaglineBadge(root, result);
                EnsureBiographyButton(root);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[PlayerBiographies] Error populating UI for player {player.id}: {ex}");
            }
        }

        private static void EnsureAndUpdateTaglineBadge(VisualElement root, PlayerBioResult result)
        {
            var badge = root.Q<VisualElement>(TaglineBadgeName);
            if (badge == null)
            {
                var anchor = root.Q<UiLabel>("PlayerAge") ?? root.Q<UiLabel>("PlayerName");
                var parent = anchor?.parent;
                if (parent == null)
                {
                    return;
                }

                badge = CreateTaglinePill(TaglineBadgeName, $"{TaglineBadgeName}Text", clickable: true);
                badge.style.marginLeft = 0;
                badge.style.marginTop = 2;
                badge.style.marginBottom = 2;
                badge.style.paddingLeft = 5;
                badge.style.paddingRight = 5;
                badge.style.alignSelf = Align.FlexStart;
                badge.style.maxWidth = Length.Percent(100);
                badge.style.overflow = Overflow.Hidden;

                var badgeLbl = badge.Q<UiLabel>($"{TaglineBadgeName}Text");
                if (badgeLbl != null)
                {
                    badgeLbl.style.fontSize = 10;
                    badgeLbl.style.textOverflow = TextOverflow.Ellipsis;
                    badgeLbl.style.overflow = Overflow.Hidden;
                    badgeLbl.style.maxWidth = Length.Percent(100);
                }

                badge.RegisterCallback<MouseUpEvent>(_ => OpenOverlayForCurrentPlayer(root));

                int idx = parent.IndexOf(anchor);
                parent.Insert(idx + 1, badge);
            }

            bool show = Plugin.ShowMediaTaglineBadge == null || Plugin.ShowMediaTaglineBadge.Value;
            if (show)
            {
                badge.RemoveFromClassList("hidden");
                badge.style.display = DisplayStyle.Flex;
                UpdateTaglinePill(badge, $"{TaglineBadgeName}Text", result.Tagline, result.TaglineTier);
                badge.tooltip = "Click to open full player biography";
            }
            else
            {
                badge.AddToClassList("hidden");
                badge.style.display = DisplayStyle.None;
            }
        }

        private static void EnsureBiographyButton(VisualElement root)
        {
            if (root.Q<VisualElement>(BioButtonName) != null)
            {
                return;
            }

            var statsBtn = root.Q<VisualElement>("PlayerDetailedStatsButton");
            var parent = statsBtn?.parent;
            if (parent == null)
            {
                return;
            }

            var row = new VisualElement { name = "PlayerBioActionRow" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Stretch;
            row.style.width = Length.Percent(100);
            row.style.flexShrink = 0;

            int idx = parent.IndexOf(statsBtn);
            parent.Insert(idx, row);

            row.Add(statsBtn);
            statsBtn.style.flexGrow = 1;
            statsBtn.style.flexBasis = 0;
            statsBtn.style.width = StyleKeyword.Auto;
            statsBtn.style.marginLeft = 0;
            statsBtn.style.marginRight = 6;

            var bioBtn = new VisualElement { name = BioButtonName };
            foreach (var cls in statsBtn.GetClasses())
            {
                if (!string.IsNullOrEmpty(cls) && !string.Equals(cls, "hidden", StringComparison.Ordinal))
                {
                    bioBtn.AddToClassList(cls);
                }
            }
            bioBtn.AddToClassList("hover-effect");
            bioBtn.AddToClassList("standard-click");

            bioBtn.style.flexGrow = 1;
            bioBtn.style.flexBasis = 0;
            bioBtn.style.width = StyleKeyword.Auto;
            bioBtn.style.marginLeft = 0;
            bioBtn.style.marginRight = 0;
            bioBtn.style.justifyContent = Justify.Center;
            bioBtn.style.alignItems = Align.Center;

            var statsLbl = statsBtn.Q<UiLabel>();
            var lbl = new UiLabel("Biography")
            {
                pickingMode = PickingMode.Ignore
            };
            if (statsLbl != null)
            {
                foreach (var cls in statsLbl.GetClasses())
                {
                    if (!string.IsNullOrEmpty(cls) && !string.Equals(cls, "hidden", StringComparison.Ordinal))
                    {
                        lbl.AddToClassList(cls);
                    }
                }
            }
            lbl.style.fontSize = 13;
            lbl.style.color = ActionText;
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            bioBtn.Add(lbl);

            bioBtn.RegisterCallback<MouseUpEvent>(_ => OpenOverlayForCurrentPlayer(root));

            row.Add(bioBtn);
        }

        private static void EnsureAndHideOverlay(VisualElement root)
        {
            var overlay = root.Q<VisualElement>(OverlayName);
            if (overlay == null)
            {
                overlay = BuildOverlay(root);
                root.Add(overlay);
            }

            overlay.AddToClassList("hidden");
            overlay.style.display = DisplayStyle.None;
        }

        private static void OpenOverlayForCurrentPlayer(VisualElement root)
        {
            if (root?.userData is not int playerId || playerId <= 0)
            {
                return;
            }

            var player = DataHandler.FindPlayerById(playerId);
            if (player == null)
            {
                return;
            }

            var overlay = root.Q<VisualElement>(OverlayName);
            if (overlay == null)
            {
                overlay = BuildOverlay(root);
                root.Add(overlay);
            }

            RenderOverlay(root, overlay, player);
            overlay.RemoveFromClassList("hidden");
            overlay.style.display = DisplayStyle.Flex;
        }

        private static void RenderOverlay(VisualElement root, VisualElement overlay, Player player)
        {
            var snapshot = PlayerBioSnapshotBuilder.Build(player);
            int reroll = RerollOffsets.TryGetValue(player.id, out int off) ? off : 0;
            bool respectFog = Plugin.RespectScoutingFogOfWar != null && Plugin.RespectScoutingFogOfWar.Value;
            BioTone tone = CurrentTone;
            var result = BiographyGenerator.Generate(snapshot, tone, respectFog, reroll);
            _lastClipboardText = result.PlainTextForClipboard;

            // Keep player page header pill synced if tone toggled from inside modal
            EnsureAndUpdateTaglineBadge(root, result);

            var nameLbl = overlay.Q<UiLabel>(CardPlayerName);
            if (nameLbl != null)
            {
                nameLbl.text = snapshot.Name;
            }

            var pill = overlay.Q<VisualElement>(CardTaglinePill);
            UpdateTaglinePill(pill, CardTaglineText, result.Tagline, result.TaglineTier);

            var summaryLbl = overlay.Q<UiLabel>(CardHeaderSummary);
            if (summaryLbl != null)
            {
                summaryLbl.text = result.HeaderSummary;
            }

            var toneLbl = overlay.Q<UiLabel>(ToneButtonLabel);
            if (toneLbl != null)
            {
                toneLbl.text = tone == BioTone.Roast ? "Tone: Roast" : "Tone: Clean FM";
            }

            var copyLbl = overlay.Q<UiLabel>(CopyButtonLabel);
            if (copyLbl != null)
            {
                copyLbl.text = "Copy";
            }

            var scroll = overlay.Q<ScrollView>(CardScrollName);
            if (scroll == null)
            {
                return;
            }

            scroll.Clear();

            foreach (var sec in result.Sections)
            {
                var block = new VisualElement();
                block.style.marginBottom = 14;

                var title = new UiLabel(sec.Title);
                title.style.fontSize = 11;
                title.style.unityFontStyleAndWeight = FontStyle.Bold;
                title.style.color = SectionTitleColor;
                title.style.marginBottom = 4;
                title.style.whiteSpace = WhiteSpace.NoWrap;
                block.Add(title);

                var body = new UiLabel(sec.Body);
                body.style.fontSize = 13;
                body.style.color = BodyTextColor;
                body.style.whiteSpace = WhiteSpace.Normal;
                body.style.unityTextAlign = TextAnchor.UpperLeft;
                block.Add(body);

                scroll.Add(block);
            }

            if (result.TriviaBullets.Count > 0)
            {
                var triviaBox = new VisualElement();
                triviaBox.style.backgroundColor = TriviaBg;
                triviaBox.style.borderLeftWidth = 3;
                triviaBox.style.borderLeftColor = TriviaAccent;
                triviaBox.style.borderTopLeftRadius = 3;
                triviaBox.style.borderTopRightRadius = 4;
                triviaBox.style.borderBottomLeftRadius = 3;
                triviaBox.style.borderBottomRightRadius = 4;
                triviaBox.style.paddingTop = 10;
                triviaBox.style.paddingBottom = 10;
                triviaBox.style.paddingLeft = 12;
                triviaBox.style.paddingRight = 12;
                triviaBox.style.marginBottom = 14;

                var triviaTitle = new UiLabel("TRIVIA & NOTES");
                triviaTitle.style.fontSize = 11;
                triviaTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                triviaTitle.style.color = TriviaAccent;
                triviaTitle.style.marginBottom = 6;
                triviaBox.Add(triviaTitle);

                foreach (var bullet in result.TriviaBullets)
                {
                    var bLbl = new UiLabel($"•  {bullet}");
                    bLbl.style.fontSize = 12;
                    bLbl.style.color = BodyTextColor;
                    bLbl.style.whiteSpace = WhiteSpace.Normal;
                    bLbl.style.marginBottom = 4;
                    triviaBox.Add(bLbl);
                }

                scroll.Add(triviaBox);
            }

            if (result.TimelineEntries.Count > 0)
            {
                var tlBox = new VisualElement();
                tlBox.style.marginBottom = 6;

                var tlTitle = new UiLabel("CAREER TIMELINE");
                tlTitle.style.fontSize = 11;
                tlTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                tlTitle.style.color = SubheaderColor;
                tlTitle.style.marginBottom = 4;
                tlBox.Add(tlTitle);

                foreach (var entry in result.TimelineEntries)
                {
                    var eLbl = new UiLabel(entry);
                    eLbl.style.fontSize = 12;
                    eLbl.style.color = SubheaderColor;
                    eLbl.style.whiteSpace = WhiteSpace.Normal;
                    eLbl.style.marginBottom = 2;
                    tlBox.Add(eLbl);
                }

                scroll.Add(tlBox);
            }
        }

        private static VisualElement BuildOverlay(VisualElement root)
        {
            var overlay = new VisualElement { name = OverlayName };
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0;
            overlay.style.right = 0;
            overlay.style.top = 0;
            overlay.style.bottom = 0;
            overlay.style.backgroundColor = BackdropColor;
            overlay.style.justifyContent = Justify.Center;
            overlay.style.alignItems = Align.Center;
            overlay.style.display = DisplayStyle.None;
            overlay.AddToClassList("hidden");

            overlay.RegisterCallback<MouseUpEvent>(evt =>
            {
                if (evt.target == overlay)
                {
                    overlay.AddToClassList("hidden");
                    overlay.style.display = DisplayStyle.None;
                }
            });

            var card = new VisualElement();
            card.style.width = Length.Percent(72);
            card.style.maxWidth = 780;
            card.style.maxHeight = Length.Percent(84);
            card.style.backgroundColor = CardBg;
            card.style.borderTopColor = CardBorder;
            card.style.borderBottomColor = CardBorder;
            card.style.borderLeftColor = CardBorder;
            card.style.borderRightColor = CardBorder;
            card.style.borderTopWidth = 1;
            card.style.borderBottomWidth = 1;
            card.style.borderLeftWidth = 1;
            card.style.borderRightWidth = 1;
            card.style.borderTopLeftRadius = 6;
            card.style.borderTopRightRadius = 6;
            card.style.borderBottomLeftRadius = 6;
            card.style.borderBottomRightRadius = 6;
            card.style.paddingTop = 18;
            card.style.paddingBottom = 16;
            card.style.paddingLeft = 20;
            card.style.paddingRight = 20;
            card.style.flexDirection = FlexDirection.Column;

            // Header row
            var headerRow = new VisualElement();
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.marginBottom = 4;

            var leftHeader = new VisualElement();
            leftHeader.style.flexDirection = FlexDirection.Row;
            leftHeader.style.alignItems = Align.Center;
            leftHeader.style.flexGrow = 1;
            leftHeader.style.flexShrink = 1;
            leftHeader.style.flexWrap = Wrap.Wrap;

            var nameLbl = new UiLabel("Player") { name = CardPlayerName };
            nameLbl.style.fontSize = 20;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = Color.white;
            nameLbl.style.marginRight = 10;
            nameLbl.style.whiteSpace = WhiteSpace.NoWrap;
            leftHeader.Add(nameLbl);

            var pill = CreateTaglinePill(CardTaglinePill, CardTaglineText, clickable: false);
            leftHeader.Add(pill);
            headerRow.Add(leftHeader);

            var actions = new VisualElement();
            actions.style.flexDirection = FlexDirection.Row;
            actions.style.alignItems = Align.Center;
            actions.style.flexShrink = 0;

            var toneBtn = CreateActionButton(ToneButtonName, ToneButtonLabel, "Tone: Roast");
            toneBtn.RegisterCallback<MouseUpEvent>(_ =>
            {
                BioTone next = CurrentTone == BioTone.Roast ? BioTone.CleanFm : BioTone.Roast;
                _sessionToneOverride = next;
                if (Plugin.ComedyTone != null)
                {
                    Plugin.ComedyTone.Value = next == BioTone.CleanFm ? "CleanFm" : "Roast";
                    Plugin.Instance?.Config.Save();
                }

                if (root.userData is int pid && pid > 0)
                {
                    var p = DataHandler.FindPlayerById(pid);
                    if (p != null) RenderOverlay(root, overlay, p);
                }
            });
            actions.Add(toneBtn);

            var rerollBtn = CreateActionButton(RerollButtonName, "PlayerBioRerollLabel", "Reroll");
            rerollBtn.RegisterCallback<MouseUpEvent>(_ =>
            {
                if (root.userData is int pid && pid > 0)
                {
                    int cur = RerollOffsets.TryGetValue(pid, out int off) ? off : 0;
                    RerollOffsets[pid] = cur + 1;
                    var p = DataHandler.FindPlayerById(pid);
                    if (p != null) RenderOverlay(root, overlay, p);
                }
            });
            actions.Add(rerollBtn);

            var copyBtn = CreateActionButton(CopyButtonName, CopyButtonLabel, "Copy");
            copyBtn.RegisterCallback<MouseUpEvent>(_ =>
            {
                if (ClipboardProp != null && !string.IsNullOrEmpty(_lastClipboardText))
                {
                    try
                    {
                        ClipboardProp.SetValue(null, _lastClipboardText, null);
                        var copyLbl = overlay.Q<UiLabel>(CopyButtonLabel);
                        if (copyLbl != null) copyLbl.text = "Copied!";
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log?.LogWarning($"[PlayerBiographies] Clipboard copy failed: {ex.Message}");
                    }
                }
            });
            actions.Add(copyBtn);

            var closeBtn = CreateActionButton(CloseButtonName, "PlayerBioCloseLabel", "X");
            closeBtn.style.minWidth = 28;
            closeBtn.RegisterCallback<MouseUpEvent>(_ =>
            {
                overlay.AddToClassList("hidden");
                overlay.style.display = DisplayStyle.None;
            });
            actions.Add(closeBtn);

            headerRow.Add(actions);
            card.Add(headerRow);

            var summary = new UiLabel { name = CardHeaderSummary };
            summary.style.fontSize = 12;
            summary.style.color = SubheaderColor;
            summary.style.marginBottom = 12;
            summary.style.paddingBottom = 10;
            summary.style.borderBottomWidth = 1;
            summary.style.borderBottomColor = new Color(1f, 1f, 1f, 0.10f);
            card.Add(summary);

            var scroll = new ScrollView { name = CardScrollName };
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            card.Add(scroll);

            overlay.Add(card);
            return overlay;
        }

        private static VisualElement CreateActionButton(string btnName, string lblName, string text)
        {
            var btn = new VisualElement { name = btnName };
            btn.AddToClassList("hover-effect");
            btn.AddToClassList("standard-click");
            btn.style.backgroundColor = ActionBg;
            btn.style.borderTopColor = ActionBorder;
            btn.style.borderBottomColor = ActionBorder;
            btn.style.borderLeftColor = ActionBorder;
            btn.style.borderRightColor = ActionBorder;
            btn.style.borderTopWidth = 1;
            btn.style.borderBottomWidth = 1;
            btn.style.borderLeftWidth = 1;
            btn.style.borderRightWidth = 1;
            btn.style.borderTopLeftRadius = 4;
            btn.style.borderTopRightRadius = 4;
            btn.style.borderBottomLeftRadius = 4;
            btn.style.borderBottomRightRadius = 4;
            btn.style.height = 26;
            btn.style.paddingLeft = 9;
            btn.style.paddingRight = 9;
            btn.style.marginLeft = 6;
            btn.style.justifyContent = Justify.Center;
            btn.style.alignItems = Align.Center;
            btn.style.flexShrink = 0;

            var lbl = new UiLabel(text)
            {
                name = lblName,
                pickingMode = PickingMode.Ignore
            };
            lbl.style.fontSize = 11;
            lbl.style.color = ActionText;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            btn.Add(lbl);
            return btn;
        }

        private static VisualElement CreateTaglinePill(string pillName, string labelName, bool clickable)
        {
            var pill = new VisualElement { name = pillName };
            if (clickable)
            {
                pill.AddToClassList("hover-effect");
                pill.AddToClassList("standard-click");
            }
            pill.style.borderTopWidth = 1;
            pill.style.borderBottomWidth = 1;
            pill.style.borderLeftWidth = 1;
            pill.style.borderRightWidth = 1;
            pill.style.borderTopLeftRadius = 4;
            pill.style.borderTopRightRadius = 4;
            pill.style.borderBottomLeftRadius = 4;
            pill.style.borderBottomRightRadius = 4;
            pill.style.paddingLeft = 7;
            pill.style.paddingRight = 7;
            pill.style.paddingTop = 2;
            pill.style.paddingBottom = 2;
            pill.style.justifyContent = Justify.Center;
            pill.style.alignItems = Align.Center;
            pill.style.flexShrink = 0;

            var lbl = new UiLabel
            {
                name = labelName,
                pickingMode = PickingMode.Ignore
            };
            lbl.style.fontSize = 11;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            pill.Add(lbl);
            return pill;
        }

        private static void UpdateTaglinePill(VisualElement pill, string labelName, string text, TaglineTier tier)
        {
            if (pill == null) return;
            var (bg, border, fg) = GetTierColors(tier);
            pill.style.backgroundColor = bg;
            pill.style.borderTopColor = border;
            pill.style.borderBottomColor = border;
            pill.style.borderLeftColor = border;
            pill.style.borderRightColor = border;

            var lbl = pill.Q<UiLabel>(labelName);
            if (lbl != null)
            {
                lbl.text = text;
                lbl.style.color = fg;
            }
        }

        private static (Color bg, Color border, Color fg) GetTierColors(TaglineTier tier) => tier switch
        {
            TaglineTier.Legend => (
                new Color(0.32f, 0.24f, 0.08f, 0.92f),
                new Color(0.92f, 0.72f, 0.24f, 1f),
                new Color(0.99f, 0.90f, 0.62f, 1f)),
            TaglineTier.Elite => (
                new Color(0.08f, 0.26f, 0.27f, 0.92f),
                new Color(0.24f, 0.76f, 0.72f, 1f),
                new Color(0.80f, 0.98f, 0.95f, 1f)),
            TaglineTier.Notable => (
                new Color(0.14f, 0.21f, 0.30f, 0.92f),
                new Color(0.38f, 0.56f, 0.76f, 1f),
                new Color(0.86f, 0.92f, 0.99f, 1f)),
            TaglineTier.Meme => (
                new Color(0.28f, 0.19f, 0.08f, 0.92f),
                new Color(0.88f, 0.58f, 0.22f, 1f),
                new Color(0.99f, 0.87f, 0.68f, 1f)),
            TaglineTier.Warning => (
                new Color(0.30f, 0.12f, 0.13f, 0.92f),
                new Color(0.85f, 0.34f, 0.34f, 1f),
                new Color(0.99f, 0.80f, 0.80f, 1f)),
            _ => (
                new Color(0.18f, 0.20f, 0.24f, 0.92f),
                new Color(0.40f, 0.44f, 0.50f, 1f),
                new Color(0.80f, 0.84f, 0.89f, 1f))
        };
    }
}
