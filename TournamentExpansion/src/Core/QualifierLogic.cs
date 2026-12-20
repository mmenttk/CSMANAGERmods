using System;
using System.Collections.Generic;
using System.Linq;
using TournamentExpansion.Models;

namespace TournamentExpansion.Core
{
    public sealed class QualifierStageDescriptor
    {
        public int StageId;
        public int TournamentId;
        public int Template;
        public int StageIndex;
        public int Region;
        public long StartDayKey; // comparable integer YYYYMMDD
        public bool Outdated;
        public bool MatchesPopulated;
        public int Capacity;
        public int CurrentParticipants;
    }

    public sealed class QualifierAdvancementPlan
    {
        public QualifierLinkRule Rule;
        public QualifierStageDescriptor TargetStage;
        public List<int> TeamIdsToAdd = new List<int>();
        public List<int> SkippedDuplicateTeamIds = new List<int>();
        public int ReleasedToVrsCount;
    }

    /// <summary>
    /// Pure, Unity-free qualifier routing, slot reservation, duplicate prevention,
    /// and underfill fallback logic. Shared with unit tests.
    /// </summary>
    public static class QualifierLogic
    {
        public static QualifierStageDescriptor ResolveTargetStage(
            QualifierLinkRule rule,
            QualifierStageDescriptor sourceStage,
            IEnumerable<QualifierStageDescriptor> allStages)
        {
            if (rule == null || sourceStage == null || allStages == null)
            {
                return null;
            }

            // Strictly match upcoming non-outdated, unpopulated target stages starting on/after the source stage.
            // Returns null if no future edition exists yet (e.g. Dec 2026 Major waiting for Nov 2027 World Finals).
            var candidates = allStages
                .Where(s => !s.Outdated
                    && !s.MatchesPopulated
                    && s.TournamentId != sourceStage.TournamentId
                    && rule.MatchesTarget(s.Template, s.StageIndex, s.Region)
                    && s.StartDayKey >= sourceStage.StartDayKey)
                .OrderBy(s => s.StartDayKey)
                .ThenBy(s => s.TournamentId)
                .ThenBy(s => s.StageId)
                .ToList();

            return candidates.Count > 0 ? candidates[0] : null;
        }

        public static int CountTotalExternalSpots(
            QualifierStageDescriptor targetStage,
            IEnumerable<QualifierLinkRule> rules,
            IEnumerable<QualifierStageDescriptor> allStages)
        {
            if (targetStage == null || rules == null || allStages == null)
            {
                return 0;
            }

            int total = 0;
            foreach (var rule in rules)
            {
                if (!rule.MatchesTarget(targetStage.Template, targetStage.StageIndex, targetStage.Region))
                {
                    continue;
                }

                // Count matching source stages that actually resolve to THIS targetStage instance
                var matchingSources = allStages
                    .Where(s => rule.MatchesSource(s.Template, s.StageIndex, s.Region))
                    .Where(s =>
                    {
                        var resolved = ResolveTargetStage(rule, s, allStages);
                        return resolved != null && resolved.StageId == targetStage.StageId;
                    });

                total += matchingSources.Count() * rule.SpotCount;
            }
            return total;
        }

        public static int CountUnfilledExternalSpots(
            QualifierStageDescriptor targetStage,
            IEnumerable<QualifierLinkRule> rules,
            IEnumerable<QualifierStageDescriptor> allStages,
            ISet<int> fallbackTriggeredStageIds = null,
            IDictionary<string, List<int>> filledSlots = null,
            ISet<int> processedSourceStageIds = null)
        {
            if (targetStage == null || rules == null || allStages == null)
            {
                return 0;
            }

            if (fallbackTriggeredStageIds != null && fallbackTriggeredStageIds.Contains(targetStage.StageId))
            {
                return 0;
            }

            int unfilled = 0;
            foreach (var rule in rules)
            {
                if (!rule.MatchesTarget(targetStage.Template, targetStage.StageIndex, targetStage.Region))
                {
                    continue;
                }

                var matchingSources = allStages
                    .Where(s => !s.Outdated
                        && (processedSourceStageIds == null || !processedSourceStageIds.Contains(s.StageId))
                        && rule.MatchesSource(s.Template, s.StageIndex, s.Region))
                    .Where(s =>
                    {
                        var resolved = ResolveTargetStage(rule, s, allStages);
                        return resolved != null && resolved.StageId == targetStage.StageId;
                    });

                foreach (var src in matchingSources)
                {
                    int alreadyFilled = 0;
                    if (filledSlots != null)
                    {
                        string key = MakeLedgerKey(src.TournamentId, src.StageId, targetStage.TournamentId, targetStage.StageId);
                        if (filledSlots.TryGetValue(key, out var list) && list != null)
                        {
                            alreadyFilled = list.Count;
                        }
                    }
                    unfilled += Math.Max(0, rule.SpotCount - alreadyFilled);
                }
            }

            int openCapacity = Math.Max(0, targetStage.Capacity - targetStage.CurrentParticipants);
            return Math.Min(unfilled, openCapacity);
        }

