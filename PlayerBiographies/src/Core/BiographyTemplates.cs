using System;

namespace PlayerBiographies.Core
{
    /// <summary>
    /// Deterministic FNV-1a seeded selector and template pools for Roast (deadpan FM + HLTV/Liquipedia)
    /// and CleanFm (straight Football Manager encyclopedia) biography modes.
    /// </summary>
    internal static class BiographyTemplates
    {
        internal sealed class SeededPicker
        {
            private uint _state;

            public SeededPicker(uint seed)
            {
                _state = seed == 0 ? 2166136261u : seed;
            }

            public static uint ComputeSeed(PlayerBioSnapshot s, int rerollOffset)
            {
                uint hash = 2166136261u;
                hash = Mix(hash, s.PlayerId);
                hash = Mix(hash, s.CurrentYear);
                hash = Mix(hash, s.MajorWins + s.STierWins + s.MvpCount + s.EvpCount);
                hash = Mix(hash, s.SaleCount);
                hash = Mix(hash, s.IsBenched ? 1 : 0);
                hash = Mix(hash, s.IsRetired ? 1 : 0);
                hash = Mix(hash, rerollOffset);
                return hash;
            }

            private static uint Mix(uint hash, int value)
            {
                unchecked
                {
                    hash ^= (uint)value;
                    hash *= 16777619u;
                    return hash;
                }
            }

            public int NextInt(int maxExclusive)
            {
                if (maxExclusive <= 1)
                {
                    return 0;
                }

                unchecked
                {
                    // xorshift32
                    uint x = _state;
                    x ^= x << 13;
                    x ^= x >> 17;
                    x ^= x << 5;
                    _state = x == 0 ? 2166136261u : x;
                    return (int)(_state % (uint)maxExclusive);
                }
            }

            public string Pick(params string[] options)
            {
                if (options == null || options.Length == 0)
                {
                    return string.Empty;
                }

                return options[NextInt(options.Length)];
            }
        }

        internal static string PickTone(SeededPicker p, BioTone tone, string[] roast, string[] clean)
        {
            return tone == BioTone.Roast ? p.Pick(roast) : p.Pick(clean);
        }

        // 1. Living Legend / Retired Icon / Rookie / Active Intro openers
        internal static readonly string[] IntroRetiredLegendRoast =
        {
            "{name} is a retired Counter-Strike icon from {nation} who finally uninstalled the competitive client at age {age}, leaving behind a trophy cabinet heavier than most orgs' entire bank balance.",
            "Having already solved Counter-Strike, {name} ({age}, {nation}) now enjoys retirement in the rarefied air of retired legends who can casually win any Twitter argument with a trophy emoji.",
            "{name} is a {age}-year-old retired competitor from {nation} whose career achievements remain the standard against which every hyped academy kid is unfairly compared."
        };

        internal static readonly string[] IntroRetiredLegendClean =
        {
            "{name} is a retired Counter-Strike professional from {nation}, widely regarded as one of the most accomplished players of his generation.",
            "At {age} years old, former star {name} (from {nation}) has called time on an illustrious playing career marked by sustained excellence at the highest level."
        };

        internal static readonly string[] IntroRetiredNormalRoast =
        {
            "{name} is a retired player from {nation} ({age}) who officially stepped away from pro play after fulfilling his lifelong dream of earning frequent-flyer miles and losing ecos in four time zones.",
            "Now retired at {age}, veteran {name} (from {nation}) has traded scrim blocks for calm evenings and telling younger ranked players how real Counter-Strike used to be played.",
            "{name} ({age}, {nation}) is a retired pro who survives in modern HLTV threads mostly as someone's answer to 'name a player everyone forgot played on that roster.'"
        };

        internal static readonly string[] IntroRetiredNormalClean =
        {
            "{name} is a retired Counter-Strike player from {nation} who spent his career competing across the professional circuit before stepping away from active play.",
            "At {age}, competitor {name} (from {nation}) is retired from professional competition following a career spent representing various rosters."
        };

