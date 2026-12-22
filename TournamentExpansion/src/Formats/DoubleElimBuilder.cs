using System;
using System.Collections.Generic;
using System.Linq;
using TournamentExpansion.Models;

namespace TournamentExpansion.Formats
{
    public sealed class DoubleElimMatchNode
    {
        public int Index;
        public int ScheduleRound;     // 1-based topological schedule round (always > all feeders)
        public int BracketRound;      // 1-based round within UB or LB
        public int IndexInBracketRound;
        public bool LowerBracket;
        public bool IsGrandFinal;
        public bool IsGslDecider;
        public string BracketTag = ""; // "UB", "LB", "GF", "GSL_OPEN", "GSL_WIN", "GSL_ELIM", "GSL_DEC"
        public int InitialSeed1;      // 1-based group seed (0 = from feeder)
        public int InitialSeed2;      // 1-based group seed (0 = from feeder)
        public int WinnerNextMatchIndex = -1;
        public int WinnerNextSlot;    // 1 or 2
        public int LoserNextMatchIndex = -1;
        public int LoserNextSlot;     // 1 or 2
    }

    public sealed class DoubleElimPlan
    {
        public int TeamCount;
        public int BracketSize;
        public int ScheduleRounds;
        public int UpperBracketRounds;
        public int LowerBracketRounds;
        public bool PlayGrandFinal;
        public int AdvanceCountPerGroup;
        public bool IsGslMode;
        public List<DoubleElimMatchNode> Matches = new List<DoubleElimMatchNode>();
    }

    /// <summary>
    /// Builds mathematically verified Double Elimination and GSL / Dual-Tournament group brackets
    /// for both power-of-2 (4, 8, 16, 32) and bye-seeded (3, 5, 6, 7, 10, 12, ...) team counts.
    /// </summary>
    public static class DoubleElimBuilder
    {
        public static bool IsGslMode(StageExtensionConfig cfg)
        {
            return cfg != null && string.Equals(cfg.mode, StageModes.GslDoubleElim, StringComparison.OrdinalIgnoreCase);
        }

        public static bool ShouldPlayGrandFinal(StageExtensionConfig cfg)
        {
            if (cfg == null)
            {
                return true;
            }
            if (IsGslMode(cfg))
            {
                return cfg.playGrandFinal && false; // GSL groups never play a grand final
            }
            return cfg.playGrandFinal;
        }

        public static int CountRounds(int teamCount, StageExtensionConfig cfg = null)
        {
            if (teamCount <= 1)
            {
                return 0;
            }
            if (teamCount == 2)
            {
                return 1;
            }
            var plan = BuildPlan(teamCount, cfg);
            return plan.ScheduleRounds;
        }

        private sealed class SlotRef
        {
            public bool IsEmpty;
            public int Seed;            // > 0 if direct seed
            public int MatchIndex = -1; // >= 0 if output of a match
            public bool FromLoser;      // true if loser of MatchIndex, false if winner

            public static SlotRef Empty() => new SlotRef { IsEmpty = true };
            public static SlotRef FromSeed(int s) => new SlotRef { Seed = s };
            public static SlotRef WinnerOf(int idx) => new SlotRef { MatchIndex = idx, FromLoser = false };
            public static SlotRef LoserOf(int idx) => new SlotRef { MatchIndex = idx, FromLoser = true };
        }

        private sealed class RawNode
        {
            public int Index;
            public bool LowerBracket;
            public bool IsGrandFinal;
            public int BracketRound;
            public int IndexInBracketRound;
            public SlotRef Input1;
            public SlotRef Input2;
            public bool Alive = true;
            public SlotRef CollapsedOutput; // non-null if eliminated/collapsed
        }

        public static DoubleElimPlan BuildPlan(int teamCount, StageExtensionConfig cfg = null)
        {
            if (teamCount < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(teamCount), "Double elimination requires at least 2 teams.");
            }

            bool isGsl = IsGslMode(cfg);
            bool playGrandFinal = !isGsl && (cfg == null || cfg.playGrandFinal);
            int advanceCount = cfg != null && cfg.advanceCountPerGroup > 0 ? cfg.advanceCountPerGroup : 2;

