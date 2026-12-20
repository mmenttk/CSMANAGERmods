# CS Manager `1.12013` — Complete Bug-Fix Spec (UMM / Harmony 2)

> **Build Verified Against:** `CS Manager 1.12013` (`Assembly-CSharp.dll`, `2,296,320` bytes, modified `2026-12-14`)  
> **Goal:** Give the Unity Mod Manager / Harmony 2 mod project a verified `1.12001 → 1.12013` scorecard so it does **not** patch already-fixed methods, plus exact Harmony patch recipes for every bug still broken in `1.12013` and optional CS2 realism toggles.

---

## 0. Unpaid Co-Dev Scorecard (`1.12001 → 1.12013`)

### Already Fixed by Crumana (12 Bugs — DO NOT Re-Patch!)

| # | Method | Original Bug (`1.12001`) | Status Verified in `1.12013` IL |
|---|---|---|---|
| 1 | `SimulationManager::CheckForRoundOverAndPostPlantInitiation` | Post-plant `atkStrength` (`loc.11`) unused | **FIXED** (`loc.10` and `loc.11` both read x2) |
| 2 | `MatchPurchaseFunctions::SetPlayerPurchaseBudget` | Inverted `hasArmor ? 650 : 0` reserve | **FIXED** (`brtrue.s` skips `$650` when armored) |
| 3 | `Weapon::CalculateDamage` | Kevlar body-shot overwrote `dmg` (wiped distance dropoff) | **FIXED** (multiplies `dmg *= armorMultiplier`; dropoff floor raised to `0.85f`) |
| 4 | `BaseMatchMap::ResetForHalf` | Halftime never reset `lossBonus` | **FIXED** (sets `lossBonus` on both teams at halftime) |
| 5 | `BaseMatchTeam::GetLossBonusLevel` | Checked `1900` three times | **FIXED** (`1400 / 1900 / 2400 / 2900` -> levels `1..4`, else `5`) |
| 6 | `BaseMatchPlayer::CheckIfBulletHits` | `Flicks` missing from skill dict; double sniper HS nerf (`0.5 * 0.15`) | **FIXED** (`ldc.i4.5` inserted into dict; single `0.15f` sniper HS mult) |
| 7 | `SimulationManager::DoShootingChance` | Defender retarget passed `(attackers, attackers)` | **FIXED** (`IL_0169..016b` passes `(defenders, attackers)`) |
| 8 | `MatchEngineManager::HandleFlashUtility` | Inverted flash stun roll (`stunChance <= Random.value`) | **FIXED** (`IL_0206: clt.un` -> `Random.value < stunChance`) |
| 9 | `MatchEngineManager::UpdateFlashReactions` | Inverted flash dodge roll | **FIXED** (`IL_0165: clt.un`) |
| 10 | `MatchEnginePlayer::AddReactionTime` | Inverted negative reaction times (0ms weak bots) | **FIXED** (`Lerp(0, 0.05)` / `Lerp(0.05, 0)` — no negative aimbot curve) |
| 11 | `MatchEnginePlayer::CheckForClearingAssumptions` | Inverted corner-clear roll (`accuracy <= Random.value`) | **FIXED** (`IL_0242: clt.un` -> `Random.value < accuracy`) |
| 12 | `DashboardManager::CheckForRetirements` | Staff `setForRetirement` skipped before `RetireStaff` | **FIXED** (now reaches `RegenFunctions::RetireStaff`) |

> **Partial note:** `Player::GetSkillPracticeChange` was tweaked (`/ 2.2f` instead of `/ 2.0f`), so double-check its exact C# via `ilspycmd` before touching age growth; however the `20.5f` cap in `PlayerSkills::ChangeSkill` is **still unfixed** (Bug 8 below).

---

## 1. Confirmed Still Unfixed in `1.12013` (13 Harmony Bugfix Recipes)

Prefer **Prefix/Postfix** over Transpilers wherever possible so patches survive future minor game updates.

