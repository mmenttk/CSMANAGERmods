using System;
using System.Collections.Generic;
using System.Linq;

namespace PlayerTraits.Core
{
    public enum TraitId
    {
        ArenaDemon,
        Onliner,
        ClutchMinister,
        PistolSpecialist,
        EcoCobra,
        EntrySpearhead,
        SiteAnchor,
        TiltProof,
        HotHeaded,
        Ironman,
        CoIgl,
        BigMatchNerves
    }

    public enum TraitPolarity
    {
        Elite,
        Positive,
        Mixed,
        Negative
    }

    public class TraitDefinition
    {
        public TraitId Id { get; set; }
        public string Name { get; set; } = "";
        public string ShortBadge { get; set; } = "";
        public TraitPolarity Polarity { get; set; }
        public string Description { get; set; } = "";
        public string EffectSummary { get; set; } = "";
    }

    public class TraitPlayerProfile
    {
        public int PlayerId { get; set; }
        public int Age { get; set; }
        public int Reputation { get; set; }

        public float Tracking { get; set; } = 10f;
        public float SprayControl { get; set; } = 10f;
        public float Reactions { get; set; } = 10f;
        public float CrosshairPlacement { get; set; } = 10f;
        public float Flicks { get; set; } = 10f;
        public float Movement { get; set; } = 10f;
        public float Pistols { get; set; } = 10f;
        public float Smgs { get; set; } = 10f;
        public float Rifles { get; set; } = 10f;
        public float Snipers { get; set; } = 10f;
        public float Overview { get; set; } = 10f;
        public float Decisions { get; set; } = 10f;
        public float Composure { get; set; } = 10f;
        public float Teamwork { get; set; } = 10f;
        public float Consistency { get; set; } = 10f;
        public float Aggression { get; set; } = 10f;
        public float Utility { get; set; } = 10f;
        public float Leadership { get; set; } = 10f;

        // Personality (1-20 in CS Manager)
        public int QuietPassion { get; set; } = 10;
        public int KindMean { get; set; } = 10;
        public int LoyalMercenary { get; set; } = 10;
        public int ContentAmbition { get; set; } = 10;
        public int StressproneResilient { get; set; } = 10;
        public int DesireToIgl { get; set; } = 10;
        public int DesireToAwp { get; set; } = 10;

        // Career pedigree
        public int MajorsWon { get; set; }
        public int BigEventWins { get; set; }
        public int MajorOrBigMvps { get; set; }
        public int TotalMaps { get; set; }
    }

    public class TraitMatchContext
    {
        public bool IsLan { get; set; }
        public bool IsPlayoffOrBigStage { get; set; }
        public bool IsPistolRound { get; set; }
        public bool IsAttacking { get; set; }
        public bool IsEcoOrForceWeapon { get; set; }
        public float BurnoutNormalized { get; set; }
    }

    public class TraitSkillMultipliers
    {
        public float AimMult { get; set; } = 1.0f;
        public float ReactionsMult { get; set; } = 1.0f;
        public float PistolMult { get; set; } = 1.0f;
        public float EcoWeaponMult { get; set; } = 1.0f;
        public float ComposureMult { get; set; } = 1.0f;
        public float TacticalMult { get; set; } = 1.0f;
        public float AggressionMult { get; set; } = 1.0f;
        public float BurnoutRecoveryBonus { get; set; } = 0.0f;
    }