            // Special case: 2 teams is just a single match
            if (teamCount == 2)
            {
                return new DoubleElimPlan
                {
                    TeamCount = 2,
                    BracketSize = 2,
                    ScheduleRounds = 1,
                    UpperBracketRounds = 1,
                    LowerBracketRounds = 0,
                    PlayGrandFinal = true,
                    AdvanceCountPerGroup = Math.Min(advanceCount, 2),
                    IsGslMode = isGsl,
                    Matches = new List<DoubleElimMatchNode>
                    {
                        new DoubleElimMatchNode
                        {
                            Index = 0,
                            ScheduleRound = 1,
                            BracketRound = 1,
                            IndexInBracketRound = 0,
                            LowerBracket = false,
                            IsGrandFinal = true,
                            BracketTag = "GF",
                            InitialSeed1 = 1,
                            InitialSeed2 = 2
                        }
                    }
                };
            }

            int bracketSize = BracketByeBuilder.NextPowerOfTwo(teamCount);
            int ubRounds = BracketByeBuilder.CountRounds(teamCount); // e.g. 4->2, 8->3, 16->4
            int[] seedOrder = BracketByeBuilder.GetSeedOrder(bracketSize);

            var rawNodes = new List<RawNode>();
            RawNode AddRaw(bool lb, bool gf, int br, int idxInBr, SlotRef in1, SlotRef in2)
            {
                var n = new RawNode
                {
                    Index = rawNodes.Count,
                    LowerBracket = lb,
                    IsGrandFinal = gf,
                    BracketRound = br,
                    IndexInBracketRound = idxInBr,
                    Input1 = in1,
                    Input2 = in2
                };
                rawNodes.Add(n);
                return n;
            }

            // 1. Build virtual power-of-2 Upper Bracket
            var ubMatchesByRound = new Dictionary<int, List<RawNode>>();
            var r1List = new List<RawNode>();
            for (int i = 0; i < bracketSize / 2; i++)
            {
                int s1 = seedOrder[i * 2];
                int s2 = seedOrder[i * 2 + 1];
                var in1 = s1 <= teamCount ? SlotRef.FromSeed(s1) : SlotRef.Empty();
                var in2 = s2 <= teamCount ? SlotRef.FromSeed(s2) : SlotRef.Empty();
                r1List.Add(AddRaw(false, false, 1, i, in1, in2));
            }
            ubMatchesByRound[1] = r1List;

            for (int r = 2; r <= ubRounds; r++)
            {
                var prev = ubMatchesByRound[r - 1];
                var curr = new List<RawNode>();
                for (int i = 0; i < prev.Count / 2; i++)
                {
                    curr.Add(AddRaw(false, false, r, i,
                        SlotRef.WinnerOf(prev[i * 2].Index),
                        SlotRef.WinnerOf(prev[i * 2 + 1].Index)));
                }
                ubMatchesByRound[r] = curr;
            }

            var ubFinalNode = ubMatchesByRound[ubRounds][0];

            // 2. Build virtual power-of-2 Lower Bracket
            // For ubRounds = k (bracketSize = 2^k):
            //   LB has 2*(k-1) rounds:
            //   - LB Round 1 (minor): pairs losers of UB R1 (count = 2^(k-2))
            //   - For step s = 2..k:
            //       - LB Round (2s - 2) (major): pairs LB prev winners with UB R(s) losers (cross-ordered!)
            //       - If s < k: LB Round (2s - 1) (minor): pairs LB major winners together
            // Special Top-3 GSL cut (isGsl && advanceCount >= 3 && ubRounds >= 2):
            //   Applies to both 4-team BLAST Top-3 GSL (4 matches, 2 rounds, no Decider)
            //   and 8-team IEM Top-3 GSL (12 matches).
            //   Do NOT drop UB Final losers into LB Final — stop LB right before the final drop
            //   so 1st = W(UBF), 2nd = L(UBF), 3rd = W(LB Final), 4th = L(LB Final).
            bool iemTop3Cut = isGsl && advanceCount >= 3 && ubRounds >= 2;
            var lbMatchesByRound = new Dictionary<int, List<RawNode>>();