### Bug 1 — CRITICAL (Quick Sim): 1v1 Gauntlet / Zero Trade-Fragging
- **Target:** `static List<BaseMatchPlayer> SimulationManager.GetPlayersForFightRound(int round, List<BaseMatchPlayer> players)`
- **Verified `1.12013` IL:** `IL_0006: ldc.i4.1` hardcodes `int maxCount = 1;` and ignores `round` (`arg.0`). Because dead players are removed beforehand, only `players[0]` ever fights even in `round == 2`.
- **Impact:** Zero 2v1 crossfires, zero trade-fragging, and teammate focus-fire stacking in `DoTargetSelection` never activates.
- **Harmony Recipe (Prefix):**
  ```csharp
  [HarmonyPatch(typeof(SimulationManager), "GetPlayersForFightRound")]
  static class FixQSMultiManFights
  {
      static bool Prefix(int round, List<BaseMatchPlayer> players, ref List<BaseMatchPlayer> __result)
      {
          // Safe in 1.12013 because DoShootingChance defender retarget bug is ALREADY fixed!
          int maxCount = round <= 1 ? 2 : players.Count; // or return all alive players
          var res = new List<BaseMatchPlayer>();
          foreach (var p in players)
          {
              if (!p.IsDead() && res.Count < maxCount)
                  res.Add(p);
          }
          __result = res;
          return false;
      }
  }
  ```

### Bug 2 — HIGH (Quick Sim): Cover Roll Immediately Overwritten with `false`
- **Target:** `static void SimulationManager.DoIsPlayerInCover(BaseMatchPlayer player, bool isEffectivelyAttacking)`
- **Verified `1.12013` IL:** `IL_0058` writes the rolled boolean to `SimulationManager.playersInCover[player]`, then `IL_005d..0064` immediately executes `playersInCover[player] = false;`.
- **Impact:** Cover never works in Quick Sim; `movement`/`overview`/`decisions` cover value is wiped.
- **Harmony Recipe (Transpiler):** Strip the trailing `ldsfld playersInCover; ldarg.0; ldc.i4.0; callvirt set_Item` sequence (`IL_005d..0064`), or use a Prefix that computes the roll and sets `playersInCover[player]` without the overwrite.

### Bug 3 — MEDIUM (Quick Sim): Round Momentum Cleared Every Round
- **Target:** `static void SimulationManager.SimulateNextStep(Match match)`
- **Verified `1.12013` IL:** Calls `BaseMatchPlayer.moodChangesFromRounds.Clear()` at `IL_01a3..01a8` and `IL_01d7..01dc` every simulated round.
- **Impact:** Quick Sim erases win/loss streak momentum and tilt after 1 round.
- **Harmony Recipe (Transpiler):** NOP out those two `Clear()` calls (or replace with a rolling decay helper so streaks gradually fade).

### Bug 4 — MEDIUM (Quick Sim): Unused Utility & Static `targetIsMoving = false`
- **Target:** `static void SimulationManager.DoFight(List<BaseMatchPlayer> attackersInLane, List<BaseMatchPlayer> defendersInLane, int lane)`
- **Verified `1.12013` IL:** `loc.1` and `loc.2` (utility bonus floats) are only written once at `IL_0021`/`IL_0027`, leaving utility unused inside `DoFight`.
- **Harmony Recipe:** Run `ilspycmd -t SimulationManager` first to read the exact `DoFight` C# body before wiring team utility scores and dynamic `targetIsMoving` via Transpiler or Prefix.

### Bug 5 — CRITICAL (Stats): 0 Sniper Kills Ever Recorded
- **Target:** `static void MatchUtil.CreateRoundPlayerStat(BaseMatchPlayer shooter, BaseMatchPlayer target, BaseMatchPlayer assister, bool bulletHit, int damage)`
- **Verified `1.12013` IL:** `IL_01d7..01f4` checks `target.GetBestWeaponCarried().type == 3` instead of `shooter`, **and** `BaseMatchPlayer.AddDamageTaken` already stripped the victim's equipment before calling `CreateRoundPlayerStat`.
- **Impact:** `0` sniper kills across entire multi-year careers.
- **Harmony Recipe (Transpiler OR Postfix):**
  - *Transpiler (cleanest):* At `IL_01d8` and `IL_01e5`, swap `ldfld <>c__DisplayClass6_0::target` → `ldfld <>c__DisplayClass6_0::shooter`.
  - *Or Postfix:* On kill (`target.IsDead()` / `target.health <= 0`), if `shooter?.primaryWeapon?.type == WeaponType.Sniper` (enum value `3`), call `shooterMapStat.AddKillToMatrix(target.id, (MatrixKillType)2)` (inspect exact enum & kill-recording path with `ilspycmd -t MatchUtil` first).

