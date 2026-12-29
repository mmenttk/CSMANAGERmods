using System;
using HarmonyLib;
using PlayerRetraining.Core;
using UnityEngine;
using UnityEngine.UIElements;
using UiLabel = UnityEngine.UIElements.Label;

namespace PlayerRetraining.Patches
{
    [HarmonyPatch]
    public static class RetrainingPatches
    {
        private const string RetrainBtnName = "PlayerRetrainActionBtn";
        private const string RetrainModalName = "PlayerRetrainModalOverlay";

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.CreateNewGame))]
        [HarmonyPrefix]
        public static void CreateNewGame_Prefix(string pathToFile)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value) return;
            RetrainingPersistence.IsCreatingNewGame = true;
            RetrainingPersistence.ResetForNewGame(pathToFile);
        }

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.CreateNewGame))]
        [HarmonyPostfix]
        public static void CreateNewGame_Postfix(string pathToFile)
        {
            try
            {
                if (Plugin.EnableMod != null && !Plugin.EnableMod.Value) return;
                RetrainingPersistence.SaveState(pathToFile);
            }
            finally
            {
                RetrainingPersistence.IsCreatingNewGame = false;
            }
        }

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.SaveGame))]
        [HarmonyPostfix]
        public static void SaveGame_Postfix(string filename)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value) return;
            RetrainingPersistence.SaveState(filename);
        }

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.LoadGame))]
        [HarmonyPrefix]
        public static void LoadGame_Prefix(string pathOfFile)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value) return;
            if (RetrainingPersistence.IsCreatingNewGame) return;
            RetrainingPersistence.LoadState(pathOfFile);
        }

        [HarmonyPatch(typeof(Player), nameof(Player.ApplyTraining))]
        [HarmonyPostfix]
        public static void ApplyTraining_Postfix(Player __instance, bool prediction)
        {
            if (prediction || __instance == null) return;
            if (Plugin.EnableMod == null || !Plugin.EnableMod.Value) return;
            if (Plugin.EnablePlayerRetraining == null || !Plugin.EnablePlayerRetraining.Value) return;

            try
            {
                var assignment = RetrainingPersistence.GetAssignment(__instance.id);
                if (assignment == null) return;

                float decisions = __instance.skills?.decisions ?? 10f;
                float teamwork = __instance.skills?.teamwork ?? 10f;
                float speed = Plugin.RetrainingSpeedMultiplier?.Value ?? 1.0f;
                float burnoutCost = Plugin.WeeklyBurnoutCost?.Value ?? 0.015f;

                var tick = RetrainingLogic.AdvanceWeeklyTick(assignment, __instance.age, decisions, teamwork, speed, burnoutCost);

                if (__instance.burnout != null && tick.BurnoutDelta > 0f)
                {
                    __instance.burnout.burnoutFromPractice = Mathf.Clamp(__instance.burnout.burnoutFromPractice + tick.BurnoutDelta, 0f, 1f);
                }

                if (tick.Completed)
                {
                    ApplyRetrainingCompletion(__instance, assignment);
                    RetrainingPersistence.RemoveAssignment(__instance.id);
                    Plugin.Log?.LogInfo($"[Retraining] {__instance.name} completed retraining as {assignment.TargetLabel}!");
                }
                else
                {
                    Plugin.LogVerbose($"[Retraining] {__instance.name} -> {assignment.TargetLabel}: {tick.NewProgress:F1}% (+{tick.DeltaProgress:F1}%)");
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"PlayerRetraining ApplyTraining_Postfix error: {ex}");
            }
        }

        private static void ApplyRetrainingCompletion(Player player, RetrainingAssignment assignment)
        {
            switch (assignment.TargetType)
            {
                case RetrainingTargetType.Igl:
                    if (player.personality != null)
                    {
                        player.personality.desireToIgl = Math.Max(player.personality.desireToIgl, 16);
                    }
                    if (player.skills != null)
                    {
                        player.skills.leadership = Mathf.Clamp(player.skills.leadership + 1.5f, 1f, 20f);
                    }
                    break;

                case RetrainingTargetType.Sniper:
                    if (player.personality != null)
                    {
                        player.personality.desireToAwp = Math.Max(player.personality.desireToAwp, 16);
                    }
                    if (player.skills != null)
                    {
                        player.skills.snipers = Mathf.Clamp(player.skills.snipers + 1.5f, 1f, 20f);
                    }
                    break;

                case RetrainingTargetType.MapPosition:
                    var targetType = (MapPositionAttribute.PositionType)assignment.PositionTypeIndex;
                    var attr = player.mapPositionAttributes?.Find(x => x != null && x.positionType == targetType);
                    if (attr != null)
                    {
                        attr.roleComfort = Math.Max(attr.roleComfort, 3);
                    }
                    break;
            }
        }

        [HarmonyPatch(typeof(UIFunctions), nameof(UIFunctions.PopulatePlayerPage))]
        [HarmonyPostfix]
        public static void PopulatePlayerPage_Postfix(VisualElement root, Player player, bool matchEngine, bool tooltip)
        {
            if (root == null || player == null || tooltip || matchEngine) return;
            if (Plugin.EnableMod == null || !Plugin.EnableMod.Value) return;
            if (Plugin.EnablePlayerRetraining == null || !Plugin.EnablePlayerRetraining.Value) return;

            try
            {
                root.Q<VisualElement>(RetrainBtnName)?.RemoveFromHierarchy();

                var contract = player.GetPlayerContract();
                if (contract == null || DataHandler.profile == null || contract.teamId != DataHandler.profile.team)
                {
                    return;
                }

                var anchor = root.Q<VisualElement>("PlayerTraitsRow")
                             ?? root.Q<VisualElement>("PlayerBioMediaTagline")
                             ?? root.Q<VisualElement>("PlayerAge")
                             ?? root.Q<VisualElement>("PlayerName");
                var parent = anchor?.parent;
                if (parent == null) return;

                var active = RetrainingPersistence.GetAssignment(player.id);
                var btn = new Button(() => OpenRetrainModal(root, player))
                {
                    name = RetrainBtnName,
                    text = active != null
                        ? $"Retraining: {active.TargetLabel} ({active.Progress:F0}%)"
                        : "Retrain Role / Pos"
                };
                btn.style.fontSize = 10;
                btn.style.unityFontStyleAndWeight = FontStyle.Bold;
                btn.style.alignSelf = Align.FlexStart;
                btn.style.marginTop = 3;
                btn.style.marginBottom = 3;
                btn.style.paddingLeft = 8;
                btn.style.paddingRight = 8;
                btn.style.paddingTop = 2;
                btn.style.paddingBottom = 2;
                btn.style.color = active != null ? new Color(0.10f, 0.08f, 0.02f, 1f) : new Color(0.84f, 0.92f, 1f, 1f);
                btn.style.backgroundColor = active != null
                    ? new Color(0.95f, 0.78f, 0.30f, 1f)
                    : new Color(0.14f, 0.24f, 0.36f, 0.96f);
                SetBorderRadius(btn, 3);

                int idx = parent.IndexOf(anchor);
                parent.Insert(Math.Min(idx + 1, parent.childCount), btn);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"PlayerRetraining UI error: {ex}");
            }
        }

        private static void OpenRetrainModal(VisualElement root, Player player)
        {
            var host = root?.panel?.visualTree ?? root;
            if (host == null) return;
            host.Q<VisualElement>(RetrainModalName)?.RemoveFromHierarchy();

            var backdrop = new VisualElement { name = RetrainModalName };
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0; backdrop.style.top = 0; backdrop.style.right = 0; backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0.03f, 0.05f, 0.08f, 0.80f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.RegisterCallback<MouseUpEvent>(evt => { if (evt.target == backdrop) backdrop.RemoveFromHierarchy(); });

            var card = new VisualElement();
            card.style.width = 420;
            card.style.paddingLeft = 16; card.style.paddingRight = 16; card.style.paddingTop = 14; card.style.paddingBottom = 14;
            card.style.backgroundColor = new Color(0.09f, 0.12f, 0.17f, 0.99f);
            SetBorderRadius(card, 6);

            var title = new UiLabel($"Retrain {player.name}");
            title.style.fontSize = 15;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(0.95f, 0.78f, 0.30f, 1f);
            title.style.marginBottom = 8;
            card.Add(title);

            void AssignAndClose(RetrainingTargetType t, int posIdx)
            {
                RetrainingPersistence.SetAssignment(new RetrainingAssignment
                {
                    PlayerId = player.id,
                    PlayerName = player.name,
                    TargetType = t,
                    PositionTypeIndex = posIdx,
                    Progress = 0f,
                    WeeksElapsed = 0,
                    TargetLabel = RetrainingLogic.GetTargetLabel(t, posIdx)
                });
                backdrop.RemoveFromHierarchy();
                PopulatePlayerPage_Postfix(root, player, false, false);
            }

            var roleRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 8 } };
            roleRow.Add(MakeOptionBtn("Train as IGL", () => AssignAndClose(RetrainingTargetType.Igl, 0)));
            roleRow.Add(MakeOptionBtn("Train as Sniper", () => AssignAndClose(RetrainingTargetType.Sniper, 0)));
            card.Add(roleRow);

            var posLbl = new UiLabel("MAP POSITIONS");
            posLbl.style.fontSize = 10;
            posLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            posLbl.style.color = new Color(0.64f, 0.74f, 0.86f, 1f);
            posLbl.style.marginBottom = 4;
            card.Add(posLbl);

            var grid = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 10 } };
            for (int i = 0; i <= 8; i++)
            {
                int posIdx = i;
                grid.Add(MakeOptionBtn(RetrainingLogic.GetPositionLabel(posIdx), () => AssignAndClose(RetrainingTargetType.MapPosition, posIdx)));
            }
            card.Add(grid);

            var footer = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween } };
            if (RetrainingPersistence.GetAssignment(player.id) != null)
            {
                footer.Add(MakeOptionBtn("Cancel Retraining", () =>
                {
                    RetrainingPersistence.RemoveAssignment(player.id);
                    backdrop.RemoveFromHierarchy();
                    PopulatePlayerPage_Postfix(root, player, false, false);
                }, danger: true));
            }
            footer.Add(MakeOptionBtn("Close", () => backdrop.RemoveFromHierarchy()));
            card.Add(footer);

            backdrop.Add(card);
            host.Add(backdrop);
        }

        private static Button MakeOptionBtn(string text, Action onClick, bool danger = false)
        {
            var btn = new Button(onClick) { text = text };
            btn.style.fontSize = 11;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.marginRight = 6;
            btn.style.marginBottom = 5;
            btn.style.paddingLeft = 10; btn.style.paddingRight = 10;
            btn.style.paddingTop = 5; btn.style.paddingBottom = 5;
            btn.style.color = Color.white;
            btn.style.backgroundColor = danger
                ? new Color(0.50f, 0.16f, 0.18f, 1f)
                : new Color(0.16f, 0.24f, 0.34f, 1f);
            SetBorderRadius(btn, 4);
            return btn;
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