            if (ubRounds >= 2)
            {
                int lbRound = 1;
                // LB R1: losers of UB R1 paired consecutively
                var ubR1 = ubMatchesByRound[1];
                var lbR1 = new List<RawNode>();
                for (int i = 0; i < ubR1.Count / 2; i++)
                {
                    lbR1.Add(AddRaw(true, false, lbRound, i,
                        SlotRef.LoserOf(ubR1[i * 2].Index),
                        SlotRef.LoserOf(ubR1[i * 2 + 1].Index)));
                }
                lbMatchesByRound[lbRound] = lbR1;
                var prevLb = lbR1;

                for (int s = 2; s <= ubRounds; s++)
                {
                    // In IEM top-3 GSL mode, skip the final major drop from UB Final
                    if (iemTop3Cut && s == ubRounds)
                    {
                        break;
                    }

                    // Major round: cross-seed UB R(s) losers against prevLb winners to avoid early rematches
                    lbRound++;
                    var ubDropRound = ubMatchesByRound[s];
                    var majorList = new List<RawNode>();
                    int mCount = prevLb.Count;
                    for (int i = 0; i < mCount; i++)
                    {
                        // Reverse drop order on even major steps for cross-bracketing
                        int dropIdx = (s % 2 == 0) ? (mCount - 1 - i) : i;
                        majorList.Add(AddRaw(true, false, lbRound, i,
                            SlotRef.LoserOf(ubDropRound[dropIdx].Index),
                            SlotRef.WinnerOf(prevLb[i].Index)));
                    }
                    lbMatchesByRound[lbRound] = majorList;
                    prevLb = majorList;

                    // Minor round (consolidation): pair prevLb winners
                    if (s < ubRounds)
                    {
                        lbRound++;
                        var minorList = new List<RawNode>();
                        for (int i = 0; i < prevLb.Count / 2; i++)
                        {
                            minorList.Add(AddRaw(true, false, lbRound, i,
                                SlotRef.WinnerOf(prevLb[i * 2].Index),
                                SlotRef.WinnerOf(prevLb[i * 2 + 1].Index)));
                        }
                        lbMatchesByRound[lbRound] = minorList;
                        prevLb = minorList;
                    }
                }

                // 3. Optional Grand Final
                if (playGrandFinal)
                {
                    AddRaw(false, true, 1, 0,
                        SlotRef.WinnerOf(ubFinalNode.Index),
                        SlotRef.WinnerOf(prevLb[0].Index));
                }
            }

            // 4. Iteratively collapse BYE slots across the entire virtual DAG
            SlotRef ResolveInput(SlotRef s)
            {
                if (s == null || s.IsEmpty || s.Seed > 0)
                {
                    return s;
                }
                var src = rawNodes[s.MatchIndex];
                if (src.Alive)
                {
                    return s;
                }
                // Source match was collapsed!
                if (s.FromLoser)
                {
                    // A match against a BYE produces a BYE loser
                    return SlotRef.Empty();
                }
                // Winner of a collapsed match is whichever real input survived (or Empty)
                return src.CollapsedOutput ?? SlotRef.Empty();
            }

            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (var n in rawNodes)
                {
                    if (!n.Alive)
                    {
                        continue;
                    }

                    n.Input1 = ResolveInput(n.Input1);
                    n.Input2 = ResolveInput(n.Input2);

                    bool e1 = n.Input1 == null || n.Input1.IsEmpty;
                    bool e2 = n.Input2 == null || n.Input2.IsEmpty;

                    if (e1 && e2)
                    {
                        n.Alive = false;
                        n.CollapsedOutput = SlotRef.Empty();
                        changed = true;
                    }
                    else if (e1)
                    {
                        n.Alive = false;
                        n.CollapsedOutput = n.Input2;
                        changed = true;
                    }
                    else if (e2)
                    {
                        n.Alive = false;
                        n.CollapsedOutput = n.Input1;
                        changed = true;
                    }
                }
            }