        internal static readonly string[] IntroAcademyRoast =
        {
            "{name} is a {age}-year-old academy gamble from {nation} currently grinding in {team}'s youth system while the scouting department prays he becomes the next generational rifler instead of a FACEIT-only merchant.",
            "Still only {age}, prospect {name} (from {nation}) is marinating in {team}'s academy lineup—technically under development, practically one hot pistol round away from fanboys demanding he replace a veteran.",
            "{name} ({age}, {nation}) is an academy prospect at {team} whose entire professional résumé currently consists of raw aim, optimistic spreadsheets, and questionable Discord profile pictures."
        };

        internal static readonly string[] IntroAcademyClean =
        {
            "{name} is a {age}-year-old prospect from {nation} currently developing within the academy setup at {team}.",
            "Regarded as a promising young talent from {nation}, {age}-year-old {name} is plying his trade in {team}'s academy roster."
        };

        internal static readonly string[] IntroBenchedRoast =
        {
            "{name} is a {age}-year-old player from {nation} currently serving an indefinite sentence on the bench of {team}, mastering the ancient art of cashing direct deposits while watching officials from the couch.",
            "Technically employed by {team} as a {status} option, {name} ({age}, {nation}) is currently parked on the inactive roster—refreshing Liquipedia and waiting for a buyout clause to magically shrink.",
            "{name} is a {age}-year-old pro from {nation} occupying a padded seat on {team}'s bench, where his primary in-game contribution is quietly boosting the team's spreadsheet payroll."
        };

        internal static readonly string[] IntroBenchedClean =
        {
            "{name} is a {age}-year-old Counter-Strike player from {nation} currently placed on the inactive bench at {team}.",
            "At {age}, professional {name} (from {nation}) remains under contract with {team} though currently sits outside the active starting five."
        };

        internal static readonly string[] IntroFreeAgentRoast =
        {
            "{name} is a {age}-year-old free agent from {nation} currently available on the open market—meaning his DMs are open, his agents are working overtime, and his FACEIT elo is doing all the talking.",
            "Without a team at {age}, {name} (from {nation}) is currently drifting through free agency, patiently awaiting any org willing to look past his recent HLTV rating.",
            "{name} ({age}, {nation}) is an unattached free agent, currently starring in the hottest roster move of the season: 'LFT, willing to IGL or AWP, no lowballs.'"
        };

        internal static readonly string[] IntroFreeAgentClean =
        {
            "{name} is a {age}-year-old Counter-Strike professional from {nation} currently without a club as a free agent.",
            "At {age}, {name} (from {nation}) is unattached and weighing options for the next chapter of his competitive career."
        };

        internal static readonly string[] IntroActiveRoast =
        {
            "{name} is a {age}-year-old {roleDesc} from {nation} currently competing for {team} on a {status} deal.",
            "Operating as a {roleDesc} for {team}, {age}-year-old {name} (from {nation}) continues to earn his keep on the server with mixed levels of public sympathy.",
            "{name} ({age}, {nation}) is a {roleDesc} plying his trade at {team}, where he is formally listed as a {status} player and informally blamed whenever the veto goes sideways."
        };

        internal static readonly string[] IntroActiveClean =
        {
            "{name} is a {age}-year-old {roleDesc} from {nation} currently playing for {team} under a {status} role.",
            "A {age}-year-old professional from {nation}, {name} represents {team} as a {roleDesc} within the active lineup."
        };

        // 2. Skill Paradoxes / Scouting Flavor (Roast & Clean)
        internal static readonly string[] ParadoxDelusionalAwpRoast =
        {
            "Scouting dossiers flag a tragic mismatch: he carries a {awpDesire}/20 desire to wield the AWP despite a {sniper}/20 sniping rating—a combination that has aged his coaching staff by roughly six years.",
            "He reportedly treats the green gun like a birthright ({awpDesire}/20 AWP ambition) even though his {sniper}/20 sniping stat strongly recommends switching to an M4 and a quiet corner.",
            "Despite posting {sniper}/20 proficiency with sniper rifles, his {awpDesire}/20 obsession with main AWPing ensures every buy round begins with a tense silence on TeamSpeak."
        };

