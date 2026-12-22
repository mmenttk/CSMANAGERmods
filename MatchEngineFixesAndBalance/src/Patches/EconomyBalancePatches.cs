using System;
using System.Collections.Generic;
using HarmonyLib;
using MatchEngineFixesAndBalance.Core;
using UnityEngine;

namespace MatchEngineFixesAndBalance.Patches
{
    /// <summary>
    /// Breaks the CS Manager economy death spiral:
    /// - Fixes backwards eco reserve (reserves decrease as loss bonus rises so ecos buy pistols/armor/flashes).
    /// - Lowers the full-buy threshold at $2,900–$3,400 loss bonus so teams don't get stuck in Fullbuy->HardEco loops.
    /// - Upgrades carried Tier<=3 SMGs to rifles on full-buy rounds when players are flush with cash.
    /// </summary>
    [HarmonyPatch]
    public static class EconomyBalancePatches
    {
        private static bool IsActive =>
            (Plugin.EnableMod == null || Plugin.EnableMod.Value)
            && (Plugin.FixEconomyDeathSpiral == null || Plugin.FixEconomyDeathSpiral.Value);

        [HarmonyPatch(typeof(MatchPurchaseFunctions), nameof(MatchPurchaseFunctions.SetPlayerPurchaseBudget))]
        [HarmonyPrefix]
        public static bool SetPlayerPurchaseBudget_Prefix(
            BaseMatchPlayer player,
            BaseMatchTeam.PurchaseStrategy purchaseStrategy,
            BaseMatchTeam team)
        {
            if (!IsActive || player == null || team == null)
            {
                return true;
            }
            if (purchaseStrategy == BaseMatchTeam.PurchaseStrategy.full)
            {
                return true;
            }
            if (purchaseStrategy == BaseMatchTeam.PurchaseStrategy.hero
                && team.players != null
                && team.players.Find(x => x.money > player.money) == null)
            {
                return true;
            }

            bool isPrimarySniper = team.GetActiveGeneralTactic() != null
                && team.GetActiveGeneralTactic().sniperId == player.id;
            int reserve = MatchBalanceLogic.ComputeEcoReserve(player.isAttacking, team.lossBonus, isPrimarySniper);
            int num = Math.Clamp(player.money - reserve, 0, player.money);

            List<Weapon> list = DataHandler.weapons.weapons.FindAll(
                x => x.IsPrimaryWeapon() && x.IsAvailableToBuy(player.isAttacking));
            int num3 = 0;
            int num4 = !player.hasArmor ? 650 : 0;
            int num5 = (team.purchaseStrategy == BaseMatchTeam.PurchaseStrategy.full && !player.hasHelmet) ? 350 : 0;
            int valueNeededForFullMiscPurchase = player.GetValueNeededForFullMiscPurchase(excludeArmor: true);

            Weapon bestCarried = player.GetBestWeaponCarried();
            if ((bestCarried == null || !bestCarried.IsPrimaryWeapon()) && list.Count > 0)
            {
                list.Sort((Weapon w1, Weapon w2) => w1.price.CompareTo(w2.price));
                int price = list[0].price;
                if (!isPrimarySniper)
                {
                    list.RemoveAll(x => x.type == Weapon.Type.sniper);
                }
                if (list.Count > 0)
                {
                    int price2 = list[list.Count - 1].price;
                    if (num > price2 + num4 + valueNeededForFullMiscPurchase)
                    {
                        num3 = price2;
                    }
                    else if (num > price + num4)
                    {
                        int num6 = num - price - num4;
                        int status = (int)player.GetPlayerContract().status;
                        if (num6 > num5)
                        {
                            num6 -= num5;
                        }
                        int num7 = 0;
                        if (num6 > valueNeededForFullMiscPurchase)
                        {
                            num7 = num6 - valueNeededForFullMiscPurchase;
                            num6 -= num7;
                        }
                        float num8 = Mathf.Lerp(1f, 0f, (float)status / 3f);
                        num3 = price + (int)((float)num6 * num8);
                        num3 += num7;
                    }
                }
            }

            player.weaponBudget = num3;
            player.miscBudget = num - num3;
            return false;
        }