    public static class TraitLogic
    {
        private static readonly Dictionary<TraitId, TraitDefinition> Definitions =
            new Dictionary<TraitId, TraitDefinition>
            {
                {
                    TraitId.ArenaDemon,
                    new TraitDefinition
                    {
                        Id = TraitId.ArenaDemon,
                        Name = "Arena Demon",
                        ShortBadge = "ARENA DEMON",
                        Polarity = TraitPolarity.Elite,
                        Description = "Feeds off arena crowds and bright lights. Steps up when trophies are on the line.",
                        EffectSummary = "LAN playoffs/big stages: +5% aim, +6% composure."
                    }
                },
                {
                    TraitId.Onliner,
                    new TraitDefinition
                    {
                        Id = TraitId.Onliner,
                        Name = "Onliner",
                        ShortBadge = "ONLINER",
                        Polarity = TraitPolarity.Mixed,
                        Description = "Untouchable from their bedroom desk, visibly tighter on the LAN stage. Cured by winning a Big Event or Major.",
                        EffectSummary = "Online: +5% aim, +4% reactions. LAN stage: -4% aim, -5% composure."
                    }
                },
                {
                    TraitId.ClutchMinister,
                    new TraitDefinition
                    {
                        Id = TraitId.ClutchMinister,
                        Name = "Clutch Minister",
                        ShortBadge = "CLUTCH MINISTER",
                        Polarity = TraitPolarity.Elite,
                        Description = "Heartbeat actually drops when left in a 1vX. Finds impossible timings.",
                        EffectSummary = "Last alive (1vX): +7% aim, reactions, composure & decisions."
                    }
                },
                {
                    TraitId.PistolSpecialist,
                    new TraitDefinition
                    {
                        Id = TraitId.PistolSpecialist,
                        Name = "Pistol Specialist",
                        ShortBadge = "PISTOL GOD",
                        Polarity = TraitPolarity.Positive,
                        Description = "Crisp first-bullet discipline that consistently sets up opening conversions.",
                        EffectSummary = "Pistol rounds: +8% pistols, +5% reactions, +3% aim."
                    }
                },
                {
                    TraitId.EcoCobra,
                    new TraitDefinition
                    {
                        Id = TraitId.EcoCobra,
                        Name = "Eco Cobra",
                        ShortBadge = "ECO COBRA",
                        Polarity = TraitPolarity.Positive,
                        Description = "Thrives in chaotic force-buy rounds with upgraded pistols, SMGs, and shotguns.",
                        EffectSummary = "Eco/force weapon rounds: +7% eco weapons/movement, +4% aim."
                    }
                },
                {
                    TraitId.EntrySpearhead,
                    new TraitDefinition
                    {
                        Id = TraitId.EntrySpearhead,
                        Name = "Entry Spearhead",
                        ShortBadge = "ENTRY DEMON",
                        Polarity = TraitPolarity.Positive,
                        Description = "Fearless first-contact rifler who loves swinging into chokepoints on T side.",
                        EffectSummary = "T-side gun rounds: +5% reactions, +3% aim, +4% aggression."
                    }
                },
                {
                    TraitId.SiteAnchor,
                    new TraitDefinition
                    {
                        Id = TraitId.SiteAnchor,
                        Name = "Site Anchor",
                        ShortBadge = "ANCHOR",
                        Polarity = TraitPolarity.Positive,
                        Description = "Disciplined defender who buys time with utility and crisp spray transfers.",
                        EffectSummary = "CT-side gun rounds: +3.5% aim, +4% composure, +4% tactical/utility."
                    }
                },
                {
                    TraitId.TiltProof,
                    new TraitDefinition
                    {
                        Id = TraitId.TiltProof,
                        Name = "Tilt-Proof",
                        ShortBadge = "TILT-PROOF",
                        Polarity = TraitPolarity.Positive,
                        Description = "Never slams the desk. Keeps calling clean rounds even down 0-7.",
                        EffectSummary = "Dampens negative in-half mood swings by 45%."
                    }
                },
                {
                    TraitId.HotHeaded,
                    new TraitDefinition
                    {
                        Id = TraitId.HotHeaded,
                        Name = "Hot-Headed",
                        ShortBadge = "HOT-HEADED",
                        Polarity = TraitPolarity.Mixed,
                        Description = "Rides emotional momentum hard — unstoppable on a roll, combustible when losing.",
                        EffectSummary = "In-half mood swings: +25% positive, +30% negative."
                    }
                },
                {
                    TraitId.Ironman,
                    new TraitDefinition
                    {
                        Id = TraitId.Ironman,
                        Name = "Ironman",
                        ShortBadge = "IRONMAN",
                        Polarity = TraitPolarity.Positive,
                        Description = "Built for relentless LAN calendars with minimal performance drop-off.",
                        EffectSummary = "Recovers up to +4% skill penalty when burnout >= 30%."
                    }
                },
                {
                    TraitId.CoIgl,
                    new TraitDefinition
                    {
                        Id = TraitId.CoIgl,
                        Name = "Second Caller",
                        ShortBadge = "CO-IGL",
                        Polarity = TraitPolarity.Positive,
                        Description = "Vocal mid-round presence who elevates decision-making and spacing.",
                        EffectSummary = "All rounds: +4.5% overview, decisions, teamwork & utility."
                    }
                },
                {
                    TraitId.BigMatchNerves,
                    new TraitDefinition
                    {
                        Id = TraitId.BigMatchNerves,
                        Name = "Big-Match Nerves",
                        ShortBadge = "STAGE NERVES",
                        Polarity = TraitPolarity.Negative,
                        Description = "Tightens up in high-pressure elimination matches. Permanently cured by winning a Big Event or Major.",
                        EffectSummary = "LAN playoffs/big stages: -4.5% aim, -5% composure."
                    }
                }
            };