        public static List<QualifierAdvancementPlan> BuildAdvancementPlans(
            QualifierStageDescriptor sourceStage,
            IEnumerable<QualifierLinkRule> rules,
            IEnumerable<QualifierStageDescriptor> allStages,
            Func<int, int> getTeamIdAtPosition,
            Func<int, int, bool> isTeamAlreadyInTournament,
            int maxSourcePosition = 0)
        {
            var plans = new List<QualifierAdvancementPlan>();
            if (sourceStage == null || rules == null || allStages == null || getTeamIdAtPosition == null)
            {
                return plans;
            }

            // Track teams newly assigned within this batch so a higher-priority rule wins (e.g. 1st-2nd -> Stage 3 before Stage 2)
            var assignedInBatch = new Dictionary<int, HashSet<int>>(); // targetTournamentId -> teamIds

            var matchingRules = rules
                .Where(r => r.MatchesSource(sourceStage.Template, sourceStage.StageIndex, sourceStage.Region))
                .OrderBy(r => r.priority)
                .ThenBy(r => r.minPosition)
                .ToList();

            foreach (var rule in matchingRules)
            {
                var target = ResolveTargetStage(rule, sourceStage, allStages);
                if (target == null)
                {
                    continue;
                }

                if (!assignedInBatch.TryGetValue(target.TournamentId, out var batchSet))
                {
                    batchSet = new HashSet<int>();
                    assignedInBatch[target.TournamentId] = batchSet;
                }

                var plan = new QualifierAdvancementPlan
                {
                    Rule = rule,
                    TargetStage = target
                };

                int remainingCapacity = Math.Max(0, target.Capacity - target.CurrentParticipants);
                int maxToAdd = Math.Min(rule.SpotCount, remainingCapacity);
                bool useNextEligible = string.Equals(rule.duplicatePolicy, QualifierDuplicatePolicies.NextEligible, StringComparison.OrdinalIgnoreCase);

                if (!useNextEligible)
                {
                    // WorldRanking / VRS policy: duplicate winner's extra spot is released to VRS instead of rolling down
                    for (int pos = rule.minPosition; pos <= rule.maxPosition; pos++)
                    {
                        if (plan.TeamIdsToAdd.Count >= remainingCapacity)
                        {
                            break;
                        }
                        int teamId = getTeamIdAtPosition(pos);
                        if (teamId <= 0)
                        {
                            continue;
                        }

                        bool alreadyInTarget = batchSet.Contains(teamId)
                            || (isTeamAlreadyInTournament != null && isTeamAlreadyInTournament(target.TournamentId, teamId));

                        if (alreadyInTarget)
                        {
                            plan.SkippedDuplicateTeamIds.Add(teamId);
                            plan.ReleasedToVrsCount++;
                            continue;
                        }

                        plan.TeamIdsToAdd.Add(teamId);
                        batchSet.Add(teamId);
                    }
                }
                else
                {
                    // NextEligible policy: skip duplicates and roll down to the next eligible finisher in the same stage
                    int scanLimit = Math.Max(rule.maxPosition, maxSourcePosition > 0 ? maxSourcePosition : sourceStage.Capacity);
                    for (int pos = rule.minPosition; pos <= scanLimit; pos++)
                    {
                        if (plan.TeamIdsToAdd.Count >= maxToAdd)
                        {
                            break;
                        }
                        int teamId = getTeamIdAtPosition(pos);
                        if (teamId <= 0)
                        {
                            continue;
                        }

                        bool alreadyInTarget = batchSet.Contains(teamId)
                            || (isTeamAlreadyInTournament != null && isTeamAlreadyInTournament(target.TournamentId, teamId));

                        if (alreadyInTarget)
                        {
                            plan.SkippedDuplicateTeamIds.Add(teamId);
                            continue;
                        }

                        plan.TeamIdsToAdd.Add(teamId);
                        batchSet.Add(teamId);
                    }

                    if (plan.TeamIdsToAdd.Count < maxToAdd)
                    {
                        plan.ReleasedToVrsCount += maxToAdd - plan.TeamIdsToAdd.Count;
                    }
                }

                if (plan.TeamIdsToAdd.Count > 0 || plan.SkippedDuplicateTeamIds.Count > 0 || plan.ReleasedToVrsCount > 0)
                {
                    plans.Add(plan);
                    target.CurrentParticipants += plan.TeamIdsToAdd.Count;
                }
            }

            return plans;
        }

        public static string MakeLedgerKey(int sourceTournamentId, int sourceStageId, int targetTournamentId, int targetStageId)
        {
            return $"{sourceTournamentId}:{sourceStageId}:{targetTournamentId}:{targetStageId}";
        }

        public static long ToDayKey(int year, int month, int day)
        {
            return (long)year * 10000L + (long)month * 100L + day;
        }

        public static bool ShouldTriggerFallback(QualifierStageDescriptor targetStage, long currentDayKey, int fallbackDaysBeforeStart = 1)
        {
            if (targetStage == null || targetStage.Outdated || targetStage.MatchesPopulated)
            {
                return false;
            }
            if (targetStage.CurrentParticipants >= targetStage.Capacity)
            {
                return false;
            }
            // Approximate day difference check (exact calendar day diff done in Unity adapter)
            return targetStage.StartDayKey - currentDayKey <= fallbackDaysBeforeStart;
        }
    }
}
