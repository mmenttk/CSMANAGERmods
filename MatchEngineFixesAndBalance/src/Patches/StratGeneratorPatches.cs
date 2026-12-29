using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MatchEngineFixesAndBalance.Core;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UIElements;
using UiLabel = UnityEngine.UIElements.Label;

namespace MatchEngineFixesAndBalance.Patches
{
    /// <summary>
    /// Adds a 1-click "Auto-Gen Meta Strats" button inside the Tactics Playbook editor
    /// that generates 5 pro-meta Attack or Defense custom strats using each map's real
    /// zones and smokeTarget utility tiles.
    /// </summary>
    [HarmonyPatch]
    public static class StratGeneratorPatches
    {
        private const string ButtonName = "TModAutoGenMetaStrats";
        private const int MaxUiStratsPerSide = 11;

        private static readonly Color BtnBg = new Color(0.24f, 0.19f, 0.08f, 0.96f);
        private static readonly Color BtnBorder = new Color(0.86f, 0.67f, 0.26f, 1f);
        private static readonly Color BtnText = new Color(0.98f, 0.89f, 0.62f, 1f);

        private sealed class ButtonContext
        {
            public VisualElement Root;
            public int MapId;
            public bool Attacking;
            public bool MatchEngine;
        }

        [HarmonyPatch(typeof(UIFunctions), nameof(UIFunctions.FillPlaybookButtonsOnSide))]
        [HarmonyPostfix]
        public static void FillPlaybookButtonsOnSide_AddAutoGenButton_Postfix(
            VisualElement root, int mapId, bool attacking, int activePlaybookId, bool matchEngine)
        {
            if ((Plugin.EnableMod != null && !Plugin.EnableMod.Value) ||
                (Plugin.EnableMetaStratGenerator != null && !Plugin.EnableMetaStratGenerator.Value) ||
                root == null)
            {
                return;
            }

            var addBtn = root.Q<VisualElement>("TacticsPlaybookAdd");
            var parent = addBtn?.parent;
            if (parent == null)
            {
                return;
            }

            var btn = parent.Q<VisualElement>(ButtonName);
            if (btn == null)
            {
                btn = new VisualElement { name = ButtonName };
                btn.AddToClassList("hover-effect");
                btn.AddToClassList("standard-click");
                btn.style.backgroundColor = BtnBg;
                btn.style.borderTopColor = BtnBorder;
                btn.style.borderBottomColor = BtnBorder;
                btn.style.borderLeftColor = BtnBorder;
                btn.style.borderRightColor = BtnBorder;
                btn.style.borderTopWidth = 1;
                btn.style.borderBottomWidth = 1;
                btn.style.borderLeftWidth = 1;
                btn.style.borderRightWidth = 1;
                btn.style.borderTopLeftRadius = 4;
                btn.style.borderTopRightRadius = 4;
                btn.style.borderBottomLeftRadius = 4;
                btn.style.borderBottomRightRadius = 4;
                btn.style.height = 26;
                btn.style.paddingLeft = 10;
                btn.style.paddingRight = 10;
                btn.style.marginTop = 4;
                btn.style.marginBottom = 4;
                btn.style.justifyContent = Justify.Center;
                btn.style.alignItems = Align.Center;
                btn.style.flexShrink = 0;
                btn.tooltip = "Generate 5 pro-meta strats for this map & side using real utility points.";

                var lbl = new UiLabel("Auto-Gen Meta Strats")
                {
                    pickingMode = PickingMode.Ignore
                };
                lbl.style.fontSize = 11;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.color = BtnText;
                lbl.style.whiteSpace = WhiteSpace.NoWrap;
                btn.Add(lbl);

                btn.RegisterCallback<MouseUpEvent>(_ =>
                {
                    if (btn.userData is ButtonContext ctx)
                    {
                        GenerateAndInsertStrats(ctx);
                    }
                });

                int idx = parent.IndexOf(addBtn);
                parent.Insert(idx + 1, btn);
            }

            btn.userData = new ButtonContext
            {
                Root = root,
                MapId = mapId,
                Attacking = attacking,
                MatchEngine = matchEngine
            };
        }

