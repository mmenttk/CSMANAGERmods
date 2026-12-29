using System;
using System.Collections.Generic;
using System.Linq;

namespace MatchEngineFixesAndBalance.Core
{
    public sealed class UtilityPointInfo
    {
        public string ZoneName { get; set; } = string.Empty;
        public int TileX { get; set; }
        public int TileY { get; set; }
        public int TileNumber { get; set; }
    }

    public sealed class MapZoneInfo
    {
        public string ZoneName { get; set; } = string.Empty;
        /// <summary>0 = A, 1 = B, 2 = Mid</summary>
        public int Lane { get; set; }
        public int YScore { get; set; }
        public bool IsBombSite { get; set; }
        public bool IsContestedEarly { get; set; }
        public bool IsMidControl { get; set; }
        public bool IsTransition { get; set; }
        /// <summary>0 = attack spawn, 1 = defend spawn, 2 = none</summary>
        public int SpawnStatus { get; set; } = 2;
        public List<UtilityPointInfo> UtilityPoints { get; set; } = new List<UtilityPointInfo>();
    }

    public sealed class GeneratedInstruction
    {
        public int Step { get; set; }
        public bool IsUtility { get; set; }
        /// <summary>1 = smoke, 2 = incendiary, 3 = flash, 4 = frag</summary>
        public int UtilityType { get; set; }
        public string ZoneName { get; set; } = string.Empty;
        public int TileNumber { get; set; }
        public int NumberOfPlayers { get; set; }
        public int TileX { get; set; }
        public int TileY { get; set; }
        public int WaitUntil { get; set; }
    }

    public sealed class GeneratedStrat
    {
        public string Name { get; set; } = string.Empty;
        public bool Attacking { get; set; }
        public List<GeneratedInstruction> Instructions { get; set; } = new List<GeneratedInstruction>();
    }

    /// <summary>
    /// Pure .NET pro-meta playbook generator (zero Unity dependencies).
    /// Classifies real map zones and smokeTarget utility points into 5 Attack (T) and 5 Defense (CT) strats.
    /// </summary>
    public static class MetaStratBuilder
    {
        public const int UtilSmoke = 1;
        public const int UtilIncendiary = 2;
        public const int UtilFlash = 3;
        public const int UtilFrag = 4;