        [HarmonyPatch(typeof(BaseMatchTeam), nameof(BaseMatchTeam.SetPurchaseStrategy))]
        [HarmonyPrefix]
        public static bool SetPurchaseStrategy_Prefix(BaseMatchTeam __instance, Match match, bool forcedFullBuy)
        {
            if (!IsActive || __instance == null || match == null || MatchUtil.activeMatchMap == null)
            {
                return true;
            }
            if (MatchEngineUtil.callMade && DataHandler.profile != null
                && __instance.id == DataHandler.profile.team
                && MatchEngineUtil.callBuy != 0)
            {
                return true;
            }
            if (forcedFullBuy)
            {
                __instance.purchaseStrategy = BaseMatchTeam.PurchaseStrategy.full;
                return false;
            }

            var activeRound = MatchUtil.activeMatchMap.GetActiveBaseMatchRound();
            if (activeRound == null || activeRound.IsLastRoundofHalf() || activeRound.IsFirstRoundOfHalf())
            {
                __instance.purchaseStrategy = BaseMatchTeam.PurchaseStrategy.full;
                return false;
            }

            int num = 0;
            int num2 = 0;
            BaseMatchTeam opponent = MatchUtil.activeMatchMap.team1.id == __instance.id
                ? MatchUtil.activeMatchMap.team2
                : MatchUtil.activeMatchMap.team1;
            if (opponent.id == MatchUtil.activeMatchMap.team1.id)
            {
                num++;
            }
            else
            {
                num2++;
            }
            if (MatchUtil.activeMatchMap.GetWinner(match, num, num2) == opponent.id)
            {
                __instance.purchaseStrategy = BaseMatchTeam.PurchaseStrategy.full;
                return false;
            }

            // Realistic pro R2/R17 force-buy after losing the pistol round (works in both MR12 & MR15)
            var prevRound = MatchUtil.activeMatchMap.GetPreviousBaseMatchRound();
            if (prevRound != null && prevRound.IsFirstRoundOfHalf()
                && MatchBalanceLogic.ShouldForceBuyAfterPistolLoss(true, __instance.isAttacking, UnityEngine.Random.value))
            {
                __instance.purchaseStrategy = BaseMatchTeam.PurchaseStrategy.full;
                return false;
            }

            float threshold = MatchBalanceLogic.ComputeFullBuyThreshold(__instance.isAttacking, __instance.lossBonus);
            float num4 = 0f;
            int num5 = 0;
            foreach (BaseMatchPlayer player in __instance.players)
            {
                float value = Mathf.Lerp(0f, 1f, (float)(player.GetEquipmentValue() + player.money) / threshold);
                value = Mathf.Clamp(value, 0f, 1f);
                if (value == 1f)
                {
                    num5++;
                }
                num4 += value;
            }

            float f = num4 / 5f;
            if (num5 >= 4)
            {
                __instance.purchaseStrategy = BaseMatchTeam.PurchaseStrategy.full;
                return false;
            }
            if (num5 == 0)
            {
                __instance.purchaseStrategy = BaseMatchTeam.PurchaseStrategy.eco;
                return false;
            }

            float num6 = Mathf.Pow(f, 2f);
            float num7 = 1f - Mathf.Pow(f, 2f);
            float num8 = 0f;
            if (num5 == 1)
            {
                num8 = UnityEngine.Random.value;
            }

            if (num6 >= num8 && num6 >= num7)
            {
                __instance.purchaseStrategy = BaseMatchTeam.PurchaseStrategy.full;
            }
            else if (num8 >= num7)
            {
                __instance.purchaseStrategy = BaseMatchTeam.PurchaseStrategy.hero;
            }
            else
            {
                __instance.purchaseStrategy = BaseMatchTeam.PurchaseStrategy.eco;
            }

            if (__instance.purchaseStrategy == BaseMatchTeam.PurchaseStrategy.eco)
            {
                var tactic = __instance.GetActiveGeneralTactic();
                float forceChance = (tactic != null
                    ? (__instance.isAttacking ? tactic.attackForceBuy : tactic.defenseForceBuy)
                    : 0.25f) * 0.6f;
                if (UnityEngine.Random.value <= forceChance)
                {
                    __instance.purchaseStrategy = BaseMatchTeam.PurchaseStrategy.full;
                }
            }

            return false;
        }