        internal static readonly string[] ParadoxDelusionalAwpClean =
        {
            "He has expressed a strong preference for the AWP role despite his sniping attributes ({sniper}/20) still being a work in progress.",
            "Although keen to take on primary sniping duties, analysts suggest his strengths currently lie more in conventional rifle play."
        };

        internal static readonly string[] ParadoxAllAimNoBrainRoast =
        {
            "Built around blistering raw mechanics ({aim}/20 average aim) and minimal tactical curiosity ({brain}/20 mental game), he is the human equivalent of wide-swinging through a smoke because he 'felt a timing.'",
            "With {aim}/20 mechanical firepower and {brain}/20 game sense, he solves almost every CS problem by aiming harder at it—which works brilliantly right up until a veteran fakes B.",
            "Analysts affectionately categorize his style as 'headshots first, minimap later': {aim}/20 aim carrying a remarkably aerodynamic {brain}/20 tactical profile."
        };

        internal static readonly string[] ParadoxAllAimNoBrainClean =
        {
            "His game is built on elite raw mechanics ({aim}/20 average aim), relying on sharp duels and aggressive spacing to create openings.",
            "A mechanically gifted competitor, he prefers high-tempo engagements where his crisp aim compensates for a less conservative tactical approach."
        };

        internal static readonly string[] ParadoxBrainIglRoast =
        {
            "Armed with a {brain}/20 tactical brain and {aim}/20 raw aim, he plays like a grandmaster who occasionally forgets which key binds his primary rifle.",
            "He calls rounds with surgical {brain}/20 precision and shoots back like a man playing on office trackpad sensitivity ({aim}/20 aim)—a trade-off teammates accept solely because the mid-round reads actually work.",
            "His coaches praise his {brain}/20 understanding of the game, quietly glossing over the {aim}/20 firepower that guarantees he is first to volunteer as the flash bitch."
        };

        internal static readonly string[] ParadoxBrainIglClean =
        {
            "A cerebral leader with {brain}/20 tactical attributes, he anchors the roster through structured calling and composure rather than pure fragging output.",
            "His value stems from exceptional game reading ({brain}/20 mental average) and disciplined communication, sacrificing personal numbers for team cohesion."
        };

        internal static readonly string[] ParadoxEcoMenaceRoast =
        {
            "Curiously, he is far more terrifying on a $1,400 force buy than on a full rifle round—posting {pistols}/20 with pistols and {smgs}/20 with SMGs against {rifles}/20 rifle mechanics.",
            "Opposing IGLs openly dread his eco rounds: armed with a Deagle or Mac-10 ({pistols}/20 pistols, {smgs}/20 SMGs), he plays like Prime s1mple; hand him an AK ({rifles}/20) and suddenly he is mortal again."
        };

        internal static readonly string[] ParadoxEcoMenaceClean =
        {
            "He stands out particularly on pistol and low-buy rounds ({pistols}/20 pistols, {smgs}/20 SMGs), regularly delivering pivotal swing rounds for his side.",
            "Known for his proficiency in economy rounds, he remains dangerous even when his team is forced onto pistols or submachine guns."
        };

        internal static readonly string[] ParadoxCoinFlipRoast =
        {
            "With a {consistency}/20 consistency rating, watching him play is effectively a coin flip: either a 1.65 life-game that ruins someone's weekend or a 0.58 cardio session nobody speaks of again.",
            "Blessed with peak ceiling and a horrifying {consistency}/20 consistency floor, he alternates between looking like a Top 5 star and a guy who forgot to warm up."
        };

        internal static readonly string[] ParadoxCoinFlipClean =
        {
            "Capable of match-winning peaks, his form fluctuates considerably across series ({consistency}/20 consistency), making him a high-variance difference-maker.",
            "His performances can swing sharply from map to map, offering explosive upside alongside periods of quieter output."
        };