        public static TraitDefinition GetDefinition(TraitId id)
        {
            return Definitions.TryGetValue(id, out var def) ? def : Definitions[TraitId.Ironman];
        }

        public static List<TraitId> EvaluateTraits(TraitPlayerProfile p, int maxTraits = 3)
        {
            var result = new List<TraitId>();
            if (p == null)
            {
                return result;
            }

            int cap = ClampInt(maxTraits, 1, 4);
            bool hasBigTrophy = p.MajorsWon > 0 || p.BigEventWins > 0 || p.MajorOrBigMvps > 0;

            var candidates = new List<(TraitId id, float score)>();

            // Arena Demon
            if (p.MajorOrBigMvps >= 1 ||
                (p.MajorsWon >= 1 && p.Composure >= 13f) ||
                (p.Composure >= 15f && p.StressproneResilient >= 14 && p.Reputation >= 12))
            {
                float s = 90f + p.MajorOrBigMvps * 14f + p.MajorsWon * 10f + (p.Composure - 13f) * 2f;
                candidates.Add((TraitId.ArenaDemon, s));
            }

            // Clutch Minister
            if (p.Composure >= 14f && p.Decisions >= 13f && p.Overview >= 12f)
            {
                float s = 76f + (p.Composure - 14f) * 4f + (p.Decisions - 13f) * 3f + (p.Overview - 12f) * 2f;
                candidates.Add((TraitId.ClutchMinister, s));
            }

            // Pistol Specialist
            if (p.Pistols >= 15f || (p.Pistols >= 13.5f && p.Reactions >= 14f))
            {
                float s = 68f + (p.Pistols - 13.5f) * 6f + (p.Reactions - 13f) * 1.5f;
                candidates.Add((TraitId.PistolSpecialist, s));
            }

            // Eco Cobra
            if (p.Movement >= 13f && p.Aggression >= 13f && (p.Smgs >= 13.5f || p.Pistols >= 14f))
            {
                float bestEco = Math.Max(p.Smgs, p.Pistols - 0.5f);
                float s = 62f + (bestEco - 13f) * 4f + (p.Movement - 13f) * 2f + (p.Aggression - 13f) * 2f;
                candidates.Add((TraitId.EcoCobra, s));
            }

            // Entry Spearhead
            if (p.DesireToAwp < 15 && p.Aggression >= 14f && p.Flicks >= 14f && p.Reactions >= 13f)
            {
                float s = 66f + (p.Aggression - 14f) * 3f + (p.Flicks - 14f) * 3f + (p.Reactions - 13f) * 2f;
                candidates.Add((TraitId.EntrySpearhead, s));
            }

            // Site Anchor
            if (p.SprayControl >= 13f && p.Composure >= 13f && p.Utility >= 13f && p.Aggression <= 11.5f)
            {
                float s = 65f + (p.SprayControl - 13f) * 2.5f + (p.Utility - 13f) * 2.5f + (p.Composure - 13f) * 2f;
                candidates.Add((TraitId.SiteAnchor, s));
            }

            // Co-IGL / Second Caller
            if (p.DesireToIgl >= 11 && p.Leadership >= 13f && p.Teamwork >= 13f)
            {
                float s = 64f + (p.Leadership - 13f) * 4f + (p.Teamwork - 13f) * 2f + (p.DesireToIgl >= 15 ? 3f : 0f);
                candidates.Add((TraitId.CoIgl, s));
            }

            // Tilt-Proof
            if (p.StressproneResilient >= 15 && p.Composure >= 13f)
            {
                float s = 60f + (p.StressproneResilient - 15) * 4f + (p.Composure - 13f) * 2f;
                candidates.Add((TraitId.TiltProof, s));
            }

            // Ironman
            if (p.Consistency >= 14f && p.StressproneResilient >= 13)
            {
                float s = 55f + (p.Consistency - 14f) * 4f + (p.StressproneResilient - 13) * 2f;
                candidates.Add((TraitId.Ironman, s));
            }

            // Hot-Headed
            if (p.QuietPassion >= 15 && (p.StressproneResilient <= 9 || p.KindMean >= 15))
            {
                float s = 58f + (p.QuietPassion - 15) * 3f + Math.Max(0, 10 - p.StressproneResilient) * 2f + Math.Max(0, p.KindMean - 14) * 2f;
                candidates.Add((TraitId.HotHeaded, s));
            }

            // Negative stage traits (auto-cured permanently by winning a Big Event or Major)
            if (!hasBigTrophy)
            {
                if (p.Composure <= 9.5f && p.StressproneResilient <= 9)
                {
                    float s = 61f + (10f - p.Composure) * 4f + (10 - p.StressproneResilient) * 2f;
                    candidates.Add((TraitId.Onliner, s));
                }

                if (p.Composure <= 10.5f && p.StressproneResilient <= 8 && p.Reputation >= 9)
                {
                    float s = 63f + (11f - p.Composure) * 3.5f + (9 - p.StressproneResilient) * 3f;
                    candidates.Add((TraitId.BigMatchNerves, s));
                }
            }

            foreach (var cand in candidates.OrderByDescending(c => c.score).ThenBy(c => (int)c.id))
            {
                if (result.Count >= cap) break;
                if (HasConflict(result, cand.id)) continue;
                result.Add(cand.id);
            }

            return result;
        }

