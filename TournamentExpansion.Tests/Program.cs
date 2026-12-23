using System;
using System.Collections.Generic;
using System.Linq;
using BetterRatingsAndAwards.Core;
using BetterTransfers.Core;
using MatchEngineFixesAndBalance.Core;
using MR15Mode.Core;
using PlayerBiographies.Core;
using TournamentExpansion.Core;
using TournamentExpansion.Formats;
using TournamentExpansion.Models;

namespace TournamentExpansion.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private static void Assert(bool cond, string message)
        {
            if (!cond)
            {
                throw new Exception("ASSERT FAILED: " + message);
            }
        }

        private static void AssertEqual<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception($"ASSERT FAILED: {message} (expected={expected}, actual={actual})");
            }
        }

        private static void RunTest(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine($"  [PASS] {name}");
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine($"  [FAIL] {name}: {ex.Message}");
            }
        }

        private static int Main()
        {
            Console.WriteLine("=== Tournament System Expansion Unit Tests ===");

            Console.WriteLine("\n--- LeagueByeBuilder ---");
            foreach (int n in new[] { 3, 5, 6, 7, 8, 9, 11 })
            {
                int teamCount = n;
                RunTest($"League schedule n={teamCount}", () => TestLeague(teamCount));
            }

            Console.WriteLine("\n--- BracketByeBuilder ---");
            foreach (int n in new[] { 3, 4, 5, 6, 7, 8, 10, 12, 16 })
            {
                int teamCount = n;
                RunTest($"Single-elim bracket n={teamCount}", () => TestSingleBracket(teamCount));
            }

            Console.WriteLine("\n--- DoubleElimBuilder ---");
            foreach (int n in new[] { 4, 6, 8, 12, 16 })
            {
                int teamCount = n;
                RunTest($"Full Double-Elim n={teamCount}", () => TestFullDoubleElim(teamCount));
            }
            RunTest("4-team GSL (top 2 advance)", TestGsl4);
            RunTest("4-team BLAST Top-3 GSL (4 matches, 2 rounds, no Decider + legacy 5-match compat)", TestGsl4BlastTop3NoDecider);
            RunTest("8-team GSL Top-2 (no Grand Final)", TestGsl8Top2);
            RunTest("8-team IEM Top-3 GSL (12 matches, UB Final loser = 2nd)", TestGsl8IemTop3);

            Console.WriteLine("\n--- QualifierLogic ---");
            RunTest("Multi-target split (1st-2nd -> S3, 3rd-6th -> S2)", TestQualifierMultiTarget);
            RunTest("Chronological target resolution across seasons", TestQualifierChronological);
            RunTest("Slot reservation & unfilled count with ledger", TestQualifierSlotReservation);
            RunTest("Duplicate prevention across target stages", TestQualifierDuplicatePrevention);
            RunTest("Duplicate winner releases slot to VRS (worldRanking)", TestQualifierDuplicateWorldRanking);
            RunTest("Duplicate winner rolls down to runner-up (nextEligible)", TestQualifierDuplicateNextEligible);
            RunTest("Cross-year chronology waits for next year's World Finals", TestQualifierCrossYearPending);
            RunTest("Underfill fallback trigger", TestQualifierFallback);

            Console.WriteLine("\n--- TournamentNameFormatter ---");
            RunTest("Roman numerals", TestRomanNumerals);
            RunTest("Dynamic edition naming tokens & whitespace cleanup", TestTournamentNamingTokens);
            RunTest("Spring/Fall pattern overrides & namePool rotation", TestTournamentNamingSeasonsAndPool);
            RunTest("City deduplication & stage key detection", TestCityDedupAndStageKeys);
            RunTest("Smart single-bracket round names", TestSmartRoundNames);

            Console.WriteLine("\n--- TournamentHarnessLogic ---");
            RunTest("Spring/Fall location pin & annual schedule", TestLocationPinsAndSchedule);
            RunTest("Parse/format custom round names & int CSV", TestHarnessParsers);
            RunTest("Tournament validation harness", TestTournamentValidator);
            RunTest("Region mismatch validation error", TestRegionMismatchValidator);

            Console.WriteLine("\n--- RatingAndAwardsLogic ---");
            RunTest("Rating 2.1 calibration (avg ~1.05, carry 1.40+, bad ~0.55, 0 rounds = 0)", TestRating21Calibration);
            RunTest("Rating 2.1 values support assists & ADR over empty fragging", TestRating21SupportAndAdr);
            RunTest("MVP selection weights playoffs & allows historic runner-up carry", TestMvpPlayoffAndRunnerUp);
            RunTest("MVP selection excludes 1-map stand-in when regulars exist", TestMvpExcludesOneMapSub);
            RunTest("HLTV Top 20 weights Major MVP 5x Minor MVP & Major EVP > Minor MVP", TestTop20PrestigeWeights);
            RunTest("HLTV Top 20 prevents Tier-3 farmer beating Top-10 star & allows 0-award star", TestTop20TierBalanceAndZeroAward);
            RunTest("Dynamic award budget scales with field strength & calendar density", TestDynamicBudgetCalendarAndFieldScaling);
            RunTest("Dynamic award selection stops when merit drops off", TestDynamicSelectionMeritBasedCount);
            RunTest("Dynamic award selection allows elite group-stage breakout EVP", TestDynamicSelectionGroupStageBreakout);
            RunTest("Dynamic award selection prevents nuclear MVP from starving Major EVPs", TestDynamicSelectionNuclearMvpDoesNotStarveEvps);

            Console.WriteLine("\n--- IgsLogic ---");
            RunTest("IGS 4 wins in 10 events with Championship wins $1M & resets season", TestIgsCompleteWithChampionship);
            RunTest("IGS 4 wins WITHOUT Championship waits until Championship win", TestIgsRequiresChampionship);
            RunTest("IGS rolling 10-event window expires win #1 on event #11", TestIgsRollingWindowExpiration);
            RunTest("IGS Giant-Killer spoiler bonus triggers on Match Point", TestIgsSpoilerBonus);

            Console.WriteLine("\n--- AiTransferLogic ---");
            RunTest("Skill score penalizes below-ideal players & protects high-skill veterans", TestTransferSkillScorePenalizesBelowIdeal);
            RunTest("Bargain bonus is zero for below-ideal listed players", TestTransferBargainBonusRequiresAboveIdeal);
            RunTest("Downgrade guard blocks washed vet over young starter", TestTransferDowngradeGuard);
            RunTest("Role score adjustment deducts bonus cleanly from both secondary roles", TestTransferRoleScoreAdjustment);

            Console.WriteLine("\n--- MatchBalanceLogic ---");
            RunTest("Anti-snowball dampens mood/cohesion/mapComfort/burnout cliffs & IGL nerf toggle", TestMatchBalanceDampensSnowballCliffs);
            RunTest("Consistency is centered around 1.0 instead of penalty-only cliff", TestMatchBalanceConsistencyCentered);
            RunTest("Bullet hit skill multiplier compressed from [0.78, 1.15] to [0.90, 1.06]", TestMatchBalanceHitChanceCompression);
            RunTest("Round mood delta helper is 0.20x & composure floor lowered to 10.8-26", TestMatchBalanceMoodDampening);
            RunTest("Quick Sim cover chance favors site defenders & per-map defense difficulty", TestMatchBalanceQuickSimCover);
            RunTest("Quick Sim normalized utility prevents 5-man T stack dumping", TestMatchBalanceNormalizedUtility);
            RunTest("Quick Sim hold utility adjusts pre-plant CT/T & maps (Train vs Anubis)", TestMatchBalanceHoldUtilityAdjustments);
            RunTest("Post-plant empty-site defuse chance respects kit & fight count", TestMatchBalanceEmptySiteDefuse);
            RunTest("Economy reserve decreases as loss bonus rises & AWPer reserves +600", TestMatchBalanceEcoReserve);
            RunTest("Full-buy threshold keeps T AK buy viable & avoids CT FAMAS bankruptcy", TestMatchBalanceFullBuyThreshold);
            RunTest("Carried Tier<=3 SMG upgrades to rifle on flush full buys", TestMatchBalanceUpgradeSmg);
            RunTest("FindRecentMatches comparator sorts newest-first with id tie-break", TestMatchBalanceRecentMatchSortDesc);
            RunTest("PlayerCareerStat Top 30 eligibility includes top30+top10 and excludes top50", TestMatchBalanceTop30Eligibility);

            Console.WriteLine("\n--- MrFormatLogic ---");
            RunTest("MR15 regulation and overtime win detection (16-14, 15-15 -> 19-17, 18-18 -> 22-20)", TestMr15RegulationAndOvertimeWins);
            RunTest("MR15 half boundaries and half numbers (reg 1-30, OT1 31-36, OT2 37-42)", TestMr15HalfBoundariesAndNumbers);
            RunTest("MR15 attacking side swaps in regulation and alternating OTs", TestMr15AttackingSideSwaps);
            RunTest("MR15 score weight scales cleanly against 16-round win target", TestMr15ScoreWeight);

            Console.WriteLine("\n--- PlayerBiographies ---");
            RunTest("Archetype priority resolves Legend/Meme/Flop/Fraud/Delusional AWPer cleanly", TestBioArchetypePriority);
            RunTest("Roast and CleanFm tones differ cleanly with zero unresolved tokens", TestBioToneSwitchingAndNoUnresolvedTokens);
            RunTest("Biography output is deterministic per milestone and cycles on reroll", TestBioDeterminismAndReroll);
            RunTest("Empty 16yo prospect and rich legend produce safe data-driven trivia", TestBioRichLegendAndEmptyProspectEdgeCases);
            RunTest("Scouting fog-of-war hides exact private personality/skill roasts", TestBioScoutingFogOfWar);

            Console.WriteLine($"\n=== Summary: {_passed} passed, {_failed} failed ===");
            return _failed == 0 ? 0 : 1;
        }

        private static void TestLeague(int n)
        {
            var sched = LeagueByeBuilder.BuildSchedule(n);
            bool odd = n % 2 != 0;
            AssertEqual(odd ? n : n - 1, sched.Rounds, "round count");
            AssertEqual(n / 2, sched.MatchesPerRound, "matches per round");
            AssertEqual(n * (n - 1) / 2, sched.Matches.Count, "total unique pairs");

            var seenPairs = new HashSet<string>();
            var byeCounts = new Dictionary<int, int>();

            for (int r = 1; r <= sched.Rounds; r++)
            {
                var roundMatches = sched.Matches.Where(m => m.Round == r).ToList();
                AssertEqual(n / 2, roundMatches.Count, $"round {r} match count");
                var active = new HashSet<int>();
                foreach (var m in roundMatches)
                {
                    Assert(m.Seed1 >= 1 && m.Seed1 <= n, "seed1 in range");
                    Assert(m.Seed2 >= 1 && m.Seed2 <= n, "seed2 in range");
                    Assert(m.Seed1 != m.Seed2, "no self-play");
                    Assert(active.Add(m.Seed1), $"seed {m.Seed1} plays once in round {r}");
                    Assert(active.Add(m.Seed2), $"seed {m.Seed2} plays once in round {r}");

                    int a = Math.Min(m.Seed1, m.Seed2);
                    int b = Math.Max(m.Seed1, m.Seed2);
                    Assert(seenPairs.Add($"{a}-{b}"), $"pair {a}-{b} unique");
                }

                if (odd)
                {
                    int byeTeam = Enumerable.Range(1, n).Single(s => !active.Contains(s));
                    AssertEqual(byeTeam, sched.ByeSeedByRound[r], $"bye team matches in round {r}");
                    byeCounts[byeTeam] = byeCounts.TryGetValue(byeTeam, out int c) ? c + 1 : 1;
                }
            }

            if (odd)
            {
                for (int s = 1; s <= n; s++)
                {
                    AssertEqual(1, byeCounts.GetValueOrDefault(s), $"seed {s} has exactly 1 bye");
                }
            }
        }

        private static void TestSingleBracket(int n)
        {
            var plan = BracketByeBuilder.BuildPlan(n);
            int expectedRounds = (int)Math.Ceiling(Math.Log2(n));
            int p = BracketByeBuilder.NextPowerOfTwo(n);
            AssertEqual(expectedRounds, plan.Rounds, "rounds");
            AssertEqual(n - 1, plan.Matches.Count, "total matches == n - 1");
            AssertEqual(p - n, plan.ByeCount, "bye count");

            // Check top seeds receive byes (placed in Round 2+) when n < p
            for (int byeSeed = 1; byeSeed <= plan.ByeCount; byeSeed++)
            {
                var startMatch = plan.Matches.Single(m => m.InitialSeed1 == byeSeed || m.InitialSeed2 == byeSeed);
                Assert(startMatch.Round >= 2, $"bye seed {byeSeed} starts in round >= 2 (got {startMatch.Round})");
            }

            // Every feeder has strictly lower round than target
            foreach (var m in plan.Matches)
            {
                if (m.WinnerNextMatchIndex >= 0)
                {
                    Assert(m.Round < plan.Matches[m.WinnerNextMatchIndex].Round, "topological edge");
                }
            }

            // Simulate bracket with lower seed always winning
            var sim = plan.Matches.Select(m => new SimpleMatchResult
            {
                MatchId = m.Index + 1,
                Round = m.Round,
                IndexInRound = m.IndexInRound,
                Team1Id = m.InitialSeed1,
                Team2Id = m.InitialSeed2
            }).ToList();

            foreach (var m in plan.Matches.OrderBy(x => x.Round))
            {
                var r = sim[m.Index];
                Assert(r.Team1Id > 0 && r.Team2Id > 0, $"match {m.Index} populated before play");
                r.WinnerId = Math.Min(r.Team1Id, r.Team2Id);
                r.IsFinished = true;
                if (m.WinnerNextMatchIndex >= 0)
                {
                    var next = sim[m.WinnerNextMatchIndex];
                    if (m.WinnerNextSlot == 1) next.Team1Id = r.WinnerId;
                    else next.Team2Id = r.WinnerId;
                }
            }

            var positions = Enumerable.Range(1, n)
                .Select(s => BracketByeBuilder.ComputeGroupPosition(s, n, sim, plan.Rounds))
                .ToList();
            AssertEqual(1, positions[0], "seed 1 wins");
            AssertEqual(2, positions[1], "seed 2 is runner-up");
            AssertEqual(n, positions.Distinct().Count(), "all placements unique 1..n");
            Assert(positions.All(pos => pos >= 1 && pos <= n), "all placements in range");
        }

        private static (List<SimpleMatchResult> sim, Dictionary<int, int> losses) SimulateDoubleElim(DoubleElimPlan plan, Func<int, int, int> pickWinner)
        {
            var sim = plan.Matches.Select(m => new SimpleMatchResult
            {
                MatchId = m.Index + 1,
                Round = m.ScheduleRound,
                IndexInRound = m.IndexInBracketRound,
                Team1Id = m.InitialSeed1,
                Team2Id = m.InitialSeed2,
                LowerBracket = m.LowerBracket,
                IsGrandFinal = m.IsGrandFinal
            }).ToList();

            var losses = Enumerable.Range(1, plan.TeamCount).ToDictionary(s => s, _ => 0);

            foreach (var m in plan.Matches.OrderBy(x => x.ScheduleRound).ThenBy(x => x.Index))
            {
                if (m.WinnerNextMatchIndex >= 0)
                {
                    Assert(m.ScheduleRound < plan.Matches[m.WinnerNextMatchIndex].ScheduleRound,
                        $"winner edge round order m{m.Index}->m{m.WinnerNextMatchIndex}");
                }
                if (m.LoserNextMatchIndex >= 0)
                {
                    Assert(m.ScheduleRound < plan.Matches[m.LoserNextMatchIndex].ScheduleRound,
                        $"loser edge round order m{m.Index}->m{m.LoserNextMatchIndex}");
                }

                var r = sim[m.Index];
                Assert(r.Team1Id > 0 && r.Team2Id > 0, $"DE match {m.Index} ({m.BracketTag}) populated");
                Assert(r.Team1Id != r.Team2Id, $"DE match {m.Index} no self-match");
                r.WinnerId = pickWinner(r.Team1Id, r.Team2Id);
                int loserId = r.WinnerId == r.Team1Id ? r.Team2Id : r.Team1Id;
                r.IsFinished = true;
                losses[loserId]++;

                if (m.WinnerNextMatchIndex >= 0)
                {
                    var next = sim[m.WinnerNextMatchIndex];
                    if (m.WinnerNextSlot == 1) next.Team1Id = r.WinnerId;
                    else next.Team2Id = r.WinnerId;
                }
                if (m.LoserNextMatchIndex >= 0)
                {
                    var next = sim[m.LoserNextMatchIndex];
                    if (m.LoserNextSlot == 1) next.Team1Id = loserId;
                    else next.Team2Id = loserId;
                }
            }

            return (sim, losses);
        }

        private static void TestFullDoubleElim(int n)
        {
            var cfg = new StageExtensionConfig { mode = StageModes.FullDoubleElim, playGrandFinal = true };
            var plan = DoubleElimBuilder.BuildPlan(n, cfg);
            AssertEqual(2 * n - 2, plan.Matches.Count, "Full DE match count == 2n - 2");

            var (sim, losses) = SimulateDoubleElim(plan, (a, b) => Math.Min(a, b));
            AssertEqual(0, losses[1], "undefeated champion has 0 losses");
            for (int s = 2; s <= n; s++)
            {
                AssertEqual(2, losses[s], $"team {s} eliminated with exactly 2 losses");
            }

            var positions = Enumerable.Range(1, n)
                .Select(s => DoubleElimBuilder.ComputeGroupPosition(s, n, sim, cfg))
                .ToList();
            AssertEqual(1, positions[0], "seed 1 is 1st");
            AssertEqual(2, positions[1], "seed 2 is 2nd");
            AssertEqual(n, positions.Distinct().Count(), "unique placements 1..n");
            Assert(positions.All(p => p >= 1 && p <= n), "all placements in range");
        }

        private static void TestGsl4()
        {
            var cfg = new StageExtensionConfig { mode = StageModes.GslDoubleElim, advanceCountPerGroup = 2, playGrandFinal = false };
            var plan = DoubleElimBuilder.BuildPlan(4, cfg);
            AssertEqual(5, plan.Matches.Count, "4-team GSL has 5 matches");
            AssertEqual(3, plan.ScheduleRounds, "4-team GSL has 3 rounds");
            Assert(!plan.Matches.Any(m => m.IsGrandFinal), "no grand final");

            var (sim, _) = SimulateDoubleElim(plan, (a, b) => Math.Min(a, b));
            var positions = Enumerable.Range(1, 4)
                .Select(s => DoubleElimBuilder.ComputeGroupPosition(s, 4, sim, cfg))
                .ToList();
            AssertEqual(1, positions[0], "seed 1 wins group");
            AssertEqual(2, positions[1], "seed 2 wins decider");
            AssertEqual(3, positions[2], "seed 3 loses decider");
            AssertEqual(4, positions[3], "seed 4 loses elimination");
        }

        private static void TestGsl4BlastTop3NoDecider()
        {
            var cfg = new StageExtensionConfig { mode = StageModes.GslDoubleElim, advanceCountPerGroup = 3, playGrandFinal = false };
            var plan = DoubleElimBuilder.BuildPlan(4, cfg);
            AssertEqual(4, plan.Matches.Count, "4-team BLAST Top-3 GSL has 4 matches (no Decider)");
            AssertEqual(2, plan.ScheduleRounds, "4-team BLAST Top-3 GSL has 2 rounds");
            Assert(!plan.Matches.Any(m => m.IsGrandFinal), "no grand final");
            AssertEqual(2, plan.Matches.Count(m => m.BracketTag == "GSL_OPEN"), "2 opening matches");
            AssertEqual(1, plan.Matches.Count(m => m.BracketTag == "GSL_WIN"), "1 winners match");
            AssertEqual(1, plan.Matches.Count(m => m.BracketTag == "GSL_ELIM"), "1 elimination match");
            AssertEqual(0, plan.Matches.Count(m => m.BracketTag == "GSL_DEC"), "0 decider matches");

            var (sim, _) = SimulateDoubleElim(plan, (a, b) => Math.Min(a, b));
            var positions = Enumerable.Range(1, 4)
                .Select(s => DoubleElimBuilder.ComputeGroupPosition(s, 4, sim, cfg))
                .ToList();
            AssertEqual(1, positions[0], "seed 1 wins group (W of Winners)");
            AssertEqual(2, positions[1], "seed 2 is 2nd (L of Winners, no Decider)");
            AssertEqual(3, positions[2], "seed 3 is 3rd (W of Elimination)");
            AssertEqual(4, positions[3], "seed 4 is 4th (L of Elimination)");

            // Backwards compatibility: existing save with legacy 5-match 4-team GSL (Round-3 Decider) under adv=3
            var legacySim = new List<SimpleMatchResult>
            {
                new SimpleMatchResult { MatchId = 1, Round = 1, IndexInRound = 0, Team1Id = 1, Team2Id = 4, WinnerId = 1, IsFinished = true, LowerBracket = false },
                new SimpleMatchResult { MatchId = 2, Round = 1, IndexInRound = 1, Team1Id = 2, Team2Id = 3, WinnerId = 2, IsFinished = true, LowerBracket = false },
                new SimpleMatchResult { MatchId = 3, Round = 2, IndexInRound = 0, Team1Id = 1, Team2Id = 2, WinnerId = 1, IsFinished = true, LowerBracket = false },
                new SimpleMatchResult { MatchId = 4, Round = 2, IndexInRound = 0, Team1Id = 4, Team2Id = 3, WinnerId = 3, IsFinished = true, LowerBracket = true },
                new SimpleMatchResult { MatchId = 5, Round = 3, IndexInRound = 0, Team1Id = 2, Team2Id = 3, WinnerId = 2, IsFinished = true, LowerBracket = true }
            };
            var legacyPos = Enumerable.Range(1, 4)
                .Select(s => DoubleElimBuilder.ComputeGroupPosition(s, 4, legacySim, cfg))
                .ToList();
            AssertEqual(1, legacyPos[0], "legacy 5-match: seed 1 = 1st");
            AssertEqual(2, legacyPos[1], "legacy 5-match: seed 2 = 2nd");
            AssertEqual(3, legacyPos[2], "legacy 5-match: seed 3 = 3rd");
            AssertEqual(4, legacyPos[3], "legacy 5-match: seed 4 = 4th");
        }

        private static void TestGsl8Top2()
        {
            var cfg = new StageExtensionConfig { mode = StageModes.GslDoubleElim, advanceCountPerGroup = 2, playGrandFinal = false };
            var plan = DoubleElimBuilder.BuildPlan(8, cfg);
            AssertEqual(13, plan.Matches.Count, "8-team Top-2 GSL has 13 matches");
            Assert(!plan.Matches.Any(m => m.IsGrandFinal), "no grand final");

            var (sim, _) = SimulateDoubleElim(plan, (a, b) => Math.Min(a, b));
            var positions = Enumerable.Range(1, 8)
                .Select(s => DoubleElimBuilder.ComputeGroupPosition(s, 8, sim, cfg))
                .ToList();
            AssertEqual(8, positions.Distinct().Count(), "all 8 uniquely placed");
            AssertEqual(1, positions[0], "seed 1 is 1st");
            AssertEqual(2, positions[1], "seed 2 is 2nd");
        }

        private static void TestGsl8IemTop3()
        {
            var cfg = new StageExtensionConfig { mode = StageModes.GslDoubleElim, advanceCountPerGroup = 3, playGrandFinal = false };
            var plan = DoubleElimBuilder.BuildPlan(8, cfg);
            AssertEqual(12, plan.Matches.Count, "IEM 8-team Top-3 GSL has 12 matches");
            Assert(!plan.Matches.Any(m => m.IsGrandFinal), "no grand final");

            var (sim, losses) = SimulateDoubleElim(plan, (a, b) => Math.Min(a, b));
            AssertEqual(0, losses[1], "seed 1 undefeated (UBF winner)");
            AssertEqual(1, losses[2], "seed 2 loses only UBF (gets 2nd directly)");
            AssertEqual(1, losses[3], "seed 3 wins LBF (gets 3rd)");

            var positions = Enumerable.Range(1, 8)
                .Select(s => DoubleElimBuilder.ComputeGroupPosition(s, 8, sim, cfg))
                .ToList();
            AssertEqual(1, positions[0], "seed 1 = 1st (Playoff Bye)");
            AssertEqual(2, positions[1], "seed 2 = 2nd (UBF loser)");
            AssertEqual(3, positions[2], "seed 3 = 3rd (LBF winner)");
            AssertEqual(8, positions.Distinct().Count(), "all 8 uniquely placed");
            Assert(positions.All(p => p >= 1 && p <= 8), "all placements in range");
        }

        private static List<QualifierStageDescriptor> MakeMajorStages() => new List<QualifierStageDescriptor>
        {
            new QualifierStageDescriptor { StageId = 101, TournamentId = 10, Template = 91, StageIndex = 1, Region = 0, StartDayKey = 20260501, Capacity = 16 },
            new QualifierStageDescriptor { StageId = 201, TournamentId = 20, Template = 9, StageIndex = 1, Region = 3, StartDayKey = 20260601, Capacity = 16 },
            new QualifierStageDescriptor { StageId = 202, TournamentId = 20, Template = 9, StageIndex = 2, Region = 3, StartDayKey = 20260606, Capacity = 16 },
            new QualifierStageDescriptor { StageId = 203, TournamentId = 20, Template = 9, StageIndex = 3, Region = 3, StartDayKey = 20260611, Capacity = 16 }
        };

        private static List<QualifierLinkRule> MakeSplitRules() => new List<QualifierLinkRule>
        {
            new QualifierLinkRule { sourceTemplate = 91, sourceStage = 1, sourceRegion = 0, minPosition = 1, maxPosition = 2, targetTemplate = 9, targetStage = 3, targetRegion = 3, priority = 1 },
            new QualifierLinkRule { sourceTemplate = 91, sourceStage = 1, sourceRegion = 0, minPosition = 3, maxPosition = 6, targetTemplate = 9, targetStage = 2, targetRegion = 3, priority = 2 }
        };

        private static void TestQualifierMultiTarget()
        {
            var stages = MakeMajorStages();
            var rules = MakeSplitRules();
            var src = stages[0];
            var plans = QualifierLogic.BuildAdvancementPlans(
                src, rules, stages,
                pos => 1000 + pos,
                (_, _) => false);

            AssertEqual(2, plans.Count, "two target rules matched");
            AssertEqual(203, plans[0].TargetStage.StageId, "1st-2nd -> Stage 3");
            AssertEqual(2, plans[0].TeamIdsToAdd.Count, "2 teams to Stage 3");
            Assert(plans[0].TeamIdsToAdd.SequenceEqual(new[] { 1001, 1002 }), "exact teams 1001,1002");

            AssertEqual(202, plans[1].TargetStage.StageId, "3rd-6th -> Stage 2");
            AssertEqual(4, plans[1].TeamIdsToAdd.Count, "4 teams to Stage 2");
            Assert(plans[1].TeamIdsToAdd.SequenceEqual(new[] { 1003, 1004, 1005, 1006 }), "exact teams 1003..1006");
        }

        private static void TestQualifierChronological()
        {
            var stages = MakeMajorStages();
            // Add Season 2 Major later in the year
            stages.Add(new QualifierStageDescriptor { StageId = 303, TournamentId = 30, Template = 9, StageIndex = 3, Region = 3, StartDayKey = 20261201, Capacity = 16 });
            // Mark Season 1 Stage 3 outdated
            stages.Single(s => s.StageId == 203).Outdated = true;

            var rule = MakeSplitRules()[0];
            var target = QualifierLogic.ResolveTargetStage(rule, stages[0], stages);
            Assert(target != null && target.StageId == 303, "skips outdated Season 1 and picks Season 2");
        }

        private static void TestQualifierSlotReservation()
        {
            var stages = MakeMajorStages();
            var rules = MakeSplitRules();
            var stage2 = stages.Single(s => s.StageId == 202);
            AssertEqual(4, QualifierLogic.CountTotalExternalSpots(stage2, rules, stages), "4 reserved spots on Stage 2");
            AssertEqual(4, QualifierLogic.CountUnfilledExternalSpots(stage2, rules, stages), "4 unfilled spots initially");

            var ledger = new Dictionary<string, List<int>>
            {
                { QualifierLogic.MakeLedgerKey(10, 101, 20, 202), new List<int> { 1003, 1004 } }
            };
            AssertEqual(2, QualifierLogic.CountUnfilledExternalSpots(stage2, rules, stages, null, ledger), "2 unfilled after 2 advance");
        }

        private static void TestQualifierDuplicatePrevention()
        {
            var stages = MakeMajorStages();
            var rules = MakeSplitRules();
            var plans = QualifierLogic.BuildAdvancementPlans(
                stages[0], rules, stages,
                pos => 1000 + pos,
                (tId, teamId) => tId == 20 && teamId == 1004); // 1004 already in Major

            Assert(!plans[1].TeamIdsToAdd.Contains(1004), "duplicate 1004 skipped");
            Assert(plans[1].SkippedDuplicateTeamIds.Contains(1004), "1004 logged in skipped duplicates");
            AssertEqual(3, plans[1].TeamIdsToAdd.Count, "3 non-duplicate teams added");
            AssertEqual(1, plans[1].ReleasedToVrsCount, "1 duplicate slot released to VRS");
        }

        private static void TestQualifierDuplicateWorldRanking()
        {
            var stages = new List<QualifierStageDescriptor>
            {
                new QualifierStageDescriptor { StageId = 501, TournamentId = 50, Template = 6, StageIndex = 3, Region = 3, StartDayKey = 20260801, Capacity = 8 },
                new QualifierStageDescriptor { StageId = 901, TournamentId = 90, Template = 57, StageIndex = 1, Region = 3, StartDayKey = 20261115, Capacity = 8 }
            };
            var rules = new List<QualifierLinkRule>
            {
                new QualifierLinkRule
                {
                    sourceTemplate = 6, sourceStage = 3, minPosition = 1, maxPosition = 1,
                    targetTemplate = 57, targetStage = 1, targetRegion = 3, priority = 1,
                    duplicatePolicy = QualifierDuplicatePolicies.WorldRanking
                }
            };

            // Team 42 already qualified via Major/Kato and also wins Cologne
            var plans = QualifierLogic.BuildAdvancementPlans(
                stages[0], rules, stages,
                pos => pos == 1 ? 42 : (pos == 2 ? 99 : 0),
                (tId, teamId) => tId == 90 && teamId == 42);

            AssertEqual(1, plans.Count, "plan returned for released VRS slot");
            AssertEqual(0, plans[0].TeamIdsToAdd.Count, "runner-up 99 is NOT auto-advanced under worldRanking");
            AssertEqual(1, plans[0].ReleasedToVrsCount, "1 spot released to VRS");
            Assert(plans[0].SkippedDuplicateTeamIds.Contains(42), "duplicate team 42 recorded");

            // After recording the negative sentinel in filledQualifierSlots, unfilled external count drops to 0
            var ledger = new Dictionary<string, List<int>>
            {
                { QualifierLogic.MakeLedgerKey(50, 501, 90, 901), new List<int> { -42 } }
            };
            var wf = stages[1];
            AssertEqual(0, QualifierLogic.CountUnfilledExternalSpots(wf, rules, stages, null, ledger), "released VRS slot frees reservation immediately");
        }

        private static void TestQualifierDuplicateNextEligible()
        {
            var stages = new List<QualifierStageDescriptor>
            {
                new QualifierStageDescriptor { StageId = 501, TournamentId = 50, Template = 6, StageIndex = 3, Region = 3, StartDayKey = 20260801, Capacity = 8 },
                new QualifierStageDescriptor { StageId = 901, TournamentId = 90, Template = 57, StageIndex = 1, Region = 3, StartDayKey = 20261115, Capacity = 8 }
            };
            var rules = new List<QualifierLinkRule>
            {
                new QualifierLinkRule
                {
                    sourceTemplate = 6, sourceStage = 3, minPosition = 1, maxPosition = 1,
                    targetTemplate = 57, targetStage = 1, targetRegion = 3, priority = 1,
                    duplicatePolicy = QualifierDuplicatePolicies.NextEligible
                }
            };

            // Team 42 already qualified; runner-up 99 gets the spot under nextEligible
            var plans = QualifierLogic.BuildAdvancementPlans(
                stages[0], rules, stages,
                pos => pos == 1 ? 42 : (pos == 2 ? 99 : (pos == 3 ? 77 : 0)),
                (tId, teamId) => tId == 90 && teamId == 42,
                maxSourcePosition: 8);

            AssertEqual(1, plans.Count, "plan returned");
            Assert(plans[0].TeamIdsToAdd.SequenceEqual(new[] { 99 }), "rolls down cleanly to runner-up 99");
            AssertEqual(0, plans[0].ReleasedToVrsCount, "0 spots released to VRS since runner-up filled it");
            Assert(plans[0].SkippedDuplicateTeamIds.Contains(42), "duplicate team 42 recorded");
        }

        private static void TestQualifierCrossYearPending()
        {
            var decMajor2026 = new QualifierStageDescriptor { StageId = 604, TournamentId = 60, Template = 9, StageIndex = 4, Region = 3, StartDayKey = 20261210, Capacity = 8 };
            var wf2026 = new QualifierStageDescriptor { StageId = 701, TournamentId = 70, Template = 57, StageIndex = 1, Region = 3, StartDayKey = 20261115, Capacity = 8 };
            var wf2027 = new QualifierStageDescriptor { StageId = 801, TournamentId = 80, Template = 57, StageIndex = 1, Region = 3, StartDayKey = 20271115, Capacity = 8 };

            var rule = new QualifierLinkRule
            {
                sourceTemplate = 9, sourceStage = 4, minPosition = 1, maxPosition = 1,
                targetTemplate = 57, targetStage = 1, targetRegion = 3, priority = 1,
                duplicatePolicy = QualifierDuplicatePolicies.WorldRanking
            };

            // Only Nov 2026 World Finals exists -> Dec 2026 Major must NOT bind backwards to it
            var before = QualifierLogic.ResolveTargetStage(rule, decMajor2026, new[] { decMajor2026, wf2026 });
            Assert(before == null, "Dec 2026 Major stays pending instead of routing backwards to Nov 2026 World Finals");

            // Once Nov 2027 World Finals spawns -> resolves cleanly to it
            var after = QualifierLogic.ResolveTargetStage(rule, decMajor2026, new[] { decMajor2026, wf2026, wf2027 });
            Assert(after != null && after.StageId == 801, "Dec 2026 Major routes forward to Nov 2027 World Finals");
        }

        private static void TestQualifierFallback()
        {
            var stages = MakeMajorStages();
            var rules = MakeSplitRules();
            var stage2 = stages.Single(s => s.StageId == 202);
            Assert(!QualifierLogic.ShouldTriggerFallback(stage2, 20260601, 1), "no fallback 5 days before");
            Assert(QualifierLogic.ShouldTriggerFallback(stage2, 20260605, 1), "fallback triggers 1 day before");

            var fallbackSet = new HashSet<int> { stage2.StageId };
            AssertEqual(0, QualifierLogic.CountUnfilledExternalSpots(stage2, rules, stages, fallbackSet), "fallback releases all reserved spots");
        }

        private static void TestRomanNumerals()
        {
            AssertEqual("I", TournamentNameFormatter.ToRoman(1), "1");
            AssertEqual("IV", TournamentNameFormatter.ToRoman(4), "4");
            AssertEqual("IX", TournamentNameFormatter.ToRoman(9), "9");
            AssertEqual("XIX", TournamentNameFormatter.ToRoman(19), "19");
            AssertEqual("XXIII", TournamentNameFormatter.ToRoman(23), "23");
            AssertEqual("XXIV", TournamentNameFormatter.ToRoman(24), "24");
            AssertEqual("XLII", TournamentNameFormatter.ToRoman(42), "42");
            AssertEqual("MMXXVI", TournamentNameFormatter.ToRoman(2026), "2026");
        }

        private static void TestTournamentNamingTokens()
        {
            var eplRule = new TournamentNamingRule
            {
                template = 54,
                baseName = "ESL Pro League",
                pattern = "{name} Season {edition}"
            };
            AssertEqual(
                "ESL Pro League Season 23",
                TournamentNameFormatter.FormatTournamentName(eplRule, "Fallback", "Copenhagen", "Denmark", 2026, true, 23),
                "EPL Season 23");

            var majorRule = new TournamentNamingRule
            {
                template = 9,
                pattern = "{city} Major {year} ({roman})",
                onlineCityLabel = ""
            };
            AssertEqual(
                "Copenhagen Major 2026 (IV)",
                TournamentNameFormatter.FormatTournamentName(majorRule, "Major", "Copenhagen", "Denmark", 2026, true, 4),
                "Major with city and roman numeral");

            AssertEqual(
                "Major 2026 (V)",
                TournamentNameFormatter.FormatTournamentName(majorRule, "Major", "", "", 2026, false, 5),
                "Empty city collapses double spaces");
        }

        private static void TestTournamentNamingSeasonsAndPool()
        {
            var rule = new TournamentNamingRule
            {
                template = 6,
                pattern = "IEM {city} {year}",
                springPattern = "{name} {season} {year}",
                fallPattern = "{name} {country} {year}",
                springLabel = "Spring",
                fallLabel = "Fall",
                editionStart = 1,
                namePool = new List<string> { "Alpha Cup", "Beta Masters" }
            };

            AssertEqual(
                "Alpha Cup Spring 2026",
                TournamentNameFormatter.FormatTournamentName(rule, "Base", "Katowice", "Poland", 2026, true, 1),
                "spring pattern + pool[0]");
            AssertEqual(
                "Beta Masters Poland 2026",
                TournamentNameFormatter.FormatTournamentName(rule, "Base", "Katowice", "Poland", 2026, false, 2),
                "fall pattern + pool[1]");
            AssertEqual(
                "Alpha Cup Spring 2027",
                TournamentNameFormatter.FormatTournamentName(rule, "Base", "Katowice", "Poland", 2027, true, 3),
                "pool wraps cleanly");
        }

        private static void TestCityDedupAndStageKeys()
        {
            Assert(!TournamentNameFormatter.ShouldAppendCity("Copenhagen Major 2026", "Copenhagen"), "skip duplicate city");
            Assert(!TournamentNameFormatter.ShouldAppendCity("IEM katowice 2026", "Katowice"), "case-insensitive duplicate");
            Assert(TournamentNameFormatter.ShouldAppendCity("ESL Pro League Season 23", "Copenhagen"), "append distinct city");
            Assert(!TournamentNameFormatter.ShouldAppendCity("Online Cup", ""), "skip empty city");

            Assert(TournamentNameFormatter.IsKnownStageLocalizationKey("GROUPS__CONTEXT_TOURNAMENT_STAGE_NAME"), "known suffix key");
            Assert(TournamentNameFormatter.IsKnownStageLocalizationKey("Playoffs"), "known plain key");
            Assert(!TournamentNameFormatter.IsKnownStageLocalizationKey("Closed Qualifier"), "free-text stage name");
            Assert(!TournamentNameFormatter.IsKnownStageLocalizationKey("Stage 3"), "free-text Stage 3");
        }

        private static void TestSmartRoundNames()
        {
            AssertEqual("ROUND OF 12", TournamentNameFormatter.GetSmartSingleBracketRoundName(1, 4, 12), "12-team R1");
            AssertEqual("ROUND OF 24", TournamentNameFormatter.GetSmartSingleBracketRoundName(1, 5, 24), "24-team R1");
            AssertEqual(null, TournamentNameFormatter.GetSmartSingleBracketRoundName(2, 4, 12), "12-team R2 keeps QF");
            AssertEqual(null, TournamentNameFormatter.GetSmartSingleBracketRoundName(1, 3, 6), "6-team R1 keeps QF");
            AssertEqual(null, TournamentNameFormatter.GetSmartSingleBracketRoundName(1, 3, 8), "8-team power-of-2");
            AssertEqual(null, TournamentNameFormatter.GetSmartSingleBracketRoundName(1, 4, 16), "16-team power-of-2");
        }

        private static void TestLocationPinsAndSchedule()
        {
            var rule = new TournamentLocationRule
            {
                template = 6,
                annualSchedule = TournamentHarnessLogic.ScheduleSpringOnly,
                springLocation = new SeasonLocationPin { nationId = 78, cityIndex = 0, customCityName = "Katowice" },
                fallLocation = new SeasonLocationPin { nationId = 36, cityIndex = 0, customCityName = "Cologne" }
            };

            AssertEqual("Katowice", TournamentHarnessLogic.ResolveSeasonPin(rule, true)?.customCityName, "spring pin");
            AssertEqual("Cologne", TournamentHarnessLogic.ResolveSeasonPin(rule, false)?.customCityName, "fall pin");
            Assert(TournamentHarnessLogic.ShouldKeepSeasonInstance(rule, true), "keep spring");
            Assert(!TournamentHarnessLogic.ShouldKeepSeasonInstance(rule, false), "drop fall when springOnly");

            AssertEqual("fallOnly", TournamentHarnessLogic.CycleAnnualSchedule("springOnly"), "cycle spring->fall");
            AssertEqual("both", TournamentHarnessLogic.CycleAnnualSchedule("fallOnly"), "cycle fall->both");
            AssertEqual("springOnly", TournamentHarnessLogic.CycleAnnualSchedule("both"), "cycle both->spring");
        }

        private static void TestHarnessParsers()
        {
            var rounds = TournamentHarnessLogic.ParseCustomRoundNames("1=Round of 12, 2 = Quarter Finals; 3=Semis");
            AssertEqual(3, rounds.Count, "3 custom round labels");
            AssertEqual("Round of 12", rounds[1], "round 1");
            AssertEqual("Quarter Finals", rounds[2], "round 2");
            AssertEqual("1=Round of 12, 2=Quarter Finals, 3=Semis", TournamentHarnessLogic.FormatCustomRoundNames(rounds), "round-trip format");

            var nums = TournamentHarnessLogic.ParseIntCsv("4, 2, 3, 2");
            Assert(nums.SequenceEqual(new[] { 2, 3, 4 }), "deduped sorted int csv");
            AssertEqual("2, 3, 4", TournamentHarnessLogic.FormatIntCsv(nums), "format int csv");
        }

        private static void TestTournamentValidator()
        {
            var stages = new List<StageValidationInput>
            {
                new StageValidationInput { Stage = 1, Name = "Groups", FormatType = 1, Participants = 24, Groups = 4, DaysOfWeekCount = 5, NextStagePrizeCount = 12 },
                new StageValidationInput { Stage = 2, Name = "Playoffs", FormatType = 0, Participants = 12, Groups = 1, DaysOfWeekCount = 4, NextStagePrizeCount = 0 }
            };
            var okIssues = TournamentHarnessLogic.ValidateTournamentSetup("ESL Pro League", stages);
            Assert(!okIssues.Any(i => i.Severity == "ERROR"), "valid EPL has 0 errors");
            Assert(okIssues.Any(i => i.Message.Contains("exact fill")), "reports exact fill 12=12");

            var badStages = new List<StageValidationInput>
            {
                new StageValidationInput { Stage = 1, Name = "Groups", FormatType = 3, Participants = 16, Groups = 4, DaysOfWeekCount = 0, NextStagePrizeCount = 12 },
                new StageValidationInput { Stage = 2, Name = "Playoffs", FormatType = 0, Participants = 8, Groups = 1, DaysOfWeekCount = 3, NextStagePrizeCount = 0 }
            };
            var badIssues = TournamentHarnessLogic.ValidateTournamentSetup("Broken Cup", badStages);
            Assert(badIssues.Any(i => i.Severity == "ERROR" && i.Message.Contains("daysOfWeekPlayed")), "catches empty days");
            Assert(badIssues.Any(i => i.Severity == "ERROR" && i.Message.Contains("exceeds Stage 2 capacity")), "catches over-advancement");
        }

        private static void TestRegionMismatchValidator()
        {
            var mismatchStages = new List<StageValidationInput>
            {
                new StageValidationInput { Stage = 1, Name = "Groups", FormatType = 3, Participants = 8, Groups = 2, DaysOfWeekCount = 3, NextStagePrizeCount = 6, Region = 3 },
                new StageValidationInput { Stage = 2, Name = "Playoffs", FormatType = 0, Participants = 6, Groups = 1, DaysOfWeekCount = 3, NextStagePrizeCount = 0, Region = 0 }
            };
            var issues = TournamentHarnessLogic.ValidateTournamentSetup("Blast World Finals", mismatchStages);
            Assert(issues.Any(i => i.Severity == "ERROR" && i.Message.Contains("region mismatch")), "catches Worldwide->Europe region mismatch");

            mismatchStages[1].Region = 3;
            var fixedIssues = TournamentHarnessLogic.ValidateTournamentSetup("Blast World Finals", mismatchStages);
            Assert(!fixedIssues.Any(i => i.Severity == "ERROR"), "Worldwide->Worldwide passes cleanly");
        }

        private static void TestRating21Calibration()
        {
            AssertEqual(0f, RatingAndAwardsLogic.ComputeRating21(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0), "0 rounds = 0");

            // Average player over 24 rounds: ~16K 16D, 4A, 74 ADR
            float avg = RatingAndAwardsLogic.ComputeRating21(24, 16, 16, 4, 1, 1776, 10, 3, 0, 0, 0, 2, 2);
            Assert(avg >= 0.95f && avg <= 1.08f, $"average player ~1.00-1.03 (got {avg})");

            // Elite Katowice-style line: 120r, 112K 66D, 43A, 105.9 ADR — must not inflate past 1.55+
            float elite = RatingAndAwardsLogic.ComputeRating21(120, 112, 66, 43, 0, 12708, 56, 20, 4, 1, 0, 18, 6);
            Assert(elite >= 1.38f && elite <= 1.52f, $"elite Katowice run calibrated ~1.38-1.52 (got {elite})");

            // Superstar carry over 24 rounds: 28K 12D, 5A, 110 ADR, multi-kills & opening kills
            float carry = RatingAndAwardsLogic.ComputeRating21(24, 28, 12, 5, 1, 2640, 12, 5, 2, 0, 0, 5, 1);
            Assert(carry >= 1.40f, $"superstar carry >= 1.40 (got {carry})");

            // Struggling player over 24 rounds: 9K 20D, 2A, 48 ADR
            float bad = RatingAndAwardsLogic.ComputeRating21(24, 9, 20, 2, 0, 1152, 7, 1, 0, 0, 0, 1, 4);
            Assert(bad >= 0.40f && bad <= 0.72f, $"struggling player ~0.55-0.65 (got {bad})");
        }

        private static void TestRating21SupportAndAdr()
        {
            // Same kills/deaths, but Player A has strong assists, flash assists, ADR, and positive openings
            float support = RatingAndAwardsLogic.ComputeRating21(24, 15, 15, 8, 4, 2088, 11, 2, 0, 0, 0, 3, 1);
            float empty = RatingAndAwardsLogic.ComputeRating21(24, 15, 15, 0, 0, 1320, 11, 2, 0, 0, 0, 1, 4);
            Assert(support > empty + 0.15f, $"support ({support}) clearly outrates empty fragger ({empty})");
        }

        private static void TestMvpPlayoffAndRunnerUp()
        {
            // Playoff carry vs group-stage farmer (same overall rating)
            var playoffCarry = new TournamentMvpCandidate { PlayerId = 1, TeamId = 10, TeamPlacement = 1, OverallRating = 1.22f, PlayoffRating = 1.32f, GrandFinalRating = 1.35f, TotalMaps = 10, PlayoffMaps = 5, GrandFinalMaps = 3, Adr = 85f };
            var groupFarmer = new TournamentMvpCandidate { PlayerId = 2, TeamId = 10, TeamPlacement = 1, OverallRating = 1.22f, PlayoffRating = 1.08f, GrandFinalRating = 1.02f, TotalMaps = 10, PlayoffMaps = 5, GrandFinalMaps = 3, Adr = 80f };
            var awards1 = RatingAndAwardsLogic.SelectTournamentAwards(new List<TournamentMvpCandidate> { groupFarmer, playoffCarry }, 1, 1);
            AssertEqual(1, awards1[0], "playoff carry beats group-stage farmer on same team");

            // Equal stats: Champion beats Runner-up
            var champEqual = new TournamentMvpCandidate { PlayerId = 3, TeamId = 10, TeamPlacement = 1, OverallRating = 1.20f, PlayoffRating = 1.20f, TotalMaps = 10, PlayoffMaps = 5, Adr = 80f };
            var runnerEqual = new TournamentMvpCandidate { PlayerId = 4, TeamId = 20, TeamPlacement = 2, OverallRating = 1.20f, PlayoffRating = 1.20f, TotalMaps = 10, PlayoffMaps = 5, Adr = 80f };
            var awards2 = RatingAndAwardsLogic.SelectTournamentAwards(new List<TournamentMvpCandidate> { runnerEqual, champEqual }, 1, 1);
            AssertEqual(3, awards2[0], "champion star beats equal runner-up");

            // Historic 1.40 runner-up carry beats 1.12 winner
            var winnerRole = new TournamentMvpCandidate { PlayerId = 5, TeamId = 10, TeamPlacement = 1, OverallRating = 1.12f, PlayoffRating = 1.12f, GrandFinalRating = 1.10f, TotalMaps = 10, PlayoffMaps = 5, GrandFinalMaps = 3, Adr = 74f };
            var monsterRunnerUp = new TournamentMvpCandidate { PlayerId = 6, TeamId = 20, TeamPlacement = 2, OverallRating = 1.40f, PlayoffRating = 1.42f, GrandFinalRating = 1.38f, TotalMaps = 10, PlayoffMaps = 5, GrandFinalMaps = 3, Adr = 96f };
            var awards3 = RatingAndAwardsLogic.SelectTournamentAwards(new List<TournamentMvpCandidate> { winnerRole, monsterRunnerUp }, 1, 1);
            AssertEqual(6, awards3[0], "historic 1.40 runner-up carry beats 1.12 winner");
        }

        private static void TestMvpExcludesOneMapSub()
        {
            var oneMapSub = new TournamentMvpCandidate { PlayerId = 99, TeamId = 10, TeamPlacement = 1, OverallRating = 1.85f, PlayoffRating = 1.85f, TotalMaps = 1, PlayoffMaps = 1, Adr = 120f };
            var regular = new TournamentMvpCandidate { PlayerId = 10, TeamId = 10, TeamPlacement = 1, OverallRating = 1.22f, PlayoffRating = 1.24f, TotalMaps = 12, PlayoffMaps = 6, Adr = 84f };
            var awards = RatingAndAwardsLogic.SelectTournamentAwards(new List<TournamentMvpCandidate> { oneMapSub, regular }, 1, 1);
            AssertEqual(10, awards[0], "1-map sub cannot steal MVP from regular");
        }

        private static void TestTop20PrestigeWeights()
        {
            float majorW = RatingAndAwardsLogic.GetTierPrestigeWeight(BetterRatingsAndAwards.Core.AwardTiers.Major);
            float minorW = RatingAndAwardsLogic.GetTierPrestigeWeight(BetterRatingsAndAwards.Core.AwardTiers.Minor);
            Assert(Math.Abs(majorW / minorW - 5.0f) < 0.001f, "Major weight is 5x Minor weight");

            var baseC = new Top20Candidate { Top10Rating = 1.18f, Top10Matches = 25, Top30Rating = 1.20f, Top30Matches = 40, BigEventRating = 1.19f, BigEventMatches = 35, AllRating = 1.20f, AllMatches = 50 };
            float scoreNoAward = RatingAndAwardsLogic.ComputeTop20Score(baseC);

            var majorMvp = new Top20Candidate { Top10Rating = 1.18f, Top10Matches = 25, Top30Rating = 1.20f, Top30Matches = 40, BigEventRating = 1.19f, BigEventMatches = 35, AllRating = 1.20f, AllMatches = 50, WeightedMvpPoints = majorW, MvpCount = 1 };
            var minorMvp = new Top20Candidate { Top10Rating = 1.18f, Top10Matches = 25, Top30Rating = 1.20f, Top30Matches = 40, BigEventRating = 1.19f, BigEventMatches = 35, AllRating = 1.20f, AllMatches = 50, WeightedMvpPoints = minorW, MvpCount = 1 };
            var majorEvp = new Top20Candidate { Top10Rating = 1.18f, Top10Matches = 25, Top30Rating = 1.20f, Top30Matches = 40, BigEventRating = 1.19f, BigEventMatches = 35, AllRating = 1.20f, AllMatches = 50, WeightedEvpPoints = majorW, EvpCount = 1 };

            float deltaMajorMvp = RatingAndAwardsLogic.ComputeTop20Score(majorMvp) - scoreNoAward;
            float deltaMinorMvp = RatingAndAwardsLogic.ComputeTop20Score(minorMvp) - scoreNoAward;
            float deltaMajorEvp = RatingAndAwardsLogic.ComputeTop20Score(majorEvp) - scoreNoAward;

            Assert(Math.Abs(deltaMajorMvp / deltaMinorMvp - 5.0f) < 0.01f, "Major MVP bonus is 5x Minor MVP bonus");
            Assert(deltaMajorEvp > deltaMinorMvp, "Major EVP outweighs Minor MVP");
        }

        private static void TestTop20TierBalanceAndZeroAward()
        {
            // Elite Top-10 player with 0 awards is still eligible and beats Tier-3 stat-padder
            var zeroAwardStar = new Top20Candidate
            {
                PlayerId = 1,
                Top10Rating = 1.21f, Top10Matches = 30,
                Top30Rating = 1.23f, Top30Matches = 45,
                BigEventRating = 1.22f, BigEventMatches = 40,
                AllRating = 1.23f, AllMatches = 50
            };
            var tier3Farmer = new Top20Candidate
            {
                PlayerId = 2,
                Top10Rating = 0f, Top10Matches = 0,
                Top30Rating = 1.28f, Top30Matches = 15,
                BigEventRating = 0f, BigEventMatches = 0,
                AllRating = 1.32f, AllMatches = 50
            };

            float starScore = RatingAndAwardsLogic.ComputeTop20Score(zeroAwardStar);
            float farmerScore = RatingAndAwardsLogic.ComputeTop20Score(tier3Farmer);
            Assert(starScore > 1.0f, $"0-award Top-10 star is eligible (got {starScore})");
            Assert(starScore > farmerScore, $"Top-10 star ({starScore}) beats Tier-3 farmer ({farmerScore})");
        }

        private static void TestDynamicBudgetCalendarAndFieldScaling()
        {
            var lean24 = RatingAndAwardsLogic.ComputeDynamicAwardBudget(BetterRatingsAndAwards.Core.AwardTiers.BigEvent, 17, 24, 5, 10, annualBigEvents: 13);
            var packed24 = RatingAndAwardsLogic.ComputeDynamicAwardBudget(BetterRatingsAndAwards.Core.AwardTiers.BigEvent, 17, 24, 5, 10, annualBigEvents: 22);
            Assert(lean24.MaxEvpCount >= 11, $"24-team BigEvent on 13-event ModTestDB calendar reaches EPL S16 scale (got {lean24.MaxEvpCount})");
            Assert(lean24.MaxEvpCount > packed24.MaxEvpCount, $"lean calendar max EVPs ({lean24.MaxEvpCount}) > packed ({packed24.MaxEvpCount})");
            Assert(lean24.EvpScoreFloor < packed24.EvpScoreFloor, $"lean calendar floor ({lean24.EvpScoreFloor}) < packed ({packed24.EvpScoreFloor})");

            var worldFinals8 = RatingAndAwardsLogic.ComputeDynamicAwardBudget(BetterRatingsAndAwards.Core.AwardTiers.SuperElite, 17, 8, 8, 8, annualBigEvents: 13);
            Assert(worldFinals8.MaxEvpCount <= 5, $"8-team SuperElite stays capped <= 5 EVPs (got {worldFinals8.MaxEvpCount})");

            var leanMedium = RatingAndAwardsLogic.ComputeDynamicAwardBudget(BetterRatingsAndAwards.Core.AwardTiers.Medium, 12, 16, 1, 3, annualBigEvents: 10);
            AssertEqual(1, leanMedium.MvpCount, "medium event on lean 10-event calendar gets an MVP");

            var stacked16 = RatingAndAwardsLogic.ComputeDynamicAwardBudget(BetterRatingsAndAwards.Core.AwardTiers.BigEvent, 14, 16, 7, 13, annualBigEvents: 14);
            Assert(stacked16.MaxEvpCount >= 9, $"stacked 16-team rep-14 event upgrades to SuperElite EVP cap (got {stacked16.MaxEvpCount})");

            var weak = RatingAndAwardsLogic.ComputeDynamicAwardBudget(BetterRatingsAndAwards.Core.AwardTiers.Medium, 11, 16, 0, 1, annualBigEvents: 14);
            Assert(weak.MaxEvpCount <= 3, $"weak Tier-3 field caps EVPs <= 3 (got {weak.MaxEvpCount})");

            var overridden = RatingAndAwardsLogic.ComputeDynamicAwardBudget(BetterRatingsAndAwards.Core.AwardTiers.Major, 20, 32, 10, 20, annualBigEvents: 13, mvpOverride: 1, evpOverride: 20);
            Assert(overridden.MaxEvpCount <= 13, $"UI cap strictly clamps EVP count <= 13 (got {overridden.MaxEvpCount})");
        }

        private static void TestDynamicSelectionMeritBasedCount()
        {
            var budget = RatingAndAwardsLogic.ComputeDynamicAwardBudget(BetterRatingsAndAwards.Core.AwardTiers.BigEvent, 16, 16, 5, 10, annualBigEvents: 12);

            // Stacked tournament: 1 MVP + 6 stars posting 1.16-1.35 -> awards 1 MVP + 6 EVPs
            var stackedCandidates = new List<TournamentMvpCandidate>
            {
                new TournamentMvpCandidate { PlayerId = 1, TeamId = 1, TeamPlacement = 1, OverallRating = 1.35f, PlayoffRating = 1.38f, GrandFinalRating = 1.40f, TotalMaps = 10, PlayoffMaps = 5, GrandFinalMaps = 3, Adr = 90f },
                new TournamentMvpCandidate { PlayerId = 2, TeamId = 1, TeamPlacement = 1, OverallRating = 1.24f, PlayoffRating = 1.26f, GrandFinalRating = 1.25f, TotalMaps = 10, PlayoffMaps = 5, GrandFinalMaps = 3, Adr = 84f },
                new TournamentMvpCandidate { PlayerId = 3, TeamId = 2, TeamPlacement = 2, OverallRating = 1.26f, PlayoffRating = 1.25f, GrandFinalRating = 1.22f, TotalMaps = 10, PlayoffMaps = 5, GrandFinalMaps = 3, Adr = 86f },
                new TournamentMvpCandidate { PlayerId = 4, TeamId = 3, TeamPlacement = 3, OverallRating = 1.22f, PlayoffRating = 1.21f, TotalMaps = 8, PlayoffMaps = 3, Adr = 83f },
                new TournamentMvpCandidate { PlayerId = 5, TeamId = 4, TeamPlacement = 4, OverallRating = 1.20f, PlayoffRating = 1.19f, TotalMaps = 8, PlayoffMaps = 3, Adr = 82f },
                new TournamentMvpCandidate { PlayerId = 6, TeamId = 5, TeamPlacement = 5, OverallRating = 1.23f, PlayoffRating = 1.22f, TotalMaps = 6, PlayoffMaps = 2, Adr = 84f },
                new TournamentMvpCandidate { PlayerId = 7, TeamId = 6, TeamPlacement = 6, OverallRating = 1.21f, PlayoffRating = 1.20f, TotalMaps = 6, PlayoffMaps = 2, Adr = 82f }
            };
            var stackedAwards = RatingAndAwardsLogic.SelectDynamicTournamentAwards(stackedCandidates, budget, out int sMvp, out int sEvp);
            AssertEqual(1, sMvp, "stacked awards 1 MVP");
            AssertEqual(6, sEvp, "stacked awards 6 merit EVPs");
            AssertEqual(7, stackedAwards.Count, "stacked total = 7");

            // One-sided tournament: 1 superstar (1.45), 2 teammates (1.18), everyone else 1.01-1.05
            var tightBudget = RatingAndAwardsLogic.ComputeDynamicAwardBudget(BetterRatingsAndAwards.Core.AwardTiers.BigEvent, 15, 16, 4, 8, annualBigEvents: 14);
            var oneSided = new List<TournamentMvpCandidate>
            {
                new TournamentMvpCandidate { PlayerId = 1, TeamId = 1, TeamPlacement = 1, OverallRating = 1.45f, PlayoffRating = 1.48f, GrandFinalRating = 1.50f, TotalMaps = 10, PlayoffMaps = 5, GrandFinalMaps = 3, Adr = 96f },
                new TournamentMvpCandidate { PlayerId = 2, TeamId = 1, TeamPlacement = 1, OverallRating = 1.18f, PlayoffRating = 1.20f, GrandFinalRating = 1.18f, TotalMaps = 10, PlayoffMaps = 5, GrandFinalMaps = 3, Adr = 81f },
                new TournamentMvpCandidate { PlayerId = 3, TeamId = 1, TeamPlacement = 1, OverallRating = 1.17f, PlayoffRating = 1.19f, GrandFinalRating = 1.17f, TotalMaps = 10, PlayoffMaps = 5, GrandFinalMaps = 3, Adr = 80f },
                new TournamentMvpCandidate { PlayerId = 4, TeamId = 2, TeamPlacement = 2, OverallRating = 1.05f, PlayoffRating = 1.04f, TotalMaps = 10, PlayoffMaps = 5, Adr = 73f },
                new TournamentMvpCandidate { PlayerId = 5, TeamId = 3, TeamPlacement = 3, OverallRating = 1.03f, PlayoffRating = 1.02f, TotalMaps = 8, PlayoffMaps = 3, Adr = 72f },
                new TournamentMvpCandidate { PlayerId = 6, TeamId = 4, TeamPlacement = 4, OverallRating = 1.01f, PlayoffRating = 1.01f, TotalMaps = 8, PlayoffMaps = 3, Adr = 71f }
            };
            RatingAndAwardsLogic.SelectDynamicTournamentAwards(oneSided, tightBudget, out int oMvp, out int oEvp);
            AssertEqual(1, oMvp, "one-sided awards 1 MVP");
            AssertEqual(2, oEvp, "one-sided stops at 2 EVPs instead of sympathy EVPs");

            // Sub-1.10 passengers on champion/playoff teams must NOT earn EVPs even with high playoff spikes
            var katoBudget = RatingAndAwardsLogic.ComputeDynamicAwardBudget(BetterRatingsAndAwards.Core.AwardTiers.SuperElite, 18, 24, 8, 16, annualBigEvents: 13);
            var katoCandidates = new List<TournamentMvpCandidate>
            {
                new TournamentMvpCandidate { PlayerId = 1, TeamId = 1, TeamPlacement = 1, OverallRating = 1.44f, PlayoffRating = 1.46f, GrandFinalRating = 1.48f, TotalMaps = 12, PlayoffMaps = 6, GrandFinalMaps = 3, Adr = 98f },
                new TournamentMvpCandidate { PlayerId = 2, TeamId = 1, TeamPlacement = 1, OverallRating = 1.37f, PlayoffRating = 1.36f, GrandFinalRating = 1.34f, TotalMaps = 12, PlayoffMaps = 6, GrandFinalMaps = 3, Adr = 90f },
                new TournamentMvpCandidate { PlayerId = 3, TeamId = 2, TeamPlacement = 2, OverallRating = 1.33f, PlayoffRating = 1.35f, GrandFinalRating = 1.30f, TotalMaps = 12, PlayoffMaps = 6, GrandFinalMaps = 3, Adr = 92f },
                new TournamentMvpCandidate { PlayerId = 4, TeamId = 3, TeamPlacement = 3, OverallRating = 1.27f, PlayoffRating = 1.29f, TotalMaps = 10, PlayoffMaps = 4, Adr = 97f },
                new TournamentMvpCandidate { PlayerId = 5, TeamId = 3, TeamPlacement = 3, OverallRating = 1.30f, PlayoffRating = 1.26f, TotalMaps = 10, PlayoffMaps = 4, Adr = 88f },
                new TournamentMvpCandidate { PlayerId = 6, TeamId = 1, TeamPlacement = 1, OverallRating = 1.07f, PlayoffRating = 1.15f, GrandFinalRating = 1.14f, TotalMaps = 12, PlayoffMaps = 6, GrandFinalMaps = 3, Adr = 71f },
                new TournamentMvpCandidate { PlayerId = 7, TeamId = 4, TeamPlacement = 4, OverallRating = 1.04f, PlayoffRating = 1.16f, TotalMaps = 10, PlayoffMaps = 4, Adr = 71f },
                new TournamentMvpCandidate { PlayerId = 8, TeamId = 2, TeamPlacement = 2, OverallRating = 1.16f, PlayoffRating = 1.18f, GrandFinalRating = 0.88f, TotalMaps = 12, PlayoffMaps = 6, GrandFinalMaps = 5, Adr = 80f }
            };
            var katoAwarded = RatingAndAwardsLogic.SelectDynamicTournamentAwards(katoCandidates, katoBudget, out _, out _);
            Assert(!katoAwarded.Contains(6), "1.07 champion passenger does NOT earn EVP");
            Assert(!katoAwarded.Contains(7), "1.04 playoff passenger with 1.16 spike does NOT earn EVP");
            Assert(katoAwarded.Contains(8), "finalist with 1.16 ov / 1.18 po earns EVP despite tough Grand Final loss");
        }

        private static void TestDynamicSelectionGroupStageBreakout()
        {
            var budget = RatingAndAwardsLogic.ComputeDynamicAwardBudget(BetterRatingsAndAwards.Core.AwardTiers.BigEvent, 16, 16, 4, 9, annualBigEvents: 14);
            var candidates = new List<TournamentMvpCandidate>
            {
                new TournamentMvpCandidate { PlayerId = 1, TeamId = 1, TeamPlacement = 1, OverallRating = 1.28f, PlayoffRating = 1.30f, TotalMaps = 10, PlayoffMaps = 5, Adr = 88f },
                new TournamentMvpCandidate { PlayerId = 2, TeamId = 1, TeamPlacement = 1, OverallRating = 1.18f, PlayoffRating = 1.19f, TotalMaps = 10, PlayoffMaps = 5, Adr = 82f },
                new TournamentMvpCandidate { PlayerId = 10, TeamId = 10, TeamPlacement = 10, OverallRating = 1.32f, TotalMaps = 5, Adr = 92f },
                new TournamentMvpCandidate { PlayerId = 11, TeamId = 11, TeamPlacement = 10, OverallRating = 1.12f, TotalMaps = 5, Adr = 78f },
                new TournamentMvpCandidate { PlayerId = 12, TeamId = 12, TeamPlacement = 20, OverallRating = 1.32f, TotalMaps = 4, Adr = 95f }
            };
            var awarded = RatingAndAwardsLogic.SelectDynamicTournamentAwards(candidates, budget, out _, out _);
            Assert(awarded.Contains(10), "1.32 5-map group-stage carry earns breakout EVP at Big Event");
            Assert(!awarded.Contains(11), "1.12 group-stage exit does NOT earn EVP");
            Assert(!awarded.Contains(12), "20th-place Play-In exit does NOT earn group-stage breakout EVP");
        }

        private static void TestDynamicSelectionNuclearMvpDoesNotStarveEvps()
        {
            var budget = RatingAndAwardsLogic.ComputeDynamicAwardBudget(
                BetterRatingsAndAwards.Core.AwardTiers.Major, 20, 32, 8, 16, annualBigEvents: 13);
            var candidates = new List<TournamentMvpCandidate>
            {
                // Spinx: historic 1.62 Major MVP
                new TournamentMvpCandidate { PlayerId = 1, TeamId = 1, TeamPlacement = 1, OverallRating = 1.62f, PlayoffRating = 1.53f, GrandFinalRating = 1.58f, TotalMaps = 13, PlayoffMaps = 6, GrandFinalMaps = 3, Adr = 107f },
                // ZywOo: 1.49 ov, 3-map QF exit
                new TournamentMvpCandidate { PlayerId = 2, TeamId = 5, TeamPlacement = 5, OverallRating = 1.49f, PlayoffRating = 1.14f, TotalMaps = 14, PlayoffMaps = 3, Adr = 92f },
                // ropz: 1.38 ov, 3-map QF exit
                new TournamentMvpCandidate { PlayerId = 3, TeamId = 5, TeamPlacement = 5, OverallRating = 1.38f, PlayoffRating = 1.07f, TotalMaps = 14, PlayoffMaps = 3, Adr = 89f },
                // sh1ro: 1.28 ov, 4-map SF exit
                new TournamentMvpCandidate { PlayerId = 4, TeamId = 3, TeamPlacement = 3, OverallRating = 1.28f, PlayoffRating = 1.06f, TotalMaps = 14, PlayoffMaps = 4, Adr = 78f },
                // b1t: 1.27 ov, #2 finalist
                new TournamentMvpCandidate { PlayerId = 5, TeamId = 2, TeamPlacement = 2, OverallRating = 1.27f, PlayoffRating = 1.14f, GrandFinalRating = 1.08f, TotalMaps = 13, PlayoffMaps = 6, GrandFinalMaps = 3, Adr = 88f },
                // EliGE: 1.20 ov, 5-map SF exit with strong playoffs
                new TournamentMvpCandidate { PlayerId = 6, TeamId = 4, TeamPlacement = 4, OverallRating = 1.20f, PlayoffRating = 1.37f, TotalMaps = 14, PlayoffMaps = 5, Adr = 86f }
            };
            var awarded = RatingAndAwardsLogic.SelectDynamicTournamentAwards(candidates, budget, out int mvpCount, out int evpCount);
            AssertEqual(1, mvpCount, "awards 1 MVP");
            AssertEqual(1, awarded[0], "Spinx wins MVP");
            Assert(evpCount >= 5, $"all 5 legitimate Major EVP stars qualify despite 1.62 MVP (got {evpCount})");
            foreach (int id in new[] { 2, 3, 4, 5, 6 })
            {
                Assert(awarded.Contains(id), $"candidate {id} earns Major EVP");
            }
            Assert(awarded.IndexOf(2) < awarded.IndexOf(6), "ZywOo (1.49 ov, 1 QF loss) ranks above EliGE (1.20 ov)");
        }

        private static IgsConfig MakeStandardIgsConfig() => new IgsConfig
        {
            enabled = true,
            winsRequired = 4,
            windowSize = 10,
            minChampionshipWins = 1,
            grandSlamPrize = 1000000,
            spoilerBonus = 100000
        };

        private static void TestIgsCompleteWithChampionship()
        {
            var state = new IgsSaveState();
            var cfg = MakeStandardIgsConfig();

            IgsLogic.RecordEligibleTournamentResult(state, cfg, 1, 54, "EPL S23", 2026, 3, false, 10, "Vitality", 20, "FaZe");
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 2, 56, "IEM Dallas", 2026, 5, false, 10, "Vitality", 20, "FaZe");
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 3, 54, "EPL S24", 2026, 9, false, 10, "Vitality", 30, "G2");
            var finalOut = IgsLogic.RecordEligibleTournamentResult(state, cfg, 4, 6, "IEM Cologne", 2026, 8, true, 10, "Vitality", 30, "G2");

            Assert(finalOut.GrandSlamWon, "Grand Slam won on 4th win with Championship");
            AssertEqual(1, finalOut.CompletedSeasonNumber, "Season 1 completed");
            AssertEqual(1000000, finalOut.GrandSlamPrize, "$1M prize");
            AssertEqual(2, state.currentSeason, "advanced to Season 2");
            AssertEqual(0, state.currentWindowEvents.Count, "active window cleared");
            AssertEqual(1, state.completedSeasons.Count, "1 completed season logged");
        }

        private static void TestIgsRequiresChampionship()
        {
            var state = new IgsSaveState();
            var cfg = MakeStandardIgsConfig();

            IgsLogic.RecordEligibleTournamentResult(state, cfg, 1, 54, "EPL 1", 2026, 2, false, 10, "Vitality", 20, "FaZe");
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 2, 54, "EPL 2", 2026, 4, false, 10, "Vitality", 20, "FaZe");
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 3, 54, "EPL 3", 2026, 6, false, 10, "Vitality", 20, "FaZe");
            var fourthNonChamp = IgsLogic.RecordEligibleTournamentResult(state, cfg, 4, 54, "EPL 4", 2026, 8, false, 10, "Vitality", 20, "FaZe");

            Assert(!fourthNonChamp.GrandSlamWon, "4 non-championship wins do NOT clinch IGS");
            var standings = IgsLogic.GetActiveStandings(state, cfg);
            Assert(standings[0].NeedsChampionship, "standing flags NeedsChampionship=true");

            var fifthChamp = IgsLogic.RecordEligibleTournamentResult(state, cfg, 5, 9, "Major", 2026, 11, true, 10, "Vitality", 20, "FaZe");
            Assert(fifthChamp.GrandSlamWon, "5th win being Championship clinches IGS");
        }

        private static void TestIgsRollingWindowExpiration()
        {
            var state = new IgsSaveState();
            var cfg = MakeStandardIgsConfig();

            // Team 10 wins Event #1 (Championship)
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 1, 6, "IEM Katowice", 2026, 2, true, 10, "Vitality", 20, "FaZe");
            // Other teams win Events #2..#10 (9 events)
            for (int i = 2; i <= 10; i++)
            {
                IgsLogic.RecordEligibleTournamentResult(state, cfg, i, 54, $"Event {i}", 2026, i % 12 + 1, false, 20 + i, $"Other {i}", 99, "Nobody");
            }
            // Event #11: Team 10 wins again — Event #1 has expired outside the 10-event window!
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 11, 54, "Event 11", 2027, 2, false, 10, "Vitality", 20, "FaZe");

            var vit = IgsLogic.GetActiveStandings(state, cfg).Single(s => s.TeamId == 10);
            AssertEqual(1, vit.ActiveWins, "win #1 expired after 10 events so only win #11 counts");
            AssertEqual(0, vit.ChampionshipWins, "expired Championship win no longer counts");
        }

        private static void TestIgsSpoilerBonus()
        {
            var state = new IgsSaveState();
            var cfg = MakeStandardIgsConfig();

            // Team 10 gets to Match Point (3/4 with a Championship win)
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 1, 6, "IEM Katowice", 2026, 2, true, 10, "Vitality", 20, "FaZe");
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 2, 54, "EPL S23", 2026, 3, false, 10, "Vitality", 20, "FaZe");
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 3, 56, "IEM Dallas", 2026, 5, false, 10, "Vitality", 20, "FaZe");

            var pre = IgsLogic.GetActiveStandings(state, cfg).Single(s => s.TeamId == 10);
            Assert(pre.IsOnMatchPoint, "Team 10 is on Match Point");

            // Team 20 beats Team 10 in the Grand Final -> Giant-Killer Spoiler Bonus!
            var spoilerOut = IgsLogic.RecordEligibleTournamentResult(state, cfg, 4, 54, "EPL S24", 2026, 9, false, 20, "FaZe", 10, "Vitality");
            Assert(!spoilerOut.GrandSlamWon, "Grand Slam not won");
            Assert(spoilerOut.SpoilerBonusTriggered, "spoiler bonus triggered");
            AssertEqual(20, spoilerOut.SpoilerTeamId, "FaZe gets spoiler");
            AssertEqual(10, spoilerOut.StoppedTeamId, "Vitality was stopped");
            AssertEqual(100000, spoilerOut.SpoilerBonusPrize, "$100k spoiler bonus");
            AssertEqual(1, state.spoilerBonuses.Count, "spoiler bonus persisted in history");
        }

        private static void TestTransferSkillScorePenalizesBelowIdeal()
        {
            float ideal = 205f;
            float krimzSkill = AiTransferLogic.ComputeSkillScoreFactor(192f - ideal) * 8.5f
                + AiTransferLogic.ComputeAgeAndPotentialAdjustment(192f - ideal, 192f - ideal, 31);
            float makazzeSkill = AiTransferLogic.ComputeSkillScoreFactor(213f - ideal) * 8.5f
                + AiTransferLogic.ComputeAgeAndPotentialAdjustment(213f - ideal, 260f - ideal, 19);

            Assert(krimzSkill < makazzeSkill, $"washed vet ({krimzSkill:F2}) must score strictly lower than young star ({makazzeSkill:F2})");

            float veryLow = AiTransferLogic.ComputeSkillScoreFactor(150f - 220f);
            Assert(veryLow <= 0.001f, $"far below-ideal skill factor should clamp to 0 (got {veryLow:F3})");

            float highSkillVetAdj = AiTransferLogic.ComputeAgeAndPotentialAdjustment(230f - ideal, 230f - ideal, 31);
            AssertEqual(0f, highSkillVetAdj, "high-skill veteran must have zero age penalty");
        }

        private static void TestTransferBargainBonusRequiresAboveIdeal()
        {
            float belowIdeal = AiTransferLogic.ComputeListedBargainFactor(-15f, 0.8f, 0.2f);
            float atIdeal = AiTransferLogic.ComputeListedBargainFactor(0f, 0.8f, 0.2f);
            float aboveIdeal = AiTransferLogic.ComputeListedBargainFactor(15f, 0.8f, 0.2f);

            AssertEqual(0f, belowIdeal, "below-ideal listed player must get 0 bargain bonus");
            AssertEqual(0f, atIdeal, "at-ideal listed player must get 0 bargain bonus");
            Assert(aboveIdeal > 0f, $"above-ideal bargain should be positive (got {aboveIdeal:F3})");
        }

        private static void TestTransferDowngradeGuard()
        {
            // KRIMZ (187 skill, 187 pot, age 31) replacing makazze (205 skill, 260 pot, age 19) -> BLOCKED
            Assert(
                AiTransferLogic.IsDowngradeSigning(187f, 187f, 31, 205f, 260f, 19, starterLeavingOrListed: false),
                "KRIMZ over makazze must be blocked");

            // Star upgrade (230 skill, 235 pot, age 26) replacing makazze -> ALLOWED
            Assert(
                !AiTransferLogic.IsDowngradeSigning(230f, 235f, 26, 205f, 260f, 19, starterLeavingOrListed: false),
                "star upgrade over makazze must be allowed");

            // 18yo prodigy (200 skill, 280 pot, age 18) replacing 31yo declining vet (205 skill, 205 pot, age 31) -> ALLOWED
            Assert(
                !AiTransferLogic.IsDowngradeSigning(200f, 280f, 18, 205f, 205f, 31, starterLeavingOrListed: false),
                "high-potential youth rebuild over declining vet must be allowed");

            // Replacing leaving/listed starter -> ALWAYS ALLOWED
            Assert(
                !AiTransferLogic.IsDowngradeSigning(187f, 187f, 31, 205f, 260f, 19, starterLeavingOrListed: true),
                "replacing a leaving/listed starter must be allowed");
        }

        private static void TestTransferRoleScoreAdjustment()
        {
            float regular = 25f;
            float igl = 20f;
            float sniper = 18f;
            AiTransferLogic.AdjustRoleScores(ref regular, ref igl, ref sniper, 5f);

            AssertEqual(25f, regular, "winning regular score untouched");
            AssertEqual(15f, igl, "igl score reduced by greatOfferBonus only");
            AssertEqual(13f, sniper, "sniper score reduced by greatOfferBonus only (not corrupted by igl)");
        }

        private static void TestMatchBalanceDampensSnowballCliffs()
        {
            // Worst-case cold map (low comfort, cohesion, mood, moderate burnout) should stay playable instead of collapsing to ~5
            int coldSkill = MatchBalanceLogic.ComputeEffectiveSkill(
                baseSkill: 15f, rolePenalty: 0f, roleJitter01: 0.5f,
                mapComfort: 10, teamCohesion: 15f, totalMood: 15f, burnoutNormalized: 0.5f,
                consistency: 10f, isIgl: false, isMentalSkill: false, removeIglNerf: true,
                flatJitterNeg1To1: 0f, consistencyRand01: 0.5f);
            Assert(coldSkill >= 10 && coldSkill <= 13, $"cold skill should be moderately lowered, not collapsed (got {coldSkill})");

            // IGL non-mental skill: nerf removed vs kept
            int iglNoNerf = MatchBalanceLogic.ComputeEffectiveSkill(
                baseSkill: 16f, rolePenalty: 0f, roleJitter01: 0.5f,
                mapComfort: 60, teamCohesion: 60f, totalMood: 60f, burnoutNormalized: 0f,
                consistency: 12f, isIgl: true, isMentalSkill: false, removeIglNerf: true,
                flatJitterNeg1To1: 0f, consistencyRand01: 0.5f);
            int iglWithNerf = MatchBalanceLogic.ComputeEffectiveSkill(
                baseSkill: 16f, rolePenalty: 0f, roleJitter01: 0.5f,
                mapComfort: 60, teamCohesion: 60f, totalMood: 60f, burnoutNormalized: 0f,
                consistency: 12f, isIgl: true, isMentalSkill: false, removeIglNerf: false,
                flatJitterNeg1To1: 0f, consistencyRand01: 0.5f);
            Assert(iglNoNerf > iglWithNerf, $"removing IGL nerf ({iglNoNerf}) should raise non-mental skill above nerfed ({iglWithNerf})");
        }

        private static void TestMatchBalanceConsistencyCentered()
        {
            // Neutral context with low consistency (1): low roll and high roll should straddle base skill
            int lowRoll = MatchBalanceLogic.ComputeEffectiveSkill(
                baseSkill: 14f, rolePenalty: 0f, roleJitter01: 0.5f,
                mapComfort: 60, teamCohesion: 60f, totalMood: 60f, burnoutNormalized: 0f,
                consistency: 1f, isIgl: false, isMentalSkill: false, removeIglNerf: true,
                flatJitterNeg1To1: 0f, consistencyRand01: 0f);
            int midRoll = MatchBalanceLogic.ComputeEffectiveSkill(
                baseSkill: 14f, rolePenalty: 0f, roleJitter01: 0.5f,
                mapComfort: 60, teamCohesion: 60f, totalMood: 60f, burnoutNormalized: 0f,
                consistency: 1f, isIgl: false, isMentalSkill: false, removeIglNerf: true,
                flatJitterNeg1To1: 0f, consistencyRand01: 0.5f);
            int highRoll = MatchBalanceLogic.ComputeEffectiveSkill(
                baseSkill: 14f, rolePenalty: 0f, roleJitter01: 0.5f,
                mapComfort: 60, teamCohesion: 60f, totalMood: 60f, burnoutNormalized: 0f,
                consistency: 1f, isIgl: false, isMentalSkill: false, removeIglNerf: true,
                flatJitterNeg1To1: 0f, consistencyRand01: 1f);

            Assert(lowRoll >= 11 && lowRoll < midRoll, $"low consistency roll stays sane and below mid ({lowRoll} vs {midRoll})");
            Assert(highRoll > midRoll && highRoll <= 17, $"high consistency roll provides upside above mid ({highRoll} vs {midRoll})");
        }

        private static void TestMatchBalanceHitChanceCompression()
        {
            float minF = MatchBalanceLogic.ComputeHitChanceSkillFactor(0f);
            float midF = MatchBalanceLogic.ComputeHitChanceSkillFactor(10f);
            float maxF = MatchBalanceLogic.ComputeHitChanceSkillFactor(20f);

            Assert(Math.Abs(minF - 0.90f) < 0.001f, $"min factor = 0.90 (got {minF})");
            Assert(Math.Abs(midF - 0.98f) < 0.001f, $"mid factor = 0.98 (got {midF})");
            Assert(Math.Abs(maxF - 1.06f) < 0.001f, $"max factor = 1.06 (got {maxF})");
        }

        private static void TestMatchBalanceMoodDampening()
        {
            Assert(Math.Abs(MatchBalanceLogic.DampenRoundMoodDelta(20f) - 4f) < 0.001f, "positive delta * 0.20");
            Assert(Math.Abs(MatchBalanceLogic.DampenRoundMoodDelta(-20f) - (-4f)) < 0.001f, "negative delta * 0.20");

            float lowFloor = MatchBalanceLogic.ComputeComposureMoodFloor(1f);
            float highFloor = MatchBalanceLogic.ComputeComposureMoodFloor(20f);
            Assert(Math.Abs(lowFloor - 10.8f) < 0.01f, $"composure=1 floor ~10.8 (got {lowFloor})");
            Assert(Math.Abs(highFloor - 26.0f) < 0.01f, $"composure=20 floor = 26.0 (got {highFloor})");
            Assert(highFloor < 30f, "composure floor never keeps players stuck above 40");
        }

        private static void TestMatchBalanceQuickSimCover()
        {
            float atkCover = MatchBalanceLogic.ComputeQuickSimCoverChance(10f, 10f, 10f, true, true, 5f, true);
            float defMirage = MatchBalanceLogic.ComputeQuickSimCoverChance(10f, 10f, 10f, false, true, 5f, true);
            float defTrainB = MatchBalanceLogic.ComputeQuickSimCoverChance(10f, 10f, 10f, false, true, 2f, true);
            float defAnubisB = MatchBalanceLogic.ComputeQuickSimCoverChance(10f, 10f, 10f, false, true, 10f, true);

            Assert(defMirage > atkCover, $"defender cover ({defMirage}) > attacker ({atkCover})");
            Assert(defTrainB > defMirage, $"Train B (diff=2) cover ({defTrainB}) > Mirage ({defMirage})");
            Assert(defAnubisB < defMirage, $"Anubis B (diff=10) cover ({defAnubisB}) < Mirage ({defMirage})");
        }

        private static void TestMatchBalanceNormalizedUtility()
        {
            float fiveT = MatchBalanceLogic.ComputeNormalizedUtilityScore(8.0f, 5);
            float twoCt = MatchBalanceLogic.ComputeNormalizedUtilityScore(3.2f, 2);

            Assert(fiveT <= 1.8f, $"5-man T stack capped <= 1.8 (got {fiveT})");
            Assert(fiveT / twoCt < 1.35f, $"5v2 utility normalized sublinearly ({fiveT} vs {twoCt})");
            AssertEqual(0f, MatchBalanceLogic.ComputeNormalizedUtilityScore(0f, 3), "zero carried = 0");
            AssertEqual(0f, MatchBalanceLogic.ComputeNormalizedUtilityScore(5f, 0), "zero alive = 0");
        }

        private static void TestMatchBalanceHoldUtilityAdjustments()
        {
            var (ppDef, ppAtk) = MatchBalanceLogic.ComputeQuickSimHoldUtilityAdjustments(false, true, 2f, true);
            AssertEqual(0f, ppDef, "post-plant def bonus = 0");
            AssertEqual(0f, ppAtk, "post-plant atk bonus = 0");

            var (mirDef, mirAtk) = MatchBalanceLogic.ComputeQuickSimHoldUtilityAdjustments(true, true, 5f, true);
            var (trnDef, trnAtk) = MatchBalanceLogic.ComputeQuickSimHoldUtilityAdjustments(true, true, 2f, true);
            var (dustBDef, _) = MatchBalanceLogic.ComputeQuickSimHoldUtilityAdjustments(true, true, 1f, true);
            var (anuDef, anuAtk) = MatchBalanceLogic.ComputeQuickSimHoldUtilityAdjustments(true, true, 10f, true);

            Assert(Math.Abs(mirDef - 1.85f) < 0.001f && mirAtk == 0f, $"neutral pre-plant CT hold ~1.85 ({mirDef}, {mirAtk})");
            Assert(trnDef > mirDef && trnAtk == 0f, $"Train CT hold ({trnDef}) > Mirage ({mirDef})");
            Assert(dustBDef <= 1.85f + 2.2f * 0.80f + 0.01f, $"Dust2 B=1 CT outlier capped cleanly ({dustBDef})");
            Assert(anuDef < mirDef && anuAtk > 0f && anuAtk < 1.0f, $"Anubis T-sided ({anuDef}, {anuAtk}) weakens CT hold & boosts T entry lightly");
        }

        private static void TestMatchBalanceEmptySiteDefuse()
        {
            float kit1 = MatchBalanceLogic.ComputePostPlantEmptySiteDefuseChance(true, 1);
            float noKit1 = MatchBalanceLogic.ComputePostPlantEmptySiteDefuseChance(false, 1);
            float noKit4 = MatchBalanceLogic.ComputePostPlantEmptySiteDefuseChance(false, 4);

            Assert(Math.Abs(kit1 - 0.90f) < 0.001f, $"kit defuse ~0.90 (got {kit1})");
            Assert(Math.Abs(noKit1 - 0.72f) < 0.001f, $"no-kit defuse ~0.72 (got {noKit1})");
            Assert(noKit4 < noKit1 && noKit4 >= 0.30f, $"time degrades no-kit defuse ({noKit4} < {noKit1})");
        }

        private static void TestMatchBalanceEcoReserve()
        {
            int ct1400 = MatchBalanceLogic.ComputeEcoReserve(false, 1400, false);
            int ct1900 = MatchBalanceLogic.ComputeEcoReserve(false, 1900, false);
            int ct2900 = MatchBalanceLogic.ComputeEcoReserve(false, 2900, false);
            int awp2900 = MatchBalanceLogic.ComputeEcoReserve(false, 2900, true);
            int t2900 = MatchBalanceLogic.ComputeEcoReserve(true, 2900, false);

            Assert(ct1400 > ct1900 && ct1900 > ct2900, $"eco reserve decreases as loss bonus rises ({ct1400} > {ct1900} > {ct2900})");
            AssertEqual(ct2900 + 600, awp2900, "AWPer reserves +600");
            Assert(t2900 < ct2900, $"T reserve ({t2900}) < CT reserve ({ct2900})");
        }

        private static void TestMatchBalanceFullBuyThreshold()
        {
            float tMax = MatchBalanceLogic.ComputeFullBuyThreshold(true, 3400);
            float ctMax = MatchBalanceLogic.ComputeFullBuyThreshold(false, 3400);
            float ctLow = MatchBalanceLogic.ComputeFullBuyThreshold(false, 1400);

            Assert(tMax <= 3300f && ctMax <= 3500f, $"max loss bonus threshold balances T AK & CT M4/eco (T={tMax}, CT={ctMax})");
            Assert(ctLow >= 3750f, $"low loss bonus keeps normal CT threshold ({ctLow})");
            Assert(MatchBalanceLogic.ShouldForceBuyAfterPistolLoss(true, true, 0.30f), "T R2 force-buy triggers within 55%");
            Assert(MatchBalanceLogic.ShouldForceBuyAfterPistolLoss(true, false, 0.45f), "CT R2 force-buy triggers within 50%");
            Assert(!MatchBalanceLogic.ShouldForceBuyAfterPistolLoss(true, false, 0.60f), "CT R2 force-buy skips above 50%");
            Assert(!MatchBalanceLogic.ShouldForceBuyAfterPistolLoss(false, true, 0.01f), "Non-R2 never triggers pistol-loss force-buy");
            Assert(Math.Abs(MatchBalanceLogic.ComputeQuickSimSniperDistanceScale(true) - 0.42f) < 0.001f, "Quick Sim sniper distance scale = 0.42");
            Assert(Math.Abs(MatchBalanceLogic.ComputeQuickSimSniperDistanceScale(false) - 0.20f) < 0.001f, "2D sniper distance scale = 0.20");
            Assert(Math.Abs(MatchBalanceLogic.ComputeQuickSimWeaponDistanceScale(true, false, true) - 0.55f) < 0.001f, "Quick Sim pistol/smg distance scale = 0.55");
            Assert(Math.Abs(MatchBalanceLogic.ComputeQuickSimWeaponDistanceScale(false, false, true) - 1.0f) < 0.001f, "2D pistol/smg distance scale = 1.0");
            Assert(Math.Abs(MatchBalanceLogic.ComputeQuickSimWeaponDistanceScale(true, true, false) - 0.42f) < 0.001f, "Quick Sim sniper distance scale via unified helper = 0.42");
            Assert(Math.Abs(MatchBalanceLogic.ComputeQuickSimRoundExecutionFactor(0f) - 0.83f) < 0.001f, "round exec low = 0.83");
            Assert(Math.Abs(MatchBalanceLogic.ComputeQuickSimRoundExecutionFactor(0.5f) - 1.00f) < 0.001f, "round exec mid = 1.00");
            Assert(Math.Abs(MatchBalanceLogic.ComputeQuickSimRoundExecutionFactor(1f) - 1.17f) < 0.001f, "round exec high = 1.17");
        }

        private static void TestMatchBalanceUpgradeSmg()
        {
            Assert(MatchBalanceLogic.ShouldUpgradeCarriedSmg(true, true, 3, 4100, false), "CT upgrades Tier 3 SMG with $4,100");
            Assert(MatchBalanceLogic.ShouldUpgradeCarriedSmg(true, true, 3, 3700, true), "T upgrades Tier 3 SMG with $3,700");
            Assert(!MatchBalanceLogic.ShouldUpgradeCarriedSmg(true, true, 3, 3000, false), "CT keeps SMG at $3,000");
            Assert(!MatchBalanceLogic.ShouldUpgradeCarriedSmg(false, true, 3, 6000, false), "No upgrade on non-full buy");
            Assert(!MatchBalanceLogic.ShouldUpgradeCarriedSmg(true, false, 5, 6000, false), "No upgrade on Tier 5 rifle");
            Assert(!MatchBalanceLogic.ShouldUpgradeCarriedSmg(true, false, 6, 6000, false), "No upgrade on AWP");
        }

        private static void TestMr15RegulationAndOvertimeWins()
        {
            AssertEqual(0, MrFormatLogic.DetermineMapWinner(1, 2, 13, 9, 15, 3), "13-9 is NOT over in MR15");
            AssertEqual(1, MrFormatLogic.DetermineMapWinner(1, 2, 13, 9, 12, 3), "13-9 IS over in MR12");
            AssertEqual(1, MrFormatLogic.DetermineMapWinner(1, 2, 16, 14, 15, 3), "16-14 wins regulation in MR15");
            AssertEqual(2, MrFormatLogic.DetermineMapWinner(1, 2, 0, 16, 15, 3), "0-16 wins regulation in MR15");
            AssertEqual(0, MrFormatLogic.DetermineMapWinner(1, 2, 15, 15, 15, 3), "15-15 goes to OT1");
            AssertEqual(0, MrFormatLogic.DetermineMapWinner(1, 2, 18, 16, 15, 3), "18-16 is NOT over in MR3 OT1 (needs 19)");
            AssertEqual(1, MrFormatLogic.DetermineMapWinner(1, 2, 19, 16, 15, 3), "19-16 wins OT1");
            AssertEqual(2, MrFormatLogic.DetermineMapWinner(1, 2, 17, 19, 15, 3), "17-19 wins OT1");
            AssertEqual(0, MrFormatLogic.DetermineMapWinner(1, 2, 18, 18, 15, 3), "18-18 goes to OT2");
            AssertEqual(0, MrFormatLogic.DetermineMapWinner(1, 2, 21, 19, 15, 3), "21-19 is NOT over in OT2 (needs 22)");
            AssertEqual(1, MrFormatLogic.DetermineMapWinner(1, 2, 22, 19, 15, 3), "22-19 wins OT2");
        }

        private static void TestMr15HalfBoundariesAndNumbers()
        {
            AssertEqual(true, MrFormatLogic.IsFirstRoundOfHalf(1, 15, 3), "R1 first");
            AssertEqual(true, MrFormatLogic.IsLastRoundOfHalf(15, 15, 3), "R15 last of H1");
            AssertEqual(false, MrFormatLogic.IsLastRoundOfHalf(12, 15, 3), "R12 NOT last in MR15");
            AssertEqual(true, MrFormatLogic.IsFirstRoundOfHalf(16, 15, 3), "R16 first of H2");
            AssertEqual(true, MrFormatLogic.IsLastRoundOfHalf(30, 15, 3), "R30 last of H2");
            AssertEqual(true, MrFormatLogic.IsFirstRoundOfHalf(31, 15, 3), "R31 first of OT1 H1");
            AssertEqual(true, MrFormatLogic.IsLastRoundOfHalf(33, 15, 3), "R33 last of OT1 H1");
            AssertEqual(true, MrFormatLogic.IsFirstRoundOfHalf(34, 15, 3), "R34 first of OT1 H2");
            AssertEqual(true, MrFormatLogic.IsLastRoundOfHalf(36, 15, 3), "R36 last of OT1 H2");
            AssertEqual(true, MrFormatLogic.IsFirstRoundOfHalf(37, 15, 3), "R37 first of OT2 H1");

            AssertEqual(1, MrFormatLogic.GetHalfNumber(1, 15, 3), "R1 = H1");
            AssertEqual(1, MrFormatLogic.GetHalfNumber(15, 15, 3), "R15 = H1");
            AssertEqual(2, MrFormatLogic.GetHalfNumber(16, 15, 3), "R16 = H2");
            AssertEqual(2, MrFormatLogic.GetHalfNumber(30, 15, 3), "R30 = H2");
            AssertEqual(3, MrFormatLogic.GetHalfNumber(31, 15, 3), "R31 = H3");
            AssertEqual(3, MrFormatLogic.GetHalfNumber(33, 15, 3), "R33 = H3");
            AssertEqual(4, MrFormatLogic.GetHalfNumber(34, 15, 3), "R34 = H4");
            AssertEqual(5, MrFormatLogic.GetHalfNumber(37, 15, 3), "R37 = H5");
        }

        private static void TestMr15AttackingSideSwaps()
        {
            // Team 1 picked map -> Team 1 attacks H1 (R1-15), Team 2 attacks H2 (R16-30)
            AssertEqual(1, MrFormatLogic.GetAttackingTeamId(1, 2, 1, 1, 15, 3), "R1 T1 attacks");
            AssertEqual(1, MrFormatLogic.GetAttackingTeamId(1, 2, 1, 15, 15, 3), "R15 T1 attacks");
            AssertEqual(2, MrFormatLogic.GetAttackingTeamId(1, 2, 1, 16, 15, 3), "R16 T2 attacks");
            AssertEqual(2, MrFormatLogic.GetAttackingTeamId(1, 2, 1, 30, 15, 3), "R30 T2 attacks");
            // OT1 starts on H2 sides (T2 attacks R31-33, T1 attacks R34-36)
            AssertEqual(2, MrFormatLogic.GetAttackingTeamId(1, 2, 1, 31, 15, 3), "R31 OT1 H1 T2 attacks");
            AssertEqual(1, MrFormatLogic.GetAttackingTeamId(1, 2, 1, 34, 15, 3), "R34 OT1 H2 T1 attacks");
            // OT2 flips back (T1 attacks R37-39, T2 attacks R40-42)
            AssertEqual(1, MrFormatLogic.GetAttackingTeamId(1, 2, 1, 37, 15, 3), "R37 OT2 H1 T1 attacks");
            AssertEqual(2, MrFormatLogic.GetAttackingTeamId(1, 2, 1, 40, 15, 3), "R40 OT2 H2 T2 attacks");
        }

        private static void TestMr15ScoreWeight()
        {
            float even = MrFormatLogic.ComputeScoreWeight(15, 15, 15);
            float blowout = MrFormatLogic.ComputeScoreWeight(16, 0, 15);
            float loss = MrFormatLogic.ComputeScoreWeight(0, 16, 15);
            float mr12Blowout = MrFormatLogic.ComputeScoreWeight(13, 0, 12);

            Assert(Math.Abs(even - 1.0f) < 0.001f, $"15-15 weight is 1.0 (got {even})");
            Assert(Math.Abs(blowout - mr12Blowout) < 0.001f, $"16-0 MR15 matches 13-0 MR12 ({blowout} vs {mr12Blowout})");
            Assert(loss >= 0.25f && loss < 0.5f, $"0-16 weight clamped low (got {loss})");
        }

        private static void TestMatchBalanceRecentMatchSortDesc()
        {
            var matches = new List<(int year, int month, int day, int hour, int id)>
            {
                (2026, 1, 10, 12, 1),
                (2026, 7, 2, 15, 50),
                (2026, 7, 2, 18, 52),
                (2026, 7, 2, 18, 55),
                (2027, 1, 5, 10, 100),
                (2026, 6, 30, 20, 40)
            };

            matches.Sort((a, b) => MatchBalanceLogic.CompareRecentMatchDesc(
                a.year, a.month, a.day, a.hour, a.id,
                b.year, b.month, b.day, b.hour, b.id));

            var top3Ids = matches.Take(3).Select(m => m.id).ToList();
            AssertEqual(100, top3Ids[0], "Newest year sorts first");
            AssertEqual(55, top3Ids[1], "Same-hour tie breaks by higher id");
            AssertEqual(52, top3Ids[2], "Next same-hour id comes third");
            AssertEqual(1, matches[matches.Count - 1].id, "Oldest match sorts last");
        }

        private static void TestBioArchetypePriority()
        {
            AssertEqual("Living Legend", BiographyGenerator.ResolveArchetype(new PlayerBioSnapshot { MajorWins = 3 }, BioTone.Roast).Tagline, "3 Majors -> Living Legend");
            AssertEqual("World-Class Legend", BiographyGenerator.ResolveArchetype(new PlayerBioSnapshot { MajorWins = 3 }, BioTone.CleanFm).Tagline, "3 Majors Clean -> World-Class Legend");
            AssertEqual("Carried to a Major", BiographyGenerator.ResolveArchetype(new PlayerBioSnapshot { MajorWins = 1, TotalMaps = 50, CareerRating = 0.89f }, BioTone.Roast).Tagline, "Low-rating Major winner");
            AssertEqual("Contract Jail Inmate", BiographyGenerator.ResolveArchetype(new PlayerBioSnapshot { IsBenched = true, MonthsBenchedOrFree = 9 }, BioTone.Roast).Tagline, "Benched 9 months");
            AssertEqual("Million-Dollar Flop", BiographyGenerator.ResolveArchetype(new PlayerBioSnapshot { BiggestBuyoutFee = 1_200_000, CurrentTeamMaps = 25, CurrentTeamRating = 0.90f }, BioTone.Roast).Tagline, "Buyout flop");
            AssertEqual("Paycheck Stealer", BiographyGenerator.ResolveArchetype(new PlayerBioSnapshot { YearlySalary = 240_000, TotalMaps = 40, CareerRating = 0.85f }, BioTone.Roast).Tagline, "High salary low rating");
            AssertEqual("Uncrowned King", BiographyGenerator.ResolveArchetype(new PlayerBioSnapshot { MajorWins = 0, BestTop20Rank = 2 }, BioTone.Roast).Tagline, "Top-2 no Major");
            AssertEqual("Group-Stage Merchant", BiographyGenerator.ResolveArchetype(new PlayerBioSnapshot { TotalMaps = 60, CareerRating = 1.20f, Top10Maps = 20, Top10Rating = 1.00f }, BioTone.Roast).Tagline, "Top-10 drop");
            AssertEqual("Big-Game Merchant", BiographyGenerator.ResolveArchetype(new PlayerBioSnapshot { TotalMaps = 60, CareerRating = 1.05f, Top10Maps = 20, Top10Rating = 1.15f }, BioTone.Roast).Tagline, "Top-10 rise");
            AssertEqual("Delusional AWPer", BiographyGenerator.ResolveArchetype(new PlayerBioSnapshot { DesireToAwp = 17, Snipers = 8 }, BioTone.Roast).Tagline, "Wants AWP bad snipers");
            AssertEqual("All-Aim No-Brain", BiographyGenerator.ResolveArchetype(new PlayerBioSnapshot { Tracking = 17, SprayControl = 16, Reactions = 17, CrosshairPlacement = 16, Flicks = 17, Overview = 8, Decisions = 8, Teamwork = 9, Composure = 9 }, BioTone.Roast).Tagline, "All aim no brain");
            AssertEqual("300 IQ, 0.78 Rating", BiographyGenerator.ResolveArchetype(new PlayerBioSnapshot { AssignedIgl = "Primary", Overview = 17, Decisions = 17, Teamwork = 16, Composure = 15, Tracking = 9, SprayControl = 8, Reactions = 9, CrosshairPlacement = 9, Flicks = 8 }, BioTone.Roast).Tagline, "Brain IGL");
            AssertEqual("Suitcase Pro", BiographyGenerator.ResolveArchetype(new PlayerBioSnapshot { SaleCount = 5 }, BioTone.Roast).Tagline, "5 sales");
            AssertEqual("Academy Gamble", BiographyGenerator.ResolveArchetype(new PlayerBioSnapshot { Age = 17, IsAcademy = true }, BioTone.Roast).Tagline, "Academy kid");

            AssertEqual(false, BiographyGenerator.IsMajorEvent(0, false, "IEM Katowice 2026"), "IEM Katowice is NOT a Major");
            AssertEqual(false, BiographyGenerator.IsMajorEvent(0, false, "IEM Cologne 2026"), "IEM Cologne is NOT a Major");
            AssertEqual(true, BiographyGenerator.IsMajorEvent(1500000, true, "Cape Town Major 2026"), "Cape Town Major IS a Major");
            AssertEqual(true, BiographyGenerator.IsMajorEvent(500000, false, "Championship 2026"), "Sticker-money event IS a Major");
        }

        private static void TestMatchBalanceTop30Eligibility()
        {
            // all = 0
            for (int rk = 0; rk <= 3; rk++)
                AssertEqual(true, MatchBalanceLogic.IsCareerStatEligible(0, rk), $"all includes {rk}");

            // top50 = 1
            AssertEqual(false, MatchBalanceLogic.IsCareerStatEligible(1, 0), "top50 excludes all(0)");
            for (int rk = 1; rk <= 3; rk++)
                AssertEqual(true, MatchBalanceLogic.IsCareerStatEligible(1, rk), $"top50 includes {rk}");

            // top30 = 2 (vanilla bug excluded 2 and included 1!)
            AssertEqual(false, MatchBalanceLogic.IsCareerStatEligible(2, 0), "top30 excludes all(0)");
            AssertEqual(false, MatchBalanceLogic.IsCareerStatEligible(2, 1), "top30 excludes top50(1)");
            AssertEqual(true, MatchBalanceLogic.IsCareerStatEligible(2, 2), "top30 includes top30(2)");
            AssertEqual(true, MatchBalanceLogic.IsCareerStatEligible(2, 3), "top30 includes top10(3)");

            // top10 = 3
            AssertEqual(false, MatchBalanceLogic.IsCareerStatEligible(3, 0), "top10 excludes all(0)");
            AssertEqual(false, MatchBalanceLogic.IsCareerStatEligible(3, 1), "top10 excludes top50(1)");
            AssertEqual(false, MatchBalanceLogic.IsCareerStatEligible(3, 2), "top10 excludes top30(2)");
            AssertEqual(true, MatchBalanceLogic.IsCareerStatEligible(3, 3), "top10 includes top10(3)");
        }

        private static void TestBioToneSwitchingAndNoUnresolvedTokens()
        {
            var snap = new PlayerBioSnapshot
            {
                PlayerId = 42,
                Name = "TestStar",
                Age = 24,
                NationName = "France",
                CurrentTeamId = 1,
                CurrentTeamName = "Vitality",
                YearlySalary = 250_000,
                TotalMaps = 90,
                CareerRating = 1.25f,
                Top10Maps = 30,
                Top10Rating = 1.34f,
                MajorWins = 1,
                STierWins = 2,
                MvpCount = 2,
                EvpCount = 3,
                Top20Appearances = 2,
                BestTop20Rank = 3,
                BestTop20Year = 2025,
                Tracking = 17, SprayControl = 16, Reactions = 17, CrosshairPlacement = 17, Flicks = 18,
                Rifles = 18, Snipers = 17, Pistols = 15, Smgs = 14, Overview = 15, Decisions = 15,
                Composure = 16, Teamwork = 14, Consistency = 15, Utility = 13,
                RivalNames = new List<string> { "RivalGuy" },
                DislikedMaps = new List<string> { "Anubis" },
                LanguageNames = new List<string> { "French", "English", "Spanish" }
            };

            var roast = BiographyGenerator.Generate(snap, BioTone.Roast, false, 0);
            var clean = BiographyGenerator.Generate(snap, BioTone.CleanFm, false, 0);

            Assert(roast.Sections.Count == 4 && clean.Sections.Count == 4, "Both tones emit 4 sections");
            Assert(roast.Tagline != clean.Tagline, "Tagline differs between Roast and CleanFm");
            Assert(roast.PlainTextForClipboard != clean.PlainTextForClipboard, "Body text differs between tones");
            Assert(!roast.PlainTextForClipboard.Contains("{") && !roast.PlainTextForClipboard.Contains("}"), "No unresolved tokens in Roast");
            Assert(!clean.PlainTextForClipboard.Contains("{") && !clean.PlainTextForClipboard.Contains("}"), "No unresolved tokens in CleanFm");
        }

        private static void TestBioDeterminismAndReroll()
        {
            var snap = new PlayerBioSnapshot
            {
                PlayerId = 77,
                Name = "Steady",
                Age = 23,
                NationName = "Denmark",
                CurrentTeamId = 2,
                CurrentTeamName = "Astralis",
                CurrentYear = 2026,
                TotalMaps = 40,
                CareerRating = 1.08f
            };

            var a = BiographyGenerator.Generate(snap, BioTone.Roast, false, 0);
            var b = BiographyGenerator.Generate(snap, BioTone.Roast, false, 0);
            AssertEqual(a.PlainTextForClipboard, b.PlainTextForClipboard, "Same snapshot and reroll offset produce identical bio");

            bool anyDiff = false;
            for (int r = 1; r <= 6; r++)
            {
                var c = BiographyGenerator.Generate(snap, BioTone.Roast, false, r);
                if (c.PlainTextForClipboard != a.PlainTextForClipboard)
                {
                    anyDiff = true;
                    break;
                }
            }
            Assert(anyDiff, "Rerolling produces alternate phrasing");

            snap.MajorWins = 1;
            var milestone = BiographyGenerator.Generate(snap, BioTone.Roast, false, 0);
            Assert(milestone.Tagline != a.Tagline, "Winning a Major updates tagline automatically");
        }

        private static void TestBioRichLegendAndEmptyProspectEdgeCases()
        {
            var rookie = new PlayerBioSnapshot
            {
                PlayerId = 9001,
                Name = "BabyAim",
                Age = 16,
                NationName = "Mongolia",
                IsAcademy = true,
                CurrentTeamId = 10,
                CurrentTeamName = "The MongolZ"
            };
            var rookieBio = BiographyGenerator.Generate(rookie, BioTone.Roast, false, 0);
            Assert(rookieBio.Sections.All(sec => !string.IsNullOrWhiteSpace(sec.Body)), "Rookie sections all populated");
            Assert(rookieBio.TriviaBullets.Count >= 2, "Rookie gets fallback trivia");
            Assert(!rookieBio.PlainTextForClipboard.Contains("{"), "Rookie has no unresolved tokens");

            var flop = new PlayerBioSnapshot
            {
                PlayerId = 9002,
                Name = "BigTicket",
                Age = 26,
                NationName = "Bosnia",
                CurrentTeamId = 5,
                CurrentTeamName = "Falcons",
                BiggestBuyoutFee = 1_400_000,
                BiggestBuyoutFromTeam = "G2",
                BiggestBuyoutToTeam = "Falcons",
                BiggestBuyoutYear = 2026,
                CurrentTeamMaps = 34,
                CurrentTeamRating = 0.91f,
                TotalMaps = 34,
                CareerRating = 0.91f,
                RivalNames = new List<string> { "NiKo" },
                DislikedMaps = new List<string> { "Anubis" },
                LanguageNames = new List<string> { "English", "Bosnian", "German" },
                DesireToAwp = 17,
                Snipers = 8
            };
            var flopBio = BiographyGenerator.Generate(flop, BioTone.Roast, false, 0);
            AssertEqual("Million-Dollar Flop", flopBio.Tagline, "Flop archetype");
            Assert(flopBio.PlainTextForClipboard.Contains("$1,400,000"), "Exact buyout fee included");
            Assert(flopBio.TriviaBullets.Any(t => t.Contains("NiKo")), "Rival name included in trivia");
            Assert(flopBio.TriviaBullets.Any(t => t.Contains("Anubis")), "Disliked map included in trivia");
        }

        private static void TestBioScoutingFogOfWar()
        {
            var snap = new PlayerBioSnapshot
            {
                PlayerId = 55,
                Name = "MysteryMan",
                Age = 21,
                NationName = "Poland",
                CurrentTeamId = 3,
                CurrentTeamName = "ENCE",
                ScoutingKnowledge = 2,
                DesireToAwp = 18,
                Snipers = 6,
                KindMean = 19,
                BurnoutTotal = 85f
            };

            var fogBio = BiographyGenerator.Generate(snap, BioTone.Roast, respectFogOfWar: true, rerollOffset: 0);
            Assert(!fogBio.PlainTextForClipboard.Contains("18/20"), "Fog-of-war hides exact AWP desire");
            Assert(!fogBio.PlainTextForClipboard.Contains("85%"), "Fog-of-war hides exact burnout");
            Assert(fogBio.Sections[3].Body.Contains("fog-of-war"), "Fog-of-war emits rumor prose");
        }
    }
}