        internal static readonly string[] FogSkillRumorRoast =
        {
            "Public scouting remains sketchy at best, though HLTV forum regulars insist he is either criminally underrated or secretly running a mid-table fraud operation.",
            "Until your scouts actually watch a demo instead of box scores, his true mechanical ceiling remains a heated debate between two Reddit comments and a Twitch chat."
        };

        internal static readonly string[] FogSkillRumorClean =
        {
            "Detailed scouting reports on his exact mechanical and tactical profile are not yet available; further observation is recommended.",
            "Limited scouting knowledge exists on his underlying attributes, with pundits drawing conclusions primarily from public match footage."
        };

        // 3. Transfer & Career Market
        internal static readonly string[] BuyoutFlopRoast =
        {
            "{toTeam} famously wired {fee} to {fromTeam} in {year} for his signature—only for him to repay the boardroom with a {rating} rating across {maps} maps (roughly {costPerMap} per map of pure cardio).",
            "The headline move of {year} saw {toTeam} spend {fee} prying him away from {fromTeam}. {maps} maps and a {rating} rating later, the finance department is still quietly asking if the receipt is refundable."
        };

        internal static readonly string[] BuyoutFlopClean =
        {
            "He completed a high-profile {fee} transfer from {fromTeam} to {toTeam} in {year}, though he has since posted a modest {rating} rating over {maps} maps while adapting to the new system.",
            "Signed by {toTeam} from {fromTeam} for {fee} in {year}, his early return of {rating} across {maps} maps has left room for improvement."
        };

        internal static readonly string[] BuyoutStealRoast =
        {
            "When {toTeam} paid {fromTeam} {fee} in {year}, armchair analysts scoffed—until he dropped a {rating} rating over {maps} maps and made the buyout look like daylight robbery.",
            "The {fee} transfer from {fromTeam} to {toTeam} in {year} has aged like fine wine, with his {rating} output across {maps} maps quietly justifying every single cent."
        };

        internal static readonly string[] BuyoutStealClean =
        {
            "He joined {toTeam} from {fromTeam} for {fee} in {year}, quickly validating the investment with a {rating} rating across {maps} maps.",
            "His {fee} move from {fromTeam} to {toTeam} in {year} has proven shrewd business, anchored by a {rating} average over {maps} maps."
        };

        internal static readonly string[] SuitcaseRoast =
        {
            "A certified suitcase pro with {sales} paid transfers across {orgs} organizations, he has seen more org onboarding slideshows than most HR managers.",
            "Across {orgs} different organizations and {sales} completed transfers, his CS wardrobe resembles a liquidation sale of slightly outdated team jerseys."
        };

        internal static readonly string[] SuitcaseClean =
        {
            "A well-traveled veteran of the circuit, he has recorded {sales} transfers across {orgs} different organizations throughout his career.",
            "His career path has spanned {orgs} organizations, bringing broad experience across multiple systems and roster environments."
        };

        internal static readonly string[] OneClubRoast =
        {
            "A rare one-club lifer with {maps} maps exclusively for {team}, he has survived so many roster rebuilds that management basically classifies him as load-bearing furniture.",
            "While peers hop orgs every six months, he has logged {maps} maps solely in {team}'s colors—either out of admirable loyalty or because nobody wanted to pay the buyout."
        };

        internal static readonly string[] OneClubClean =
        {
            "A loyal servant to {team}, he has played all {maps} recorded maps of his career under the same banner.",
            "Having committed his entire {maps}-map career to {team}, he has become a cornerstone of the organization's modern identity."
        };

        internal static readonly string[] PaycheckRoast =
        {
            "Collecting {salary} per year while posting a {rating} career rating, he holds an honorary doctorate in negotiating contract extensions right after one good pistol round.",
            "At {salary} a year against a {rating} rating, his agent deserves a statue outside headquarters and at least 15% of whatever magic dust closed that deal."
        };

        internal static readonly string[] PaycheckClean =
        {
            "Earning {salary} annually, he carries significant financial expectations relative to his {rating} career average rating.",
            "His {salary} per-year salary reflects the trust placed in his experience despite a {rating} statistical return."
        };

