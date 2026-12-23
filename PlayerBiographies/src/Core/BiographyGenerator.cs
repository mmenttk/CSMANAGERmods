using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PlayerBiographies.Core
{
    /// <summary>
    /// Pure .NET FM-style player biography generator (zero Unity dependencies).
    /// Produces deterministic, evolving narrative biographies, media taglines, trivia,
    /// and timeline summaries in both Roast (deadpan HLTV/Liquipedia humor) and CleanFm tones.
    /// </summary>
    public static class BiographyGenerator
    {
        public static PlayerBioResult Generate(
            PlayerBioSnapshot snapshot,
            BioTone tone = BioTone.Roast,
            bool respectFogOfWar = false,
            int rerollOffset = 0)
        {
            var s = snapshot ?? new PlayerBioSnapshot();
            var picker = new BiographyTemplates.SeededPicker(BiographyTemplates.SeededPicker.ComputeSeed(s, rerollOffset));

            var (tagline, tier) = ResolveArchetype(s, tone);
            bool hidePrivateDetails = respectFogOfWar && s.ScoutingKnowledge < 6;

            var result = new PlayerBioResult
            {
                Tagline = tagline,
                TaglineTier = tier,
                HeaderSummary = BuildHeaderSummary(s),
                Sections = new List<BioSection>
                {
                    new BioSection
                    {
                        Title = "OVERVIEW & PLAYSTYLE",
                        Body = BuildOverviewSection(s, picker, tone, hidePrivateDetails)
                    },
                    new BioSection
                    {
                        Title = "CAREER & TRANSFER MARKET",
                        Body = BuildCareerSection(s, picker, tone)
                    },
                    new BioSection
                    {
                        Title = "SILVERWARE & FORM CHECK",
                        Body = BuildSilverwareSection(s, picker, tone)
                    },
                    new BioSection
                    {
                        Title = "LOCKER ROOM & MAP POOL",
                        Body = BuildLockerRoomSection(s, picker, tone, hidePrivateDetails)
                    }
                },
                TriviaBullets = BuildTriviaBullets(s, tone, hidePrivateDetails),
                TimelineEntries = BuildTimelineEntries(s)
            };

            result.PlainTextForClipboard = FormatForClipboard(s, result);
            return result;
        }

        public static bool IsMajorEvent(int stickerMoneyHigh, bool hasStickerMoney, string tournamentName)
        {
            if (stickerMoneyHigh > 0 || hasStickerMoney)
            {
                return true;
            }

            return !string.IsNullOrWhiteSpace(tournamentName) &&
                   tournamentName.IndexOf("major", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static (string Tagline, TaglineTier Tier) ResolveArchetype(PlayerBioSnapshot s, BioTone tone)
        {
            bool roast = tone == BioTone.Roast;

            if ((s.Top1Count >= 1 && s.MajorWins >= 2) || s.MajorWins >= 3)
            {
                return (roast ? "Living Legend" : "World-Class Legend", TaglineTier.Legend);
            }

            if (s.IsRetired && (s.MajorWins >= 1 || s.Top20Appearances >= 2 || s.MvpCount >= 2))
            {
                return (roast ? "Hall of Fame Unc" : "Retired Icon", TaglineTier.Legend);
            }

            if (s.IsRetired)
            {
                return (roast ? "Retired Server Tourist" : "Retired Professional", TaglineTier.Neutral);
            }

            if (s.MajorWins >= 1 && s.TotalMaps >= 30 && s.CareerRating > 0f && s.CareerRating < 0.96f)
            {
                return (roast ? "Carried to a Major" : "Major-Winning Support", TaglineTier.Meme);
            }

            if (s.IsBenched && s.MonthsBenchedOrFree >= 6)
            {
                return (roast ? "Contract Jail Inmate" : "Long-Term Bench Player", TaglineTier.Warning);
            }

            if (s.BiggestBuyoutFee >= 500_000 && s.CurrentTeamMaps >= 15 && s.CurrentTeamRating > 0f && s.CurrentTeamRating < 0.96f)
            {
                return (roast ? "Million-Dollar Flop" : "High-Profile Signing", TaglineTier.Warning);
            }

            if (s.YearlySalary >= 180_000 && s.TotalMaps >= 25 && s.CareerRating > 0f && s.CareerRating < 0.92f)
            {
                return (roast ? "Paycheck Stealer" : "Experienced Squad Player", TaglineTier.Warning);
            }

            if (s.MajorWins == 0 &&
                ((s.BestTop20Rank >= 1 && s.BestTop20Rank <= 5) ||
                 (s.CareerRating >= 1.18f && s.TotalMaps >= 80 && s.STierWins == 0)))
            {
                return (roast ? "Uncrowned King" : "Elite Contender", TaglineTier.Elite);
            }

            if (s.Top10Maps >= 15 && s.Top10Rating > 0f && (s.CareerRating - s.Top10Rating) >= 0.14f)
            {
                return (roast ? "Group-Stage Merchant" : "Consistent Circuit Performer", TaglineTier.Meme);
            }

            if (s.Top10Maps >= 15 && s.Top10Rating > 0f && (s.Top10Rating - s.CareerRating) >= 0.08f)
            {
                return (roast ? "Big-Game Merchant" : "Big-Match Specialist", TaglineTier.Elite);
            }

            if (s.Age <= 19 && (s.SkillAverage >= 13.5f || (s.TotalMaps >= 15 && s.CareerRating >= 1.15f)))
            {
                return (roast ? "Generational Wonderkid" : "Wonderkid", TaglineTier.Elite);
            }

            if (s.DesireToAwp >= 15 && s.Snipers > 0f && s.Snipers <= 10f)
            {
                return (roast ? "Delusional AWPer" : "Aspiring Sniper", TaglineTier.Meme);
            }

            if (s.AimAvg >= 15f && s.BrainAvg > 0f && s.BrainAvg <= 10.5f)
            {
                return (roast ? "All-Aim No-Brain" : "Explosive Entry Fragger", TaglineTier.Meme);
            }

            if (s.BrainAvg >= 15f && s.AimAvg > 0f && s.AimAvg <= 10.5f &&
                (IsPrimary(s.AssignedIgl) || s.DesireToIgl >= 14))
            {
                return (roast ? "300 IQ, 0.78 Rating" : "Tactical Mastermind", TaglineTier.Notable);
            }

            if (s.Pistols >= 15.5f && s.Smgs >= 14.5f && s.Rifles > 0f && s.Rifles <= 12.5f)
            {
                return (roast ? "Eco-Round Menace" : "Eco Specialist", TaglineTier.Meme);
            }

            if (s.Consistency > 0f && s.Consistency <= 7f && (s.AimAvg >= 13f || s.CareerRating >= 1.04f))
            {
                return (roast ? "Coin-Flip Simulator" : "Streaky Playmaker", TaglineTier.Meme);
            }

            if (s.SaleCount >= 4 || s.DistinctTeamsCount >= 5)
            {
                return (roast ? "Suitcase Pro" : "Seasoned Journeyman", TaglineTier.Notable);
            }

            if (s.KindMean >= 16 || (s.RivalNames != null && s.RivalNames.Count >= 2))
            {
                return (roast ? "Locker-Room Menace" : "Fierce Competitor", TaglineTier.Warning);
            }

            if (s.DistinctTeamsCount == 1 && s.TotalMaps >= 100 && s.LoyalMercenary <= 6)
            {
                return (roast ? "One-Club Lifer" : "Club Icon", TaglineTier.Notable);
            }

            if (s.MajorWins >= 1)
            {
                return ("Major Champion", TaglineTier.Legend);
            }

            if (s.Age >= 31)
            {
                return (roast ? "Last-Dance Unc" : "Veteran Leader", TaglineTier.Notable);
            }

            if (s.IsAcademy || s.Age <= 18)
            {
                return (roast ? "Academy Gamble" : "Youth Prospect", TaglineTier.Notable);
            }

            if (s.CurrentTeamId == 0 && s.MonthsBenchedOrFree >= 6)
            {
                return (roast ? "Free-Agent Ghost" : "Unattached Veteran", TaglineTier.Warning);
            }

            // Contextual role / rating fallbacks
            if (IsPrimary(s.AssignedSniper) && (s.Snipers >= 14f || s.CareerRating >= 1.10f))
            {
                return (roast ? "Star AWPer" : "Key Sniper", TaglineTier.Elite);
            }

            if (IsPrimary(s.AssignedIgl))
            {
                return (roast ? "IGL Tactician" : "In-Game Leader", TaglineTier.Notable);
            }

            if (s.Utility >= 15.5f && s.AimAvg < 13.5f)
            {
                return (roast ? "Utility Mule" : "Support Specialist", TaglineTier.Neutral);
            }

            if (s.CareerRating >= 1.20f && s.TotalMaps >= 20)
            {
                return (roast ? "Generational Carry" : "Star Player", TaglineTier.Elite);
            }

            if (s.IsBenched)
            {
                return (roast ? "Bench Warmer" : "Reserve Player", TaglineTier.Warning);
            }

            if (s.CareerRating >= 1.05f && s.TotalMaps >= 20)
            {
                return (roast ? "Reliable Rifler" : "Established Pro", TaglineTier.Notable);
            }

            if (s.Age <= 21)
            {
                return (roast ? "Up-and-Coming Rifler" : "Developing Talent", TaglineTier.Neutral);
            }

            return (roast ? "Circuit Grinder" : "Squad Player", TaglineTier.Neutral);
        }

        private static string BuildHeaderSummary(PlayerBioSnapshot s)
        {
            var parts = new List<string>
            {
                $"Age {s.Age}",
                SafeText(s.NationName, "Unknown")
            };

            if (s.IsRetired)
            {
                parts.Add("Retired");
            }
            else if (s.CurrentTeamId > 0 && !string.IsNullOrWhiteSpace(s.CurrentTeamName))
            {
                parts.Add(s.IsBenched ? $"{s.CurrentTeamName} (Benched)" : (s.IsAcademy ? $"{s.CurrentTeamName} Academy" : s.CurrentTeamName));
            }
            else
            {
                parts.Add("Free Agent");
            }

            if (s.TotalMaps > 0 && s.CareerRating > 0f)
            {
                parts.Add($"{FmtRating(s.CareerRating)} Career Rating ({s.TotalMaps} maps)");
            }
            else
            {
                parts.Add("0 Official Maps");
            }

            return string.Join("  •  ", parts);
        }

        private static string BuildOverviewSection(
            PlayerBioSnapshot s,
            BiographyTemplates.SeededPicker picker,
            BioTone tone,
            bool hidePrivateDetails)
        {
            var sb = new StringBuilder();
            string name = SafeText(s.Name, "This player");
            string nation = SafeText(s.NationName, "international");
            string team = SafeText(s.CurrentTeamName, "his current side");
            string status = string.IsNullOrWhiteSpace(s.ContractStatus) ? "regular" : s.ContractStatus.ToLowerInvariant();
            string roleDesc = DescribeRole(s);

            string opener;
            if (s.IsRetired && (s.MajorWins >= 1 || s.Top20Appearances >= 2 || s.MvpCount >= 2))
            {
                opener = BiographyTemplates.PickTone(picker, tone,
                    BiographyTemplates.IntroRetiredLegendRoast, BiographyTemplates.IntroRetiredLegendClean);
            }
            else if (s.IsRetired)
            {
                opener = BiographyTemplates.PickTone(picker, tone,
                    BiographyTemplates.IntroRetiredNormalRoast, BiographyTemplates.IntroRetiredNormalClean);
            }
            else if (s.IsAcademy)
            {
                opener = BiographyTemplates.PickTone(picker, tone,
                    BiographyTemplates.IntroAcademyRoast, BiographyTemplates.IntroAcademyClean);
            }
            else if (s.IsBenched)
            {
                opener = BiographyTemplates.PickTone(picker, tone,
                    BiographyTemplates.IntroBenchedRoast, BiographyTemplates.IntroBenchedClean);
            }
            else if (s.CurrentTeamId <= 0)
            {
                opener = BiographyTemplates.PickTone(picker, tone,
                    BiographyTemplates.IntroFreeAgentRoast, BiographyTemplates.IntroFreeAgentClean);
            }
            else
            {
                opener = BiographyTemplates.PickTone(picker, tone,
                    BiographyTemplates.IntroActiveRoast, BiographyTemplates.IntroActiveClean);
            }

            sb.Append(opener
                .Replace("{name}", name)
                .Replace("{age}", s.Age.ToString(CultureInfo.InvariantCulture))
                .Replace("{nation}", nation)
                .Replace("{team}", team)
                .Replace("{status}", status)
                .Replace("{roleDesc}", roleDesc));

            if (s.SetForRetirement && !s.IsRetired)
            {
                sb.Append(tone == BioTone.Roast
                    ? " He has already announced his upcoming retirement, officially entering the 'one last Major before coaching or streaming gambling slots' arc."
                    : " He has already announced his intention to retire at the conclusion of the current period.");
            }

            sb.Append(' ');

            if (hidePrivateDetails)
            {
                sb.Append(BiographyTemplates.PickTone(picker, tone,
                    BiographyTemplates.FogSkillRumorRoast, BiographyTemplates.FogSkillRumorClean));
                return sb.ToString().Trim();
            }

            if (s.DesireToAwp >= 15 && s.Snipers > 0f && s.Snipers <= 10f)
            {
                sb.Append(BiographyTemplates.PickTone(picker, tone,
                        BiographyTemplates.ParadoxDelusionalAwpRoast, BiographyTemplates.ParadoxDelusionalAwpClean)
                    .Replace("{awpDesire}", s.DesireToAwp.ToString(CultureInfo.InvariantCulture))
                    .Replace("{sniper}", FmtSkill(s.Snipers)));
            }
            else if (s.AimAvg >= 15f && s.BrainAvg > 0f && s.BrainAvg <= 10.5f)
            {
                sb.Append(BiographyTemplates.PickTone(picker, tone,
                        BiographyTemplates.ParadoxAllAimNoBrainRoast, BiographyTemplates.ParadoxAllAimNoBrainClean)
                    .Replace("{aim}", FmtSkill(s.AimAvg))
                    .Replace("{brain}", FmtSkill(s.BrainAvg)));
            }
            else if (s.BrainAvg >= 15f && s.AimAvg > 0f && s.AimAvg <= 10.5f &&
                     (IsPrimary(s.AssignedIgl) || s.DesireToIgl >= 14))
            {
                sb.Append(BiographyTemplates.PickTone(picker, tone,
                        BiographyTemplates.ParadoxBrainIglRoast, BiographyTemplates.ParadoxBrainIglClean)
                    .Replace("{aim}", FmtSkill(s.AimAvg))
                    .Replace("{brain}", FmtSkill(s.BrainAvg)));
            }
            else if (s.Pistols >= 15.5f && s.Smgs >= 14.5f && s.Rifles > 0f && s.Rifles <= 12.5f)
            {
                sb.Append(BiographyTemplates.PickTone(picker, tone,
                        BiographyTemplates.ParadoxEcoMenaceRoast, BiographyTemplates.ParadoxEcoMenaceClean)
                    .Replace("{pistols}", FmtSkill(s.Pistols))
                    .Replace("{smgs}", FmtSkill(s.Smgs))
                    .Replace("{rifles}", FmtSkill(s.Rifles)));
            }
            else if (s.Consistency > 0f && s.Consistency <= 7f && (s.AimAvg >= 13f || s.CareerRating >= 1.04f))
            {
                sb.Append(BiographyTemplates.PickTone(picker, tone,
                        BiographyTemplates.ParadoxCoinFlipRoast, BiographyTemplates.ParadoxCoinFlipClean)
                    .Replace("{consistency}", FmtSkill(s.Consistency)));
            }
            else if (s.SkillAverage >= 14.5f)
            {
                sb.Append(tone == BioTone.Roast
                    ? $"Mechanically frightening ({FmtSkill(s.AimAvg)}/20 aim, {FmtSkill(s.Rifles)}/20 rifles), he routinely forces opposing coaches to spend their entire timeout staring silently at a tactical tablet."
                    : $"Possessing elite all-round quality ({FmtSkill(s.AimAvg)}/20 aim average), he provides dependable firepower and composure in high-pressure rounds.");
            }
            else if (s.Composure > 0f && s.Composure <= 7f && s.AimAvg >= 13f)
            {
                sb.Append(tone == BioTone.Roast
                    ? $"His aim looks crisp in warmup ({FmtSkill(s.AimAvg)}/20), though his {FmtSkill(s.Composure)}/20 composure means 1v1 clutches on match point often end in an unscheduled heart-rate spike."
                    : $"Technically capable ({FmtSkill(s.AimAvg)}/20 aim average), he is still working to stay calm under late-round pressure ({FmtSkill(s.Composure)}/20 composure).");
            }
            else if (!string.IsNullOrWhiteSpace(s.PreferredPlaystyle))
            {
                sb.Append(tone == BioTone.Roast
                    ? $"He favors a {s.PreferredPlaystyle.ToLowerInvariant()} playstyle with {FmtSkill(s.AimAvg)}/20 aim and {FmtSkill(s.BrainAvg)}/20 game sense—not quite terrifying, not quite terrible, entirely capable of ruining a favorite's day."
                    : $"Comfortable within a {s.PreferredPlaystyle.ToLowerInvariant()} system, he balances {FmtSkill(s.AimAvg)}/20 aim with {FmtSkill(s.BrainAvg)}/20 tactical awareness.");
            }
            else
            {
                sb.Append(tone == BioTone.Roast
                    ? $"Sporting {FmtSkill(s.AimAvg)}/20 aim and {FmtSkill(s.BrainAvg)}/20 tactical fundamentals, he operates firmly in the honest-work tier of professional Counter-Strike."
                    : $"He brings balanced fundamentals across the board ({FmtSkill(s.AimAvg)}/20 aim, {FmtSkill(s.BrainAvg)}/20 game sense).");
            }

            if (s.Aggression >= 17f)
            {
                sb.Append(tone == BioTone.Roast
                    ? " His W-key reportedly lacks any return spring."
                    : " He naturally gravitates toward aggressive, space-taking plays.");
            }

            return sb.ToString().Trim();
        }

        private static string BuildCareerSection(
            PlayerBioSnapshot s,
            BiographyTemplates.SeededPicker picker,
            BioTone tone)
        {
            var sentences = new List<string>();

            if (s.BiggestBuyoutFee >= 500_000 && !string.IsNullOrWhiteSpace(s.BiggestBuyoutToTeam))
            {
                string fromTeam = SafeText(s.BiggestBuyoutFromTeam, "his former org");
                string toTeam = s.BiggestBuyoutToTeam;
                string fee = FmtMoney(s.BiggestBuyoutFee);
                string year = s.BiggestBuyoutYear > 0 ? s.BiggestBuyoutYear.ToString(CultureInfo.InvariantCulture) : "recent memory";

                if (s.CurrentTeamMaps >= 15 && s.CurrentTeamRating > 0f && s.CurrentTeamRating < 0.96f)
                {
                    int costPerMap = s.CurrentTeamMaps > 0 ? s.BiggestBuyoutFee / s.CurrentTeamMaps : s.BiggestBuyoutFee;
                    sentences.Add(BiographyTemplates.PickTone(picker, tone,
                            BiographyTemplates.BuyoutFlopRoast, BiographyTemplates.BuyoutFlopClean)
                        .Replace("{fromTeam}", fromTeam)
                        .Replace("{toTeam}", toTeam)
                        .Replace("{fee}", fee)
                        .Replace("{year}", year)
                        .Replace("{rating}", FmtRating(s.CurrentTeamRating))
                        .Replace("{maps}", s.CurrentTeamMaps.ToString(CultureInfo.InvariantCulture))
                        .Replace("{costPerMap}", FmtMoney(costPerMap)));
                }
                else if (s.CurrentTeamMaps >= 15 && s.CurrentTeamRating >= 1.12f)
                {
                    sentences.Add(BiographyTemplates.PickTone(picker, tone,
                            BiographyTemplates.BuyoutStealRoast, BiographyTemplates.BuyoutStealClean)
                        .Replace("{fromTeam}", fromTeam)
                        .Replace("{toTeam}", toTeam)
                        .Replace("{fee}", fee)
                        .Replace("{year}", year)
                        .Replace("{rating}", FmtRating(s.CurrentTeamRating))
                        .Replace("{maps}", s.CurrentTeamMaps.ToString(CultureInfo.InvariantCulture)));
                }
                else
                {
                    sentences.Add(tone == BioTone.Roast
                        ? $"His marquee career transaction remains a {fee} switch from {fromTeam} to {toTeam} in {year}, a price tag that keeps accountants nervously monitoring every pistol round."
                        : $"His largest recorded transfer was a {fee} move from {fromTeam} to {toTeam} in {year}.");
                }
            }
            else if (s.SaleCount >= 4 || s.DistinctTeamsCount >= 5)
            {
                sentences.Add(BiographyTemplates.PickTone(picker, tone,
                        BiographyTemplates.SuitcaseRoast, BiographyTemplates.SuitcaseClean)
                    .Replace("{sales}", s.SaleCount.ToString(CultureInfo.InvariantCulture))
                    .Replace("{orgs}", Math.Max(s.DistinctTeamsCount, s.SaleCount + 1).ToString(CultureInfo.InvariantCulture)));
            }
            else if (s.DistinctTeamsCount == 1 && s.TotalMaps >= 100)
            {
                string club = SafeText(s.CurrentTeamName, "one organization");
                sentences.Add(BiographyTemplates.PickTone(picker, tone,
                        BiographyTemplates.OneClubRoast, BiographyTemplates.OneClubClean)
                    .Replace("{team}", club)
                    .Replace("{maps}", s.TotalMaps.ToString(CultureInfo.InvariantCulture)));
            }
            else if (s.DistinctTeamsCount > 1)
            {
                sentences.Add(tone == BioTone.Roast
                    ? $"Having represented {s.DistinctTeamsCount} organizations so far, he knows exactly where the good catering is at every studio LAN."
                    : $"He has competed for {s.DistinctTeamsCount} organizations across his recorded career.");
            }
            else if (s.CurrentTeamId > 0 && !string.IsNullOrWhiteSpace(s.CurrentTeamName))
            {
                sentences.Add(tone == BioTone.Roast
                    ? $"Still on his first major chapter with {s.CurrentTeamName}, he has not yet triggered a messy late-night 'thank you for everything' graphic."
                    : $"He is currently progressing through his spell with {s.CurrentTeamName}.");
            }
            else
            {
                sentences.Add(tone == BioTone.Roast
                    ? "With minimal transfer drama on file, his career ledger currently reads like a crisp spreadsheet waiting for its first reckless buyout."
                    : "His career transfer record remains relatively quiet to date.");
            }

            if (s.ReturnedToFormerOrg && !string.IsNullOrWhiteSpace(s.FormerOrgName))
            {
                sentences.Add(tone == BioTone.Roast
                    ? $"In classic Counter-Strike fashion, he even completed a nostalgic boomerang reunion with {s.FormerOrgName}—proving nobody in esports ever truly deletes their ex's Discord."
                    : $"Notably, he later returned for a second spell with former organization {s.FormerOrgName}.");
            }

            if (s.IsBenched && s.MonthsBenchedOrFree >= 6)
            {
                sentences.Add(tone == BioTone.Roast
                    ? $"Now {s.MonthsBenchedOrFree} months deep in contract jail, he has mastered reading subtle buyout rumors while collecting checks without risking a single negative K/D."
                    : $"He has spent {s.MonthsBenchedOrFree} months inactive on the bench while awaiting his next opportunity.");
            }
            else if (s.IsTransferListed && s.AskingPrice > 0)
            {
                sentences.Add(tone == BioTone.Roast
                    ? $"Management has openly placed him on the transfer list at {FmtMoney(s.AskingPrice)}, the polite corporate way of saying 'please take this contract off our spreadsheet.'"
                    : $"He is currently transfer-listed with an asking price of {FmtMoney(s.AskingPrice)}.");
            }
            else if (s.YearlySalary >= 180_000 && s.TotalMaps >= 25 && s.CareerRating > 0f && s.CareerRating < 0.92f)
            {
                sentences.Add(BiographyTemplates.PickTone(picker, tone,
                        BiographyTemplates.PaycheckRoast, BiographyTemplates.PaycheckClean)
                    .Replace("{salary}", FmtMoney(s.YearlySalary))
                    .Replace("{rating}", FmtRating(s.CareerRating)));
            }
            else if (s.YearlySalary > 0 && s.CurrentTeamId > 0)
            {
                sentences.Add(tone == BioTone.Roast
                    ? $"He takes home {FmtMoney(s.YearlySalary)} annually on a contract running through {s.ContractEndYear}, which feels either well-earned or deeply ambitious depending on the scoreboard."
                    : $"He earns {FmtMoney(s.YearlySalary)} per year under terms running through {s.ContractEndYear}.");
            }

            return string.Join(" ", sentences);
        }

        private static string BuildSilverwareSection(
            PlayerBioSnapshot s,
            BiographyTemplates.SeededPicker picker,
            BioTone tone)
        {
            var sentences = new List<string>();

            if (s.TotalMaps <= 0)
            {
                sentences.Add(BiographyTemplates.PickTone(picker, tone,
                    BiographyTemplates.NoMapsRoast, BiographyTemplates.NoMapsClean));
                return string.Join(" ", sentences);
            }

            int totalTitles = s.MajorWins + s.STierWins + s.OtherWins;
            if (s.MajorWins >= 1)
            {
                string majorWord = s.MajorWins == 1 ? "1 Major" : $"{s.MajorWins} Majors";
                if (s.CareerRating < 0.96f && s.TotalMaps >= 30)
                {
                    sentences.Add(tone == BioTone.Roast
                        ? $"Critics can say whatever they want—he owns {majorWord} ({totalTitles} total titles) despite a {FmtRating(s.CareerRating)} career rating, proving timing and great teammates beat aim labs every time."
                        : $"He has lifted {majorWord} as part of {totalTitles} total titles, contributing veteran discipline to championship runs.");
                }
                else
                {
                    string titlesNote = totalTitles > s.MajorWins ? $" ({totalTitles} total titles)" : string.Empty;
                    sentences.Add(tone == BioTone.Roast
                        ? $"His trophy case boasts {majorWord}{titlesNote} alongside {s.MvpCount} MVP and {s.EvpCount} EVP medals, permanently exempting him from 'never won anything real' forum bait."
                        : $"He has claimed {majorWord}{titlesNote}, backed by {s.MvpCount} MVP and {s.EvpCount} EVP honors.");
                }
            }
            else if (s.STierWins >= 1)
            {
                string latest = !string.IsNullOrWhiteSpace(s.LatestNotableWinName)
                    ? $" (including {s.LatestNotableWinName})"
                    : string.Empty;
                sentences.Add(tone == BioTone.Roast
                    ? $"He holds {s.STierWins} S-tier crown{(s.STierWins == 1 ? "" : "s")}{latest} plus {s.MvpCount} MVP and {s.EvpCount} EVP nods, though a Major trophy still politely dodges his grasp."
                    : $"He has secured {s.STierWins} S-tier title{(s.STierWins == 1 ? "" : "s")}{latest}, collecting {s.MvpCount} MVP and {s.EvpCount} EVP awards along the way.");
            }
            else
            {
                sentences.Add(BiographyTemplates.PickTone(picker, tone,
                        BiographyTemplates.DroughtRoast, BiographyTemplates.DroughtClean)
                    .Replace("{maps}", s.TotalMaps.ToString(CultureInfo.InvariantCulture))
                    .Replace("{rating}", FmtRating(s.CareerRating)));
            }

            if (s.Top20Appearances > 0 && s.BestTop20Rank > 0)
            {
                string yr = s.BestTop20Year > 0 ? $" in {s.BestTop20Year}" : string.Empty;
                sentences.Add(tone == BioTone.Roast
                    ? $"He has featured in the annual Top 20 {s.Top20Appearances} time{(s.Top20Appearances == 1 ? "" : "s")}, peaking at #{s.BestTop20Rank}{yr} when analysts briefly ran out of adjectives."
                    : $"He has earned {s.Top20Appearances} Top 20 year-end appearance{(s.Top20Appearances == 1 ? "" : "s")}, peaking at #{s.BestTop20Rank}{yr}.");
            }

            if (s.Top10Maps >= 15 && s.Top10Rating > 0f)
            {
                float diff = s.CareerRating - s.Top10Rating;
                if (diff >= 0.14f)
                {
                    sentences.Add(BiographyTemplates.PickTone(picker, tone,
                            BiographyTemplates.Top10FraudRoast, BiographyTemplates.Top10FraudClean)
                        .Replace("{overall}", FmtRating(s.CareerRating))
                        .Replace("{top10}", FmtRating(s.Top10Rating))
                        .Replace("{top10Maps}", s.Top10Maps.ToString(CultureInfo.InvariantCulture)));
                }
                else if (diff <= -0.08f)
                {
                    sentences.Add(BiographyTemplates.PickTone(picker, tone,
                            BiographyTemplates.BigGameRoast, BiographyTemplates.BigGameClean)
                        .Replace("{overall}", FmtRating(s.CareerRating))
                        .Replace("{top10}", FmtRating(s.Top10Rating))
                        .Replace("{top10Maps}", s.Top10Maps.ToString(CultureInfo.InvariantCulture)));
                }
            }

            if (s.Last3MonthsMaps >= 5 && s.Last3MonthsRating > 0f)
            {
                if (s.Last3MonthsRating <= Math.Max(0.88f, s.CareerRating - 0.12f))
                {
                    sentences.Add(BiographyTemplates.PickTone(picker, tone,
                            BiographyTemplates.SlumpRoast, BiographyTemplates.SlumpClean)
                        .Replace("{recent}", FmtRating(s.Last3MonthsRating))
                        .Replace("{recentMaps}", s.Last3MonthsMaps.ToString(CultureInfo.InvariantCulture)));
                }
                else if (s.Last3MonthsRating >= s.CareerRating + 0.12f || s.Last3MonthsRating >= 1.25f)
                {
                    sentences.Add(BiographyTemplates.PickTone(picker, tone,
                            BiographyTemplates.HotStreakRoast, BiographyTemplates.HotStreakClean)
                        .Replace("{recent}", FmtRating(s.Last3MonthsRating))
                        .Replace("{recentMaps}", s.Last3MonthsMaps.ToString(CultureInfo.InvariantCulture)));
                }
            }

            if (s.PeakYear > 0 && s.WorstYear > 0 && s.PeakYear != s.WorstYear && (s.PeakYearRating - s.WorstYearRating) >= 0.22f)
            {
                sentences.Add(tone == BioTone.Roast
                    ? $"His career arc covers serious emotional whiplash: peaking at {FmtRating(s.PeakYearRating)} in {s.PeakYear} before plummeting to {FmtRating(s.WorstYearRating)} in {s.WorstYear}."
                    : $"His highest recorded calendar year came in {s.PeakYear} ({FmtRating(s.PeakYearRating)}), compared to a quieter {s.WorstYear} campaign ({FmtRating(s.WorstYearRating)}).");
            }

            return string.Join(" ", sentences);
        }

        private static string BuildLockerRoomSection(
            PlayerBioSnapshot s,
            BiographyTemplates.SeededPicker picker,
            BioTone tone,
            bool hidePrivateDetails)
        {
            var sentences = new List<string>();

            if (!hidePrivateDetails)
            {
                if (s.KindMean >= 16)
                {
                    sentences.Add(tone == BioTone.Roast
                        ? "Teammates describe him as fiercely 'passionate,' which translates roughly to slamming his desk after a pistol eco loss and immediately muting his mic."
                        : "Known as an intense, outspoken competitor, he brings a sharp edge to team discussions and high-stakes matches.");
                }
                else if (s.StressproneResilient <= 5)
                {
                    sentences.Add(tone == BioTone.Roast
                        ? "His mental resilience is fragile enough that losing an anti-eco can visibly tilt his posture for the remaining three maps of a BO5."
                        : "He can occasionally struggle with momentum swings and benefits from calm leadership during tight series.");
                }
                else if (s.LoyalMercenary >= 16)
                {
                    sentences.Add(tone == BioTone.Roast
                        ? "He treats team loyalty like a temporary parking pass—one higher salary offer and his bio updates faster than a tournament veto."
                        : "Ambitious and commercially driven, he is rarely hesitant to entertain stronger offers if the package fits.");
                }
                else if (s.QuietPassion >= 16)
                {
                    sentences.Add(tone == BioTone.Roast
                        ? "Never short on energy on LAN, he screams loud enough after round-12 multifrags to register on adjacent arena microphones."
                        : "A vocal and expressive presence on LAN, he thrives on energy and helps rally teammates in big moments.");
                }
                else
                {
                    sentences.Add(tone == BioTone.Roast
                        ? "Inside the locker room he maintains a mercifully low drama footprint, which in professional Counter-Strike basically qualifies as sainthood."
                        : "He is generally regarded as a composed, easy-to-coach presence within the locker room.");
                }
            }
            else
            {
                sentences.Add(tone == BioTone.Roast
                    ? "Exact locker-room chemistry reports are still sealed behind scouting fog-of-war, though nobody has leaked a cryptic TwitLonger about him yet."
                    : "Little verified detail is publicly known about his day-to-day temperament behind closed doors.");
            }

            if (s.RivalNames != null && s.RivalNames.Count > 0)
            {
                string rivals = JoinNames(s.RivalNames, 2);
                sentences.Add(tone == BioTone.Roast
                    ? $"He shares a well-documented grudge with {rivals}; mutual trash talk is practically guaranteed whenever they meet in a bracket."
                    : $"He holds an ongoing competitive rivalry with {rivals}.");
            }

            if (s.FriendNames != null && s.FriendNames.Count > 0)
            {
                string friends = JoinNames(s.FriendNames, 2);
                sentences.Add(tone == BioTone.Roast
                    ? $"Away from the firing line he stays close with {friends}, forming the exact kind of friendship that scares GMs during package-deal negotiations."
                    : $"He maintains strong personal ties with {friends}.");
            }

            if (s.DislikedMaps != null && s.DislikedMaps.Count > 0)
            {
                string hated = JoinNames(s.DislikedMaps, 2);
                sentences.Add(tone == BioTone.Roast
                    ? $"In the veto booth he openly despises {hated}, treating every map decider there like an unscheduled trip to the dentist."
                    : $"He is known to prefer avoiding {hated} during the map veto whenever alternatives exist.");
            }
            else if (s.LikedMaps != null && s.LikedMaps.Count > 0)
            {
                string loved = JoinNames(s.LikedMaps, 2);
                sentences.Add(tone == BioTone.Roast
                    ? $"Give him {loved} in the veto and his mood noticeably jumps two notches before knife round even starts."
                    : $"He feels particularly comfortable competing on {loved}.");
            }

            if (s.LanguageNames != null && s.LanguageNames.Count >= 3)
            {
                sentences.Add(tone == BioTone.Roast
                    ? $"Fluent across {s.LanguageNames.Count} languages, he possesses the rare ability to ignore a mid-round call in {s.LanguageNames.Count} different dialects."
                    : $"He speaks {s.LanguageNames.Count} languages, offering valuable flexibility for international rosters.");
            }

            if (!hidePrivateDetails && s.BurnoutTotal >= 65f)
            {
                sentences.Add(tone == BioTone.Roast
                    ? $"Burnout sits at a concerning {s.BurnoutTotal:F0}%—he is one delayed studio flight away from requesting a sabbatical in a cabin with no Wi-Fi."
                    : $"Current fatigue levels are elevated ({s.BurnoutTotal:F0}% burnout), making rest management an immediate priority.");
            }

            return string.Join(" ", sentences);
        }

        private static List<string> BuildTriviaBullets(PlayerBioSnapshot s, BioTone tone, bool hidePrivateDetails)
        {
            var bullets = new List<string>();
            bool roast = tone == BioTone.Roast;

            if (s.BiggestBuyoutFee >= 300_000 && !string.IsNullOrWhiteSpace(s.BiggestBuyoutToTeam))
            {
                string yr = s.BiggestBuyoutYear > 0 ? $" in {s.BiggestBuyoutYear}" : string.Empty;
                if (s.CurrentTeamMaps >= 15 && s.CurrentTeamRating > 0f && s.CurrentTeamRating < 0.96f)
                {
                    bullets.Add(roast
                        ? $"Signed by {s.BiggestBuyoutToTeam} for {FmtMoney(s.BiggestBuyoutFee)}{yr} and rewarded the board with a {FmtRating(s.CurrentTeamRating)} rating across {s.CurrentTeamMaps} maps."
                        : $"Transferred to {s.BiggestBuyoutToTeam} for {FmtMoney(s.BiggestBuyoutFee)}{yr}, averaging {FmtRating(s.CurrentTeamRating)} across {s.CurrentTeamMaps} maps.");
                }
                else
                {
                    bullets.Add($"Career-high buyout: {FmtMoney(s.BiggestBuyoutFee)} ({SafeText(s.BiggestBuyoutFromTeam, "former org")} -> {s.BiggestBuyoutToTeam}{yr}).");
                }
            }

            if (s.MvpCount == 0 && s.EvpCount >= 4)
            {
                bullets.Add(roast
                    ? $"Has collected {s.EvpCount} EVPs and 0 MVPs—eternally the bridesmaid, one lost grand final away from a villain arc."
                    : $"Has earned {s.EvpCount} EVP honors while still seeking his first tournament MVP medal.");
            }
            else if (s.MvpCount >= 1)
            {
                string ev = !string.IsNullOrWhiteSpace(s.NotableMvpEventName) ? $" (including {s.NotableMvpEventName})" : string.Empty;
                bullets.Add(roast
                    ? $"Hoards {s.MvpCount} MVP medal{(s.MvpCount == 1 ? "" : "s")}{ev}, casually bringing them up whenever a teammate blames the strats."
                    : $"Career award haul includes {s.MvpCount} MVP medal{(s.MvpCount == 1 ? "" : "s")}{ev}.");
            }

            if (s.RivalNames != null && s.RivalNames.Count > 0)
            {
                string rival = s.RivalNames[0];
                bullets.Add(roast
                    ? $"Maintains an active rivalry with {rival}; teammates reportedly avoid sitting between them at LAN."
                    : $"Listed as having a competitive rivalry with {rival}.");
            }

            if (s.IsBenched && s.MonthsBenchedOrFree >= 6 && s.YearlySalary > 0)
            {
                bullets.Add(roast
                    ? $"Has spent {s.MonthsBenchedOrFree} consecutive months on the bench while still cashing {FmtMoney(s.YearlySalary)}/year—undisputed king of passive income."
                    : $"Currently inactive for {s.MonthsBenchedOrFree} months while remaining on a {FmtMoney(s.YearlySalary)} annual contract.");
            }

            if (s.DislikedMaps != null && s.DislikedMaps.Count > 0)
            {
                string map = s.DislikedMaps[0];
                bullets.Add(roast
                    ? $"Openly despises {map}, which somehow keeps making it through the veto anyway."
                    : $"Recorded as disliking {map} in his map preferences.");
            }

            if (s.LanguageNames != null && s.LanguageNames.Count >= 3)
            {
                bullets.Add(roast
                    ? $"Speaks {s.LanguageNames.Count} languages and still allegedly ignores mid-round calls in all of them."
                    : $"Speaks {s.LanguageNames.Count} languages ({JoinNames(s.LanguageNames, 4)}).");
            }

            if (!hidePrivateDetails && s.DesireToAwp >= 15 && s.Snipers > 0f && s.Snipers <= 10f)
            {
                bullets.Add(roast
                    ? $"Carries {s.DesireToAwp}/20 desire to AWP paired with {FmtSkill(s.Snipers)}/20 sniper proficiency—the bravest delusion on the server."
                    : $"High preference for sniping ({s.DesireToAwp}/20) despite modest current sniper attribute ({FmtSkill(s.Snipers)}/20).");
            }

            if (s.Adr > 0f && s.Kpr > 0f && bullets.Count < 4)
            {
                bullets.Add($"Career output sits at {s.Kpr:F2} KPR, {s.Dpr:F2} DPR, and {s.Adr:F1} ADR across {s.TotalMaps} recorded maps.");
            }

            if (bullets.Count == 0)
            {
                bullets.Add(roast
                    ? "So fresh on the scene that his Liquipedia page is still two sentences and a blurred headshot from a regional qualifier."
                    : "Still building his professional record with limited trivia logged so far.");
                bullets.Add(roast
                    ? "Zero recorded scandals, zero paid buyouts, and zero excuses—management appreciates the peace while it lasts."
                    : "Has maintained a clean disciplinary and transfer record to date.");
            }

            return bullets.Take(5).ToList();
        }

        private static List<string> BuildTimelineEntries(PlayerBioSnapshot s)
        {
            var entries = new List<string>();
            if (s.Stints != null)
            {
                foreach (var stint in s.Stints.Take(10))
                {
                    if (stint == null || string.IsNullOrWhiteSpace(stint.TeamName)) continue;
                    string years = stint.FirstYear == stint.LastYear
                        ? stint.FirstYear.ToString(CultureInfo.InvariantCulture)
                        : $"{stint.FirstYear}–{stint.LastYear}";
                    string trophies = stint.TrophiesWon > 0
                        ? $", {stint.TrophiesWon} troph{(stint.TrophiesWon == 1 ? "y" : "ies")}"
                        : string.Empty;
                    string rat = stint.AvgRating > 0f ? $", {FmtRating(stint.AvgRating)} rating" : string.Empty;
                    entries.Add($"{years} — {stint.TeamName} ({stint.Maps} maps{rat}{trophies})");
                }
            }

            if (s.IsRetired)
            {
                entries.Add($"{s.CurrentYear} — Retired from professional Counter-Strike");
            }
            else if (s.CurrentTeamId == 0)
            {
                entries.Add($"{s.CurrentYear} — Free Agent");
            }

            return entries;
        }

        private static string FormatForClipboard(PlayerBioSnapshot s, PlayerBioResult r)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{s.Name} — [{r.Tagline}]");
            sb.AppendLine(r.HeaderSummary);
            sb.AppendLine();

            foreach (var sec in r.Sections)
            {
                sb.AppendLine(sec.Title);
                sb.AppendLine(sec.Body);
                sb.AppendLine();
            }

            if (r.TriviaBullets.Count > 0)
            {
                sb.AppendLine("TRIVIA & NOTES");
                foreach (var b in r.TriviaBullets)
                {
                    sb.AppendLine($"• {b}");
                }
            }

            return sb.ToString().TrimEnd();
        }

        private static string DescribeRole(PlayerBioSnapshot s)
        {
            if (IsPrimary(s.AssignedIgl) && IsPrimary(s.AssignedSniper)) return "IGL-AWPer hybrid";
            if (IsPrimary(s.AssignedIgl)) return "in-game leader";
            if (IsPrimary(s.AssignedSniper)) return "primary AWPer";
            if (s.Utility >= 15.5f && s.AimAvg < 13.5f) return "support rifler";
            return "rifler";
        }

        private static bool IsPrimary(string role) =>
            string.Equals(role, "Primary", StringComparison.OrdinalIgnoreCase);

        private static string SafeText(string value, string fallback) =>
            string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

        private static string JoinNames(List<string> names, int max)
        {
            var clean = names.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().Take(max).ToList();
            if (clean.Count == 0) return string.Empty;
            if (clean.Count == 1) return clean[0];
            if (clean.Count == 2) return $"{clean[0]} and {clean[1]}";
            return string.Join(", ", clean.Take(clean.Count - 1)) + $", and {clean[clean.Count - 1]}";
        }

        private static string FmtRating(float val) =>
            val.ToString("F2", CultureInfo.InvariantCulture);

        private static string FmtSkill(float val) =>
            val.ToString("0.#", CultureInfo.InvariantCulture);

        private static string FmtMoney(int amount) =>
            "$" + amount.ToString("N0", CultureInfo.InvariantCulture);
    }
}