        public static List<GeneratedStrat> BuildMetaStrats(List<MapZoneInfo> zones, bool attacking)
        {
            var result = new List<GeneratedStrat>();
            if (zones == null || zones.Count == 0)
            {
                return result;
            }

            var usable = zones
                .Where(z => z != null && !string.IsNullOrWhiteSpace(z.ZoneName) && z.SpawnStatus == 2)
                .ToList();

            if (usable.Count == 0)
            {
                usable = zones.Where(z => z != null && !string.IsNullOrWhiteSpace(z.ZoneName)).ToList();
            }

            if (usable.Count == 0)
            {
                return result;
            }

            var aZones = usable.Where(z => z.Lane == 0).OrderByDescending(z => z.IsBombSite).ThenByDescending(z => z.YScore).ToList();
            var bZones = usable.Where(z => z.Lane == 1).OrderByDescending(z => z.IsBombSite).ThenByDescending(z => z.YScore).ToList();
            var midZones = usable.Where(z => z.Lane == 2).OrderByDescending(z => z.IsMidControl || z.IsContestedEarly).ThenByDescending(z => z.YScore).ToList();

            var aSite = aZones.FirstOrDefault(z => z.IsBombSite) ?? aZones.FirstOrDefault() ?? usable[0];
            var bSite = bZones.FirstOrDefault(z => z.IsBombSite) ?? bZones.FirstOrDefault() ?? usable[usable.Count - 1];

            var aApproach = aZones.FirstOrDefault(z => z != aSite && (z.IsContestedEarly || z.IsTransition))
                ?? aZones.FirstOrDefault(z => z != aSite)
                ?? aSite;
            var bApproach = bZones.FirstOrDefault(z => z != bSite && (z.IsContestedEarly || z.IsTransition))
                ?? bZones.FirstOrDefault(z => z != bSite)
                ?? bSite;

            var midZone = midZones.FirstOrDefault(z => z.IsMidControl || z.IsContestedEarly)
                ?? midZones.FirstOrDefault();

            var aUtil = CollectLaneUtils(aZones, aSite, aApproach);
            var bUtil = CollectLaneUtils(bZones, bSite, bApproach);
            var midUtil = midZone != null ? CollectLaneUtils(midZones, midZone, null) : new List<UtilityPointInfo>();

            if (attacking)
            {
                result.Add(BuildAttackExecute(
                    "[Meta] A Site Execute", aApproach, aSite, midZone ?? bApproach, aUtil, 78));
                result.Add(BuildAttackExecute(
                    "[Meta] B Site Execute", bApproach, bSite, midZone ?? aApproach, bUtil, 78));
                result.Add(BuildAttackSplit(
                    "[Meta] Mid-to-A Split", midZone ?? aApproach, aApproach, aSite, midUtil, aUtil, 72));
                result.Add(BuildAttackSplit(
                    "[Meta] Mid-to-B Split", midZone ?? bApproach, bApproach, bSite, midUtil, bUtil, 72));
                result.Add(BuildAttackDefaultLateHit(
                    "[Meta] Default -> Late Hit", aApproach, bApproach, midZone, aSite, midUtil, aUtil, 55));
            }
            else
            {
                result.Add(BuildDefenseMidContest(
                    "[Meta] Early Mid Contest", aApproach, aSite, bApproach, bSite, midZone, midUtil, aUtil, bUtil));
                result.Add(BuildDefenseAntiRush(
                    "[Meta] Anti-Rush A Util", aApproach, midZone ?? aSite, bApproach, aUtil, 88));
                result.Add(BuildDefenseAntiRush(
                    "[Meta] Anti-Rush B Util", bApproach, midZone ?? bSite, aApproach, bUtil, 88));
                result.Add(BuildDefenseStack(
                    "[Meta] 3-A Stack + B Delay", aSite, midZone ?? aApproach, bSite, aUtil, bUtil, 82));
                result.Add(BuildDefenseStack(
                    "[Meta] 3-B Stack + A Delay", bSite, midZone ?? bApproach, aSite, bUtil, aUtil, 82));
            }

            return result;
        }

        private static GeneratedStrat BuildAttackExecute(
            string name,
            MapZoneInfo approach,
            MapZoneInfo site,
            MapZoneInfo lurk,
            List<UtilityPointInfo> siteUtils,
            int step1Wait)
        {
            var strat = new GeneratedStrat { Name = name, Attacking = true };
            AddPlayers(strat, 1, approach, 4, step1Wait);
            AddPlayers(strat, 1, lurk, 1, step1Wait);

            AddPlayers(strat, 2, site, 4, 0);
            AddPlayers(strat, 2, lurk, 1, 0);

            AddUtils(strat, 2, siteUtils, new[] { UtilSmoke, UtilSmoke, UtilIncendiary, UtilFlash });
            return strat;
        }

        private static GeneratedStrat BuildAttackSplit(
            string name,
            MapZoneInfo midOrSupport,
            MapZoneInfo approach,
            MapZoneInfo site,
            List<UtilityPointInfo> midUtils,
            List<UtilityPointInfo> siteUtils,
            int step1Wait)
        {
            var strat = new GeneratedStrat { Name = name, Attacking = true };
            AddPlayers(strat, 1, midOrSupport, 3, step1Wait);
            AddPlayers(strat, 1, approach, 2, step1Wait);
            AddUtils(strat, 1, midUtils.Count > 0 ? midUtils : siteUtils, new[] { UtilSmoke, UtilFlash });

            AddPlayers(strat, 2, site, 5, 0);
            AddUtils(strat, 2, siteUtils, new[] { UtilSmoke, UtilIncendiary, UtilFlash });
            return strat;
        }