            // 5. Materialize surviving matches into DoubleElimMatchNode list with compact indices
            var aliveNodes = rawNodes.Where(n => n.Alive).ToList();
            var rawToNew = new Dictionary<int, int>(aliveNodes.Count);
            var nodes = new List<DoubleElimMatchNode>(aliveNodes.Count);

            for (int i = 0; i < aliveNodes.Count; i++)
            {
                var r = aliveNodes[i];
                rawToNew[r.Index] = i;
                nodes.Add(new DoubleElimMatchNode
                {
                    Index = i,
                    LowerBracket = r.LowerBracket,
                    IsGrandFinal = r.IsGrandFinal,
                    BracketRound = r.BracketRound,
                    IndexInBracketRound = r.IndexInBracketRound
                });
            }

            // 6. Wire inputs (initial seeds & winner/loser feeder edges)
            for (int i = 0; i < aliveNodes.Count; i++)
            {
                var r = aliveNodes[i];
                var m = nodes[i];

                if (r.Input1.Seed > 0)
                {
                    m.InitialSeed1 = r.Input1.Seed;
                }
                else if (rawToNew.TryGetValue(r.Input1.MatchIndex, out int feederIdx1))
                {
                    if (r.Input1.FromLoser)
                    {
                        nodes[feederIdx1].LoserNextMatchIndex = i;
                        nodes[feederIdx1].LoserNextSlot = 1;
                    }
                    else
                    {
                        nodes[feederIdx1].WinnerNextMatchIndex = i;
                        nodes[feederIdx1].WinnerNextSlot = 1;
                    }
                }

                if (r.Input2.Seed > 0)
                {
                    m.InitialSeed2 = r.Input2.Seed;
                }
                else if (rawToNew.TryGetValue(r.Input2.MatchIndex, out int feederIdx2))
                {
                    if (r.Input2.FromLoser)
                    {
                        nodes[feederIdx2].LoserNextMatchIndex = i;
                        nodes[feederIdx2].LoserNextSlot = 2;
                    }
                    else
                    {
                        nodes[feederIdx2].WinnerNextMatchIndex = i;
                        nodes[feederIdx2].WinnerNextSlot = 2;
                    }
                }
            }

            // 7. Re-compact BracketRound numbering separately for UB and LB (in case byes emptied an LB round)
            CompactBracketRounds(nodes.Where(n => !n.LowerBracket && !n.IsGrandFinal).ToList());
            CompactBracketRounds(nodes.Where(n => n.LowerBracket).ToList());

            int maxUbRound = nodes.Where(n => !n.LowerBracket && !n.IsGrandFinal).Select(n => n.BracketRound).DefaultIfEmpty(0).Max();
            int maxLbRound = nodes.Where(n => n.LowerBracket).Select(n => n.BracketRound).DefaultIfEmpty(0).Max();

