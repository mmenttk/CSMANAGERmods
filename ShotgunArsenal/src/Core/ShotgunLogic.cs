using System;
using System.Collections.Generic;

namespace ShotgunArsenal.Core
{
    public sealed class ShotgunSpec
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>0 = attack (T), 1 = defense (CT), 2 = both</summary>
        public int Availability { get; set; }
        public int Price { get; set; }
        public int Tier { get; set; }
        public int KillReward { get; set; }
        public int BaseDamage { get; set; }
        public float ArmorMultiplier { get; set; }
        public float HsMultiplier { get; set; }
        public float Accuracy { get; set; }
        public float MovingAccuracyPenalty { get; set; }
        public float RecoilIncreasePerShot { get; set; }
        public float RecoilResetTime { get; set; }
        public float ShotInterval { get; set; }
        public float DamageDropoffPerUnit { get; set; }
        public int Ammo { get; set; }
        public int ReloadTime { get; set; }
        public float CloseRangeUnits { get; set; }
        public float MidRangeUnits { get; set; }
        public float MinLongRangeFactor { get; set; }
        public string IconName { get; set; } = string.Empty;
        public string SoundKey { get; set; } = string.Empty;
    }

    /// <summary>
    /// Pure .NET shotgun catalog, multi-pellet distance ballistics, and pro-CS buy logic
    /// (zero Unity dependencies for full .NET 8 unit-test coverage).
    /// </summary>
    public static class ShotgunLogic
    {
        public const int Xm1014Id = 29;
        public const int Mag7Id = 30;
        public const int NovaId = 31;
        public const int SawedOffId = 32;

        private static readonly ShotgunSpec[] Specs =
        {
            new ShotgunSpec
            {
                Id = Xm1014Id,
                Name = "XM1014",
                Availability = 2,
                Price = 2000,
                Tier = 3,
                KillReward = 900,
                BaseDamage = 96,
                ArmorMultiplier = 0.80f,
                HsMultiplier = 1.90f,
                Accuracy = 18.5f,
                MovingAccuracyPenalty = 0.32f,
                RecoilIncreasePerShot = 0.34f,
                RecoilResetTime = 0.42f,
                ShotInterval = 0.35f,
                DamageDropoffPerUnit = 0.045f,
                Ammo = 7,
                ReloadTime = 3,
                CloseRangeUnits = 7.5f,
                MidRangeUnits = 15.5f,
                MinLongRangeFactor = 0.18f,
                IconName = "cs2_xm1014_default",
                SoundKey = "cs2_xm1014_fire"
            },
            new ShotgunSpec
            {
                Id = Mag7Id,
                Name = "MAG-7",
                Availability = 1,
                Price = 1300,
                Tier = 3,
                KillReward = 900,
                BaseDamage = 126,
                ArmorMultiplier = 0.80f,
                HsMultiplier = 2.00f,
                Accuracy = 19.5f,
                MovingAccuracyPenalty = 0.22f,
                RecoilIncreasePerShot = 0.45f,
                RecoilResetTime = 0.55f,
                ShotInterval = 0.85f,
                DamageDropoffPerUnit = 0.055f,
                Ammo = 5,
                ReloadTime = 2,
                CloseRangeUnits = 7.5f,
                MidRangeUnits = 14.5f,
                MinLongRangeFactor = 0.14f,
                IconName = "cs2_mag7_default",
                SoundKey = "cs2_mag7_fire"
            },
            new ShotgunSpec
            {
                Id = NovaId,
                Name = "Nova",
                Availability = 2,
                Price = 1050,
                Tier = 3,
                KillReward = 900,
                BaseDamage = 104,
                ArmorMultiplier = 0.61f,
                HsMultiplier = 2.10f,
                Accuracy = 20.5f,
                MovingAccuracyPenalty = 0.35f,
                RecoilIncreasePerShot = 0.42f,
                RecoilResetTime = 0.55f,
                ShotInterval = 0.88f,
                DamageDropoffPerUnit = 0.042f,
                Ammo = 8,
                ReloadTime = 3,
                CloseRangeUnits = 8.0f,
                MidRangeUnits = 16.0f,
                MinLongRangeFactor = 0.18f,
                IconName = "cs2_nova_default",
                SoundKey = "cs2_nova_fire"
            },
            new ShotgunSpec
            {
                Id = SawedOffId,
                Name = "Sawed-Off",
                Availability = 0,
                Price = 1100,
                Tier = 3,
                KillReward = 900,
                BaseDamage = 130,
                ArmorMultiplier = 0.78f,
                HsMultiplier = 1.95f,
                Accuracy = 17.5f,
                MovingAccuracyPenalty = 0.30f,
                RecoilIncreasePerShot = 0.48f,
                RecoilResetTime = 0.58f,
                ShotInterval = 0.85f,
                DamageDropoffPerUnit = 0.065f,
                Ammo = 7,
                ReloadTime = 3,
                CloseRangeUnits = 6.5f,
                MidRangeUnits = 13.0f,
                MinLongRangeFactor = 0.10f,
                IconName = "cs2_sawedoff_default",
                SoundKey = "cs2_sawedoff_fire"
            }
        };

        public static bool IsShotgun(int weaponId) =>
            weaponId >= Xm1014Id && weaponId <= SawedOffId;

        public static ShotgunSpec GetSpec(int weaponId)
        {
            for (int i = 0; i < Specs.Length; i++)
            {
                if (Specs[i].Id == weaponId)
                {
                    return Specs[i];
                }
            }
            return null;
        }

        public static IReadOnlyList<ShotgunSpec> GetAllSpecs() => Specs;

        public static float ComputePelletRangeMultiplier(int weaponId, float distance)
        {
            var spec = GetSpec(weaponId);
            if (spec == null)
            {
                return 1.0f;
            }

            if (distance <= spec.CloseRangeUnits)
            {
                return 1.0f;
            }

            if (distance <= spec.MidRangeUnits)
            {
                float t = (distance - spec.CloseRangeUnits) / Math.Max(0.1f, spec.MidRangeUnits - spec.CloseRangeUnits);
                return Lerp(1.0f, 0.36f, Clamp01(t));
            }

            float longT = (distance - spec.MidRangeUnits) / Math.Max(0.1f, 26.0f - spec.MidRangeUnits);
            return Lerp(0.36f, spec.MinLongRangeFactor, Clamp01(longT));
        }

        public static int ComputeShotgunDamage(int weaponId, bool isHeadshot, bool hasKevlar, bool hasHelmet, float distance)
        {
            var spec = GetSpec(weaponId);
            if (spec == null)
            {
                return 1;
            }

            float dmg = spec.BaseDamage * ComputePelletRangeMultiplier(weaponId, distance);
            if (isHeadshot)
            {
                dmg *= spec.HsMultiplier;
                if (hasHelmet)
                {
                    dmg *= spec.ArmorMultiplier;
                }
                if (dmg > 220f)
                {
                    dmg = 220f;
                }
            }
            else if (hasKevlar)
            {
                dmg *= spec.ArmorMultiplier;
            }

            return Math.Max(1, (int)Math.Round(dmg));
        }

        public static float ComputeShotgunHitChanceMultiplier(int weaponId, float distance)
        {
            var spec = GetSpec(weaponId);
            if (spec == null)
            {
                return 1.0f;
            }

            if (distance <= spec.CloseRangeUnits)
            {
                return 1.18f;
            }

            if (distance <= spec.MidRangeUnits)
            {
                float t = (distance - spec.CloseRangeUnits) / Math.Max(0.1f, spec.MidRangeUnits - spec.CloseRangeUnits);
                return Lerp(1.18f, 0.80f, Clamp01(t));
            }

            float longT = (distance - spec.MidRangeUnits) / Math.Max(0.1f, 28.0f - spec.MidRangeUnits);
            return Lerp(0.80f, 0.42f, Clamp01(longT));
        }

        public static float ComputeQuickSimShotgunDistanceScale() => 0.52f;

        public static float ComputeQuickSimShotgunHitDistanceScale() => 0.78f;

        /// <summary>
        /// Decides whether a living player carrying a shotgun should drop it for a rifle on a full-buy round.
        /// </summary>
        public static bool ShouldUpgradeCarriedShotgun(
            bool isFullBuy,
            int weaponId,
            int playerMoney,
            bool isAttacking,
            bool isCloseAnchorOnCloseMap)
        {
            if (!isFullBuy || !IsShotgun(weaponId))
            {
                return false;
            }

            if (weaponId == Xm1014Id && !isAttacking && isCloseAnchorOnCloseMap)
            {
                return playerMoney >= 4400;
            }

            return playerMoney >= (isAttacking ? 3700 : 3900);
        }

        /// <summary>
        /// Pro-CS selective shotgun buy decision. Returns shotgun weapon ID (29-32) or 0 to buy normal rifles/SMGs.
        /// </summary>
        public static int SelectShotgunIdForBuy(
            bool isAttacking,
            bool wantsSniper,
            int weaponBudget,
            int mapId,
            bool isCloseAnchorRole,
            float buyFrequencyMult,
            float randRoll,
            float randVariant)
        {
            if (wantsSniper || weaponBudget < 1050 || buyFrequencyMult <= 0f)
            {
                return 0;
            }

            float mult = Clamp(buyFrequencyMult, 0f, 3.0f);
            bool isCloseMap = mapId == 1 || mapId == 3 || mapId == 4 || mapId == 7 || mapId == 8; // Mirage, Train, Ancient, Overpass, Inferno
            bool isLongMap = mapId == 2 || mapId == 5; // Dust2, Anubis
            float mapFactor = isCloseMap ? 1.15f : (isLongMap ? 0.70f : 1.0f);

            int fullBuyCutoff = isAttacking ? 2700 : 2900;
            if (weaponBudget >= fullBuyCutoff)
            {
                // Rifles overwhelmingly dominate full buys; only CT close-anchors occasionally play niche XM1014/MAG-7
                if (!isAttacking && isCloseAnchorRole && isCloseMap)
                {
                    float nicheChance = Clamp(0.03f * mult, 0f, 0.15f);
                    if (randRoll <= nicheChance)
                    {
                        return randVariant < 0.65f ? Xm1014Id : Mag7Id;
                    }
                }
                return 0;
            }

            if (!isAttacking)
            {
                if (weaponBudget >= 1950)
                {
                    // CT FAMAS-tier budget: avoid cannibalizing FAMAS buys
                    float baseChance = isCloseAnchorRole ? 0.10f : 0.05f;
                    float chance = Clamp(baseChance * mapFactor * mult, 0f, 0.30f);
                    if (randRoll > chance)
                    {
                        return 0;
                    }

                    if (weaponBudget >= 2000)
                    {
                        return randVariant < 0.70f ? Xm1014Id : Mag7Id;
                    }
                    return Mag7Id;
                }

                // CT SMG/force budget ($1050..$1949)
                float smgBaseChance = isCloseAnchorRole ? 0.18f : 0.11f;
                float smgChance = Clamp(smgBaseChance * mapFactor * mult, 0f, 0.45f);
                if (randRoll > smgChance)
                {
                    return 0;
                }

                if (weaponBudget >= 1300)
                {
                    return randVariant < 0.65f ? Mag7Id : NovaId;
                }
                return NovaId;
            }
            else
            {
                if (weaponBudget >= 1800)
                {
                    // T Galil-tier budget: never cannibalize Galil buys ($1800..$1999)
                    if (weaponBudget < 2000)
                    {
                        return 0;
                    }

                    float chance = Clamp(0.05f * mapFactor * mult, 0f, 0.20f);
                    if (randRoll > chance)
                    {
                        return 0;
                    }

                    return randVariant < 0.70f ? Xm1014Id : NovaId;
                }

                // T SMG/force budget ($1050..$1799)
                float forceChance = Clamp(0.11f * mapFactor * mult, 0f, 0.35f);
                if (randRoll > forceChance)
                {
                    return 0;
                }

                if (weaponBudget >= 1100)
                {
                    return randVariant < 0.55f ? NovaId : SawedOffId;
                }
                return NovaId;
            }
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