        private static bool HasConflict(List<TraitId> chosen, TraitId candidate)
        {
            if (candidate == TraitId.Onliner && chosen.Contains(TraitId.ArenaDemon)) return true;
            if (candidate == TraitId.ArenaDemon && chosen.Contains(TraitId.Onliner)) return true;
            if (candidate == TraitId.BigMatchNerves && chosen.Contains(TraitId.ArenaDemon)) return true;
            if (candidate == TraitId.ArenaDemon && chosen.Contains(TraitId.BigMatchNerves)) return true;
            if (candidate == TraitId.HotHeaded && chosen.Contains(TraitId.TiltProof)) return true;
            if (candidate == TraitId.TiltProof && chosen.Contains(TraitId.HotHeaded)) return true;
            if (candidate == TraitId.SiteAnchor && chosen.Contains(TraitId.EntrySpearhead)) return true;
            if (candidate == TraitId.EntrySpearhead && chosen.Contains(TraitId.SiteAnchor)) return true;
            return false;
        }

        public static TraitSkillMultipliers ComputeRoundMultipliers(
            IList<TraitId> traits,
            TraitMatchContext ctx,
            float strength = 1.0f)
        {
            var m = new TraitSkillMultipliers();
            if (traits == null || traits.Count == 0 || ctx == null)
            {
                return m;
            }

            float k = ClampFloat(strength, 0f, 2f);
            if (k <= 0f) return m;

            for (int i = 0; i < traits.Count; i++)
            {
                switch (traits[i])
                {
                    case TraitId.ArenaDemon:
                        if (ctx.IsLan && ctx.IsPlayoffOrBigStage)
                        {
                            m.AimMult += 0.05f * k;
                            m.ComposureMult += 0.06f * k;
                        }
                        break;

                    case TraitId.Onliner:
                        if (!ctx.IsLan)
                        {
                            m.AimMult += 0.05f * k;
                            m.ReactionsMult += 0.04f * k;
                        }
                        else if (ctx.IsPlayoffOrBigStage)
                        {
                            m.AimMult -= 0.04f * k;
                            m.ComposureMult -= 0.05f * k;
                        }
                        break;

                    case TraitId.BigMatchNerves:
                        if (ctx.IsLan && ctx.IsPlayoffOrBigStage)
                        {
                            m.AimMult -= 0.045f * k;
                            m.ComposureMult -= 0.05f * k;
                        }
                        break;

                    case TraitId.PistolSpecialist:
                        if (ctx.IsPistolRound)
                        {
                            m.PistolMult += 0.08f * k;
                            m.ReactionsMult += 0.05f * k;
                            m.AimMult += 0.03f * k;
                        }
                        break;

                    case TraitId.EcoCobra:
                        if (!ctx.IsPistolRound && ctx.IsEcoOrForceWeapon)
                        {
                            m.EcoWeaponMult += 0.07f * k;
                            m.AimMult += 0.04f * k;
                        }
                        break;

                    case TraitId.EntrySpearhead:
                        if (ctx.IsAttacking && !ctx.IsPistolRound)
                        {
                            m.ReactionsMult += 0.05f * k;
                            m.AimMult += 0.03f * k;
                            m.AggressionMult += 0.04f * k;
                        }
                        break;

                    case TraitId.SiteAnchor:
                        if (!ctx.IsAttacking && !ctx.IsPistolRound)
                        {
                            m.AimMult += 0.035f * k;
                            m.ComposureMult += 0.04f * k;
                            m.TacticalMult += 0.04f * k;
                        }
                        break;

                    case TraitId.CoIgl:
                        m.TacticalMult += 0.045f * k;
                        break;

                    case TraitId.Ironman:
                        if (ctx.BurnoutNormalized >= 0.30f)
                        {
                            float factor = Math.Min(1f, (ctx.BurnoutNormalized - 0.30f) / 0.40f + 0.4f);
                            m.BurnoutRecoveryBonus += 0.04f * factor * k;
                        }
                        break;
                }
            }

            m.AimMult = ClampFloat(m.AimMult, 0.90f, 1.14f);
            m.ReactionsMult = ClampFloat(m.ReactionsMult, 0.90f, 1.14f);
            m.PistolMult = ClampFloat(m.PistolMult, 0.90f, 1.14f);
            m.EcoWeaponMult = ClampFloat(m.EcoWeaponMult, 0.90f, 1.14f);
            m.ComposureMult = ClampFloat(m.ComposureMult, 0.90f, 1.14f);
            m.TacticalMult = ClampFloat(m.TacticalMult, 0.90f, 1.14f);
            m.AggressionMult = ClampFloat(m.AggressionMult, 0.90f, 1.14f);
            m.BurnoutRecoveryBonus = ClampFloat(m.BurnoutRecoveryBonus, 0f, 0.08f);
            return m;
        }