            // 8. Compute topological ScheduleRound: 1 + max(feeder ScheduleRound)
            var sched = new int[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
            {
                sched[i] = 1;
            }
            bool schedChanged = true;
            while (schedChanged)
            {
                schedChanged = false;
                foreach (var n in nodes)
                {
                    if (n.WinnerNextMatchIndex >= 0 && sched[n.WinnerNextMatchIndex] < sched[n.Index] + 1)
                    {
                        sched[n.WinnerNextMatchIndex] = sched[n.Index] + 1;
                        schedChanged = true;
                    }
                    if (n.LoserNextMatchIndex >= 0 && sched[n.LoserNextMatchIndex] < sched[n.Index] + 1)
                    {
                        sched[n.LoserNextMatchIndex] = sched[n.Index] + 1;
                        schedChanged = true;
                    }
                }
            }
            for (int i = 0; i < nodes.Count; i++)
            {
                nodes[i].ScheduleRound = sched[i];
                if (nodes[i].IsGrandFinal)
                {
                    nodes[i].BracketRound = maxUbRound + 1;
                    nodes[i].IndexInBracketRound = 0;
                    nodes[i].BracketTag = "GF";
                }
                else if (isGsl && teamCount == 4)
                {
                    if (!nodes[i].LowerBracket && nodes[i].BracketRound == 1)
                    {
                        nodes[i].BracketTag = "GSL_OPEN";
                    }
                    else if (!nodes[i].LowerBracket && nodes[i].BracketRound == 2)
                    {
                        nodes[i].BracketTag = "GSL_WIN";
                    }
                    else if (nodes[i].LowerBracket && nodes[i].BracketRound == 1)
                    {
                        nodes[i].BracketTag = "GSL_ELIM";
                    }
                    else
                    {
                        nodes[i].BracketTag = "GSL_DEC";
                        nodes[i].IsGslDecider = true;
                    }
                }
                else
                {
                    nodes[i].BracketTag = nodes[i].LowerBracket ? "LB" : "UB";
                    if (isGsl && nodes[i].LowerBracket && nodes[i].BracketRound == maxLbRound)
                    {
                        nodes[i].IsGslDecider = true;
                    }
                }
            }

            // 9. Sort nicely by (ScheduleRound, LowerBracket, BracketRound, IndexInBracketRound) and remap indices
            var sorted = nodes
                .OrderBy(n => n.ScheduleRound)
                .ThenBy(n => n.IsGrandFinal ? 2 : (n.LowerBracket ? 1 : 0))
                .ThenBy(n => n.IndexInBracketRound)
                .ToList();

            var oldToNew = new Dictionary<int, int>(sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                oldToNew[sorted[i].Index] = i;
                sorted[i].Index = i;
            }
            foreach (var n in sorted)
            {
                if (n.WinnerNextMatchIndex >= 0)
                {
                    n.WinnerNextMatchIndex = oldToNew[n.WinnerNextMatchIndex];
                }
                if (n.LoserNextMatchIndex >= 0)
                {
                    n.LoserNextMatchIndex = oldToNew[n.LoserNextMatchIndex];
                }
            }

            return new DoubleElimPlan
            {
                TeamCount = teamCount,
                BracketSize = bracketSize,
                ScheduleRounds = sorted.Count > 0 ? sorted.Max(n => n.ScheduleRound) : 0,
                UpperBracketRounds = maxUbRound,
                LowerBracketRounds = maxLbRound,
                PlayGrandFinal = playGrandFinal,
                AdvanceCountPerGroup = advanceCount,
                IsGslMode = isGsl,
                Matches = sorted
            };
        }

        private static void CompactBracketRounds(List<DoubleElimMatchNode> subset)
        {
            var distinctRounds = subset.Select(m => m.BracketRound).Distinct().OrderBy(x => x).ToList();
            var roundMap = new Dictionary<int, int>();
            for (int i = 0; i < distinctRounds.Count; i++)
            {
                roundMap[distinctRounds[i]] = i + 1;
            }
            var counts = new Dictionary<int, int>();
            foreach (var m in subset.OrderBy(x => x.BracketRound).ThenBy(x => x.IndexInBracketRound))
            {
                int r = roundMap[m.BracketRound];
                m.BracketRound = r;
                if (!counts.TryGetValue(r, out int c))
                {
                    c = 0;
                }
                m.IndexInBracketRound = c;
                counts[r] = c + 1;
            }
        }