        private static GeneratedStrat BuildAttackDefaultLateHit(
            string name,
            MapZoneInfo aApproach,
            MapZoneInfo bApproach,
            MapZoneInfo midZone,
            MapZoneInfo aSite,
            List<UtilityPointInfo> midUtils,
            List<UtilityPointInfo> aUtils,
            int step1Wait)
        {
            var strat = new GeneratedStrat { Name = name, Attacking = true };
            if (midZone != null)
            {
                AddPlayers(strat, 1, aApproach, 1, step1Wait);
                AddPlayers(strat, 1, midZone, 3, step1Wait);
                AddPlayers(strat, 1, bApproach, 1, step1Wait);
                AddUtils(strat, 1, midUtils.Count > 0 ? midUtils : aUtils, new[] { UtilSmoke, UtilFrag });
            }
            else
            {
                AddPlayers(strat, 1, aApproach, 3, step1Wait);
                AddPlayers(strat, 1, bApproach, 2, step1Wait);
                AddUtils(strat, 1, aUtils, new[] { UtilSmoke, UtilFrag });
            }

            AddPlayers(strat, 2, aSite, 4, 0);
            AddPlayers(strat, 2, bApproach, 1, 0);
            AddUtils(strat, 2, aUtils, new[] { UtilSmoke, UtilFlash, UtilIncendiary });
            return strat;
        }

        private static GeneratedStrat BuildDefenseMidContest(
            string name,
            MapZoneInfo aApproach,
            MapZoneInfo aSite,
            MapZoneInfo bApproach,
            MapZoneInfo bSite,
            MapZoneInfo midZone,
            List<UtilityPointInfo> midUtils,
            List<UtilityPointInfo> aUtils,
            List<UtilityPointInfo> bUtils)
        {
            var strat = new GeneratedStrat { Name = name, Attacking = false };
            if (midZone != null)
            {
                AddPlayers(strat, 1, midZone, 2, 85);
                AddPlayers(strat, 1, aApproach, 2, 85);
                AddPlayers(strat, 1, bApproach, 1, 85);
                AddUtils(strat, 1, midUtils.Count > 0 ? midUtils : aUtils, new[] { UtilSmoke, UtilFrag, UtilFlash });

                AddPlayers(strat, 2, aSite, 2, 0);
                AddPlayers(strat, 2, midZone, 1, 0);
                AddPlayers(strat, 2, bSite, 2, 0);
            }
            else
            {
                AddPlayers(strat, 1, aApproach, 3, 85);
                AddPlayers(strat, 1, bApproach, 2, 85);
                AddUtils(strat, 1, aUtils, new[] { UtilSmoke, UtilFrag });

                AddPlayers(strat, 2, aSite, 3, 0);
                AddPlayers(strat, 2, bSite, 2, 0);
            }

            var used = new HashSet<string>();
            TryAddSingleUtil(strat, 2, aUtils, UtilSmoke, used);
            TryAddSingleUtil(strat, 2, bUtils, UtilSmoke, used);
            return strat;
        }

        private static GeneratedStrat BuildDefenseAntiRush(
            string name,
            MapZoneInfo primaryApproach,
            MapZoneInfo midOrAnchor,
            MapZoneInfo offSiteApproach,
            List<UtilityPointInfo> primaryUtils,
            int waitUntil)
        {
            var strat = new GeneratedStrat { Name = name, Attacking = false };
            AddPlayers(strat, 1, primaryApproach, 2, waitUntil);
            AddPlayers(strat, 1, midOrAnchor, 1, waitUntil);
            AddPlayers(strat, 1, offSiteApproach, 2, waitUntil);
            AddUtils(strat, 1, primaryUtils, new[] { UtilSmoke, UtilIncendiary, UtilFrag });
            return strat;
        }

