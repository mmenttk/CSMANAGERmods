using System;
using System.Collections.Generic;
using System.Linq;

namespace DynamicRivalries.Core
{
    public enum RivalryTier
    {
        None = 0,
        HeatingUp = 1,
        Rivalry = 2,
        FierceDerby = 3,
        BloodFeud = 4
    }

    public class RivalryMatchSample
    {
        public int Team1Id { get; set; }
        public int Team2Id { get; set; }
        public int WinnerTeamId { get; set; }
        public bool IsPlayoff { get; set; }
        public bool IsMajor { get; set; }
        public bool IsFinal { get; set; }
        public string TournamentName { get; set; } = "";
        public int Year { get; set; }
    }

    public class RivalryTransferSample
    {
        public int FromTeamId { get; set; }
        public int ToTeamId { get; set; }
        public string PlayerName { get; set; } = "";
        public int Fee { get; set; }
        public int Year { get; set; }
    }

    public class RivalryReport
    {
        public int TeamAId { get; set; }
        public int TeamBId { get; set; }
        public int HeatScore { get; set; }
        public RivalryTier Tier { get; set; }
        public string TierLabel { get; set; } = "NONE";
        public int TotalMeetings { get; set; }
        public int PlayoffMeetings { get; set; }
        public int MajorMeetings { get; set; }
        public int FinalsMeetings { get; set; }
        public List<string> PoachedPlayers { get; set; } = new List<string>();
        public string StorylineSummary { get; set; } = "";
    }

    public static class RivalryLogic
    {
        public static RivalryReport EvaluateRivalry(
            int teamA,
            int teamB,
            IEnumerable<RivalryMatchSample> matches,
            IEnumerable<RivalryTransferSample> transfers)
        {
            var report = new RivalryReport { TeamAId = teamA, TeamBId = teamB };
            if (teamA <= 0 || teamB <= 0 || teamA == teamB)
            {
                return report;
            }

            int winsA = 0, winsB = 0;
            if (matches != null)
            {
                foreach (var m in matches)
                {
                    if (m == null) continue;
                    bool pair = (m.Team1Id == teamA && m.Team2Id == teamB) ||
                                (m.Team1Id == teamB && m.Team2Id == teamA);
                    if (!pair) continue;

                    report.TotalMeetings++;
                    if (m.IsPlayoff) report.PlayoffMeetings++;
                    if (m.IsMajor) report.MajorMeetings++;
                    if (m.IsFinal) report.FinalsMeetings++;

                    if (m.WinnerTeamId == teamA) winsA++;
                    else if (m.WinnerTeamId == teamB) winsB++;
                }
            }

            var poached = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (transfers != null)
            {
                foreach (var t in transfers)
                {
                    if (t == null) continue;
                    bool pair = (t.FromTeamId == teamA && t.ToTeamId == teamB) ||
                                (t.FromTeamId == teamB && t.ToTeamId == teamA);
                    if (!pair) continue;
                    string name = string.IsNullOrWhiteSpace(t.PlayerName) ? "Star Transfer" : t.PlayerName.Trim();
                    poached.Add(name);
                }
            }
            report.PoachedPlayers = poached.ToList();

            int closeSeriesBonus = (report.TotalMeetings >= 4 && Math.Abs(winsA - winsB) <= 2) ? 8 : 0;
            report.HeatScore =
                report.TotalMeetings * 4 +
                report.PlayoffMeetings * 10 +
                report.MajorMeetings * 14 +
                report.FinalsMeetings * 18 +
                report.PoachedPlayers.Count * 12 +
                closeSeriesBonus;

            if (report.HeatScore >= 90)
            {
                report.Tier = RivalryTier.BloodFeud;
                report.TierLabel = "BLOOD FEUD";
            }
            else if (report.HeatScore >= 65)
            {
                report.Tier = RivalryTier.FierceDerby;
                report.TierLabel = "FIERCE DERBY";
            }
            else if (report.HeatScore >= 40)
            {
                report.Tier = RivalryTier.Rivalry;
                report.TierLabel = "RIVALRY";
            }
            else if (report.HeatScore >= 22)
            {
                report.Tier = RivalryTier.HeatingUp;
                report.TierLabel = "HEATING UP";
            }
            else
            {
                report.Tier = RivalryTier.None;
                report.TierLabel = "NONE";
            }

            var parts = new List<string>();
            if (report.TotalMeetings > 0) parts.Add($"{report.TotalMeetings} meeting{(report.TotalMeetings == 1 ? "" : "s")}");
            if (report.PlayoffMeetings > 0) parts.Add($"{report.PlayoffMeetings} playoff clash{(report.PlayoffMeetings == 1 ? "" : "es")}");
            if (report.MajorMeetings > 0) parts.Add($"{report.MajorMeetings} Major{(report.MajorMeetings == 1 ? "" : "s")}");
            if (report.FinalsMeetings > 0) parts.Add($"{report.FinalsMeetings} Grand Final{(report.FinalsMeetings == 1 ? "" : "s")}");
            if (report.PoachedPlayers.Count > 0)
            {
                parts.Add("Poached: " + string.Join(", ", report.PoachedPlayers.Take(3)));
            }
            report.StorylineSummary = string.Join("  •  ", parts);
            return report;
        }

        public static float ComputeDerbySkillBoost(RivalryTier tier, float intensityMult = 1.0f)
        {
            float baseDelta;
            switch (tier)
            {
                case RivalryTier.Rivalry: baseDelta = 0.015f; break;
                case RivalryTier.FierceDerby: baseDelta = 0.025f; break;
                case RivalryTier.BloodFeud: baseDelta = 0.035f; break;
                default: return 1.0f;
            }

            float k = intensityMult < 0f ? 0f : (intensityMult > 2f ? 2f : intensityMult);
            float mult = 1.0f + baseDelta * k;
            return mult > 1.06f ? 1.06f : mult;
        }
    }
}