        /// <summary>
        /// Computes exact 1-based group placement for a team in a double-elimination or GSL group.
        /// Returns 0 if the team has not yet reached a final placement.
        /// </summary>
        public static int ComputeGroupPosition(
            int teamId,
            int teamCount,
            List<SimpleMatchResult> groupMatches,
            StageExtensionConfig cfg = null)
        {
            if (groupMatches == null || groupMatches.Count == 0)
            {
                return 0;
            }

            bool isGsl = IsGslMode(cfg);
            bool playGrandFinal = !isGsl && (cfg == null || cfg.playGrandFinal);
            int advanceCount = cfg != null && cfg.advanceCountPerGroup > 0 ? cfg.advanceCountPerGroup : 2;

            var teamMatches = groupMatches
                .Where(m => m.Team1Id == teamId || m.Team2Id == teamId)
                .ToList();

            if (teamMatches.Count == 0 || teamMatches.Any(m => !m.IsFinished))
            {
                return 0;
            }

            var ubMatches = groupMatches.Where(m => !m.LowerBracket && !m.IsGrandFinal).ToList();
            var lbMatches = groupMatches.Where(m => m.LowerBracket).ToList();
            var gfMatch = groupMatches.FirstOrDefault(m => m.IsGrandFinal);

            // Fallback detection if IsGrandFinal wasn't populated
            if (gfMatch == null && playGrandFinal && ubMatches.Count > 0)
            {
                int maxRound = groupMatches.Max(m => m.Round);
                var candidates = groupMatches.Where(m => m.Round == maxRound && !m.LowerBracket).ToList();
                if (candidates.Count == 1)
                {
                    gfMatch = candidates[0];
                    ubMatches = ubMatches.Where(m => m.MatchId != gfMatch.MatchId).ToList();
                }
            }

            // 1. Check Grand Final winner / runner-up
            if (playGrandFinal && gfMatch != null && (gfMatch.Team1Id == teamId || gfMatch.Team2Id == teamId))
            {
                if (!gfMatch.IsFinished)
                {
                    return 0;
                }
                return gfMatch.WinnerId == teamId ? 1 : 2;
            }

            // 2. GSL / No-Grand-Final mode top placements
            if (!playGrandFinal && ubMatches.Count > 0)
            {
                int maxUbRound = ubMatches.Max(m => m.Round);
                var ubFinal = ubMatches.FirstOrDefault(m => m.Round == maxUbRound);
                int maxLbRound = lbMatches.Count > 0 ? lbMatches.Max(m => m.Round) : 0;
                var lbFinal = lbMatches.FirstOrDefault(m => m.Round == maxLbRound);
                bool top3NoDrop = IsTop3NoDropGroup(isGsl, advanceCount, teamCount, groupMatches, ubMatches, lbMatches);

                if (ubFinal != null && ubFinal.IsFinished)
                {
                    if (ubFinal.WinnerId == teamId)
                    {
                        return 1;
                    }
                    // Top-3 GSL (4-team BLAST & 8-team IEM): UB Final loser doesn't play LB Final -> automatic 2nd place!
                    if (top3NoDrop && (ubFinal.Team1Id == teamId || ubFinal.Team2Id == teamId))
                    {
                        bool enteredLbLater = lbMatches.Any(m => (m.Team1Id == teamId || m.Team2Id == teamId) && m.Round >= ubFinal.Round);
                        if (!enteredLbLater)
                        {
                            return 2;
                        }
                    }
                }

                if (lbFinal != null && lbFinal.IsFinished && (lbFinal.Team1Id == teamId || lbFinal.Team2Id == teamId))
                {
                    if (top3NoDrop)
                    {
                        return lbFinal.WinnerId == teamId ? 3 : 4;
                    }
                    return lbFinal.WinnerId == teamId ? 2 : 3;
                }
            }

            // 3. Lower Bracket elimination placement
            var lbLoss = teamMatches
                .Where(m => m.LowerBracket && m.IsFinished && m.WinnerId != 0 && m.WinnerId != teamId)
                .OrderByDescending(m => m.Round)
                .FirstOrDefault();

            if (lbLoss != null)
            {
                // Count how many distinct teams are still guaranteed above this LB round
                int lbRoundsAfter = lbMatches.Count(m => m.Round > lbLoss.Round);
                bool iemTop3 = !playGrandFinal && IsTop3NoDropGroup(isGsl, advanceCount, teamCount, groupMatches, ubMatches, lbMatches);

                // Teams ranked ahead of everyone eliminated in lbLoss.Round:
                //   In Full DE: GF winner (1) + GF loser (2) + losers of later LB rounds (lbRoundsAfter)
                //   In Top-2 GSL: UBF winner (1) + LBF winner (2) + losers of later LB rounds (lbRoundsAfter)
                //   In IEM Top-3 GSL: UBF winner (1) + UBF loser (2) + LBF winner (3) + losers of later LB rounds (lbRoundsAfter)
                int ahead = (iemTop3 ? 3 : 2) + lbRoundsAfter;

                var sameRound = lbMatches
                    .Where(m => m.Round == lbLoss.Round)
                    .OrderBy(m => m.IndexInRound)
                    .ThenBy(m => m.MatchId)
                    .ToList();
                int idx = sameRound.FindIndex(m => m.MatchId == lbLoss.MatchId);
                if (idx < 0)
                {
                    idx = 0;
                }

                return Math.Min(teamCount, Math.Max(1, ahead + 1 + idx));
            }

            return 0;
        }