        [HarmonyPatch(typeof(BaseMatchTeam), nameof(BaseMatchTeam.DistributeWeapons))]
        [HarmonyPrefix]
        public static bool DistributeWeapons_UpgradeSmgs_Prefix(BaseMatchTeam __instance)
        {
            if (!IsActive || __instance?.players == null
                || __instance.purchaseStrategy != BaseMatchTeam.PurchaseStrategy.full)
            {
                return true;
            }

            foreach (BaseMatchPlayer player in __instance.players)
            {
                if (player == null || player.IsDead() || player.primaryWeapon == null)
                {
                    continue;
                }
                if (MatchBalanceLogic.ShouldUpgradeCarriedSmg(
                    isFullBuy: true,
                    isPrimarySmg: player.primaryWeapon.type == Weapon.Type.smg,
                    weaponTier: player.primaryWeapon.tier,
                    playerMoney: player.money,
                    isAttacking: __instance.isAttacking))
                {
                    player.primaryWeapon = null;
                }
            }

            return true;
        }

        [HarmonyPatch(typeof(MatchPurchaseFunctions), nameof(MatchPurchaseFunctions.PurchaseForPlayer))]
        [HarmonyPostfix]
        public static void PurchaseForPlayer_BuyEcoPistol_Postfix(
            BaseMatchTeam team,
            BaseMatchPlayer player,
            bool isAttacking)
        {
            if (!IsActive || player == null || team == null || player.primaryWeapon != null)
            {
                return;
            }
            if (player.miscBudget < 300 || player.money < 300)
            {
                return;
            }
            if (player.secondaryWeapon != null && player.secondaryWeapon.price >= 300)
            {
                return;
            }
            if (DataHandler.weapons?.weapons == null)
            {
                return;
            }

            Weapon bestPistol = null;
            foreach (var w in DataHandler.weapons.weapons)
            {
                if (w == null || w.type != Weapon.Type.pistol || w.price <= 0)
                {
                    continue;
                }
                if (w.price > player.miscBudget || w.price > player.money || !w.IsAvailableToBuy(isAttacking))
                {
                    continue;
                }
                if (bestPistol == null
                    || w.tier > bestPistol.tier
                    || (w.tier == bestPistol.tier && w.price > bestPistol.price))
                {
                    bestPistol = w;
                }
            }

            if (bestPistol != null)
            {
                player.secondaryWeapon = bestPistol;
                player.miscBudget -= bestPistol.price;
                player.money -= bestPistol.price;
                player.weaponPurchased = bestPistol.Clone();
            }
        }

        [HarmonyPatch(typeof(BaseMatchTeam), nameof(BaseMatchTeam.ApplyRoundMoney))]
        [HarmonyPostfix]
        public static void ApplyRoundMoney_BombPlantBonus_Postfix(BaseMatchTeam __instance, bool won)
        {
            if (!IsActive || won || __instance == null || !__instance.isAttacking
                || __instance.players == null || MatchUtil.activeMatchMap == null)
            {
                return;
            }

            var activeRound = MatchUtil.activeMatchMap.GetActiveBaseMatchRound();
            if (activeRound == null || !activeRound.bombPlanted)
            {
                return;
            }

            foreach (var player in __instance.players)
            {
                if (player != null)
                {
                    player.money = Math.Min(player.money + 800, 16000);
                }
            }
        }
    }
}