        // 4. Silverware & Form Check
        internal static readonly string[] Top10FraudRoast =
        {
            "A closer look at the splits triggers full fraud-watch alarms: he bullies unranked rosters to a {overall} overall rating, then mysteriously shrinks to {top10} across {top10Maps} maps against Top 10 opposition.",
            "The HLTV filter is not his friend. His shiny {overall} headline rating drops to {top10} in {top10Maps} maps versus Top 10 teams—suggesting he feasts in group stages and respectfully vanishes on arena Sundays."
        };

        internal static readonly string[] Top10FraudClean =
        {
            "While he maintains a strong {overall} overall rating, his numbers dip to {top10} across {top10Maps} maps when facing Top 10 opponents.",
            "Statistical splits indicate solid consistency across the circuit ({overall}), though reproducing that level against elite opposition ({top10} over {top10Maps} maps) remains a challenge."
        };

        internal static readonly string[] BigGameRoast =
        {
            "Forget farming tier-two online cups: he holds a {overall} overall rating but jumps to {top10} across {top10Maps} maps against Top 10 teams—literally refusing to wake up unless there is a crowd.",
            "While ordinary mortals slump against elite rosters, he levels up: {top10} against Top 10 sides ({top10Maps} maps) versus {overall} overall, proving the arena lights are basically his cheat code."
        };

        internal static readonly string[] BigGameClean =
        {
            "He consistently rises to the occasion against top competition, posting a {top10} rating over {top10Maps} maps versus Top 10 opposition compared to {overall} overall.",
            "A reliable big-match performer, his impact actually climbs against elite opposition ({top10} vs Top 10 across {top10Maps} maps)."
        };

        internal static readonly string[] SlumpRoast =
        {
            "Recent form is rough: a {recent} rating over his last {recentMaps} maps has fans refreshing the HLTV rating page with genuine concern and slightly too many meme replies.",
            "Over his past {recentMaps} maps he has slid to {recent}, entering the delicate phase where casters start calling every 1v1 win a 'confidence-boosting frag.'"
        };

        internal static readonly string[] SlumpClean =
        {
            "His recent form has dipped to a {recent} rating over his last {recentMaps} maps, leaving him looking to rediscover his rhythm.",
            "Heading into upcoming events, he carries a modest {recent} rating across his most recent {recentMaps} maps."
        };

        internal static readonly string[] HotStreakRoast =
        {
            "He is currently on a heater, blasting a {recent} rating across his last {recentMaps} maps and single-handedly keeping opposing analysts awake past 2 AM.",
            "Form-wise he is red hot: {recent} over his last {recentMaps} maps, prompting immediate overreactions about whether he is the greatest player to ever touch a mouse."
        };

        internal static readonly string[] HotStreakClean =
        {
            "He enters his next run of fixtures in strong form, averaging a {recent} rating over his last {recentMaps} maps.",
            "Recent output has been highly encouraging, highlighted by a {recent} rating across his previous {recentMaps} maps."
        };

        internal static readonly string[] DroughtRoast =
        {
            "Despite logging {maps} official maps at a respectable {rating} rating, his trophy cabinet remains impressively dust-free—an elite resume desperately searching for literally one gold medal.",
            "At {maps} maps played with zero tier-one titles to show for it, he is dangerously close to earning an honorary lifetime achievement award in 'almost winning.'"
        };

        internal static readonly string[] DroughtClean =
        {
            "Across {maps} official maps, a major trophy has so far eluded him despite strong individual contributions ({rating} rating).",
            "He remains in pursuit of his first major silverware, having logged {maps} career maps with an average rating of {rating}."
        };

        internal static readonly string[] NoMapsRoast =
        {
            "He has played exactly zero recorded official maps so far—making him simultaneously undefeated in theory and completely unproven in reality.",
            "With 0 official maps on the ledger, his career stats currently remain an immaculate blank canvas free from embarrassing eco deaths."
        };

        internal static readonly string[] NoMapsClean =
        {
            "He has yet to record an official match appearance in the current career archive.",
            "With no recorded official maps to date, his competitive story is still at its opening chapter."
        };
    }
}