### Bug 6 — MEDIUM (Stats): `MapPlayerStat.flashAssists` Has Zero Writers
- **Target:** `MapPlayerStat.GetFlashAssists()` (field only read in `GetMatchPlayerData`, `GetAsssistsByPlayer`, `GetFlashAssists`)
- **Verified `1.12013` IL:** Zero write paths anywhere in `Assembly-CSharp.dll`.
- **Impact:** Flash assists stay `0` permanently.
- **Harmony Recipe (Postfix):** Track last flash thrower per blinded player in `MatchEngineManager.HandleFlashUtility`; on kill inside `MatchUtil.CreateRoundPlayerStat` when `target.flashedScore > 0`, increment `flashAssists` on the flasher's `MapPlayerStat` via reflection/Traverse.

### Bug 7 — HIGH (Dead Stat): `PlayerSkills.composure` Never Used in Matches
- **Target:** `float BaseMatchPlayer.GetTotalMood(bool includeMoodFromRounds)`
- **Verified `1.12013` IL:** `PlayerSkills.composure` only appears in skill-total/copy/getter/setter methods — **0 match-engine reads**.
- **Impact:** Composure does nothing against tilt or pressure.
- **Harmony Recipe (Postfix):**
  ```csharp
  [HarmonyPatch(typeof(BaseMatchPlayer), "GetTotalMood")]
  static class FixComposureStat
  {
      static void Postfix(BaseMatchPlayer __instance, ref float __result)
      {
          if (__instance?.skills == null) return;
          float floor = __instance.skills.composure * 1.5f + 15f; // e.g., 20 comp -> >= 45 mood floor
          if (__result < floor) __result = floor;
      }
  }
  ```

### Bug 8 — MEDIUM (Progression): Skill Growth Clamped at `20.5f` Instead of `20.0f`
- **Target:** `void PlayerSkills.ChangeSkill(int skillId, float change)`
- **Verified `1.12013` IL:** Contains **18** `ldc.r4 20.5` clamps.
- **Impact:** Skills drift past `20.0`.
- **Harmony Recipe (Postfix or Transpiler):**
  ```csharp
  [HarmonyPatch(typeof(PlayerSkills), "ChangeSkill")]
  static class FixSkillClamp20
  {
      static void Postfix(PlayerSkills __instance, int skillId)
      {
          float v = __instance.GetSkillById(skillId);
          if (v > 20f) __instance.SetSkillById(skillId, 20f);
      }
  }
  ```

### Bug 9 — HIGH (2D Engine Fairness): AI Hijacks User-Called Timeouts
- **Target:** `void MatchEngineManager.HandleAITimeoutChanges()`
- **Verified `1.12013` IL:** Unconditionally runs `aiTeam.HandleAIPeptalk()` and AI tactical adjustments even when `this.timeOutBy == DataHandler.profile.team`.
- **Harmony Recipe (Prefix):**
  ```csharp
  [HarmonyPatch(typeof(MatchEngineManager), "HandleAITimeoutChanges")]
  static class FixAITimeoutHijack
  {
      static bool Prefix(int ___timeOutBy)
      {
          return ___timeOutBy != DataHandler.profile.team;
      }
  }
  ```

### Bug 10 — MEDIUM (2D Engine): LOS Shooting Hesitation on Residual Recoil
- **Target:** `static float MatchEngineUtil.GetShootingScore(Weapon weapon, float distanceToTarget, float recoilFactorShooting, MatchEnginePlayer player)`
- **Verified `1.12013` IL:** `+1.0f` bonus at `IL_0053..0062` only fires when `recoilFactorShooting == 0f` (`bne.un.s`), causing players in clear LOS with tiny residual recoil (`0 < recoil < 0.25f`) to hesitate/stall.
- **Harmony Recipe (Postfix):**
  ```csharp
  [HarmonyPatch(typeof(MatchEngineUtil), "GetShootingScore")]
  static class FixShootingHesitation
  {
      static void Postfix(float recoilFactorShooting, ref float __result)
      {
          if (recoilFactorShooting < 0.25f && __result < 1.0f)
              __result = 1.0f;
      }
  }
  ```