        public static float AdjustRoundMoodDelta(IList<TraitId> traits, float moodFromRounds, float strength = 1.0f)
        {
            if (traits == null || traits.Count == 0 || Math.Abs(moodFromRounds) < 0.001f)
            {
                return moodFromRounds;
            }

            float k = ClampFloat(strength, 0f, 1.5f);
            float mult = 1.0f;

            for (int i = 0; i < traits.Count; i++)
            {
                if (traits[i] == TraitId.TiltProof && moodFromRounds < 0f)
                {
                    mult *= ClampFloat(1f - 0.45f * k, 0.30f, 1f);
                }
                else if (traits[i] == TraitId.HotHeaded)
                {
                    mult *= moodFromRounds > 0f
                        ? (1f + 0.25f * k)
                        : (1f + 0.30f * k);
                }
            }

            return moodFromRounds * mult;
        }

        public static float ComputeClutchSkillBoost(IList<TraitId> traits, float strength = 1.0f)
        {
            if (traits == null || traits.Count == 0)
            {
                return 1.0f;
            }
            float k = ClampFloat(strength, 0f, 2f);
            for (int i = 0; i < traits.Count; i++)
            {
                if (traits[i] == TraitId.ClutchMinister)
                {
                    return 1.0f + 0.07f * k;
                }
            }
            return 1.0f;
        }

        private static int ClampInt(int v, int min, int max) => v < min ? min : (v > max ? max : v);
        private static float ClampFloat(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}