        private static void GenerateAndInsertStrats(ButtonContext ctx)
        {
            if (ctx?.Root == null)
            {
                return;
            }

            try
            {
                if (DataHandler.playbookZones == null || DataHandler.playbookZones.Count == 0 || DataHandler.smokeTargetsCopy == null)
                {
                    Plugin.Log?.LogWarning("[MetaStrats] Map playbookZones or smokeTargetsCopy not loaded yet; cannot generate strats.");
                    return;
                }

                Team team = DataHandler.profileTeam;
                if (ctx.MatchEngine && MatchUtil.activeMatchMap != null && DataHandler.profile != null)
                {
                    team = MatchUtil.activeMatchMap.team1.id == DataHandler.profile.team
                        ? MatchUtil.activeMatchMap.team1
                        : MatchUtil.activeMatchMap.team2;
                }

                if (team == null)
                {
                    return;
                }

                team.playbooks ??= new List<MapTacticPlaybook>();
                var zoneInfos = ScanMapZonesAndUtilities();
                if (zoneInfos.Count == 0)
                {
                    Plugin.Log?.LogWarning($"[MetaStrats] No usable zones found for map {ctx.MapId}.");
                    return;
                }

                var blueprints = MetaStratBuilder.BuildMetaStrats(zoneInfos, ctx.Attacking);
                var existingForSide = team.playbooks
                    .Where(pb => pb != null && pb.mapId == ctx.MapId && pb.attacking == ctx.Attacking)
                    .ToList();

                int currentCount = existingForSide.Count;
                int firstCreatedId = existingForSide.FirstOrDefault()?.id ?? 0;
                int addedCount = 0;

                foreach (var bp in blueprints)
                {
                    if (currentCount >= MaxUiStratsPerSide)
                    {
                        break;
                    }

                    bool duplicate = team.playbooks.Any(pb =>
                        pb != null && pb.mapId == ctx.MapId && pb.attacking == ctx.Attacking &&
                        string.Equals(pb.name, bp.Name, StringComparison.OrdinalIgnoreCase));
                    if (duplicate)
                    {
                        continue;
                    }

                    var pbNew = new MapTacticPlaybook
                    {
                        id = team.FindIdForPlaybook(),
                        mapId = ctx.MapId,
                        attacking = ctx.Attacking,
                        name = bp.Name,
                        active = true,
                        instructions = new List<MapTacticPlaybookInstruction>()
                    };

                    foreach (var ins in bp.Instructions)
                    {
                        pbNew.instructions.Add(new MapTacticPlaybookInstruction
                        {
                            id = pbNew.GetIdForInstruction(),
                            step = ins.Step,
                            instructionType = ins.IsUtility
                                ? MapTacticPlaybookInstruction.InstructionType.utility
                                : MapTacticPlaybookInstruction.InstructionType.player,
                            utilityType = ins.IsUtility
                                ? (MatchEngineUtilityConnection.UtilityType)ins.UtilityType
                                : MatchEngineUtilityConnection.UtilityType.none,
                            zoneName = ins.ZoneName,
                            tileNumber = ins.TileNumber,
                            numberOfPlayers = ins.NumberOfPlayers,
                            tileX = ins.TileX,
                            tileY = ins.TileY,
                            waitUntil = ins.WaitUntil
                        });
                    }

                    team.playbooks.Add(pbNew);
                    if (addedCount == 0)
                    {
                        firstCreatedId = pbNew.id;
                    }
                    addedCount++;
                    currentCount++;
                }

                string side = ctx.Attacking ? "Attack (T)" : "Defense (CT)";
                Plugin.Log?.LogInfo($"[MetaStrats] Added {addedCount} {side} meta strat(s) for map {ctx.MapId} ({zoneInfos.Count} zones scanned).");

                UIFunctions.FillPlaybookSide(ctx.Root, ctx.MapId, ctx.Attacking, firstCreatedId, ctx.MatchEngine);
                UIFunctions.FillMapSpecificTacticPlaybookButton(ctx.Root, ctx.MapId, ctx.Attacking, ctx.MatchEngine);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[MetaStrats] Error generating meta strats: {ex}");
            }
        }

        private static List<MapZoneInfo> ScanMapZonesAndUtilities()
        {
            var result = new List<MapZoneInfo>();
            Tilemap smokeMap = DataHandler.smokeTargetsCopy;
            BoundsInt bounds = smokeMap.cellBounds;

            foreach (Tilemap zoneMap in DataHandler.playbookZones)
            {
                if (zoneMap == null || string.IsNullOrWhiteSpace(zoneMap.name))
                {
                    continue;
                }

                MatchEngineZone zone = zoneMap.gameObject.GetComponent<MatchEngineZone>();
                if (zone == null)
                {
                    continue;
                }

                var info = new MapZoneInfo
                {
                    ZoneName = zoneMap.name,
                    Lane = (int)zone.lane,
                    YScore = zone.yScore,
                    IsBombSite = zone.bombSite,
                    IsContestedEarly = zone.contestedEarly,
                    IsMidControl = zone.midControlZone,
                    IsTransition = zone.transitionZone,
                    SpawnStatus = (int)zone.spawnStatus
                };

                // Scan in identical (x, y) order as UIFunctions.GetUtilityTileNumberOnTilemap
                int tileNum = 1;
                for (int x = bounds.xMin; x < bounds.xMax; x++)
                {
                    for (int y = bounds.yMin; y < bounds.yMax; y++)
                    {
                        var pos = new Vector3Int(x, y, 0);
                        if (smokeMap.GetTile(pos) != null && zoneMap.GetTile(pos) != null)
                        {
                            info.UtilityPoints.Add(new UtilityPointInfo
                            {
                                ZoneName = zoneMap.name,
                                TileX = x,
                                TileY = y,
                                TileNumber = tileNum
                            });
                            tileNum++;
                        }
                    }
                }

                result.Add(info);
            }

            return result;
        }
    }
}