### Bug 11 — HIGH (UI Crash): `ShowFinanceSponsors` NullRef on Pruned / `0` Tournament ID
- **Target:** `void DashboardManager.ShowFinanceSponsors(bool includeWaitingOffers)`
- **Verified `1.12013` IL:** Calls `DataHandler.FindTournamentById(sponsor.bonusTournamentId)` at `IL_01ed` and `IL_05f1` with no null check before dereferencing the returned `Tournament`.
- **Impact:** Opening Finance → Sponsors crashes with `NullReferenceException` when `bonusTournamentId == 0` or after `PruneTournaments` deletes the referenced tournament.
- **Harmony Recipe (Transpiler or Prefix):** Check `ilspycmd -t DashboardManager` around `ShowFinanceSponsors` and wrap/replace dereferences on `FindTournamentById(...)` when `null` (do NOT patch `DataHandler.FindTournamentById` globally to return dummy objects, since other callers expect `null`!).

### Bug 12 — MEDIUM (AI Transfers): Inverted `!igl` / `!sniper` Price Multipliers
- **Target:** `int Team.CalculateMinOfferForPlayer(Player player)`
- **Verified `1.12013` IL:**
  - `IL_009f..00ac`: `if (!contract.igl) mult *= 1.15f;` (`brtrue.s` skips the bonus *for* IGLs!)
  - `IL_00af..00bc`: `if (!contract.sniper) mult *= 1.10f;` (`brtrue.s` skips the bonus *for* AWPers!)
- **Harmony Recipe (Transpiler):** Flip both `brtrue.s` opcodes at `IL_00a4` and `IL_00b4` to `brfalse.s`.

### Bug 13 — HIGH (AI Transfers): "Vulture" Downgrade Churn & Mid-Tournament User-Team Raid Exemption
- **Targets:**
  - `void Team.ProcessMakingBids(HashSet<int> teamIdsInActiveTournaments)`
  - `float Team.GetRelevanceRatioOfPlayer(Player playerToCheck, int roleInterest)`
  - `bool Player.IsEligibleAsTransferTarget(int idealReputation, int idealSkill)`
  - `void Team.FillPlayerTransferInterests(HashSet<int> teamIdsInActiveTournaments)`
  - `void Team.FillStaffTransferInterests(bool includePlayer)`
- **Verified `1.12013` IL:**
  1. `ProcessMakingBids` bids whenever `ratio + rep/200f - recentSigningsScore > 0.75f` (`IL_043d`), letting full 5-man rosters sign players up to **34% worse** (`ratio = 0.66`).
  2. `IL_0139`: mid-tournament raid protection explicitly **exempts `DataHandler.profile.team`** so AI teams can still poach your starters during active events.
  3. `Team.recentSigningsScore` (`+0.5f` per signing) decays `-0.5f` monthly and doesn't stop immediate repeat signings.
  4. `SetTransferInterestsUrgency` multiplies daily bid chance by **`4.0f`** in Jan/Jul (`IL_0593`).
- **Harmony Recipes (toggleable in UMM settings):**
  - **Calm AI Vultures:**
    - Postfix `GetRelevanceRatioOfPlayer`: if `__instance.activePlayers != null && __instance.activePlayers.Count >= 5`, `__result = Mathf.Max(0f, __result - 0.35f);`
    - Prefix `ProcessMakingBids`: if `__instance.activePlayers != null && __instance.activePlayers.Count >= 5 && __instance.recentSigningsScore > 0f`, `return false;`
  - **Protect User Starters (Allows Benched / Listed):**
    - Prefix `IsEligibleAsTransferTarget` (`__instance` is `Player`) and `GetRelevanceRatioOfPlayer` (`playerToCheck`): if player's team ID == `DataHandler.profile.team` and player is active (`contract == null || (!contract.benched && contract.transferStatus != 1)`), return `false` / `0f`.
  - **Remove Mid-Tournament User Exemption (Transpiler):** Remove `IL_0128..013e` check in `ProcessMakingBids` so your team gets the same active-tournament raid protection as AI teams.
  - **Freeze All AI Transfers:** Prefix `FillPlayerTransferInterests` → `return false;`, Prefix `ProcessMakingBids` → `return false;`, Prefix `FillStaffTransferInterests(bool includePlayer)` → `return includePlayer;` (**CRITICAL:** preserve `includePlayer == true` so `Profile.ApplyForJob` still works!).

