using System;
using System.Collections.Generic;
using PlayerTraits.Core;

namespace PlayerTraits.Patches
{
    internal static class TraitSnapshotBuilder
    {
        private struct CacheEntry
        {
            public int AwardsCount;
            public int PracticalTotal;
            public int MaxTraits;
            public List<TraitId> Traits;
        }

        private static readonly Dictionary<int, CacheEntry> Cache = new Dictionary<int, CacheEntry>();

        public static void ClearCache()
        {
            Cache.Clear();
        }

        public static List<TraitId> GetTraitsForPlayer(Player player)
        {
            if (player == null)
            {
                return new List<TraitId>();
            }

            int maxTraits = Plugin.MaxTraitsPerPlayer?.Value ?? 3;
            int awardsCount = player.playerAwards?.Count ?? 0;
            int practical = 0;
            try
            {
                practical = player.GetAllPracticalSkillTotal();
            }
            catch
            {
                practical = 0;
            }

            if (player.id > 0 && Cache.TryGetValue(player.id, out var cached) &&
                cached.AwardsCount == awardsCount &&
                cached.PracticalTotal == practical &&
                cached.MaxTraits == maxTraits &&
                cached.Traits != null)
            {
                return cached.Traits;
            }

            var profile = BuildProfile(player);
            var traits = TraitLogic.EvaluateTraits(profile, maxTraits);

            if (player.id > 0)
            {
                Cache[player.id] = new CacheEntry
                {
                    AwardsCount = awardsCount,
                    PracticalTotal = practical,
                    MaxTraits = maxTraits,
                    Traits = traits
                };
            }

            return traits;
        }

        private static TraitPlayerProfile BuildProfile(Player player)
        {
            var p = new TraitPlayerProfile
            {
                PlayerId = player.id,
                Age = player.age,
                Reputation = player.reputation
            };

            if (player.skills != null)
            {
                p.Tracking = player.skills.tracking;
                p.SprayControl = player.skills.sprayControl;
                p.Reactions = player.skills.reactions;
                p.CrosshairPlacement = player.skills.crosshairPlacement;
                p.Flicks = player.skills.flicks;
                p.Movement = player.skills.movement;
                p.Pistols = player.skills.pistols;
                p.Smgs = player.skills.smgs;
                p.Rifles = player.skills.rifles;
                p.Snipers = player.skills.snipers;
                p.Overview = player.skills.overview;
                p.Decisions = player.skills.decisions;
                p.Composure = player.skills.composure;
                p.Teamwork = player.skills.teamwork;
                p.Consistency = player.skills.consistency;
                p.Aggression = player.skills.aggression;
                p.Utility = player.skills.utility;
                p.Leadership = player.skills.leadership;
            }

            if (player.personality != null)
            {
                p.QuietPassion = player.personality.quietPassion;
                p.KindMean = player.personality.kindMean;
                p.LoyalMercenary = player.personality.loyalMercenary;
                p.ContentAmbition = player.personality.contentAmbition;
                p.StressproneResilient = player.personality.stressproneResillient;
                p.DesireToIgl = player.personality.desireToIgl;
                p.DesireToAwp = player.personality.desireToAwp;
            }

            if (player.playerAwards != null)
            {
                foreach (var a in player.playerAwards)
                {
                    if (a == null || a.tournamentTemplate == -1) continue;
                    Tournament t = null;
                    try
                    {
                        t = DataHandler.FindTournamentByTemplate(a.tournamentTemplate);
                    }
                    catch
                    {
                        t = null;
                    }
                    if (t == null) continue;

                    bool hasSticker = false;
                    try
                    {
                        hasSticker = t.HasStickerMoney();
                    }
                    catch
                    {
                        hasSticker = false;
                    }
                    bool isMajor = hasSticker || t.stickerMoneyHigh > 0 ||
                                   (!string.IsNullOrEmpty(t.name) && t.name.IndexOf("major", StringComparison.OrdinalIgnoreCase) >= 0);
                    bool isBig = isMajor || t.reputation >= 13;

                    if (a.type == PlayerAward.Type.win)
                    {
                        if (isMajor) p.MajorsWon++;
                        else if (isBig) p.BigEventWins++;
                    }
                    else if (a.type == PlayerAward.Type.mvp && isBig)
                    {
                        p.MajorOrBigMvps++;
                    }
                }
            }

            return p;
        }
    }
}