        public static int ComputeGroupMinGuaranteedPosition(
            int teamId,
            int teamCount,
            List<SimpleMatchResult> groupMatches,
            StageExtensionConfig cfg = null)
        {
            int exact = ComputeGroupPosition(teamId, teamCount, groupMatches, cfg);
            if (exact > 0)
            {
                return exact;
            }

            // Conservative fallback: if team has played LB matches, guarantee worst place of its highest LB round
            var ubMatches = groupMatches.Where(m => !m.LowerBracket && !m.IsGrandFinal).ToList();
            var lbMatches = groupMatches.Where(m => m.LowerBracket).ToList();
            var myLb = lbMatches.Where(m => m.Team1Id == teamId || m.Team2Id == teamId).ToList();
            if (myLb.Count > 0)
            {
                int highestLb = myLb.Max(m => m.Round);
                int laterCount = lbMatches.Count(m => m.Round > highestLb);
                int sameCount = lbMatches.Count(m => m.Round == highestLb);
                bool iemTop3 = IsTop3NoDropGroup(
                    IsGslMode(cfg), cfg?.advanceCountPerGroup ?? 2, teamCount, groupMatches, ubMatches, lbMatches);
                int ahead = (iemTop3 ? 3 : 2) + laterCount;
                return Math.Min(teamCount, Math.Max(1, ahead + sameCount));
            }

            return teamCount;
        }

        private static bool IsTop3NoDropGroup(
            bool isGsl,
            int advanceCount,
            int teamCount,
            List<SimpleMatchResult> groupMatches,
            List<SimpleMatchResult> ubMatches,
            List<SimpleMatchResult> lbMatches)
        {
            if (!isGsl || advanceCount < 3 || teamCount < 4)
            {
                return false;
            }
            // Legacy 5-match 4-team GSL saves include a Round-3 Decider where UB Final loser plays.
            if (teamCount == 4 && groupMatches.Count >= 5)
            {
                return false;
            }
            if (ubMatches.Count > 0 && lbMatches.Count > 0)
            {
                int maxUbRound = ubMatches.Max(m => m.Round);
                var ubFinal = ubMatches.FirstOrDefault(m => m.Round == maxUbRound);
                if (ubFinal != null && ubFinal.IsFinished && ubFinal.WinnerId != 0)
                {
                    int ubfLoser = ubFinal.WinnerId == ubFinal.Team1Id ? ubFinal.Team2Id : ubFinal.Team1Id;
                    bool enteredLb = lbMatches.Any(m => m.Round >= ubFinal.Round && (m.Team1Id == ubfLoser || m.Team2Id == ubfLoser));
                    if (enteredLb)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        public static string GetRoundLabel(int scheduleRound, bool isGsl, int totalScheduleRounds, int teamCount)
        {
            if (isGsl && teamCount == 4)
            {
                return scheduleRound switch
                {
                    1 => "OPENING MATCHES",
                    2 => "WINNERS / ELIMINATION",
                    3 => "DECIDER MATCH",
                    _ => $"ROUND {scheduleRound}"
                };
            }

            if (scheduleRound == totalScheduleRounds && !isGsl)
            {
                return "GRAND FINAL";
            }
            if (scheduleRound == totalScheduleRounds - 1 && !isGsl)
            {
                return "LOWER FINAL";
            }
            return $"ROUND {scheduleRound}";
        }
    }
}