---

## 2. Optional CS2 Realism / Balance Toggles (Working as Coded, Not Strict Typos)

- **CTs Never Pick Up Dropped AK-47 (`Weapon::IsBetterThan`):** Only checks `this.tier > comparisonWeapon.tier` (`IL_0017..0023`); AK-47 and M4 are both Tier 4.
- **Unbuyable Weapons (`WeaponFunctions::GetBestWeaponAffordable`):** Only considers the single highest affordable tier (hiding AUG/SG 553/SCAR-20/PP-Bizon).
- **Silent IGL `-10%` Nerf & Penalty-Only `Consistency` (`BaseMatchPlayer::UpdateCurrentSkills`):** Multiplies non-mental skills by `0.90f` for `GeneralTactic.iglId` (`IL_00d0`, `IL_01f0`), and clamps `Consistency` to `[0.5f, 1.0f]` (`IL_024b`, `IL_0286`).
- **OT Starting Cash (`BaseMatchMap::ResetForHalf`):** Uses `$16,000` instead of CS2 MR3 `$10,000` / `$12,500`.
- **Awards / MVP / Top 20 (`Tournament::CalculateAndGetAwardsList`, `CheckForPlayerOfTheYearEvents`):** Flat placement multipliers (`1.20 / 1.10 / 1.00 / 0.90`), hard Top-8 cutoff, `<50` Top-10 match cliff, uncapped `1.05^MVP` stacking.
  - **Fair Score reference:** `BayesRating(k=25% MaxM) + PlaceBonus (+0.055 / +0.030 / +0.010 / -0.015 / -0.055) + OppRank(±0.040) + PlayoffVol(+0.045 * PO/MaxPO)`, MVP locked to Grand Finalists (1st/2nd).
  - **Dave's Rating 2.0 reference:** `0.0073*KAST + 0.3591*KPR - 0.5329*DPR + 0.2372*Impact + 0.0032*ADR + 0.1587` (`-0.06` rough CS2 shift); secondary impact approx `2.13*KPR + 0.42*APR - 0.41`.

---

## 3. Recommended UMM `Settings` Structure

Group toggles into 4 clean sections in your `UnityModManager.ModSettings` class:
1. **Core Bugfixes (Default ON):** Sniper Kills, Composure Floor, Skill Cap `20.0`, Fair Timeouts, 2D LOS Hesitation, Sponsor Null-Guard, Inverted IGL/Sniper Pricing, Flash Assists.
2. **Quick Sim Fixes (Default ON):** Multi-Man Fights (`GetPlayersForFightRound`), Cover Roll Fix (`DoIsPlayerInCover`), Keep Round Momentum (`SimulateNextStep`).
3. **AI Transfer Sanity (Default OFF / User Choice):** Calm AI Vultures, Protect User Starters, Mid-Tournament Protection, Freeze All AI Transfers.
4. **Optional CS2 Realism (Default OFF):** Dropped AK-47 Pickup, Remove IGL `-10%` Nerf, `$10k/$12.5k` OT Cash, Fair MVP/EVP Formula.

---

## 4. Decompilation & Verification Workflow (`ilspycmd` + `tools/read_clr.py`)

Since you have **`ilspycmd`** installed, use it as your primary C# viewer before writing any Harmony patch (and use `tools/read_clr.py` for quick automated Python searches/checks):

```powershell
# 1. Decompile one class straight to readable C#
ilspycmd -t SimulationManager "C:\Program Files (x86)\Steam\steamapps\common\CS Manager\CS Manager_Data\Managed\Assembly-CSharp.dll"

# 2. Dump the ENTIRE game into a browsable/greppable C# project folder
ilspycmd -p -o decompiled_src "C:\Program Files (x86)\Steam\steamapps\common\CS Manager\CS Manager_Data\Managed\Assembly-CSharp.dll"

# 3. Dump exact IL opcodes for a class (ideal before writing Harmony Transpilers)
ilspycmd -il -t Team "C:\Program Files (x86)\Steam\steamapps\common\CS Manager\CS Manager_Data\Managed\Assembly-CSharp.dll"
```

> **Tip:** Add `decompiled_src/` to `.gitignore` so you don't accidentally commit decompiled game source to GitHub.
