using System;
using System.Collections.Generic;
using System.Linq;
using BetterRatingsAndAwards.Core;
using BetterTransfers.Core;
using DynamicRivalries.Core;
using EconomyRebalancer.Core;
using EsportsHistory.Core;
using MatchEngineFixesAndBalance.Core;
using ModSettingsTab.Core;
using MR15Mode.Core;
using PlayerBiographies.Core;
using PlayerRetraining.Core;
using PlayerTraits.Core;
using ProRegenNames.Core;
using ShotgunArsenal.Core;
using SmartEventScheduler.Core;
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
            RunTest("IGS Champion & Giant-Killer email formatting covers user and AI teams", TestIgsEmailFormatting);
            RunTest("IGS 3/5 core continuity survives 1-player swaps & logs winning core", TestIgsCoreContinuityWithRosterSwaps);
            RunTest("IGS roster rebuild (<3 core) resets progress & blocks false spoiler bonus", TestIgsCoreRebuildResetsProgressAndBlocksFalseSpoiler);
            RunTest("IGS transferred 3-player core carries progress to new org & clinches", TestIgsCoreTransferCarriesToNewOrg);
            RunTest("IGS trackByPlayerCore=false falls back to org-only tracking", TestIgsCoreTrackingDisabledFallsBackToOrg);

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
            RunTest("2D utility hoarding fix rewards full utility instead of empty utility", Test2DUtilityHoardingFix);
            RunTest("2D offensive utility Catch-22 fix allows fresh pre-throws & protects friendly-fire", Test2DOffensiveUtilityCatch22Fix);
            RunTest("2D spotted-enemy targeting scales 0.50-0.85 without NaN", Test2DSpottedEnemyTargetingProbability);
            RunTest("MetaStratBuilder creates 5 Attack + 5 Defense strats with real util tiles", TestMetaStratBuilderAttackAndDefense);
            RunTest("IGL tactical impact wires calling rating and decisionPower into execution multiplier", TestIglTacticalImpactExecutionAndAura);
            RunTest("IGL enhanced overview, fast-rotate bonus, and loss mood shield scale properly", TestIglOverviewFastRotateAndMoodShield);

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

            Console.WriteLine("\n--- ShotgunArsenal ---");
            RunTest("Shotgun catalog integrity (4 CS shotguns, IDs 29-32, $900 kill reward)", TestShotgunCatalogIntegrity);
            RunTest("Shotgun multi-pellet distance curve (1-shot close, steep long-range dropoff)", TestShotgunPelletDistanceCurve);
            RunTest("Shotgun hit chance bonus up close and confetti penalty long range", TestShotgunHitChanceCurve);
            RunTest("Pro-CS shotgun buy selector respects sides, full buys, anchors, and mult=0", TestShotgunProBuySelector);

            Console.WriteLine("\n--- MajorAndHostPoolLogic ---");
            RunTest("Host pool excludes blocked nations (RU/BY/UA), respects region, avoids repeats, and parses custom CSV", TestHostPoolExcludesBlockedNationsAndRepeats);
            RunTest("Dynamic Major naming picks regional TOs, avoids back-to-back repeats, and formats {organizer}", TestDynamicMajorNamingOrganizers);
            RunTest("Sticker money pool unlocker supports multipliers, direct overrides, and 2B overflow guard", TestStickerMoneyPoolUnlocker);
            RunTest("Dynamic Major TO rules support weights, regions, disabled skips, and per-TO IGS priority", TestDynamicMajorOrganizerRulesAndIgs);
            RunTest("Dynamic logo resolution matches explicit, auto texture, DB tournament logos, and fallback", TestDynamicLogoResolution);

            Console.WriteLine("\n--- EsportsHistory ---");
            RunTest("Hall of Fame score & tier classification (IMMORTAL / HOF / LEGEND / NOTABLE PRO)", TestHistoryHallOfFameScoring);
            RunTest("All-time leaderboard sorting & Top-10 rating minimum maps filter", TestHistoryLeaderboardSorting);
            RunTest("Era & Dynasty detector merges overlapping spans & rejects non-qualifying teams", TestHistoryEraAndDynastyDetection);
            RunTest("Head-to-Head computes series, maps, streak, last-5 form, and per-map breakdown", TestHistoryHeadToHeadAndForm);
            RunTest("Retirement archival threshold & active/retired merge deduplication", TestHistoryRetirementArchiveAndMerge);
            RunTest("Legendary IGL converts to Head Coach with high chance & valid staff stats", TestPlayerToStaffIglCoach);
            RunTest("Young/low-map retirees blocked & role routing picks Analyst/PerfCoach cleanly", TestPlayerToStaffEligibilityAndRoles);
            RunTest("500 randomized retirement conversions stay strictly within valid staff bounds", TestPlayerToStaffBoundsAcrossManyRolls);

            Console.WriteLine("\n--- ProRegenNames ---");
            RunTest("Generates 2,500 unique handles across regions with zero random alphanumeric suffix spam", TestProRegenNamesUniquenessAndStyle);
            RunTest("Region flavor resolver maps countries & fallback regions cleanly", TestProRegenNamesRegionResolution);
            RunTest("Custom handles parser & leet/caps style toggles respected", TestProRegenNamesCustomAndToggles);

            Console.WriteLine("\n--- PlayerTraits ---");
            RunTest("Trait evaluation assigns expected badges, enforces exclusions, and caps count", TestPlayerTraitsEvaluationAndExclusions);
            RunTest("Negative stage traits auto-cure permanently after winning a Big Event or Major", TestPlayerTraitsNegativeAutoCure);
            RunTest("Round multipliers apply LAN/Online/Pistol/Eco/Ironman safely within [0.90, 1.14]", TestPlayerTraitsMatchMultipliers);
            RunTest("Mood modifiers (Tilt-Proof/Hot-Headed) and Clutch Minister 1vX boost", TestPlayerTraitsMoodAndClutch);

            Console.WriteLine("\n--- ModSettingsTab ---");
            RunTest("Setting label formatter preserves acronyms and filtering hides Debug entries", TestModSettingsLabelAndFiltering);
            RunTest("Numeric step helpers avoid float drift and scale step size cleanly", TestModSettingsNumericSteps);

            Console.WriteLine("\n--- SmartEventScheduler ---");
            RunTest("Never skips Majors/rep-15+ or risks underfilling brackets", TestSchedulerProtections);
            RunTest("Scales skip probability with burnout, congestion, and prestige", TestSchedulerBurnoutScaling);

            Console.WriteLine("\n--- PlayerRetraining ---");
            RunTest("Young high-IQ players retrain faster than older veterans & complete at 100%", TestRetrainingSpeedAndCompletion);
            RunTest("Position labels cover all 9 MapPositionAttribute slots cleanly", TestRetrainingPositionLabels);

            Console.WriteLine("\n--- DynamicRivalries ---");
            RunTest("Rivalry heat tiers escalate with playoffs, Majors, finals, and poaching", TestRivalryHeatAndTiers);
            RunTest("Derby skill boost scales safely and caps at 1.06x", TestRivalryDerbyBoost);

            Console.WriteLine("\n--- EconomyRebalancer ---");
            RunTest("Scales $260k Branding Lv 9 & $110k Academy Lv 4 cleanly with curve softening", TestEconomyFacilityScaling);
            RunTest("Zero/negative costs stay safe and rounding hits $500/$100 increments", TestEconomyZeroAndRounding);
            RunTest("Player salary curve matches realistic T2/T1.5/Superstar tiers and semi-pro scaling", TestEconomySalaryCurveRealism);
            RunTest("Washed overpay ratchet capped at 1.25x fair value & staff salaries scaled cleanly", TestEconomySalaryOverpayRatchetFixAndStaff);

            Console.WriteLine("\n--- StaffStabilityLogic ---");
            RunTest("Coach sack weekly chance is strictly monotonic and enforces honeymoon", TestStaffCoachSackCurveAndHoneymoon);
            RunTest("Role skill average covers all 6 roles including HeadOfAcademy and Scout", TestStaffRoleSkillAverageAllRoles);
            RunTest("Random AI release only targets long-tenured underqualified support staff", TestStaffReleaseQualificationAndTenure);
            RunTest("Filled-role replacement hunt honors retirement/expiry, tenure, and 0.00025 roll", TestStaffHuntReplacementRules);
            RunTest("AI poaching guard blocks 6-17m lateral moves & permits step-ups/expiries", TestStaffPoachingGuard);
            RunTest("Upgrade gate blocks lateral/downgrades and approves clear skill/potential gains", TestStaffUpgradeGate);
            RunTest("Candidate scoring weights role skill, free-agent preference, and poach friction", TestStaffCandidateScoring);

            Console.WriteLine("\n--- GodModeObserver ---");
            RunTest("Target date calculation handles Days, Dec->Jan EndOfMonth, EndOfSeason, and leap years", TestObserverTargetDates);
            RunTest("Pause trigger evaluation enforces priority ordering cleanly", TestObserverPausePriorities);
            RunTest("GOTV spectator lead routing never enters Speech, Tactics, or Call screens", TestObserverSpectatorRouting);
            RunTest("Observer email auto-dismiss preserves employed mail and applied job offers", TestObserverEmailDismissal);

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

        private static void TestIgsCoreContinuityWithRosterSwaps()
        {
            var state = new IgsSaveState();
            var cfg = MakeStandardIgsConfig();

            IgsLogic.RecordEligibleTournamentResult(state, cfg, 1, 6, "IEM Katowice", 2026, 2, true, 10, "MOUZ", 20, "FaZe",
                new List<int> { 1, 2, 3, 4, 5 }, new List<string> { "p1", "p2", "p3", "p4", "p5" });
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 2, 54, "EPL S23", 2026, 3, false, 10, "MOUZ", 20, "FaZe",
                new List<int> { 1, 2, 3, 4, 6 }, new List<string> { "p1", "p2", "p3", "p4", "p6" });
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 3, 56, "IEM Dallas", 2026, 5, false, 10, "MOUZ", 20, "FaZe",
                new List<int> { 1, 2, 3, 7, 6 }, new List<string> { "p1", "p2", "p3", "p7", "p6" });
            var clinch = IgsLogic.RecordEligibleTournamentResult(state, cfg, 4, 54, "EPL S24", 2026, 9, false, 10, "MOUZ", 20, "FaZe",
                new List<int> { 1, 2, 3, 7, 8 }, new List<string> { "p1", "p2", "p3", "p7", "p8" });

            Assert(clinch.GrandSlamWon, "4 wins keeping 3/5 core [1,2,3] clinches Grand Slam");
            Assert(clinch.WinningPlayerIds.SequenceEqual(new[] { 1, 2, 3, 7, 8 }), "winning player IDs stored on outcome");
            Assert(state.completedSeasons[0].winningPlayerNames.SequenceEqual(new[] { "p1", "p2", "p3", "p7", "p8" }), "winning player names persisted on season record");

            var (_, paragraphs) = IgsLogic.BuildGrandSlamEmailContent(clinch, state.currentSeason, true);
            Assert(paragraphs.Any(p => p.Contains("Winning Core:") && p.Contains("p1") && p.Contains("p8")), "email includes winning core");
        }

        private static void TestIgsCoreRebuildResetsProgressAndBlocksFalseSpoiler()
        {
            var state = new IgsSaveState();
            var cfg = MakeStandardIgsConfig();

            // Team 10 wins 3 events with [1,2,3,4,5]
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 1, 6, "IEM Katowice", 2026, 2, true, 10, "Vitality", 20, "FaZe",
                new List<int> { 1, 2, 3, 4, 5 }, new List<string> { "a", "b", "c", "d", "e" });
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 2, 54, "EPL S23", 2026, 3, false, 10, "Vitality", 20, "FaZe",
                new List<int> { 1, 2, 3, 4, 5 }, new List<string> { "a", "b", "c", "d", "e" });
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 3, 56, "IEM Dallas", 2026, 5, false, 10, "Vitality", 20, "FaZe",
                new List<int> { 1, 2, 3, 4, 5 }, new List<string> { "a", "b", "c", "d", "e" });

            // Rebuild: only 2 players [1,2] remain!
            var rebuiltRoster = new List<int> { 1, 2, 6, 7, 8 };
            var standings = IgsLogic.GetActiveStandings(
                state, cfg,
                new Dictionary<int, List<int>> { { 10, rebuiltRoster } },
                new Dictionary<int, string> { { 10, "Vitality" } });
            AssertEqual(0, standings.Count, "rebuilt org (<3 core) drops out of active standings");

            // Rebuilt Vitality loses a final -> NO false Spoiler Bonus
            var lossOut = IgsLogic.RecordEligibleTournamentResult(state, cfg, 4, 54, "EPL S24", 2026, 9, false, 20, "FaZe", 10, "Vitality",
                new List<int> { 21, 22, 23, 24, 25 }, null, rebuiltRoster);
            Assert(!lossOut.SpoilerBonusTriggered, "rebuilt org losing final must NOT trigger spoiler bonus");

            // Rebuilt Vitality wins a 4th event -> resets to 1/4 instead of clinching
            var winOut = IgsLogic.RecordEligibleTournamentResult(state, cfg, 5, 56, "IEM Cologne", 2026, 10, false, 10, "Vitality", 20, "FaZe",
                rebuiltRoster, new List<string> { "a", "b", "f", "g", "h" });
            Assert(!winOut.GrandSlamWon, "rebuilt org winning 4th event must NOT clinch");
            var post = IgsLogic.GetActiveStandings(state, cfg,
                new Dictionary<int, List<int>> { { 10, rebuiltRoster } },
                new Dictionary<int, string> { { 10, "Vitality" } });
            AssertEqual(1, post.Single(s => s.TeamId == 10).ActiveWins, "rebuilt org resets to 1/4");
        }

        private static void TestIgsCoreTransferCarriesToNewOrg()
        {
            var state = new IgsSaveState();
            var cfg = MakeStandardIgsConfig();

            // Core [1,2,3] wins 2 events under Team 10
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 1, 6, "IEM Katowice", 2026, 2, true, 10, "OldOrg", 30, "G2",
                new List<int> { 1, 2, 3, 4, 5 }, new List<string> { "p1", "p2", "p3", "p4", "p5" });
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 2, 54, "EPL S23", 2026, 3, false, 10, "OldOrg", 30, "G2",
                new List<int> { 1, 2, 3, 4, 5 }, new List<string> { "p1", "p2", "p3", "p4", "p5" });

            // Core [1,2,3] moves to Team 20!
            var rosters = new Dictionary<int, List<int>>
            {
                { 10, new List<int> { 4, 5, 90, 91, 92 } },
                { 20, new List<int> { 1, 2, 3, 10, 11 } }
            };
            var names = new Dictionary<int, string> { { 10, "OldOrg" }, { 20, "NewOrg" } };

            var standings = IgsLogic.GetActiveStandings(state, cfg, rosters, names);
            AssertEqual(1, standings.Count, "only NewOrg remains eligible");
            AssertEqual(20, standings[0].TeamId, "NewOrg inherits the 2 wins");
            AssertEqual(2, standings[0].ActiveWins, "2/4 active wins carried over");

            // 2 more wins under NewOrg clinch IGS!
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 3, 56, "IEM Dallas", 2026, 5, false, 20, "NewOrg", 30, "G2",
                new List<int> { 1, 2, 3, 10, 11 }, new List<string> { "p1", "p2", "p3", "p10", "p11" });
            var clinch = IgsLogic.RecordEligibleTournamentResult(state, cfg, 4, 54, "EPL S24", 2026, 9, false, 20, "NewOrg", 30, "G2",
                new List<int> { 1, 2, 3, 10, 11 }, new List<string> { "p1", "p2", "p3", "p10", "p11" });
            Assert(clinch.GrandSlamWon, "transferred 3-player core clinches IGS under NewOrg");
            AssertEqual(20, clinch.GrandSlamWinnerTeamId, "NewOrg credited as winning org");
        }

        private static void TestIgsCoreTrackingDisabledFallsBackToOrg()
        {
            var state = new IgsSaveState();
            var cfg = MakeStandardIgsConfig();
            cfg.trackByPlayerCore = false;

            IgsLogic.RecordEligibleTournamentResult(state, cfg, 1, 6, "IEM Katowice", 2026, 2, true, 10, "OrgA", 20, "OrgB",
                new List<int> { 1, 2, 3, 4, 5 });
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 2, 54, "EPL S23", 2026, 3, false, 10, "OrgA", 20, "OrgB",
                new List<int> { 1, 2, 3, 4, 5 });
            IgsLogic.RecordEligibleTournamentResult(state, cfg, 3, 56, "IEM Dallas", 2026, 5, false, 10, "OrgA", 20, "OrgB",
                new List<int> { 1, 2, 3, 4, 5 });
            var clinch = IgsLogic.RecordEligibleTournamentResult(state, cfg, 4, 54, "EPL S24", 2026, 9, false, 10, "OrgA", 20, "OrgB",
                new List<int> { 50, 51, 52, 53, 54 });

            Assert(clinch.GrandSlamWon, "org-only mode ignores full 5-player roster swap");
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

            // Custom high-acc sniper cap & realistic HS% & Fight Round 2 bolt carryover reset
            Assert(Math.Abs(MatchBalanceLogic.ComputeBaseHitChanceCap(false, 54f) - 0.80f) < 0.001f, "non-sniper cap stays 0.80");
            Assert(Math.Abs(MatchBalanceLogic.ComputeBaseHitChanceCap(true, 36f) - 0.80f) < 0.001f, "vanilla 36-acc sniper cap = 0.80");
            float awp54Cap = MatchBalanceLogic.ComputeBaseHitChanceCap(true, 54f);
            Assert(awp54Cap > 0.87f && awp54Cap <= 0.90f, $"custom 54-acc AWP cap in (0.87, 0.90] (got {awp54Cap})");
            Assert(Math.Abs(MatchBalanceLogic.ComputeHeadshotRatio(0f, false) - 0.50f) < 0.001f, "rifler base HS ratio = 0.50");
            Assert(MatchBalanceLogic.ComputeHeadshotRatio(0f, true) < 0.12f, "sniper base HS ratio < 0.12");
            Assert(Math.Abs(MatchBalanceLogic.CapFightRound2ShotCooldown(1.18f) - 0.25f) < 0.001f, "AWP bolt carryover capped to 0.25");
            Assert(Math.Abs(MatchBalanceLogic.CapFightRound2ShotCooldown(0.15f) - 0.15f) < 0.001f, "normal reaction timer untouched");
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
            float defSniper = MatchBalanceLogic.ComputeQuickSimCoverChance(10f, 10f, 10f, false, true, 5f, true, isSniper: true);
            float defTrainB = MatchBalanceLogic.ComputeQuickSimCoverChance(10f, 10f, 10f, false, true, 2f, true);
            float defAnubisB = MatchBalanceLogic.ComputeQuickSimCoverChance(10f, 10f, 10f, false, true, 10f, true);

            Assert(defMirage > atkCover, $"defender cover ({defMirage}) > attacker ({atkCover})");
            Assert(defSniper > defMirage, $"sniper cover ({defSniper}) > non-sniper ({defMirage})");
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

            Assert(Math.Abs(mirDef - 2.55f) < 0.001f && mirAtk == 0f, $"neutral pre-plant CT hold ~2.55 ({mirDef}, {mirAtk})");
            Assert(trnDef > mirDef && trnAtk == 0f, $"Train CT hold ({trnDef}) > Mirage ({mirDef})");
            Assert(dustBDef <= 2.55f + 2.6f * 1.05f + 0.01f, $"Dust2 B=1 CT outlier capped cleanly ({dustBDef})");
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
            Assert(Math.Abs(MatchBalanceLogic.ComputeQuickSimSniperDistanceScale(true) - 0.22f) < 0.001f, "Quick Sim sniper distance scale = 0.22");
            Assert(Math.Abs(MatchBalanceLogic.ComputeQuickSimSniperDistanceScale(false) - 0.20f) < 0.001f, "2D sniper distance scale = 0.20");
            Assert(Math.Abs(MatchBalanceLogic.ComputeQuickSimWeaponDistanceScale(true, false, true) - 0.55f) < 0.001f, "Quick Sim pistol/smg distance scale = 0.55");
            Assert(Math.Abs(MatchBalanceLogic.ComputeQuickSimWeaponDistanceScale(false, false, true) - 1.0f) < 0.001f, "2D pistol/smg distance scale = 1.0");
            Assert(Math.Abs(MatchBalanceLogic.ComputeQuickSimWeaponDistanceScale(true, true, false) - 0.22f) < 0.001f, "Quick Sim sniper distance scale via unified helper = 0.22");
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

        private static void Test2DUtilityHoardingFix()
        {
            Assert(Math.Abs(MatchBalanceLogic.Compute2DUtilityLeftTimingScore(10f) - 1.0f) < 0.001f, "10 smokes/mollies -> 1.0");
            Assert(Math.Abs(MatchBalanceLogic.Compute2DUtilityLeftTimingScore(5f) - 0.5f) < 0.001f, "5 smokes/mollies -> 0.5");
            Assert(Math.Abs(MatchBalanceLogic.Compute2DUtilityLeftTimingScore(0f) - 0.0f) < 0.001f, "0 smokes/mollies -> 0.0");
            Assert(Math.Abs(MatchBalanceLogic.Compute2DUtilityLeftTimingScore(15f) - 1.0f) < 0.001f, "Clamped <= 1.0");
        }

        private static void Test2DOffensiveUtilityCatch22Fix()
        {
            float boosted = MatchBalanceLogic.Compute2DOffensiveUtilityThrowScore(
                vanillaScore: -3.5f, timingScore: 0.7f, utilityTimeBias: 0.4f,
                alreadyThrownDivider: 1f, throwersAssigned: 0, isPlaybook: false, isOffensiveIntention: true);
            Assert(boosted > 0f, $"Fresh unspotted offensive throw allowed (got {boosted})");

            float ffBlocked = MatchBalanceLogic.Compute2DOffensiveUtilityThrowScore(
                vanillaScore: -1000f, timingScore: 0.9f, utilityTimeBias: 0.2f,
                alreadyThrownDivider: 1f, throwersAssigned: 0, isPlaybook: false, isOffensiveIntention: true);
            AssertEqual(-1000f, ffBlocked, "Friendly-fire LOS block preserved");

            float alreadyAssigned = MatchBalanceLogic.Compute2DOffensiveUtilityThrowScore(
                vanillaScore: -2.0f, timingScore: 0.7f, utilityTimeBias: 0.4f,
                alreadyThrownDivider: 1f, throwersAssigned: 1, isPlaybook: false, isOffensiveIntention: true);
            AssertEqual(-2.0f, alreadyAssigned, "No spam when thrower already assigned");

            float alreadyThrown = MatchBalanceLogic.Compute2DOffensiveUtilityThrowScore(
                vanillaScore: -2.0f, timingScore: 0.7f, utilityTimeBias: 0.4f,
                alreadyThrownDivider: 2.0f, throwersAssigned: 0, isPlaybook: false, isOffensiveIntention: true);
            AssertEqual(-2.0f, alreadyThrown, "No spam when already thrown");
        }

        private static void Test2DSpottedEnemyTargetingProbability()
        {
            Assert(MatchBalanceLogic.ShouldTargetSpottedEnemyTile(0f, 0.49f), "0 overview hits at 0.49 (min 0.50)");
            Assert(!MatchBalanceLogic.ShouldTargetSpottedEnemyTile(0f, 0.51f), "0 overview misses at 0.51");
            Assert(MatchBalanceLogic.ShouldTargetSpottedEnemyTile(1f, 0.84f), "1.0 overview hits at 0.84 (max 0.85)");
            Assert(!MatchBalanceLogic.ShouldTargetSpottedEnemyTile(1f, 0.86f), "1.0 overview misses at 0.86");
        }

        private static void TestMetaStratBuilderAttackAndDefense()
        {
            var zones = new List<MapZoneInfo>
            {
                new MapZoneInfo
                {
                    ZoneName = "A_Site", Lane = 0, YScore = 10, IsBombSite = true,
                    UtilityPoints = new List<UtilityPointInfo>
                    {
                        new UtilityPointInfo { ZoneName = "A_Site", TileX = 1, TileY = 1, TileNumber = 1 },
                        new UtilityPointInfo { ZoneName = "A_Site", TileX = 2, TileY = 1, TileNumber = 2 },
                        new UtilityPointInfo { ZoneName = "A_Site", TileX = 3, TileY = 1, TileNumber = 3 }
                    }
                },
                new MapZoneInfo
                {
                    ZoneName = "A_Main", Lane = 0, YScore = 5, IsContestedEarly = true,
                    UtilityPoints = new List<UtilityPointInfo>
                    {
                        new UtilityPointInfo { ZoneName = "A_Main", TileX = 4, TileY = 2, TileNumber = 1 }
                    }
                },
                new MapZoneInfo
                {
                    ZoneName = "B_Site", Lane = 1, YScore = 10, IsBombSite = true,
                    UtilityPoints = new List<UtilityPointInfo>
                    {
                        new UtilityPointInfo { ZoneName = "B_Site", TileX = 10, TileY = 1, TileNumber = 1 },
                        new UtilityPointInfo { ZoneName = "B_Site", TileX = 11, TileY = 1, TileNumber = 2 },
                        new UtilityPointInfo { ZoneName = "B_Site", TileX = 12, TileY = 1, TileNumber = 3 }
                    }
                },
                new MapZoneInfo
                {
                    ZoneName = "B_Main", Lane = 1, YScore = 5, IsTransition = true,
                    UtilityPoints = new List<UtilityPointInfo>
                    {
                        new UtilityPointInfo { ZoneName = "B_Main", TileX = 13, TileY = 2, TileNumber = 1 }
                    }
                },
                new MapZoneInfo
                {
                    ZoneName = "Mid", Lane = 2, YScore = 7, IsMidControl = true, IsContestedEarly = true,
                    UtilityPoints = new List<UtilityPointInfo>
                    {
                        new UtilityPointInfo { ZoneName = "Mid", TileX = 6, TileY = 5, TileNumber = 1 },
                        new UtilityPointInfo { ZoneName = "Mid", TileX = 7, TileY = 5, TileNumber = 2 }
                    }
                },
                new MapZoneInfo { ZoneName = "T_Spawn", Lane = 2, SpawnStatus = 0 }
            };

            var atk = MetaStratBuilder.BuildMetaStrats(zones, attacking: true);
            var def = MetaStratBuilder.BuildMetaStrats(zones, attacking: false);
            AssertEqual(5, atk.Count, "5 Attack strats");
            AssertEqual(5, def.Count, "5 Defense strats");

            foreach (var strat in atk.Concat(def))
            {
                Assert(strat.Instructions.Any(i => !i.IsUtility), $"{strat.Name} has player instructions");
                Assert(strat.Instructions.Any(i => i.IsUtility), $"{strat.Name} has utility instructions");
                foreach (var grp in strat.Instructions.Where(i => !i.IsUtility).GroupBy(i => i.Step))
                {
                    AssertEqual(5, grp.Sum(i => i.NumberOfPlayers), $"{strat.Name} step {grp.Key} assigns 5 players");
                }
            }

            // Graceful fallback for maps without a Mid zone
            var noMid = zones.Where(z => z.Lane != 2).ToList();
            var atkNoMid = MetaStratBuilder.BuildMetaStrats(noMid, attacking: true);
            var defNoMid = MetaStratBuilder.BuildMetaStrats(noMid, attacking: false);
            AssertEqual(5, atkNoMid.Count, "5 Attack strats without Mid");
            AssertEqual(5, defNoMid.Count, "5 Defense strats without Mid");
        }

        private static void TestIglTacticalImpactExecutionAndAura()
        {
            float eliteSolo = MatchBalanceLogic.ComputeIglCallingRating(19f, 18f, 18f, 0f, 0f, 0f, false);
            float eliteWithCo = MatchBalanceLogic.ComputeIglCallingRating(19f, 18f, 18f, 16f, 15f, 16f, true);
            float eliteWithWeakSec = MatchBalanceLogic.ComputeIglCallingRating(19f, 18f, 18f, 6f, 6f, 6f, true);
            Assert(eliteSolo > 18f, $"elite solo IGL rating > 18 (got {eliteSolo})");
            Assert(eliteWithCo < eliteSolo && eliteWithCo > 17f, $"elite IGL + strong Co-IGL stays > 17 (got {eliteWithCo})");
            Assert(eliteWithCo > eliteWithWeakSec, "strong Co-IGL beats weak Co-IGL");

            float eliteMult = MatchBalanceLogic.ComputeIglExecutionMultiplier(eliteSolo, 0.80f);
            float neutralMult = MatchBalanceLogic.ComputeIglExecutionMultiplier(10.5f, 0.42f);
            float pugMult = MatchBalanceLogic.ComputeIglExecutionMultiplier(5.5f, 0.18f);
            float extremeHigh = MatchBalanceLogic.ComputeIglExecutionMultiplier(30f, 2.0f);
            float extremeLow = MatchBalanceLogic.ComputeIglExecutionMultiplier(0f, -1.0f);

            Assert(eliteMult >= 1.04f && eliteMult <= 1.055f, $"elite IGL mult ~1.04-1.055 (got {eliteMult})");
            Assert(Math.Abs(neutralMult - 1.000f) < 0.0001f, $"neutral IGL mult = 1.000 (got {neutralMult})");
            Assert(pugMult >= 0.955f && pugMult <= 0.975f, $"no-IGL PUG mult ~0.955-0.975 (got {pugMult})");
            Assert(Math.Abs(extremeHigh - 1.055f) < 0.0001f, "upper clamp = 1.055");
            Assert(Math.Abs(extremeLow - 0.955f) < 0.0001f, "lower clamp = 0.955");
        }

        private static void TestIglOverviewFastRotateAndMoodShield()
        {
            float lowOv = MatchBalanceLogic.ComputeEnhancedOverviewPower(0.45f, 0.20f);
            float highOv = MatchBalanceLogic.ComputeEnhancedOverviewPower(0.45f, 0.80f);
            float minOv = MatchBalanceLogic.ComputeEnhancedOverviewPower(0f, 0f);
            float maxOv = MatchBalanceLogic.ComputeEnhancedOverviewPower(1f, 2f);
            Assert(highOv > lowOv, $"enhanced overview rises with decisionPower ({highOv} > {lowOv})");
            Assert(Math.Abs(minOv - 0.05f) < 0.0001f, $"overview floor = 0.05 (got {minOv})");
            Assert(Math.Abs(maxOv - 1.00f) < 0.0001f, $"overview ceiling = 1.00 (got {maxOv})");

            float rotHigh = MatchBalanceLogic.ComputeIglFastRotateBonus(0.75f);
            float rotMid = MatchBalanceLogic.ComputeIglFastRotateBonus(0.42f);
            float rotLow = MatchBalanceLogic.ComputeIglFastRotateBonus(0.15f);
            Assert(rotHigh > 0f && rotHigh <= 0.18f, $"high decisionPower boosts fast-rotate (got {rotHigh})");
            Assert(Math.Abs(rotMid) < 0.0001f, $"neutral decisionPower = 0 bonus (got {rotMid})");
            Assert(rotLow < 0f && rotLow >= -0.12f, $"low decisionPower penalizes fast-rotate (got {rotLow})");

            float shield20 = MatchBalanceLogic.ComputeIglLossMoodShield(20f);
            float shieldMid = MatchBalanceLogic.ComputeIglLossMoodShield(10.5f);
            float shield1 = MatchBalanceLogic.ComputeIglLossMoodShield(1f);
            Assert(Math.Abs(shield20 - 0.65f) < 0.0001f, $"leadership 20 mood shield = 0.65 (got {shield20})");
            Assert(Math.Abs(shieldMid - 1.00f) < 0.0001f, $"leadership 10.5 mood shield = 1.00 (got {shieldMid})");
            Assert(Math.Abs(shield1 - 1.15f) < 0.0001f, $"leadership 1 mood shield = 1.15 (got {shield1})");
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

        private static void TestShotgunCatalogIntegrity()
        {
            var specs = ShotgunLogic.GetAllSpecs();
            AssertEqual(4, specs.Count, "4 shotguns registered");
            Assert(ShotgunLogic.IsShotgun(29) && ShotgunLogic.IsShotgun(32), "IDs 29-32 recognized");
            Assert(!ShotgunLogic.IsShotgun(28) && !ShotgunLogic.IsShotgun(33), "Adjacent IDs rejected");
            foreach (var s in specs)
            {
                AssertEqual(900, s.KillReward, $"{s.Name} has $900 kill reward");
                Assert(s.Price >= 1050 && s.Price <= 2000, $"{s.Name} price sane");
            }
            AssertEqual(3, ShotgunLogic.GetSpec(ShotgunLogic.Xm1014Id).Tier, "XM1014 is Tier 3 for rifle upgrade compatibility");
            AssertEqual(1, ShotgunLogic.GetSpec(ShotgunLogic.Mag7Id).Availability, "MAG-7 is CT-only");
            AssertEqual(0, ShotgunLogic.GetSpec(ShotgunLogic.SawedOffId).Availability, "Sawed-Off is T-only");
        }

        private static void TestShotgunPelletDistanceCurve()
        {
            int mag7CloseHs = ShotgunLogic.ComputeShotgunDamage(ShotgunLogic.Mag7Id, true, true, true, 5f);
            int mag7LongBody = ShotgunLogic.ComputeShotgunDamage(ShotgunLogic.Mag7Id, false, true, true, 26f);
            int novaUnarmored = ShotgunLogic.ComputeShotgunDamage(ShotgunLogic.NovaId, false, false, false, 6f);
            int novaArmored = ShotgunLogic.ComputeShotgunDamage(ShotgunLogic.NovaId, false, true, true, 6f);
            int sawedLong = ShotgunLogic.ComputeShotgunDamage(ShotgunLogic.SawedOffId, false, true, true, 26f);

            float qsDist = 12f * ShotgunLogic.ComputeQuickSimShotgunDistanceScale();
            int mag7QsBody = ShotgunLogic.ComputeShotgunDamage(ShotgunLogic.Mag7Id, false, true, true, qsDist);
            int sawedQsBody = ShotgunLogic.ComputeShotgunDamage(ShotgunLogic.SawedOffId, false, true, true, qsDist);

            Assert(mag7CloseHs >= 100, $"MAG-7 point-blank headshot kills armored enemy (got {mag7CloseHs})");
            Assert(mag7QsBody >= 100, $"MAG-7 Quick Sim mean-duel body kills armored enemy (got {mag7QsBody} at {qsDist:F2}u)");
            Assert(sawedQsBody >= 100, $"Sawed-Off Quick Sim mean-duel body kills armored enemy (got {sawedQsBody} at {qsDist:F2}u)");
            Assert(mag7LongBody <= 20, $"MAG-7 long-range body shoots confetti (got {mag7LongBody})");
            Assert(novaUnarmored >= 100 && novaArmored < 65, $"Nova shreds unarmored ({novaUnarmored}) vs armored ({novaArmored})");
            Assert(sawedLong <= 15, $"Sawed-Off long-range is tiny (got {sawedLong})");
        }

        private static void TestShotgunHitChanceCurve()
        {
            float closeMult = ShotgunLogic.ComputeShotgunHitChanceMultiplier(ShotgunLogic.Mag7Id, 4f);
            float longMult = ShotgunLogic.ComputeShotgunHitChanceMultiplier(ShotgunLogic.Mag7Id, 28f);
            Assert(closeMult > 1.10f, $"Close hit multiplier > 1.10 (got {closeMult})");
            Assert(longMult < 0.50f, $"Long hit multiplier < 0.50 (got {longMult})");
        }

        private static void TestShotgunProBuySelector()
        {
            // Full buy non-anchor always buys rifle
            AssertEqual(0, ShotgunLogic.SelectShotgunIdForBuy(false, false, 3500, 8, false, 1f, 0.01f, 0.1f), "CT non-anchor buys rifle on full buy");
            AssertEqual(0, ShotgunLogic.SelectShotgunIdForBuy(true, false, 3500, 8, false, 1f, 0.01f, 0.1f), "T buys rifle on full buy");
            // Sniper never buys shotgun
            AssertEqual(0, ShotgunLogic.SelectShotgunIdForBuy(false, true, 1500, 8, true, 1f, 0.01f, 0.1f), "AWPer never buys shotgun");
            // Mult=0 disables buys completely
            AssertEqual(0, ShotgunLogic.SelectShotgunIdForBuy(false, false, 1500, 8, true, 0f, 0.01f, 0.1f), "Mult=0 disables buys");
            // CT force-buy anchor picks MAG-7 / XM1014
            AssertEqual(ShotgunLogic.Mag7Id, ShotgunLogic.SelectShotgunIdForBuy(false, false, 1400, 8, true, 1f, 0.10f, 0.2f), "CT anchor buys MAG-7 at $1400");
            AssertEqual(ShotgunLogic.Xm1014Id, ShotgunLogic.SelectShotgunIdForBuy(false, false, 2100, 8, true, 1f, 0.10f, 0.1f), "CT anchor buys XM1014 at $2100");
            // FAMAS / Galil budget protection
            AssertEqual(0, ShotgunLogic.SelectShotgunIdForBuy(true, false, 1850, 8, false, 1f, 0.01f, 0.5f), "T buys Galil instead of shotgun at $1850");
            AssertEqual(0, ShotgunLogic.SelectShotgunIdForBuy(false, false, 2100, 8, true, 1f, 0.20f, 0.1f), "CT anchor prefers FAMAS most of the time at $2100");
            AssertEqual(ShotgunLogic.Mag7Id, ShotgunLogic.SelectShotgunIdForBuy(false, false, 1950, 8, false, 1f, 0.03f, 0.2f), "CT non-anchor low roll at $1950 buys MAG-7");
            // T force-buy never gets MAG-7, CT never gets Sawed-Off
            int tPick = ShotgunLogic.SelectShotgunIdForBuy(true, false, 1500, 8, false, 1f, 0.05f, 0.8f);
            Assert(tPick == ShotgunLogic.SawedOffId, $"T picks Sawed-Off at high variant (got {tPick})");
            int ctPick = ShotgunLogic.SelectShotgunIdForBuy(false, false, 1200, 8, true, 1f, 0.05f, 0.9f);
            Assert(ctPick == ShotgunLogic.NovaId, $"CT picks Nova at $1200 (got {ctPick})");
            // Carried shotgun upgrade policy
            Assert(ShotgunLogic.ShouldUpgradeCarriedShotgun(true, ShotgunLogic.Mag7Id, 3900, false, true), "CT upgrades MAG-7 at $3900");
            Assert(!ShotgunLogic.ShouldUpgradeCarriedShotgun(true, ShotgunLogic.Mag7Id, 3899, false, true), "CT keeps MAG-7 below $3900");
            Assert(ShotgunLogic.ShouldUpgradeCarriedShotgun(true, ShotgunLogic.SawedOffId, 3700, true, false), "T upgrades Sawed-Off at $3700");
            Assert(!ShotgunLogic.ShouldUpgradeCarriedShotgun(true, ShotgunLogic.Xm1014Id, 4000, false, true), "CT close-anchor keeps XM1014 at $4000");
            Assert(ShotgunLogic.ShouldUpgradeCarriedShotgun(true, ShotgunLogic.Xm1014Id, 4400, false, true), "CT close-anchor upgrades XM1014 at $4400");
            Assert(!ShotgunLogic.ShouldUpgradeCarriedShotgun(false, ShotgunLogic.Mag7Id, 5000, false, true), "No upgrade on non-full-buy round");
        }

        private static void TestHostPoolExcludesBlockedNationsAndRepeats()
        {
            var excluded = MajorAndHostPoolLogic.ParseExcludedNationIds(null);
            Assert(excluded.Contains(82) && excluded.Contains(12) && excluded.Contains(99), "Russia, Belarus, Ukraine excluded by default");

            // 200 rolls across major/non-major must never pick blocked nations
            for (int i = 0; i < 200; i++)
            {
                double r = (i * 0.37123) % 1.0;
                double regR = (i * 0.1931) % 1.0;
                var picked = MajorAndHostPoolLogic.PickHostCity(i % 2 == 0, null, null, excluded, null, r, regR);
                Assert(!excluded.Contains(picked.NationId), $"Picked nation {picked.NationId} ({picked.CityName}) must not be excluded");
            }

            // insideRegion stays inside Americas (1)
            for (int i = 0; i < 30; i++)
            {
                var picked = MajorAndHostPoolLogic.PickHostCity(false, 1, null, excluded, null, i / 30.0, 0.1);
                AssertEqual(1, picked.Region, $"insideRegion=1 picked Americas city ({picked.CityName})");
            }

            // Recent cities avoided when alternatives exist
            var custom = MajorAndHostPoolLogic.ParseHostCityPoolCsv("27:Copenhagen, 34:Paris");
            AssertEqual(2, custom.Count, "Custom CSV parsed 2 entries");
            var avoidCph = MajorAndHostPoolLogic.PickHostCity(true, null, custom, excluded, new[] { "Copenhagen" }, 0.0, 0.1);
            AssertEqual("Paris", avoidCph.CityName, "Avoids recently used Copenhagen");
        }

        private static void TestDynamicMajorNamingOrganizers()
        {
            // China (20, region 2) strongly favors Perfect World
            int pwCount = 0;
            for (int i = 0; i < 40; i++)
            {
                var spec = MajorAndHostPoolLogic.PickMajorOrganizer(20, 2, "", null, i / 40.0);
                if (spec.Name == "Perfect World") pwCount++;
            }
            Assert(pwCount >= 18, $"China Majors heavily prefer Perfect World (got {pwCount}/40)");

            // USA (102, region 1) allows ELEAGUE/MLG/BLAST.tv
            var usaOrgs = new HashSet<string>();
            for (int i = 0; i < 100; i++)
            {
                usaOrgs.Add(MajorAndHostPoolLogic.PickMajorOrganizer(102, 1, "", null, i / 100.0).Name);
            }
            Assert(usaOrgs.Contains("ELEAGUE") && usaOrgs.Contains("MLG") && usaOrgs.Contains("BLAST.tv"), "USA pool includes ELEAGUE, MLG, BLAST.tv");

            // Never repeats lastOrganizer back-to-back
            for (int i = 0; i < 20; i++)
            {
                var spec = MajorAndHostPoolLogic.PickMajorOrganizer(27, 0, "PGL", null, i / 20.0);
                Assert(spec.Name != "PGL", $"Should not repeat PGL back-to-back (got {spec.Name})");
            }

            // Formats Major name & {organizer} token cleanly
            var pgl = MajorAndHostPoolLogic.DefaultMajorOrganizers.First(o => o.Name == "PGL");
            AssertEqual("PGL Major Copenhagen 2027", MajorAndHostPoolLogic.FormatMajorName(pgl, "Copenhagen", 2027), "PGL Major format");

            var rule = new TournamentNamingRule { template = 9, pattern = "{organizer} {city} Major {year}" };
            AssertEqual("BLAST.tv Austin Major 2027",
                TournamentNameFormatter.FormatTournamentName(rule, "Major", "Austin", "USA", 2027, true, 1, "BLAST.tv"),
                "{organizer} token formatted");

            // Upgrade detection
            Assert(MajorAndHostPoolLogic.ShouldUseDynamicMajorNaming(new TournamentNamingRule { pattern = "{city} Major {year}" }), "Generic {city} Major {year} upgrades");
            Assert(!MajorAndHostPoolLogic.ShouldUseDynamicMajorNaming(new TournamentNamingRule { pattern = "{name} Season {edition}" }), "Custom non-Major pattern preserved");
            Assert(MajorAndHostPoolLogic.IsGenericCityMajorName("Cologne Major 2027", "Cologne", 2027), "Detects generic city major name");
            Assert(!MajorAndHostPoolLogic.IsGenericCityMajorName("PGL Major Cologne 2027", "Cologne", 2027), "Leaves already-branded Major alone");
        }

        private static void TestStickerMoneyPoolUnlocker()
        {
            var scaled = MajorAndHostPoolLogic.ResolveStickerPoolRange(6_500_000, 7_000_000, 10f, 0, 0);
            AssertEqual(65_000_000, scaled.low, "10x multiplier low = $65M");
            AssertEqual(70_000_000, scaled.high, "10x multiplier high = $70M");

            var paris = MajorAndHostPoolLogic.ResolveStickerPoolRange(6_500_000, 7_000_000, 1f, 70_000_000, 110_000_000);
            AssertEqual(70_000_000, paris.low, "Paris override low = $70M");
            AssertEqual(110_000_000, paris.high, "Paris override high = $110M");

            var clamped = MajorAndHostPoolLogic.ResolveStickerPoolRange(6_500_000, 7_000_000, 500f, 0, 0);
            AssertEqual(MajorAndHostPoolLogic.MaxSafeStickerMoney, clamped.low, "Overflow clamped to $2B");
            AssertEqual(MajorAndHostPoolLogic.MaxSafeStickerMoney, clamped.high, "Overflow clamped to $2B");
        }

        private static void TestDynamicMajorOrganizerRulesAndIgs()
        {
            var defaults = MajorAndHostPoolLogic.CreateDefaultOrganizerRules();
            AssertEqual(10, defaults.Count, "10 default pro TO rules");
            AssertEqual(IgsTiers.Championship, defaults.Single(r => r.name == "IEM").igsTier, "IEM defaults to IGS Championship");
            AssertEqual(IgsTiers.Championship, defaults.Single(r => r.name == "ESL One").igsTier, "ESL One defaults to IGS Championship");
            AssertEqual(IgsTiers.None, defaults.Single(r => r.name == "PGL").igsTier, "PGL defaults to Not IGS");
            AssertEqual(IgsTiers.None, defaults.Single(r => r.name == "BLAST.tv").igsTier, "BLAST.tv defaults to Not IGS");

            // Custom rules: skip disabled, enforce region, avoid back-to-back repeat
            var rules = new List<MajorOrganizerRule>
            {
                new MajorOrganizerRule { name = "IEM", pattern = "IEM {city} Major {year}", weight = 10, igsTier = IgsTiers.Championship, logo = "iem_logo", enabled = true },
                new MajorOrganizerRule { name = "DisabledTO", weight = 999, enabled = false },
                new MajorOrganizerRule { name = "AsiaOnly", weight = 50, allowedRegions = new List<int> { 2 }, igsTier = IgsTiers.None, enabled = true }
            };

            var euPick = MajorAndHostPoolLogic.PickMajorOrganizerRule(rules, 36, 0, "", null, 0.5);
            AssertEqual("IEM", euPick.Name, "EU skips DisabledTO and AsiaOnly -> picks IEM");
            AssertEqual(IgsTiers.Championship, euPick.IgsTier, "Picked IEM carries IGS Championship");
            AssertEqual("iem_logo", euPick.Logo, "Picked IEM carries custom logo");

            var asiaNoRepeat = MajorAndHostPoolLogic.PickMajorOrganizerRule(rules, 20, 2, "IEM", null, 0.5);
            AssertEqual("AsiaOnly", asiaNoRepeat.Name, "Avoids repeating IEM back-to-back in Asia");

            // Priority: per-tournament override > TO rule > template
            AssertEqual(IgsTiers.Eligible, MajorAndHostPoolLogic.ResolveEffectiveIgsTier(IgsTiers.Eligible, IgsTiers.None, IgsTiers.Championship), "Per-tournament override wins");
            AssertEqual(IgsTiers.Championship, MajorAndHostPoolLogic.ResolveEffectiveIgsTier("", IgsTiers.Championship, IgsTiers.None), "TO rule overrides template");
            AssertEqual(IgsTiers.None, MajorAndHostPoolLogic.ResolveEffectiveIgsTier(null, "default", IgsTiers.None), "Default inherits template");
            AssertEqual(IgsTiers.None, MajorAndHostPoolLogic.ResolveEffectiveIgsTier(null, IgsTiers.None, IgsTiers.Championship), "Explicit TO 'none' blocks template championship");
        }

        private static void TestDynamicLogoResolution()
        {
            var avail = new List<string> { "major_base", "blast_major", "pgl", "custom_iem_katowice" };
            var dbLogos = new List<(string TournamentName, string Logo)>
            {
                ("IEM Katowice 2026", "custom_iem_katowice"),
                ("ESL Pro League", "epl_logo")
            };

            AssertEqual("major_base", MajorAndHostPoolLogic.ResolveDynamicLogo("IEM", "default", avail, dbLogos, "major_base"), "'default' keeps template logo");
            AssertEqual("pgl", MajorAndHostPoolLogic.ResolveDynamicLogo("IEM", "pgl", avail, dbLogos, "major_base"), "Explicit logo honored");
            AssertEqual("blast_major", MajorAndHostPoolLogic.ResolveDynamicLogo("BLAST.tv", "auto", avail, dbLogos, "major_base"), "Auto prefers <key>_major texture");
            AssertEqual("pgl", MajorAndHostPoolLogic.ResolveDynamicLogo("PGL", "", avail, dbLogos, "major_base"), "Auto matches exact texture");
            AssertEqual("custom_iem_katowice", MajorAndHostPoolLogic.ResolveDynamicLogo("IEM", "auto", avail, dbLogos, "major_base"), "Auto borrows matching DB tournament logo");
            AssertEqual("major_base", MajorAndHostPoolLogic.ResolveDynamicLogo("ELEAGUE", "auto", avail, dbLogos, "major_base"), "Falls back cleanly when no match exists");

            var label = MajorAndHostPoolLogic.FormatCityReferenceLabel(
                MajorAndHostPoolLogic.DefaultHostCities.First(c => c.CityName == "Copenhagen"), "Denmark");
            Assert(label.Contains("27:Copenhagen") && label.Contains("Denmark") && label.Contains("[MAJOR]"), $"City ref label clean ({label})");
        }

        private static void TestHistoryHallOfFameScoring()
        {
            var goat = new PlayerHistoryEntry
            {
                PlayerId = 1,
                Name = "Goat",
                MajorsWon = 4,
                MajorMvps = 3,
                TotalMvps = 12,
                TotalEvps = 15,
                BigEventTrophies = 10,
                TotalTrophies = 18,
                Top1Count = 3,
                Top20Count = 8,
                BestTop20Rank = 1,
                Top10Maps = 350,
                Top10Rating = 1.28f,
                CareerMaps = 600
            };
            var hof = new PlayerHistoryEntry
            {
                PlayerId = 2,
                Name = "HofStar",
                MajorsWon = 1,
                MajorMvps = 1,
                TotalMvps = 3,
                TotalEvps = 6,
                BigEventTrophies = 3,
                TotalTrophies = 5,
                Top20Count = 3,
                BestTop20Rank = 4,
                Top10Maps = 150,
                Top10Rating = 1.12f,
                CareerMaps = 250
            };
            var legend = new PlayerHistoryEntry
            {
                PlayerId = 3,
                Name = "MajorChamp",
                MajorsWon = 1,
                BigEventTrophies = 2,
                TotalTrophies = 3,
                TotalEvps = 3,
                Top10Maps = 80,
                Top10Rating = 1.05f,
                CareerMaps = 120
            };
            var rookie = new PlayerHistoryEntry
            {
                PlayerId = 4,
                Name = "Rookie",
                CareerMaps = 20,
                Top10Maps = 5,
                Top10Rating = 1.40f
            };

            HistoryLogic.ComputeHallOfFameScore(goat);
            HistoryLogic.ComputeHallOfFameScore(hof);
            HistoryLogic.ComputeHallOfFameScore(legend);
            HistoryLogic.ComputeHallOfFameScore(rookie);

            AssertEqual("IMMORTAL", goat.HallOfFameTier, "4-Major GOAT is IMMORTAL");
            AssertEqual("HALL OF FAME", hof.HallOfFameTier, "Major MVP + Top 20 star is HALL OF FAME");
            AssertEqual("LEGEND", legend.HallOfFameTier, "Major champ + big events is LEGEND");
            AssertEqual("COMPETITOR", rookie.HallOfFameTier, "Tiny sample rookie stays COMPETITOR");
            Assert(goat.HallOfFameScore > hof.HallOfFameScore && hof.HallOfFameScore > legend.HallOfFameScore, "HOF scores strictly ordered");
        }

        private static void TestHistoryLeaderboardSorting()
        {
            var entries = new List<PlayerHistoryEntry>
            {
                new PlayerHistoryEntry { PlayerId = 1, Name = "SmallSample", Top10Maps = 12, Top10Rating = 1.65f, MajorsWon = 0, TotalMvps = 0 },
                new PlayerHistoryEntry { PlayerId = 2, Name = "RealStar", Top10Maps = 120, Top10Rating = 1.24f, MajorsWon = 1, TotalMvps = 4, CareerMaps = 200 },
                new PlayerHistoryEntry { PlayerId = 3, Name = "MajorKing", Top10Maps = 100, Top10Rating = 1.15f, MajorsWon = 3, MajorMvps = 2, TotalMvps = 3, CareerMaps = 350 },
                new PlayerHistoryEntry { PlayerId = 4, Name = "Grinder", Top10Maps = 80, Top10Rating = 1.02f, MajorsWon = 0, TotalTrophies = 8, CareerMaps = 500 }
            };

            var byTop10 = HistoryLogic.RankLeaderboard(entries, LeaderboardCategory.Top10Rating, limit: 10, minTop10Maps: 30);
            AssertEqual(3, byTop10.Count, "SmallSample (<30 top-10 maps) excluded from Top-10 rating leaderboard");
            AssertEqual("RealStar", byTop10[0].Name, "RealStar leads Top-10 rating");

            var byMajors = HistoryLogic.RankLeaderboard(entries, LeaderboardCategory.Majors);
            AssertEqual("MajorKing", byMajors[0].Name, "MajorKing leads Majors");

            var byMvps = HistoryLogic.RankLeaderboard(entries, LeaderboardCategory.Mvps);
            AssertEqual("RealStar", byMvps[0].Name, "RealStar leads MVPs");

            var byTrophies = HistoryLogic.RankLeaderboard(entries, LeaderboardCategory.Trophies);
            AssertEqual("Grinder", byTrophies[0].Name, "Grinder leads Trophies");

            var byMaps = HistoryLogic.RankLeaderboard(entries, LeaderboardCategory.MapsPlayed);
            AssertEqual("Grinder", byMaps[0].Name, "Grinder leads Maps Played");
        }

        private static void TestHistoryEraAndDynastyDetection()
        {
            var trophies = new List<TeamTrophyRecord>
            {
                // Team 1: 3 Majors + 3 Big Events across 20 months -> merged into 1 DYNASTY
                new TeamTrophyRecord { TournamentId = 1, TournamentName = "Major 1", TeamId = 1, TeamName = "AstralisX", Year = 2026, Month = 5, Reputation = 15, IsMajor = true, IsBigEvent = true, RosterNames = new List<string> { "p1", "p2", "p3", "p4", "p5" } },
                new TeamTrophyRecord { TournamentId = 2, TournamentName = "IEM Kato", TeamId = 1, TeamName = "AstralisX", Year = 2026, Month = 8, Reputation = 14, IsMajor = false, IsBigEvent = true, RosterNames = new List<string> { "p1", "p2", "p3", "p4", "p5" } },
                new TeamTrophyRecord { TournamentId = 3, TournamentName = "Major 2", TeamId = 1, TeamName = "AstralisX", Year = 2026, Month = 11, Reputation = 15, IsMajor = true, IsBigEvent = true, RosterNames = new List<string> { "p1", "p2", "p3", "p4", "p5" } },
                new TeamTrophyRecord { TournamentId = 4, TournamentName = "Cologne", TeamId = 1, TeamName = "AstralisX", Year = 2027, Month = 3, Reputation = 14, IsMajor = false, IsBigEvent = true, RosterNames = new List<string> { "p1", "p2", "p3", "p4", "p6" } },
                new TeamTrophyRecord { TournamentId = 5, TournamentName = "Major 3", TeamId = 1, TeamName = "AstralisX", Year = 2027, Month = 10, Reputation = 15, IsMajor = true, IsBigEvent = true, RosterNames = new List<string> { "p1", "p2", "p3", "p4", "p6" } },
                // Team 2: 2 scattered big events -> NOT an era
                new TeamTrophyRecord { TournamentId = 6, TournamentName = "Blast", TeamId = 2, TeamName = "OneHit", Year = 2026, Month = 2, Reputation = 13, IsMajor = false, IsBigEvent = true },
                new TeamTrophyRecord { TournamentId = 7, TournamentName = "EPL", TeamId = 2, TeamName = "OneHit", Year = 2027, Month = 9, Reputation = 13, IsMajor = false, IsBigEvent = true }
            };

            var eras = HistoryLogic.DetectTeamEras(trophies, windowMonths: 18);
            AssertEqual(1, eras.Count, "Only Team 1 qualifies & overlapping spans merge into 1 era");
            AssertEqual("DYNASTY", eras[0].TierLabel, "3 Majors + 2 Big Events = DYNASTY");
            AssertEqual(3, eras[0].MajorsWon, "Dynasty counts all 3 Majors");
            AssertEqual(2, eras[0].BigEventsWon, "Dynasty counts 2 Big Events");
            Assert(eras[0].CorePlayers.Contains("p1") && eras[0].CorePlayers.Contains("p2"), "Core roster captured");
        }

        private static void TestHistoryHeadToHeadAndForm()
        {
            var matches = new List<H2HMatchInput>
            {
                new H2HMatchInput
                {
                    MatchId = 1, Team1Id = 10, Team2Id = 20, WinnerTeamId = 20,
                    Team1MapsWon = 1, Team2MapsWon = 2, SortDateKey = 20260110, DateLabel = "2026-01-10",
                    MapResults = new List<H2HMapResult>
                    {
                        new H2HMapResult { MapId = 1, MapName = "Mirage", WinnerTeamId = 10 },
                        new H2HMapResult { MapId = 2, MapName = "Inferno", WinnerTeamId = 20 },
                        new H2HMapResult { MapId = 3, MapName = "Nuke", WinnerTeamId = 20 }
                    }
                },
                new H2HMatchInput
                {
                    MatchId = 2, Team1Id = 20, Team2Id = 10, WinnerTeamId = 10,
                    Team1MapsWon = 0, Team2MapsWon = 2, SortDateKey = 20260215, DateLabel = "2026-02-15",
                    MapResults = new List<H2HMapResult>
                    {
                        new H2HMapResult { MapId = 1, MapName = "Mirage", WinnerTeamId = 10 },
                        new H2HMapResult { MapId = 2, MapName = "Inferno", WinnerTeamId = 10 }
                    }
                },
                new H2HMatchInput
                {
                    MatchId = 3, Team1Id = 10, Team2Id = 20, WinnerTeamId = 10,
                    Team1MapsWon = 2, Team2MapsWon = 0, SortDateKey = 20260320, DateLabel = "2026-03-20",
                    MapResults = new List<H2HMapResult>
                    {
                        new H2HMapResult { MapId = 1, MapName = "Mirage", WinnerTeamId = 10 },
                        new H2HMapResult { MapId = 4, MapName = "Anubis", WinnerTeamId = 10 }
                    }
                },
                // Non-H2H match for form
                new H2HMatchInput { MatchId = 4, Team1Id = 10, Team2Id = 99, WinnerTeamId = 99, SortDateKey = 20260401 },
                new H2HMatchInput { MatchId = 5, Team1Id = 20, Team2Id = 88, WinnerTeamId = 20, SortDateKey = 20260402 }
            };

            var h2h = HistoryLogic.ComputeHeadToHead(10, 20, matches);
            AssertEqual(3, h2h.SeriesPlayed, "3 H2H series");
            AssertEqual(2, h2h.SeriesWins, "2 wins for team 10");
            AssertEqual(1, h2h.SeriesLosses, "1 loss for team 10");
            AssertEqual(5, h2h.MapsWon, "5 maps won");
            AssertEqual(2, h2h.MapsLost, "2 maps lost");
            AssertEqual(2, h2h.CurrentStreakCount, "W2 streak");
            AssertEqual(4, h2h.MyRecentForm.Count, "4 recent matches for team 10");
            AssertEqual(false, h2h.MyRecentForm.Last(), "Team 10 lost most recent match");
            AssertEqual(true, h2h.OpponentRecentForm.Last(), "Team 20 won most recent match");
            AssertEqual("Mirage", h2h.MapBreakdown[0].MapName, "Mirage is most-played H2H map");
            AssertEqual(3, h2h.MapBreakdown[0].Wins, "Team 10 is 3-0 on Mirage vs Team 20");

            var first = HistoryLogic.ComputeHeadToHead(10, 777, matches);
            AssertEqual(0, first.SeriesPlayed, "No meetings = 0 series played");
            AssertEqual(0, first.CurrentStreakCount, "No meetings = 0 streak");
        }

        private static void TestHistoryRetirementArchiveAndMerge()
        {
            var nobody = new PlayerHistoryEntry { PlayerId = 1, CareerMaps = 3 };
            var regular = new PlayerHistoryEntry { PlayerId = 2, CareerMaps = 15 };
            var trophySub = new PlayerHistoryEntry { PlayerId = 3, CareerMaps = 2, TotalTrophies = 1 };

            Assert(!HistoryLogic.ShouldArchiveRetiredPlayer(nobody, 10), "3-map zero-award player skipped");
            Assert(HistoryLogic.ShouldArchiveRetiredPlayer(regular, 10), "15-map retiree archived");
            Assert(HistoryLogic.ShouldArchiveRetiredPlayer(trophySub, 10), "Trophy winner archived even with 2 maps");

            var merged = HistoryLogic.MergeActiveAndRetired(
                new[] { new PlayerHistoryEntry { PlayerId = 10, Name = "ActiveName", IsRetired = false } },
                new[] { new PlayerHistoryEntry { PlayerId = 10, Name = "StaleRetired", IsRetired = true }, new PlayerHistoryEntry { PlayerId = 11, Name = "LegendRet", IsRetired = true } });
            AssertEqual(2, merged.Count, "Deduplicated by PlayerId");
            AssertEqual("ActiveName", merged.First(x => x.PlayerId == 10).Name, "Active entry takes precedence on ID collision");
        }

        private static void TestProRegenNamesUniquenessAndStyle()
        {
            var rng = new Random(42);
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var regions = (RegionFlavor[])Enum.GetValues(typeof(RegionFlavor));

            for (int i = 0; i < 2500; i++)
            {
                var flavor = regions[i % regions.Length];
                string name = RegenNameLogic.GenerateUniqueName(taken, flavor, rng);
                Assert(!string.IsNullOrWhiteSpace(name), "Generated name non-empty");
                Assert(name.Length >= 3 && name.Length <= 14, $"Name length 3..14 ({name})");
                Assert(taken.Add(name), $"Name must be unique case-insensitively ({name})");

                // Reject vanilla-style random uppercase/digit suffix spam (e.g., ShadowK7Q9)
                if (name.Length >= 6)
                {
                    int trailingUpperOrDigit = 0;
                    for (int c = name.Length - 1; c >= 0; c--)
                    {
                        if (char.IsUpper(name[c]) || char.IsDigit(name[c])) trailingUpperOrDigit++;
                        else break;
                    }
                    bool isAllCapsTag = name.All(ch => !char.IsLetter(ch) || char.IsUpper(ch));
                    Assert(isAllCapsTag || trailingUpperOrDigit <= 2, $"No ugly trailing random suffix spam ({name})");
                }
            }
            AssertEqual(2500, taken.Count, "All 2,500 generated names unique");
        }

        private static void TestProRegenNamesRegionResolution()
        {
            AssertEqual(RegionFlavor.Nordic, RegenNameLogic.ResolveRegionFlavor("Denmark", "EU"), "Denmark -> Nordic");
            AssertEqual(RegionFlavor.Nordic, RegenNameLogic.ResolveRegionFlavor("Finland", "EU"), "Finland -> Nordic");
            AssertEqual(RegionFlavor.EasternEuCis, RegenNameLogic.ResolveRegionFlavor("Russia", "EU"), "Russia -> EasternEuCis");
            AssertEqual(RegionFlavor.EasternEuCis, RegenNameLogic.ResolveRegionFlavor("Poland", "EU"), "Poland -> EasternEuCis");
            AssertEqual(RegionFlavor.BrazilSouthAmerica, RegenNameLogic.ResolveRegionFlavor("Brazil", "Americas"), "Brazil -> BrazilSouthAmerica");
            AssertEqual(RegionFlavor.NorthAmericaOceania, RegenNameLogic.ResolveRegionFlavor("Australia", "Asia"), "Australia -> NorthAmericaOceania");
            AssertEqual(RegionFlavor.AsiaMena, RegenNameLogic.ResolveRegionFlavor("Mongolia", "Asia"), "Mongolia -> AsiaMena");
            AssertEqual(RegionFlavor.WesternEu, RegenNameLogic.ResolveRegionFlavor("France", "EU"), "France -> WesternEu");
            AssertEqual(RegionFlavor.WesternEu, RegenNameLogic.ResolveRegionFlavor("Unknownland", "EU"), "EU fallback -> WesternEu");
            AssertEqual(RegionFlavor.Global, RegenNameLogic.ResolveRegionFlavor("", ""), "Empty -> Global");
        }

        private static void TestProRegenNamesCustomAndToggles()
        {
            var custom = RegenNameLogic.ParseCustomNamesText("# comment line\n  zyx_pro  \n\nKRAVEN # inline\nx\nThisHandleIsWayTooLongForCs\nkraven\n");
            AssertEqual(2, custom.Count, "Parsed 2 valid unique custom handles");
            AssertEqual("zyx_pro", custom[0], "Trimmed handle preserved");
            AssertEqual("KRAVEN", custom[1], "Inline comment stripped");

            var rng = new Random(123);
            var opts = new RegenNameOptions
            {
                AllowSubtleLeet = false,
                AllowShortCapsTags = false,
                UseRegionalFlavor = false
            };
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < 400; i++)
            {
                string name = RegenNameLogic.GenerateUniqueName(taken, RegionFlavor.Nordic, rng, opts);
                Assert(!name.Any(ch => ch == '0' || ch == '3' || ch == '4'), $"AllowSubtleLeet=false avoided leet swaps ({name})");
                Assert(!name.All(char.IsUpper), $"AllowShortCapsTags=false avoided ALL-CAPS tags ({name})");
                taken.Add(name);
            }
        }

        private static void TestPlayerToStaffIglCoach()
        {
            var igl = new PlayerRetirementProfile
            {
                Name = "karrigoat",
                Age = 33,
                Reputation = 16,
                CareerMaps = 420,
                MajorsWon = 2,
                TotalTrophies = 12,
                HallOfFameScore = 150f,
                IsPrimaryIgl = true,
                Leadership = 18f,
                Overview = 16f,
                Decisions = 15f,
                Composure = 15f,
                Teamwork = 16f,
                Utility = 16f,
                Consistency = 14f,
                QuietPassion = 80f
            };

            float chance = PlayerToStaffLogic.ComputeConversionChance(igl, 1.0f, 15);
            Assert(chance >= 0.70f && chance <= 0.88f, $"Legendary IGL conversion chance high & capped ({chance:F2})");

            var plan = PlayerToStaffLogic.BuildConversionPlan(igl, new Random(7), 1.0f, 15);
            AssertEqual(StaffRoleKind.HeadCoach, plan.PreferredRole, "Primary IGL picks HeadCoach");
            AssertEqual(20, plan.RoleInterests[(int)StaffRoleKind.HeadCoach], "Preferred role interest is 20");
            Assert(plan.Tactical >= 14 && plan.Motivation >= 13, $"Strong coach stats (tac={plan.Tactical}, mot={plan.Motivation})");
            Assert(plan.TotalStaffPotential >= 45 && plan.TotalStaffPotential <= 120, $"Valid staff potential ({plan.TotalStaffPotential})");
            AssertEqual("HEAD COACH", PlayerToStaffLogic.FormatRoleShort(plan.PreferredRole), "Short role label matches");
        }

        private static void TestPlayerToStaffEligibilityAndRoles()
        {
            var young = new PlayerRetirementProfile { Age = 21, CareerMaps = 80, Reputation = 12 };
            var bench = new PlayerRetirementProfile { Age = 27, CareerMaps = 5, TotalTrophies = 0, Reputation = 6 };
            AssertEqual(0f, PlayerToStaffLogic.ComputeConversionChance(young), "Under-23 blocked");
            AssertEqual(0f, PlayerToStaffLogic.ComputeConversionChance(bench), "Low-maps zero-trophy blocked");

            var analystCounts = 0;
            var brain = new PlayerRetirementProfile
            {
                Age = 30, CareerMaps = 200, Reputation = 12,
                IsPrimaryIgl = false, Leadership = 9f, Overview = 15f, Utility = 14f, Decisions = 13f
            };
            var rng = new Random(99);
            for (int i = 0; i < 60; i++)
            {
                var r = PlayerToStaffLogic.PickPreferredRole(brain, rng, out _);
                Assert(r == StaffRoleKind.Analyst || r == StaffRoleKind.AssistantCoach, $"High-brain non-IGL picks Analyst/Asst ({r})");
                if (r == StaffRoleKind.Analyst) analystCounts++;
            }
            Assert(analystCounts > 20, $"Analyst chosen majority of the time ({analystCounts}/60)");

            var people = new PlayerRetirementProfile
            {
                Age = 31, CareerMaps = 220, Reputation = 11,
                Leadership = 10f, Overview = 10f, Utility = 10f, Decisions = 10f,
                Composure = 15f, Teamwork = 15f
            };
            var pr = PlayerToStaffLogic.PickPreferredRole(people, rng, out _);
            Assert(pr == StaffRoleKind.PerformanceCoach || pr == StaffRoleKind.HeadOfAcademy, $"High-people vet picks PerfCoach/Academy ({pr})");
        }

        private static void TestPlayerToStaffBoundsAcrossManyRolls()
        {
            var rng = new Random(2026);
            for (int i = 0; i < 500; i++)
            {
                var p = new PlayerRetirementProfile
                {
                    Age = 23 + rng.Next(15),
                    Reputation = 1 + rng.Next(20),
                    CareerMaps = 15 + rng.Next(600),
                    MajorsWon = rng.Next(4),
                    TotalTrophies = rng.Next(15),
                    HallOfFameScore = rng.Next(220),
                    IsPrimaryIgl = rng.Next(5) == 0,
                    IsSecondaryIgl = rng.Next(4) == 0,
                    Leadership = 1 + rng.Next(20),
                    Overview = 1 + rng.Next(20),
                    Decisions = 1 + rng.Next(20),
                    Composure = 1 + rng.Next(20),
                    Teamwork = 1 + rng.Next(20),
                    Utility = 1 + rng.Next(20),
                    Consistency = 1 + rng.Next(20),
                    QuietPassion = rng.Next(101)
                };

                var plan = PlayerToStaffLogic.BuildConversionPlan(p, rng, 1.0f, 15);
                Assert(plan.StaffReputation >= 1 && plan.StaffReputation <= 18, "Rep in 1..18");
                Assert(plan.TotalStaffPotential >= 45 && plan.TotalStaffPotential <= 120, "Potential in 45..120");
                Assert(plan.Tactical >= 1 && plan.Tactical <= 20, "Tactical in 1..20");
                Assert(plan.Mental >= 1 && plan.Mental <= 20, "Mental in 1..20");
                Assert(plan.Discipline >= 1 && plan.Discipline <= 20, "Discipline in 1..20");
                Assert(plan.Motivation >= 1 && plan.Motivation <= 20, "Motivation in 1..20");
                Assert(plan.Youngsters >= 1 && plan.Youngsters <= 20, "Youngsters in 1..20");
                Assert(plan.JudgingAbility >= 1 && plan.JudgingAbility <= 20, "JudgingAbility in 1..20");
                Assert(plan.JudgingPotential >= 1 && plan.JudgingPotential <= 20, "JudgingPotential in 1..20");
                AssertEqual(6, plan.RoleInterests.Length, "6 role interests");
                AssertEqual(20, plan.RoleInterests[(int)plan.PreferredRole], "Preferred role interest is 20");
            }
        }

        private static void TestPlayerTraitsEvaluationAndExclusions()
        {
            var star = new TraitPlayerProfile
            {
                PlayerId = 1, Reputation = 17, MajorsWon = 2, MajorOrBigMvps = 2,
                Composure = 17f, Decisions = 16f, Overview = 15f, StressproneResilient = 17,
                Pistols = 16f, Reactions = 16f, Movement = 15f, Aggression = 15f,
                Flicks = 16f, SprayControl = 14f, Utility = 14f, DesireToAwp = 4,
                Consistency = 16f, QuietPassion = 16, KindMean = 16
            };

            var starTraits = TraitLogic.EvaluateTraits(star, maxTraits: 3);
            AssertEqual(3, starTraits.Count, "Respects MaxTraitsPerPlayer=3");
            Assert(starTraits.Contains(TraitId.ArenaDemon), "Major MVP legend gets ArenaDemon");
            Assert(starTraits.Contains(TraitId.ClutchMinister), "High composure/decisions/overview gets ClutchMinister");
            Assert(!starTraits.Contains(TraitId.Onliner), "ArenaDemon excludes Onliner");
            Assert(!starTraits.Contains(TraitId.BigMatchNerves), "ArenaDemon excludes BigMatchNerves");
            Assert(!starTraits.Contains(TraitId.HotHeaded), "TiltProof excludes HotHeaded if selected");

            var anchor = new TraitPlayerProfile
            {
                PlayerId = 2, Reputation = 10, SprayControl = 15f, Composure = 14f,
                Utility = 15f, Aggression = 9f, Flicks = 15f, Reactions = 14f,
                DesireToIgl = 13, Leadership = 15f, Teamwork = 15f
            };
            var anchorTraits = TraitLogic.EvaluateTraits(anchor, maxTraits: 4);
            Assert(anchorTraits.Contains(TraitId.SiteAnchor), "Low-aggro high-utility defender gets SiteAnchor");
            Assert(!anchorTraits.Contains(TraitId.EntrySpearhead), "SiteAnchor excludes EntrySpearhead");
            Assert(anchorTraits.Contains(TraitId.CoIgl), "High leadership/teamwork secondary caller gets CoIgl");
        }

        private static void TestPlayerTraitsNegativeAutoCure()
        {
            var nervous = new TraitPlayerProfile
            {
                PlayerId = 10, Reputation = 12,
                Composure = 8f, StressproneResilient = 7,
                MajorsWon = 0, BigEventWins = 0, MajorOrBigMvps = 0
            };

            var beforeWin = TraitLogic.EvaluateTraits(nervous, maxTraits: 3);
            Assert(beforeWin.Contains(TraitId.Onliner), "Zero-trophy nervous player gets Onliner");
            Assert(beforeWin.Contains(TraitId.BigMatchNerves), "Zero-trophy nervous rep>=9 player gets BigMatchNerves");

            nervous.BigEventWins = 1;
            var afterWin = TraitLogic.EvaluateTraits(nervous, maxTraits: 3);
            Assert(!afterWin.Contains(TraitId.Onliner), "Big Event win cures Onliner");
            Assert(!afterWin.Contains(TraitId.BigMatchNerves), "Big Event win cures BigMatchNerves");
        }

        private static void TestPlayerTraitsMatchMultipliers()
        {
            var lanPlayoff = new TraitMatchContext { IsLan = true, IsPlayoffOrBigStage = true, IsPistolRound = false, IsEcoOrForceWeapon = false, BurnoutNormalized = 0.6f };
            var online = new TraitMatchContext { IsLan = false, IsPlayoffOrBigStage = false, IsPistolRound = false };
            var pistol = new TraitMatchContext { IsLan = true, IsPlayoffOrBigStage = false, IsPistolRound = true };
            var eco = new TraitMatchContext { IsLan = true, IsPlayoffOrBigStage = false, IsPistolRound = false, IsEcoOrForceWeapon = true };

            var demon = TraitLogic.ComputeRoundMultipliers(new[] { TraitId.ArenaDemon }, lanPlayoff, 1.0f);
            Assert(Math.Abs(demon.AimMult - 1.05f) < 0.001f && Math.Abs(demon.ComposureMult - 1.06f) < 0.001f, "ArenaDemon buffs LAN playoffs");

            var onlinerOnline = TraitLogic.ComputeRoundMultipliers(new[] { TraitId.Onliner }, online, 1.0f);
            var onlinerLan = TraitLogic.ComputeRoundMultipliers(new[] { TraitId.Onliner }, lanPlayoff, 1.0f);
            Assert(onlinerOnline.AimMult > 1.04f && onlinerLan.AimMult < 0.97f, "Onliner buffs online and dips on LAN stage");

            var pistolM = TraitLogic.ComputeRoundMultipliers(new[] { TraitId.PistolSpecialist }, pistol, 1.0f);
            Assert(pistolM.PistolMult > 1.07f && pistolM.ReactionsMult > 1.04f, "PistolSpecialist buffs pistol rounds");

            var ecoM = TraitLogic.ComputeRoundMultipliers(new[] { TraitId.EcoCobra }, eco, 1.0f);
            Assert(ecoM.EcoWeaponMult > 1.06f && ecoM.AimMult > 1.03f, "EcoCobra buffs eco/force rounds");

            var iron = TraitLogic.ComputeRoundMultipliers(new[] { TraitId.Ironman }, lanPlayoff, 1.0f);
            Assert(iron.BurnoutRecoveryBonus > 0.02f && iron.BurnoutRecoveryBonus <= 0.08f, "Ironman offsets high burnout");

            // Clamp guard even at strength=2.0 with stacked buffs
            var stacked = TraitLogic.ComputeRoundMultipliers(new[] { TraitId.ArenaDemon, TraitId.PistolSpecialist, TraitId.EntrySpearhead },
                new TraitMatchContext { IsLan = true, IsPlayoffOrBigStage = true, IsPistolRound = true, IsAttacking = true }, 2.0f);
            Assert(stacked.AimMult <= 1.14f && stacked.ReactionsMult <= 1.14f, "Multipliers clamped safely <= 1.14");
        }

        private static void TestPlayerTraitsMoodAndClutch()
        {
            float tiltNeg = TraitLogic.AdjustRoundMoodDelta(new[] { TraitId.TiltProof }, -10f, 1.0f);
            float tiltPos = TraitLogic.AdjustRoundMoodDelta(new[] { TraitId.TiltProof }, 10f, 1.0f);
            Assert(Math.Abs(tiltNeg - (-5.5f)) < 0.01f, $"TiltProof dampens negative mood ({tiltNeg})");
            Assert(Math.Abs(tiltPos - 10f) < 0.01f, "TiltProof leaves positive mood untouched");

            float hotNeg = TraitLogic.AdjustRoundMoodDelta(new[] { TraitId.HotHeaded }, -10f, 1.0f);
            float hotPos = TraitLogic.AdjustRoundMoodDelta(new[] { TraitId.HotHeaded }, 10f, 1.0f);
            Assert(Math.Abs(hotNeg - (-13f)) < 0.01f && Math.Abs(hotPos - 12.5f) < 0.01f, "HotHeaded amplifies both directions");

            Assert(Math.Abs(TraitLogic.ComputeClutchSkillBoost(new[] { TraitId.ClutchMinister }, 1.0f) - 1.07f) < 0.001f, "ClutchMinister gives 1.07x");
            Assert(Math.Abs(TraitLogic.ComputeClutchSkillBoost(new[] { TraitId.Ironman }, 1.0f) - 1.0f) < 0.001f, "Non-clutcher gives 1.0x");
        }

        private static void TestIgsEmailFormatting()
        {
            var winOutcome = new IgsOutcome
            {
                GrandSlamWon = true,
                CompletedSeasonNumber = 2,
                GrandSlamWinnerName = "Vitality",
                GrandSlamPrize = 1000000,
                WinningEventNames = new List<string> { "IEM Katowice", "IEM Cologne", "IEM Dallas", "IEM Krakow" }
            };

            var (userSubj, userParas) = IgsLogic.BuildGrandSlamEmailContent(winOutcome, 3, isUserTeam: true);
            Assert(userSubj.Contains("SEASON 2") && userSubj.Contains("Vitality") && userSubj.Contains("1,000,000"), $"Grand Slam subject clean ({userSubj})");
            AssertEqual(3, userParas.Count, "3 Grand Slam paragraphs");
            Assert(userParas[0].StartsWith("Congratulations!"), "User team gets congratulatory opener");
            Assert(userParas[1].Contains("IEM Katowice") && userParas[1].Contains("IEM Krakow"), "Qualifying titles listed");
            Assert(userParas[2].Contains("Season 3"), "Mentions next season opening");

            var (_, aiParas) = IgsLogic.BuildGrandSlamEmailContent(winOutcome, 3, isUserTeam: false);
            Assert(aiParas[0].StartsWith("Official Circuit Announcement:"), "AI winner gets circuit announcement");

            var spOutcome = new IgsOutcome
            {
                SpoilerBonusTriggered = true,
                SpoilerTeamName = "MOUZ",
                StoppedTeamName = "FaZe",
                SpoilerBonusPrize = 100000
            };
            var (spSubj, spParas) = IgsLogic.BuildSpoilerEmailContent(spOutcome, "IEM Cologne", isUserTeam: true);
            Assert(spSubj.Contains("MOUZ") && spSubj.Contains("FaZe") && spSubj.Contains("100,000"), $"Spoiler subject clean ({spSubj})");
            Assert(spParas[0].Contains("IEM Cologne") && spParas[0].Contains("Giant-Killer Alert!"), "Spoiler body references event & user alert");
        }

        private static void TestModSettingsLabelAndFiltering()
        {
            AssertEqual("Enable IGS Emails", ModSettingsLogic.FormatSettingLabel("EnableIgsEmails"), "IGS acronym preserved");
            AssertEqual("Show Match Prep H2H", ModSettingsLogic.FormatSettingLabel("ShowMatchPrepH2H"), "H2H acronym preserved");
            AssertEqual("Enable MR15 Mode", ModSettingsLogic.FormatSettingLabel("EnableMr15Mode"), "MR15 acronym preserved");
            AssertEqual("Enable 2D Fix", ModSettingsLogic.FormatSettingLabel("Enable2DFix"), "2D acronym preserved");

            Assert(ModSettingsLogic.GetPluginDisplayOrder("com.csmanager.tournamentexpansion") < ModSettingsLogic.GetPluginDisplayOrder("com.csmanager.modsettingstab"), "Suite ordered deterministically");
            AssertEqual(999, ModSettingsLogic.GetPluginDisplayOrder("com.other.plugin"), "Unknown plugin falls back to 999");

            var dbg = new ModSettingDescriptor { PluginName = "Player Traits", Section = "Debug", Key = "VerboseLogging", DisplayLabel = "Verbose Logging", IsDebug = true };
            var feat = new ModSettingDescriptor { PluginName = "Player Traits", Section = "General", Key = "ShowProfileBadges", DisplayLabel = "Show Profile Badges", Description = "Render pills on player page" };

            Assert(!ModSettingsLogic.MatchesFilter(dbg, "", showDebug: false), "Debug hidden when showDebug=false");
            Assert(ModSettingsLogic.MatchesFilter(dbg, "verbose", showDebug: true), "Debug shown when showDebug=true");
            Assert(ModSettingsLogic.MatchesFilter(feat, "pills", showDebug: false), "Searches description text");
            Assert(!ModSettingsLogic.MatchesFilter(feat, "nonexistent", showDebug: false), "Non-matching query excluded");
        }

        private static void TestModSettingsNumericSteps()
        {
            AssertEqual(4, ModSettingsLogic.StepIntValue(3, 1), "Int +1");
            AssertEqual(2, ModSettingsLogic.StepIntValue(3, -1), "Int -1");
            Assert(Math.Abs(ModSettingsLogic.StepFloatValue(0.1f, 0.2f) - 0.3f) < 0.0001f, "Float rounded cleanly");
            Assert(Math.Abs(ModSettingsLogic.ChooseFloatStep(1.0f) - 0.1f) < 0.0001f, "Small float step 0.1");
            Assert(Math.Abs(ModSettingsLogic.ChooseFloatStep(10.0f) - 0.5f) < 0.0001f, "Medium float step 0.5");
            Assert(Math.Abs(ModSettingsLogic.ChooseFloatStep(50.0f) - 1.0f) < 0.0001f, "Large float step 1.0");
        }

        private static void TestSchedulerProtections()
        {
            var cfg = new SmartSchedulerSettings();
            var majorCtx = new AiSkipContext { IsMajor = true, AvgRosterBurnout = 95f, UpcomingEventCount = 6, TournamentReputation = 15, RemainingCandidates = 40, SlotsNeeded = 8 };
            var rep15Ctx = new AiSkipContext { IsMajor = false, AvgRosterBurnout = 95f, UpcomingEventCount = 6, TournamentReputation = 15, RemainingCandidates = 40, SlotsNeeded = 8 };
            var lowPoolCtx = new AiSkipContext { IsMajor = false, AvgRosterBurnout = 95f, UpcomingEventCount = 6, TournamentReputation = 12, RemainingCandidates = 12, SlotsNeeded = 8 };
            var freshCtx = new AiSkipContext { IsMajor = false, AvgRosterBurnout = 15f, UpcomingEventCount = 1, TournamentReputation = 12, RemainingCandidates = 40, SlotsNeeded = 8 };

            AssertEqual(0f, SmartSchedulerLogic.ComputeSkipProbability(majorCtx, cfg), "Majors never skipped");
            AssertEqual(0f, SmartSchedulerLogic.ComputeSkipProbability(rep15Ctx, cfg), "Rep 15+ never skipped");
            AssertEqual(0f, SmartSchedulerLogic.ComputeSkipProbability(lowPoolCtx, cfg), "Minimum candidate floor prevents underfill");
            AssertEqual(0f, SmartSchedulerLogic.ComputeSkipProbability(freshCtx, cfg), "Fresh team does not skip");
        }

        private static void TestSchedulerBurnoutScaling()
        {
            var cfg = new SmartSchedulerSettings { MinBurnoutToSkip = 35f, MaxUpcomingEvents = 3, Aggressiveness = 1.0f };
            var tier1 = new AiSkipContext { AvgRosterBurnout = 65f, UpcomingEventCount = 4, TournamentReputation = 14, RemainingCandidates = 50, SlotsNeeded = 8 };
            var tier2 = new AiSkipContext { AvgRosterBurnout = 65f, UpcomingEventCount = 4, TournamentReputation = 12, RemainingCandidates = 50, SlotsNeeded = 8 };

            float p1 = SmartSchedulerLogic.ComputeSkipProbability(tier1, cfg);
            float p2 = SmartSchedulerLogic.ComputeSkipProbability(tier2, cfg);
            Assert(p1 > 0f && p2 > p1, $"Skips lower-tier ({p2:F2}) more readily than T1 ({p1:F2})");
            Assert(p2 <= 0.85f, $"Skip probability capped <= 0.85 ({p2:F2})");
        }

        private static void TestRetrainingSpeedAndCompletion()
        {
            var youngA = new RetrainingAssignment { PlayerId = 1, TargetType = RetrainingTargetType.Igl, Progress = 0f };
            var oldA = new RetrainingAssignment { PlayerId = 2, TargetType = RetrainingTargetType.Igl, Progress = 0f };

            var ry = RetrainingLogic.AdvanceWeeklyTick(youngA, playerAge: 19, decisions: 16f, teamwork: 16f, speedMultiplier: 1.0f, baseBurnoutCost: 0.015f);
            var ro = RetrainingLogic.AdvanceWeeklyTick(oldA, playerAge: 32, decisions: 10f, teamwork: 10f, speedMultiplier: 1.0f, baseBurnoutCost: 0.015f);

            Assert(ry.DeltaProgress > ro.DeltaProgress, $"Young high-IQ ({ry.DeltaProgress}) faster than veteran ({ro.DeltaProgress})");
            Assert(Math.Abs(ry.BurnoutDelta - 0.015f) < 0.0001f, "Burnout delta preserved");

            int safety = 0;
            while (!youngA.Progress.Equals(100f) && safety < 40)
            {
                RetrainingLogic.AdvanceWeeklyTick(youngA, 19, 16f, 16f, 1.0f, 0.015f);
                safety++;
            }
            AssertEqual(100f, youngA.Progress, "Reaches 100% completion cleanly");
        }

        private static void TestRetrainingPositionLabels()
        {
            AssertEqual("IGL", RetrainingLogic.GetTargetLabel(RetrainingTargetType.Igl), "IGL label");
            AssertEqual("Sniper", RetrainingLogic.GetTargetLabel(RetrainingTargetType.Sniper), "Sniper label");
            for (int i = 0; i <= 8; i++)
            {
                string lbl = RetrainingLogic.GetPositionLabel(i);
                Assert(!string.IsNullOrWhiteSpace(lbl) && !lbl.StartsWith("Position #"), $"Real position label for {i}: {lbl}");
            }
        }

        private static void TestRivalryHeatAndTiers()
        {
            var empty = RivalryLogic.EvaluateRivalry(1, 2, null, null);
            AssertEqual(RivalryTier.None, empty.Tier, "No history = None");

            var matches = new List<RivalryMatchSample>
            {
                new RivalryMatchSample { Team1Id = 1, Team2Id = 2, WinnerTeamId = 1, IsPlayoff = true, IsMajor = true, IsFinal = true },
                new RivalryMatchSample { Team1Id = 2, Team2Id = 1, WinnerTeamId = 2, IsPlayoff = true, IsMajor = true, IsFinal = false },
                new RivalryMatchSample { Team1Id = 1, Team2Id = 2, WinnerTeamId = 1, IsPlayoff = true, IsMajor = false, IsFinal = false },
                new RivalryMatchSample { Team1Id = 2, Team2Id = 1, WinnerTeamId = 2, IsPlayoff = false, IsMajor = false, IsFinal = false }
            };
            var transfers = new List<RivalryTransferSample>
            {
                new RivalryTransferSample { FromTeamId = 1, ToTeamId = 2, PlayerName = "StarPoach", Fee = 500000 }
            };

            var rep = RivalryLogic.EvaluateRivalry(1, 2, matches, transfers);
            AssertEqual(RivalryTier.BloodFeud, rep.Tier, $"Major final + playoffs + poach = BLOOD FEUD (heat={rep.HeatScore})");
            Assert(rep.StorylineSummary.Contains("StarPoach") && rep.StorylineSummary.Contains("Grand Final"), "Storyline includes key drama");
        }

        private static void TestRivalryDerbyBoost()
        {
            AssertEqual(1.0f, RivalryLogic.ComputeDerbySkillBoost(RivalryTier.None, 1.0f), "None = 1.0x");
            AssertEqual(1.0f, RivalryLogic.ComputeDerbySkillBoost(RivalryTier.HeatingUp, 1.0f), "HeatingUp = 1.0x");
            Assert(RivalryLogic.ComputeDerbySkillBoost(RivalryTier.BloodFeud, 1.0f) > RivalryLogic.ComputeDerbySkillBoost(RivalryTier.Rivalry, 1.0f), "Higher tier gives stronger boost");
            Assert(RivalryLogic.ComputeDerbySkillBoost(RivalryTier.BloodFeud, 2.0f) <= 1.06f, "Derby boost safely capped <= 1.06x");
        }

        private static void TestEconomyFacilityScaling()
        {
            var cfg = new EconomySettings { BrandingCostMultiplier = 0.60f, AcademyCostMultiplier = 0.65f, PracticeFacilityCostMultiplier = 0.85f, SoftenTopTierCurve = true };
            int b9 = EconomyLogic.ScaleFacilityCost(260000, FacilityCategory.Branding, 9, cfg);
            int a4 = EconomyLogic.ScaleFacilityCost(110000, FacilityCategory.Academy, 4, cfg);
            int p3 = EconomyLogic.ScaleFacilityCost(40000, FacilityCategory.Practice, 3, cfg);

            Assert(b9 >= 120000 && b9 <= 156000, $"Branding Lv9 $260k scaled cleanly ({b9})");
            Assert(a4 >= 60000 && a4 <= 72000, $"Academy Lv4 $110k scaled cleanly ({a4})");
            AssertEqual(34000, p3, "Practice $40k * 0.85 = $34k");
        }

        private static void TestEconomyZeroAndRounding()
        {
            var cfg = new EconomySettings();
            AssertEqual(0, EconomyLogic.ScaleFacilityCost(0, FacilityCategory.Branding, 5, cfg), "Zero cost stays zero");
            int small = EconomyLogic.ScaleFacilityCost(555, FacilityCategory.Practice, 1, cfg);
            AssertEqual(0, small % 100, $"Small cost rounded to $100 ({small})");
            int big = EconomyLogic.ScaleFacilityCost(12345, FacilityCategory.Academy, 2, cfg);
            AssertEqual(0, big % 500, $"Large cost rounded to $500 ({big})");
        }

        private static void TestEconomySalaryCurveRealism()
        {
            var cfg = new SalaryRebalanceSettings();
            var t2 = EconomyLogic.ComputeRebalancedPlayerSalary(new SalaryRebalanceInput
            {
                PracticalSkillTotal = 140, PotentialTotal = 155, Age = 25, AveragePeakAge = 24f,
                Reputation = 10, LoyalMercenary = 10, TeamFinancialStrength = 12, HasTeam = true
            }, cfg);
            var t15 = EconomyLogic.ComputeRebalancedPlayerSalary(new SalaryRebalanceInput
            {
                PracticalSkillTotal = 175, PotentialTotal = 185, Age = 24, AveragePeakAge = 24f,
                Reputation = 12, LoyalMercenary = 10, TeamFinancialStrength = 14, HasTeam = true
            }, cfg);
            var star = EconomyLogic.ComputeRebalancedPlayerSalary(new SalaryRebalanceInput
            {
                PracticalSkillTotal = 255, PotentialTotal = 265, Age = 24, AveragePeakAge = 24f,
                Reputation = 18, LoyalMercenary = 11, TeamFinancialStrength = 18, HasTeam = true
            }, cfg);
            var semiPro = EconomyLogic.ComputeRebalancedPlayerSalary(new SalaryRebalanceInput
            {
                PracticalSkillTotal = 140, PotentialTotal = 155, Age = 25, AveragePeakAge = 24f,
                Reputation = 10, LoyalMercenary = 10, TeamFinancialStrength = 12, HasTeam = true, IsSemiPro = true
            }, cfg);

            Assert(t2 >= 40000 && t2 <= 115000, $"T2 1-star salary realistic ({t2})");
            Assert(t15 >= 95000 && t15 <= 210000, $"T1.5 2-star salary realistic ({t15})");
            Assert(star >= 340000 && star <= 750000, $"Superstar salary realistic ({star})");
            Assert(semiPro < t2 * 0.45f, $"Semi-pro scaled down ({semiPro} vs {t2})");
        }

        private static void TestEconomySalaryOverpayRatchetFixAndStaff()
        {
            var cfg = new SalaryRebalanceSettings { ExistingOverpayRetention = 0.20f };
            var baseFair = EconomyLogic.ComputeRebalancedPlayerSalary(new SalaryRebalanceInput
            {
                PracticalSkillTotal = 140, PotentialTotal = 145, Age = 26, AveragePeakAge = 24f,
                Reputation = 10, LoyalMercenary = 10, TeamFinancialStrength = 12, HasTeam = true,
                ExistingYearlySalary = 0
            }, cfg);
            var washedLegacy = EconomyLogic.ComputeRebalancedPlayerSalary(new SalaryRebalanceInput
            {
                PracticalSkillTotal = 140, PotentialTotal = 145, Age = 26, AveragePeakAge = 24f,
                Reputation = 10, LoyalMercenary = 10, TeamFinancialStrength = 12, HasTeam = true,
                ExistingYearlySalary = 750000
            }, cfg);

            Assert(washedLegacy <= (int)(baseFair * 1.26f), $"Legacy $750k capped near fair value ({washedLegacy} vs fair {baseFair})");
            Assert(washedLegacy < 130000, $"Drops dramatically from $750k ({washedLegacy})");

            int staff = EconomyLogic.ScaleStaffSalary(200000, 0.75f);
            AssertEqual(150000, staff, "Staff $200k * 0.75 = $150k");
        }

        private static void TestStaffCoachSackCurveAndHoneymoon()
        {
            float c00 = StaffStabilityLogic.ComputeCoachSackWeeklyChance(0.00f, 18);
            float c10 = StaffStabilityLogic.ComputeCoachSackWeeklyChance(0.10f, 18);
            float c19 = StaffStabilityLogic.ComputeCoachSackWeeklyChance(0.19f, 18);
            float c25 = StaffStabilityLogic.ComputeCoachSackWeeklyChance(0.25f, 18);
            float c34 = StaffStabilityLogic.ComputeCoachSackWeeklyChance(0.34f, 18);
            float c35 = StaffStabilityLogic.ComputeCoachSackWeeklyChance(0.35f, 18);

            Assert(c00 > c10 && c10 > c19 && c19 > c25 && c25 > c34, $"Monotonic decreasing sack odds ({c00:F4} > {c10:F4} > {c19:F4} > {c25:F4} > {c34:F4})");
            AssertEqual(0f, c35, "Safe at jobSecurity >= 0.35");

            // Honeymoon protection
            AssertEqual(0f, StaffStabilityLogic.ComputeCoachSackWeeklyChance(0.00f, 0), "0% at month 0");
            AssertEqual(0f, StaffStabilityLogic.ComputeCoachSackWeeklyChance(0.01f, 3), "0% at month 3");
            AssertEqual(0f, StaffStabilityLogic.ComputeCoachSackWeeklyChance(0.15f, 5), "0% at month 5 unless catastrophic");
            Assert(StaffStabilityLogic.ComputeCoachSackWeeklyChance(0.05f, 5) > 0f, "Small catastrophic chance at month 5 with js=0.05");

            // Half-rate ramp during months 6-11 vs 12+
            float ramp = StaffStabilityLogic.ComputeCoachSackWeeklyChance(0.10f, 8);
            Assert(Math.Abs(ramp - c10 * 0.5f) < 0.0001f, $"Month 6-11 uses half sack rate ({ramp:F4} vs {c10 * 0.5f:F4})");
        }

        private static void TestStaffRoleSkillAverageAllRoles()
        {
            float hc = StaffStabilityLogic.GetRoleSkillAverage(StaffStabilityLogic.RoleKind.HeadCoach, 15, 10, 12, 13, 10, 2, 2);
            float ac = StaffStabilityLogic.GetRoleSkillAverage(StaffStabilityLogic.RoleKind.AssistantCoach, 15, 10, 12, 13, 10, 2, 2);
            float hoa = StaffStabilityLogic.GetRoleSkillAverage(StaffStabilityLogic.RoleKind.HeadOfAcademy, 15, 10, 12, 13, 10, 2, 2);
            float an = StaffStabilityLogic.GetRoleSkillAverage(StaffStabilityLogic.RoleKind.Analyst, 15, 1, 12, 1, 9, 1, 1);
            float pc = StaffStabilityLogic.GetRoleSkillAverage(StaffStabilityLogic.RoleKind.PerformanceCoach, 1, 12, 1, 15, 9, 1, 1);
            float sc = StaffStabilityLogic.GetRoleSkillAverage(StaffStabilityLogic.RoleKind.Scout, 1, 1, 1, 1, 1, 14, 18);

            Assert(Math.Abs(hc - 12f) < 0.001f, $"HC avg=12 (got {hc})");
            Assert(Math.Abs(ac - 12f) < 0.001f, $"AC avg=12 (got {ac})");
            Assert(Math.Abs(hoa - 12f) < 0.001f, $"HeadOfAcademy non-zero avg=12 (got {hoa})");
            Assert(Math.Abs(an - 12f) < 0.001f, $"Analyst avg=12 (got {an})");
            Assert(Math.Abs(pc - 12f) < 0.001f, $"PerfCoach avg=12 (got {pc})");
            Assert(Math.Abs(sc - 16f) < 0.001f, $"Scout avg=16 (got {sc})");
        }

        private static void TestStaffReleaseQualificationAndTenure()
        {
            Assert(!StaffStabilityLogic.ShouldAiConsiderReleasingSupportStaff(12, 5, 16, 4.0f), "Protected under 18 months");
            Assert(!StaffStabilityLogic.ShouldAiConsiderReleasingSupportStaff(24, 14, 15, 13.0f), "Qualified long-tenured staff kept");
            Assert(StaffStabilityLogic.ShouldAiConsiderReleasingSupportStaff(24, 10, 16, 12.0f), "Rep gap >= 5 eligible");
            Assert(StaffStabilityLogic.ShouldAiConsiderReleasingSupportStaff(24, 13, 15, 9.0f), "Top team with sub-10.5 skill eligible");
            Assert(StaffStabilityLogic.ShouldAiConsiderReleasingSupportStaff(24, 9, 10, 6.5f), "Mid team with sub-7.5 skill eligible");
            Assert(StaffStabilityLogic.ShouldAiConsiderReleasingSupportStaff(24, 6, 6, 4.5f), "Sub-5.0 skill eligible everywhere");
        }

        private static void TestStaffHuntReplacementRules()
        {
            Assert(StaffStabilityLogic.ShouldAiHuntReplacementForFilledRole(2, true, true, false, 0.99f), "Retiring incumbent triggers hunt immediately");
            Assert(StaffStabilityLogic.ShouldAiHuntReplacementForFilledRole(2, false, false, true, 0.99f), "Expiring incumbent triggers hunt immediately");
            Assert(!StaffStabilityLogic.ShouldAiHuntReplacementForFilledRole(17, true, false, false, 0.0f), "HC protected < 18m");
            Assert(!StaffStabilityLogic.ShouldAiHuntReplacementForFilledRole(11, false, false, false, 0.0f), "Support protected < 12m");
            Assert(StaffStabilityLogic.ShouldAiHuntReplacementForFilledRole(18, true, false, false, 0.00025f), "HC eligible at 18m when roll <= 0.00025");
            Assert(!StaffStabilityLogic.ShouldAiHuntReplacementForFilledRole(24, true, false, false, 0.00026f), "Roll > 0.00025 rejected");
        }

        private static void TestStaffPoachingGuard()
        {
            Assert(StaffStabilityLogic.CanAiPoachEmployedStaff(1, 12, 12, isFixedContract: false, contractExpiringSoon: false), "Non-fixed/free agent always signable");
            Assert(StaffStabilityLogic.CanAiPoachEmployedStaff(4, 12, 12, isFixedContract: true, contractExpiringSoon: true), "Expiring fixed contract always signable");
            Assert(!StaffStabilityLogic.CanAiPoachEmployedStaff(8, 12, 12, isFixedContract: true, contractExpiringSoon: false), "Lateral poach blocked at 8m");
            Assert(!StaffStabilityLogic.CanAiPoachEmployedStaff(17, 14, 12, isFixedContract: true, contractExpiringSoon: false), "Small step-up blocked at 17m");
            Assert(StaffStabilityLogic.CanAiPoachEmployedStaff(10, 16, 12, isFixedContract: true, contractExpiringSoon: false), "+4 rep step-up allowed at 10m");
            Assert(StaffStabilityLogic.CanAiPoachEmployedStaff(18, 12, 12, isFixedContract: true, contractExpiringSoon: false), "Any poach allowed at 18m+");
        }

        private static void TestStaffUpgradeGate()
        {
            Assert(!StaffStabilityLogic.IsClearStaffUpgrade(12.0f, 6, 11.0f, 6, isHeadCoach: false), "Lateral +1.0 rejected for support");
            Assert(StaffStabilityLogic.IsClearStaffUpgrade(13.0f, 6, 11.0f, 6, isHeadCoach: false), "+2.0 clear upgrade approved for support");
            Assert(!StaffStabilityLogic.IsClearStaffUpgrade(13.0f, 6, 11.0f, 6, isHeadCoach: true), "+2.0 insufficient for HC");
            Assert(StaffStabilityLogic.IsClearStaffUpgrade(13.5f, 6, 11.0f, 6, isHeadCoach: true), "+2.5 clear upgrade approved for HC");
            Assert(StaffStabilityLogic.IsClearStaffUpgrade(12.8f, 8, 11.0f, 6, isHeadCoach: true), "Near-upgrade (+1.8) with +2 potential approved for HC");
        }

        private static void TestStaffCandidateScoring()
        {
            float skilled = StaffStabilityLogic.ComputeStaffCandidateScore(16f, 8, 15, 10, 14, 14, isFreeAgentOrNonFixed: true, isPeerOrBetterTeamPoach: false, isProfileApplying: false);
            float weakHighDesire = StaffStabilityLogic.ComputeStaffCandidateScore(8f, 4, 20, 10, 14, 14, isFreeAgentOrNonFixed: true, isPeerOrBetterTeamPoach: false, isProfileApplying: false);
            Assert(skilled > weakHighDesire + 15f, $"Skill outweighs roleInterest ({skilled:F1} vs {weakHighDesire:F1})");

            float freeAgent = StaffStabilityLogic.ComputeStaffCandidateScore(13f, 6, 15, 10, 14, 14, isFreeAgentOrNonFixed: true, isPeerOrBetterTeamPoach: false, isProfileApplying: false);
            float weakerClubEmployed = StaffStabilityLogic.ComputeStaffCandidateScore(13f, 6, 15, 10, 14, 14, isFreeAgentOrNonFixed: false, isPeerOrBetterTeamPoach: false, isProfileApplying: false);
            float peerClubEmployed = StaffStabilityLogic.ComputeStaffCandidateScore(13f, 6, 15, 10, 14, 14, isFreeAgentOrNonFixed: false, isPeerOrBetterTeamPoach: true, isProfileApplying: false);
            Assert(freeAgent > weakerClubEmployed && weakerClubEmployed > peerClubEmployed, $"FA ({freeAgent:F1}) > lower-club poach ({weakerClubEmployed:F1}) > peer poach ({peerClubEmployed:F1})");

            AssertEqual(3, StaffStabilityLogic.MonthsUntilDate(2026, 11, 2027, 2), "MonthsUntilDate crosses year boundary");
        }

        private static void TestObserverTargetDates()
        {
            var d1 = GodModeObserver.Core.ObserverLogic.ComputeTargetDate(2027, 8, 28, GodModeObserver.Core.SimTargetKind.Days, 7);
            AssertEqual((2027, 9, 4), d1, "+7 days across Aug->Sep");

            var eom = GodModeObserver.Core.ObserverLogic.ComputeTargetDate(2027, 12, 15, GodModeObserver.Core.SimTargetKind.EndOfMonth);
            AssertEqual((2028, 1, 1), eom, "EndOfMonth Dec -> Jan 1 next year");

            var spring = GodModeObserver.Core.ObserverLogic.ComputeTargetDate(2027, 4, 10, GodModeObserver.Core.SimTargetKind.EndOfSeason);
            AssertEqual((2027, 7, 1), spring, "Spring EndOfSeason -> Jul 1");

            var fall = GodModeObserver.Core.ObserverLogic.ComputeTargetDate(2027, 9, 10, GodModeObserver.Core.SimTargetKind.EndOfSeason);
            AssertEqual((2028, 1, 1), fall, "Fall EndOfSeason -> Jan 1 next year");

            var leap = GodModeObserver.Core.ObserverLogic.ComputeTargetDate(2028, 2, 29, GodModeObserver.Core.SimTargetKind.NextYear);
            AssertEqual((2029, 2, 28), leap, "Leap day +1 year clamps to Feb 28");

            Assert(GodModeObserver.Core.ObserverLogic.IsDateReached(2028, 1, 1, 2028, 1, 1), "Exact target date reached");
            Assert(!GodModeObserver.Core.ObserverLogic.IsDateReached(2027, 12, 31, 2028, 1, 1), "Day before target not reached");
            Assert(!GodModeObserver.Core.ObserverLogic.IsDateReached(2028, 5, 1, 0, 0, 0), "Unset target never reached");
        }

        private static void TestObserverPausePriorities()
        {
            var ctx = new GodModeObserver.Core.PauseCheckContext
            {
                CurrentYear = 2027, CurrentMonth = 12, CurrentDay = 30,
                TargetYear = 2027, TargetMonth = 12, TargetDay = 30,
                TargetKind = GodModeObserver.Core.SimTargetKind.SpecificMatch,
                HasTargetMatchToday = true,
                HasMajorMatchToday = true,
                HasMajorFinalToday = true,
                HasBigEventFinalToday = true,
                HasFollowedTeamMatchToday = true,
                PauseOnMajorFinal = true,
                PauseOnBigEventFinal = true,
                PauseOnFollowedTeamMatch = true,
                PauseOnTop20Reveal = true,
                FeaturedMatchLabel = "MOUZ vs Vitality"
            };
            Assert(GodModeObserver.Core.ObserverLogic.EvaluatePauseReason(ctx).StartsWith("Target match ready:"), "SpecificMatch wins priority");

            ctx.TargetKind = GodModeObserver.Core.SimTargetKind.NextMajor;
            AssertEqual("Major started!", GodModeObserver.Core.ObserverLogic.EvaluatePauseReason(ctx), "NextMajor wins over finals");

            ctx.TargetKind = GodModeObserver.Core.SimTargetKind.Days;
            Assert(GodModeObserver.Core.ObserverLogic.EvaluatePauseReason(ctx).StartsWith("Major Grand Final:"), "MajorFinal wins over BigEvent/Followed/Top20");

            ctx.HasMajorFinalToday = false;
            Assert(GodModeObserver.Core.ObserverLogic.EvaluatePauseReason(ctx).StartsWith("Big Event Final:"), "BigEventFinal wins over Followed/Top20");

            ctx.HasBigEventFinalToday = false;
            Assert(GodModeObserver.Core.ObserverLogic.EvaluatePauseReason(ctx).StartsWith("Followed team match:"), "FollowedTeam wins over Top20");

            ctx.HasFollowedTeamMatchToday = false;
            AssertEqual("HLTV Top 20 Awards Day!", GodModeObserver.Core.ObserverLogic.EvaluatePauseReason(ctx), "Top20 wins over target date");

            ctx.PauseOnTop20Reveal = false;
            Assert(GodModeObserver.Core.ObserverLogic.EvaluatePauseReason(ctx).StartsWith("Reached target date"), "TargetDate triggers last");

            ctx.TargetYear = 0;
            AssertEqual(null, GodModeObserver.Core.ObserverLogic.EvaluatePauseReason(ctx), "Returns null when no trigger fires");
        }

        private static void TestObserverSpectatorRouting()
        {
            foreach (GodModeObserver.Core.SpectatorPauseKind pk in Enum.GetValues(typeof(GodModeObserver.Core.SpectatorPauseKind)))
            {
                foreach (GodModeObserver.Core.SpectatorScreen sc in Enum.GetValues(typeof(GodModeObserver.Core.SpectatorScreen)))
                {
                    var lead = GodModeObserver.Core.ObserverLogic.ResolveSpectatorNextLead(pk, sc);
                    Assert(lead == GodModeObserver.Core.SpectatorLead.ToOverview ||
                           lead == GodModeObserver.Core.SpectatorLead.ToMatch ||
                           lead == GodModeObserver.Core.SpectatorLead.ToNewMap ||
                           lead == GodModeObserver.Core.SpectatorLead.ToDashboard,
                           $"Safe spectator lead for {pk}/{sc}: {lead}");
                }
            }
            AssertEqual(GodModeObserver.Core.SpectatorLead.ToDashboard, GodModeObserver.Core.ObserverLogic.ResolveSpectatorNextLead(GodModeObserver.Core.SpectatorPauseKind.MatchOver, GodModeObserver.Core.SpectatorScreen.Overview), "MatchOver skips Speech straight to Dashboard");
            AssertEqual(GodModeObserver.Core.SpectatorLead.ToNewMap, GodModeObserver.Core.ObserverLogic.ResolveSpectatorNextLead(GodModeObserver.Core.SpectatorPauseKind.MapOver, GodModeObserver.Core.SpectatorScreen.Overview), "MapOver goes to Next Map");
            AssertEqual(GodModeObserver.Core.SpectatorLead.ToOverview, GodModeObserver.Core.ObserverLogic.ResolveSpectatorNextLead(GodModeObserver.Core.SpectatorPauseKind.AwaitingMapStart, GodModeObserver.Core.SpectatorScreen.Intro), "Intro goes to Overview");
            AssertEqual(GodModeObserver.Core.SpectatorLead.ToMatch, GodModeObserver.Core.ObserverLogic.ResolveSpectatorNextLead(GodModeObserver.Core.SpectatorPauseKind.AwaitingMapStart, GodModeObserver.Core.SpectatorScreen.Overview), "Overview skips coach menus straight to Live Match");
        }

        private static void TestObserverEmailDismissal()
        {
            Assert(GodModeObserver.Core.ObserverLogic.ShouldAutoDismissEmailInObserver(true, false, false), "Unemployed routine email dismissed");
            Assert(GodModeObserver.Core.ObserverLogic.ShouldAutoDismissEmailInObserver(true, true, false), "Unapplied random job offer dismissed in observer sim");
            Assert(!GodModeObserver.Core.ObserverLogic.ShouldAutoDismissEmailInObserver(true, true, true), "Applied job offer preserved");
            Assert(!GodModeObserver.Core.ObserverLogic.ShouldAutoDismissEmailInObserver(false, false, false), "Employed manager must-respond email preserved");
        }
    }
}
