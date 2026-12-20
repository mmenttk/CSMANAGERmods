using System;
using System.Collections.Generic;
using System.Linq;
using BetterRatingsAndAwards.Core;
using BetterTransfers.Core;
using MatchEngineFixesAndBalance.Core;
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
            RunTest("4-team GSL with advanceCount=3 still builds Decider", TestGsl4WithAdvance3StillHasDecider);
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
            RunTest("Bullet hit skill multiplier compressed from [0.78, 1.15] to [0.86, 1.09]", TestMatchBalanceHitChanceCompression);
            RunTest("Round mood delta dampened by 0.45x", TestMatchBalanceMoodDampening);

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

        private static void TestGsl4WithAdvance3StillHasDecider()
        {
            var cfg = new StageExtensionConfig { mode = StageModes.GslDoubleElim, advanceCountPerGroup = 3, playGrandFinal = false };
            var plan = DoubleElimBuilder.BuildPlan(4, cfg);
            AssertEqual(5, plan.Matches.Count, "4-team GSL with adv=3 still has 5 matches (incl. Decider)");
            AssertEqual(3, plan.ScheduleRounds, "4-team GSL with adv=3 still has 3 rounds");
            Assert(!plan.Matches.Any(m => m.IsGrandFinal), "no grand final");
            AssertEqual(2, plan.Matches.Count(m => m.BracketTag == "GSL_OPEN"), "2 opening matches");
            AssertEqual(1, plan.Matches.Count(m => m.BracketTag == "GSL_WIN"), "1 winners match");
            AssertEqual(1, plan.Matches.Count(m => m.BracketTag == "GSL_ELIM"), "1 elimination match");
            AssertEqual(1, plan.Matches.Count(m => m.BracketTag == "GSL_DEC"), "1 decider match");

            var (sim, _) = SimulateDoubleElim(plan, (a, b) => Math.Min(a, b));
            var positions = Enumerable.Range(1, 4)
                .Select(s => DoubleElimBuilder.ComputeGroupPosition(s, 4, sim, cfg))
                .ToList();
            AssertEqual(1, positions[0], "seed 1 wins group");
            AssertEqual(2, positions[1], "seed 2 wins decider");
            AssertEqual(3, positions[2], "seed 3 loses decider");
            AssertEqual(4, positions[3], "seed 4 loses elimination");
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

            Assert(Math.Abs(minF - 0.86f) < 0.001f, $"min factor = 0.86 (got {minF})");
            Assert(Math.Abs(midF - 0.975f) < 0.001f, $"mid factor = 0.975 (got {midF})");
            Assert(Math.Abs(maxF - 1.09f) < 0.001f, $"max factor = 1.09 (got {maxF})");
        }

        private static void TestMatchBalanceMoodDampening()
        {
            Assert(Math.Abs(MatchBalanceLogic.DampenRoundMoodDelta(20f) - 9f) < 0.001f, "positive delta * 0.45");
            Assert(Math.Abs(MatchBalanceLogic.DampenRoundMoodDelta(-20f) - (-9f)) < 0.001f, "negative delta * 0.45");
        }
    }
}