        private static GeneratedStrat BuildDefenseStack(
            string name,
            MapZoneInfo stackedSite,
            MapZoneInfo midOrSupport,
            MapZoneInfo delaySite,
            List<UtilityPointInfo> stackUtils,
            List<UtilityPointInfo> delayUtils,
            int waitUntil)
        {
            var strat = new GeneratedStrat { Name = name, Attacking = false };
            AddPlayers(strat, 1, stackedSite, 3, waitUntil);
            AddPlayers(strat, 1, midOrSupport, 1, waitUntil);
            AddPlayers(strat, 1, delaySite, 1, waitUntil);

            var used = new HashSet<string>();
            TryAddSingleUtil(strat, 1, stackUtils, UtilSmoke, used);
            TryAddSingleUtil(strat, 1, stackUtils, UtilIncendiary, used);
            TryAddSingleUtil(strat, 1, stackUtils, UtilFlash, used);
            TryAddSingleUtil(strat, 1, delayUtils, UtilSmoke, used);
            return strat;
        }

        private static void AddPlayers(GeneratedStrat strat, int step, MapZoneInfo zone, int count, int waitUntil)
        {
            if (zone == null || count <= 0)
            {
                return;
            }

            var existing = strat.Instructions.FirstOrDefault(i =>
                !i.IsUtility && i.Step == step && string.Equals(i.ZoneName, zone.ZoneName, StringComparison.Ordinal));
            if (existing != null)
            {
                existing.NumberOfPlayers += count;
                return;
            }

            strat.Instructions.Add(new GeneratedInstruction
            {
                Step = step,
                IsUtility = false,
                ZoneName = zone.ZoneName,
                NumberOfPlayers = count,
                WaitUntil = waitUntil
            });
        }

        private static void AddUtils(GeneratedStrat strat, int step, List<UtilityPointInfo> pool, int[] types)
        {
            if (pool == null || pool.Count == 0 || types == null || types.Length == 0)
            {
                return;
            }

            var used = new HashSet<string>();
            for (int i = 0; i < types.Length; i++)
            {
                if (!TryAddSingleUtil(strat, step, pool, types[i], used))
                {
                    break;
                }
            }
        }

        private static bool TryAddSingleUtil(
            GeneratedStrat strat,
            int step,
            List<UtilityPointInfo> pool,
            int utilityType,
            HashSet<string> usedKeys)
        {
            if (pool == null || pool.Count == 0)
            {
                return false;
            }

            UtilityPointInfo chosen = null;
            for (int i = 0; i < pool.Count; i++)
            {
                var pt = pool[i];
                if (pt == null) continue;
                string key = $"{step}:{pt.TileX}:{pt.TileY}";
                if (!usedKeys.Contains(key))
                {
                    chosen = pt;
                    usedKeys.Add(key);
                    break;
                }
            }

            if (chosen == null)
            {
                return false;
            }

            strat.Instructions.Add(new GeneratedInstruction
            {
                Step = step,
                IsUtility = true,
                UtilityType = utilityType,
                ZoneName = chosen.ZoneName,
                TileNumber = chosen.TileNumber,
                TileX = chosen.TileX,
                TileY = chosen.TileY
            });
            return true;
        }

        private static List<UtilityPointInfo> CollectLaneUtils(
            List<MapZoneInfo> laneZones,
            MapZoneInfo primary,
            MapZoneInfo secondary)
        {
            var pts = new List<UtilityPointInfo>();
            var seen = new HashSet<string>();

            void AddFrom(MapZoneInfo z)
            {
                if (z?.UtilityPoints == null) return;
                foreach (var p in z.UtilityPoints)
                {
                    if (p == null) continue;
                    string key = $"{p.TileX}:{p.TileY}";
                    if (seen.Add(key))
                    {
                        pts.Add(p);
                    }
                }
            }

            AddFrom(primary);
            AddFrom(secondary);
            if (laneZones != null)
            {
                foreach (var z in laneZones)
                {
                    AddFrom(z);
                }
            }

            return pts;
        }
    }
}
