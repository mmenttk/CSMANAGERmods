# CS Manager Codebase Knowledge Drop (for Unity Mod Manager / Harmony Modding)

> **Build Verified Against:** `CS Manager 1.12013` (`Assembly-CSharp.dll`, `2,296,320` bytes, modified `2026-12-14`)  
> **Primary Goal:** Quick-start reference for building a **Unity Mod Manager (UMM) / Harmony 2** mod — especially for lifting **tournament limitations** (hardcoded templates, format/participant constraints, scheduling/overlap locks, DB editor caps, pruning crashes) and optionally porting unofficial bugfixes from Cheat Engine into clean C# patches.

---

## 1. Runtime, Build & UMM Target Specs

| Property | Value |
|---|---|
| **Unity Version** | **`6000.0.71f1`** (Unity 6) |
| **Architecture / OS** | Windows x64 (`UnityPlayer.dll`) |
| **Scripting Backend** | **MonoBleedingEdge** (NOT IL2CPP — direct C# / Harmony 2 patching works natively!) |
| **CLR Metadata** | `v4.0.30319` (.NET Standard 2.1 / .NET Framework 4.x compatible) |
| **Managed Assemblies Dir** | `C:\Program Files (x86)\Steam\steamapps\common\CS Manager\CS Manager_Data\Managed\` (158 DLLs) |
| **Persistent Data Dir** | `C:\Users\Duy\AppData\LocalLow\Crumana\CS Manager\` |
| **Save Files** | `<PersistentData>\SavedGames\*.json` |
| **Custom Databases** | `<PersistentData>\Databases\<name>\` (`tournaments.json`, `tournamentStages.json`, teams/players/staff JSONs) |
| **Custom Weapon Packs** | `<PersistentData>\Weapons\<name>\` (`weapons.json` + `workshop_manifest.json` with `category: 2` + `CustomIcons` / `CustomSounds` / `CustomWeaponSkins`) |

### Key Referenced Assemblies (`Managed\`)
- `Assembly-CSharp.dll` (all game logic)
- `Newtonsoft.Json.dll` (available in runtime, though `FileHandler` uses `UnityEngine.JsonUtility`!)
- `UnityEngine.CoreModule.dll`
- `UnityEngine.UI.dll`
- `UnityEngine.UIElementsModule.dll` (**UI Toolkit / UXML / USS** — Dashboard & Database Editor heavily use `VisualElement` + `UQueryExtensions.Q<T>()`)
- `Unity.TextMeshPro.dll`

### Companion Work (Already Built in `C:\Users\Duy\Documents\csmanagereditor\`)
- **Cheat Engine Table:** `cs_manager_2d_cheats.CT` (working runtime hooks for 1.12013: bugfixes + anti-vulture/freeze AI transfers + 2D cheats)
- **Save & Database Editor:** Python/web suite (`save_engine.py`, `studio_engine.py`, `csm/databaseeditor/cs2_weapons_converter.py`, `cs2_weapons_calibrated.json`)
- **Historical Bug Reports:** `CS_MANAGER_1.12001_BUG_REPORT.md`, `CS_MANAGER_1.12001_2D_ENGINE_BUGS.md`, `CS_MANAGER_1.12001_QUICKSIM_BUGS.md`

---

## 2. Global State & Core Architecture

### `DataHandler` (Global Static Hub)
Key static fields on `DataHandler`:
- `profile` (`Profile`): `.team` (`int` user team ID), `.staffId` (`int`)
- `datetime` (`Datetime`): current in-game date
- `teams` (`Teams`, `.teams` list)
- `players` (`Players`, `.players` list)
- `staffers` (`Staffers`, `.staffers` list)
- `tournaments` (`Tournaments`, `.tournaments` list)
- `tournamentStages` (`TournamentStages`, `.tournamentStages` list)
- `tournamentLookup` / `tournamentStageLookup` / `tournamentCareerStatLookup`
- `matchEvents`
- `useWorkshopDatabase` (`bool`)
- `gameVersion`

### Key Manager & Utility Classes
- `DashboardManager`: daily loop (`UpdatePersonInterests`, `UpdateTournaments`, `UpdateTournamentInvites`, `CheckForFinishedTournaments`, `PruneTournaments`), UI rendering (`ShowTournamentHome`, `ShowTournamentPage`, `FillTournamentMatches`, `FillTournamentStandings`, `ShowFinanceSponsors`).
- `DatabaseEditorManager`: in-game DB Editor UI (`ShowTournamentsList`, `ShowTournament`, `FillTournamentSubMenu`, `UpdateTournamentsListViewSource`).
- `FileHandler`: JSON load/save (`LoadTournamentsFromDatabase`, `LoadTournamentStagesFromDatabase`, `LoadTournamentsFromResources`, `LoadTournamentStagesFromResources`, `SaveTournamentsToDatabase`, `SaveTournamentStagesToDatabase`).
- `MatchEngineManager` & `MatchEnginePlayer`: live 2D match simulation engine.
- `SimulationManager`: Quick Sim match engine.
- `BaseMatchPlayer`, `BaseMatchTeam`, `BaseMatchMap`, `MatchUtil`, `MatchPurchaseFunctions`: shared match state & economy.
- `TransferFunctions`: transfer completion (`SignPlayer`, `SignStaff`, `BenchPlayer`, `RunStaffTransferCompetition`, `SetCooldownAfterBuyoutWithdrawal`). Note: `RunPlayerTransferCompetition` lives on **`UIFunctions`** (`[3413]`), not `TransferFunctions`!
- `Weapon` & `WeaponFunctions`, `RegenFunctions`, `ContractFunctions`, `EmailFunctions`, `MiscFunctions`, `AchievementsManager`.

### Class Hierarchy & `List<T>` x64 Layout
- `MatchEnginePlayer` → `BaseMatchPlayer` → `Player` → `Person` → `Object`
- `PlayerContract` → `BaseContract` → `Object`
- `System.Collections.Generic.List<T>` (x64 Mono `mscorlib.dll`): `_items` `+0x10`, `_size` `+0x18`, `_version` `+0x1C`, `_syncRoot` `+0x20`.

---

## 3. Tournament System & Hardcoded Limitations (Primary UMM Target Map)

### 3.1 Loading & Storage (`FileHandler`)
- `FileHandler::LoadTournamentsFromDatabase(string dbName)`:
  - If `DataHandler.useWorkshopDatabase` is true: reads `Path.Combine(dbName, "tournaments.json")`.
  - Else: reads `Path.Combine(Application.persistentDataPath, "Databases", dbName, "tournaments.json")`.
  - If missing, falls back to `LoadTournamentsFromResources()` (`Resources.Load<TextAsset>("Data/tournaments")`).
  - Deserializes via **`UnityEngine.JsonUtility.FromJson<T>()`** (same pattern for `tournamentStages.json` → `Resources.Load<TextAsset>("Data/tournamentStages")`).
  - **Pitfall:** `JsonUtility` ignores non-`[Serializable]` types and polymorphic dictionaries — if your mod adds richer schema fields, parse with `Newtonsoft.Json` in a Harmony Prefix/Postfix.

### 3.2 Data Model (`Tournament` & `TournamentStage`)

**`Tournament` fields:**
- `teams`, `id`, `template`, `name`, `logo`, `reputation`, `tournamentStageNames`, `outdated`, `startDayRange`, `startMonthRange`, `dynamicLocation`, `playersAwarded`, `bestOfFiveGrandFinals`, `stickerMoneyGranted`, `stickerMoneyHigh`, `stickerMoneyLow`, `mvpId`, `evpIds`, `cachedStages` (private cache)
- Constants: `TIER_5_THRESHOLD`, `TIER_4_THRESHOLD`, `TIER_3_THRESHOLD`

**`TournamentStage` fields:**
- `stickerMoneyPercentages`, `id`, `parentId`, `parentTemplate`, `stage`, `name`, `numberOfParticipants`, `groups`, `formatType`, `mapsPerMatch`, `matchSessionSlot`, `matchesGenerated`, `matchesPopulated`, `daysOfWeekPlayed`, `startDatetime`, `endDatetime`, `participants`, `venue`, `location`, `cityIndex`, `regionEligibility`, `openSignup`, `outdated`, `invitationDate`, `requiredWins`, `maxLosses`, `prizes`, `participationFee`, `<parentTournament>k__BackingField`, `allMatches` (private cache)
- Constants: `SESSION_TIME_1`, `SESSION_TIME_2`

**Enums (check exact integer values via IL if switching on them):**
- `Format`: `singleBracket`, `league`, `swiss`, `doubleBracket` (in `TournamentStage::CountRounds`: `0` = single-elim power-of-2 loop, `1` = league, `2` = swiss `requiredWins + maxLosses`, else/double-elim = `log2(n/groups) + 3`)
- `Venue`: `online`, `studio`, `arena` (`venue > 0` is treated as LAN!)
- `TournamentStatus`: `none`, `signedUp`, `notSignedUp`, `openForSignUp`, `ineligible`, `likelyToBeInvited`

### 3.3 Exact Tournament Limitations & Hook Points to Crack

1. **Hardcoded `Tournament.template` / `TournamentStage.parentTemplate` checks**
   These methods directly branch on `Tournament.template` or `TournamentStage.parentTemplate` (important if adding brand-new tournament templates or custom Majors/leagues):
   - **Creation & Cloning:** `DataHandler::CreateNewGame`, `DashboardManager::CheckForFinishedTournaments`, `Tournament::CloneTemplate`, `TournamentStage::CloneTemplate`
   - **Invites, Signups & Progression:** `Tournament::CheckIfCanSignUp`, `Tournament::IsPromotionFrom`, `Tournament::IsRelegationFrom`, `TournamentStage::IsRegionalLeague`, `TournamentStage::PopulateMatches`, `TournamentStage::CompleteMatch`, `TournamentStage::AddTeamAsParticipant`, `TournamentPrize::GetNextStageOfProgress`, `DashboardManager::UpdateTournamentInvites`, `DashboardManager::InviteTeamsToTournament`, `DashboardManager::CheckForMatchLinksToHandle`, `DashboardManager::AddParticipantsWithPrizeLinkToNext`
   - **Awards, Stats, Goals & Emails:** `Tournament::CalculateAndGetAwardsList`, `Tournament::GiveAwards`, `Team::CalculateSeasonalGoals`, `Team::GivePlayersAndStaffCareerStatWin`, `DashboardManager::SetPlayerMoodsFromTournaments`, `DashboardManager::GetTournamentPerformanceInfo`, `DashboardManager::GetTournamentFinancialInfo`, `DashboardManager::GetTournamentLeagueInfo`, `DashboardManager::SendTournamentConclusionEmails`, `AchievementsManager::CheckIfTournamentAchievementIsCompleted`, `MatchUtil::UpdatePlayerAndStaffCareerStats`, `EmailFunctions::PopulateAndSendMail`, `MiscFunctions::CheckAndSendForStickerMoneyStatusEmail`, `MiscFunctions::SendTournamentProgressEmail`, `MiscFunctions::GetLeagueGoalDifference`
   - **UI & DB Editor:** `DashboardManager::PopulateTournamentElement`, `DashboardManager::ShowTournamentPage`, `DashboardManager::ShowEmail`, `DashboardManager::DynamicTournamentSearch`, `DatabaseEditorManager::ShowTournament` (**863 IL lines**, binds UIElements directly by `template`), `DashboardManager::UpdateSponsorOffers`, `DashboardManager::CheckForTravels`

2. **Format & Participant Count Limits (`TournamentStage`)**
   - `CountRounds` (and bracket generation):
     - Single-elim (`formatType == 0`) & double-elim (`formatType == 3`) loop `n /= 2` until `n == 1` (`bne.un`). **Infinite loop / freeze if `numberOfParticipants / groups` is not a power of 2!**
     - Swiss (`formatType == 2`): `CountRounds = requiredWins + maxLosses`; driven by `PopulateNextSwissRound`.
   - Related methods to inspect/patch together: `GenerateMatches`, `GenerateDoubleBracketMatches`, `SeedParticipants`, `AssignParticipantsToGroups`, `PopulateMatches`, `PopulateNextSwissRound`, `GetMinimumGuaranteedPositionOfTeam`, `GetPositionOfTeam`, `GetRoundOfPosition`, `GetNameOfRound`.
   - UI rendering also branches on `formatType` in `DashboardManager::FillTournamentMatches`, `FillTournamentStandings`, `ShowMatchDay`, plus `Match::CalculateBaseNumberOfViewers` and `Profile::UpdateNotifications`.

3. **Scheduling, Overlap & Hard-Stop Constraints**
   - `Tournament::GenerateAndSetDates`
   - `Tournament::HasOverlappingDates`, `Tournament::HasOverlappingLanDates`, `Tournament::GetAllPotentialOverlappingTournaments`
   - `Tournament::CheckIfCanSignUp`
   - `Team::HasOverlappingHardStopTournament` (filters `venue > 0` LAN stages, checks `IsRegionEligible` and date overlap to block conflicting invites/signups).

4. **Seasonal Cloning & Pruning**
   - `DashboardManager::CheckForFinishedTournaments` clones next season's events via `Tournament::CloneTemplate`.
   - `DashboardManager::PruneTournaments` (`1.11+`) clears `DataHandler.matchEvents` and prunes old tournament data.
   - **Known crash bug:** `DashboardManager::ShowFinanceSponsors` calls `DataHandler.FindTournamentById(sponsor.bonusTournamentId)` without a null guard — if `bonusTournamentId == 0` or the referenced tournament was pruned, opening Finance → Sponsors throws `NullReferenceException`.

5. **Awards & Reputation Tiers (`Tournament::GetNumberOfAwards` / `CalculateAndGetAwardsList`)**
   - MVP: requires `reputation >= 13` (returns `1`, else `0`).
   - EVP slots by `reputation`: `20 → 7`, `19 → 6`, `17–18 → 5`, `14–16 → 4`, `11–13 → 3`, `9–10 → 2`, `8 → 1`, `<8 → 0`.
   - Vanilla MVP/EVP formula: `rating * mult` (`1.20x` 1st, `1.10x` 2nd, `1.00x` Final Stage 3rd–8th, `0.90x` Non-Final Top 8; 9th+ ineligible).
   - Reference "Fair Score" used in Save Editor: `BayesRating(k=25% MaxM) + PlaceBonus (+0.055 / +0.030 / +0.010 / -0.015 / -0.055) + OppRank(±0.040) + PlayoffVol(+0.045 * PO/MaxPO)`, with MVP locked to Grand Finalists (1st/2nd).
   - Dave's Rating 2.0 reference: `0.0073*KAST + 0.3591*KPR - 0.5329*DPR + 0.2372*Impact + 0.0032*ADR + 0.1587` (`-0.06` rough CS2 shift); secondary impact approx `2.13*KPR + 0.42*APR - 0.41`.

6. **In-Game Database Editor (`DatabaseEditorManager`)**
   - `ShowTournamentsList` → `UpdateTournamentsListViewSource`
   - `ShowTournament` (863 IL lines) — loads `DataHandler.FindTournamentByTemplate(template)`, toggles UIElements instances (`DataEditorTournamentBasicsInstance`, `DataEditorTournamentLogoInstance`, etc.).
   - `DataHandler::SaveDatabase` branches on `TournamentStage.formatType`.

---

## 4. Match Simulation Engines & Weapons

- **`Weapon.accuracy`:** Read in `CheckIfBulletHits`, `GetShootingScore`, `GetZoneScoreTowardsStepToHold`, `RunTick`.
- **Why AWP/snipers underperform:** In `BaseMatchPlayer::CheckIfBulletHits` (historically double HS nerf on `weapon.type == 3`), plus `WeaponFunctions::GetBestWeaponAffordable` only buys from the single highest affordable `tier`, and `Weapon::IsBetterThan` compares `tier > other.tier` (so CTs never pick up dropped AK-47 over M4, both Tier 4).
- **Silent penalties in `BaseMatchPlayer::UpdateCurrentSkills`:**
  - IGL (`iglId`) has all non-mental skills multiplied by **`0.90x`**.
  - `Consistency` is clamped to **`[0.5f, 1.0f]`** (penalty-only; can never boost above `1.0x`).
- **Two match engines:**
  - **Quick Sim (`SimulationManager`):** Clears `moodChangesFromRounds` every round (`SimulateNextStep`). Hardcodes `maxCount = 1` in `GetPlayersForFightRound` (1v1 gauntlet, zero multi-man fights/trades).
  - **2D Engine (`MatchEngineManager` / `MatchEnginePlayer`):** Preserves round-to-round tilt; AI timeouts (`HandleAITimeoutChanges`) call `HandleAIPeptalk` and can hijack user timeouts if unpatched.

---

## 5. AI Transfer System ("Vulture" Mechanics in `1.12013`)

Daily loop: **`DashboardManager::UpdatePersonInterests`** (for every `team.id != DataHandler.profile.team`):
1. `Team::FillPlayerTransferInterests(HashSet<int> teamIdsInActiveTournaments)`
2. `Team::FillStaffTransferInterests(bool includePlayer)` (`false` here; `true` ONLY in `Profile::ApplyForJob` — preserve `includePlayer == true` if patching!)
3. `Team::SetTransferInterestsUrgency()`
   - `< 5` active players → `urgency = 0` (100% immediate bid)
   - Month `1` (Jan) or `7` (Jul) → `urgency = 1` (**`4.0x`** bid chance multiplier)
   - Otherwise → `urgency = 2`
4. `Team::ProcessMakingBids(HashSet<int> teamIdsInActiveTournaments)`

### Why AI Teams Hunt Like Vultures
- `ProcessMakingBids` computes: `score = GetRelevanceRatioOfPlayer(p, role) + p.reputation / 200f - team.recentSigningsScore` and bids whenever **`score > 0.75f`**. Full 5-man rosters can bid on players up to **34% worse** (`ratio = 0.66`) than their weakest starter!
- `Team.recentSigningsScore` (`+0.5f` per signing in `TransferFunctions::SignPlayer`) decays `-0.5f` every month in `DashboardManager::UpdateTeamRankingsHistoryAndMapStatsAndRecentSigningsScore` — doesn't reliably stop rapid repeat signings.
- Mid-tournament raid protection in `ProcessMakingBids` explicitly **exempts `DataHandler.profile.team`**, letting AI raid your starters mid-tournament.
- `Team::CalculateMinOfferForPlayer`: inverted `igl` (`!igl → *1.15f`) and `sniper` (`!sniper → *1.10f`) checks.
- `Player::DisinterestedDueToRecentlySigningNewContract`: only **3 months** (non-fixed) / **5 months** (fixed).

---

## 6. Verified Bug Status Matrix (`1.12013`) — Prime Harmony Patch Targets

### Confirmed Still Unfixed in `1.12013`
| Method | Issue Verified in `1.12013` IL |
|---|---|
| `SimulationManager::GetPlayersForFightRound` | `maxCount = 1` hardcoded (`ldc.i4.1`); `fightRound` arg unused → 1v1 gauntlet, zero trade-fragging |
| `MatchUtil::CreateRoundPlayerStat` | Still calls `GetBestWeaponCarried()` on target (after `RemoveAllEquipment`) → 0 sniper kills recorded |
| `PlayerSkills::ChangeSkill` | Still clamps at **`20.5f`** (18 hits in IL) instead of `20.0f` |
| `MatchEngineManager::HandleAITimeoutChanges` | Still invokes `HandleAIPeptalk` even on user-called timeouts |
| `BaseMatchPlayer::GetTotalMood` | `PlayerSkills.composure` has **0 reads** |
| `Weapon::CalculateDamage` | Body-shot `kevlar` branch (`armorMultiplier` read x2) — verify via IL whether it still overwrites `dmg = this.damage * armorMultiplier` |
| `Team::CalculateMinOfferForPlayer` | Inverted `!PlayerContract.igl` (`*1.15`) and `!PlayerContract.sniper` (`*1.10`) pricing checks |
| `Team::ProcessMakingBids` | Explicitly exempts `DataHandler.profile.team` from mid-tournament raid protection + `0.75f` downgrade churn |
| `DashboardManager::ShowFinanceSponsors` | Missing null guard on `FindTournamentById` (crashes after `PruneTournaments` or `bonusTournamentId == 0`) |
| `MapPlayerStat::GetFlashAssists` | Never written anywhere (always `0`) |
| `MatchEngineUtil::GetShootingScore` | Shooting hesitation when `recoilFactorShooting < 0.25f` |

> **Re-check before writing Harmony transpilers:** Several `1.12001` bugs (e.g., full-buy fix and "various calculation errors") were patched in `1.12002`–`1.12013`, so always dump the target method's exact IL with `tools/read_clr.py` first.

---

## 7. Quick-Start IL Inspection Tooling (`tools/read_clr.py`)

`tools\read_clr.py` is a zero-dependency pure-Python ECMA-335 metadata & IL disassembler. On Windows PowerShell 5.1, use single-quoted heredocs (`@' ... '@ | python -`) so quotes and `$` aren't mangled.

### Dump a Method's IL
```powershell
@'
import sys
sys.path.insert(0, r"C:\Users\Duy\Documents\csmanagersubmod\tools")
from read_clr import DotNetReader

r = DotNetReader(r"C:\Program Files (x86)\Steam\steamapps\common\CS Manager\CS Manager_Data\Managed\Assembly-CSharp.dll")
r.build_index()
mt = r.tables[0x06]

for td in r.typedefs:
    if td['name'] == 'TournamentStage':
        for mid in range(*td['m_range']):
            if r.get_str(mt[mid - 1][3]) == 'CountRounds':
                print(r.dump_method_il(mid))
'@ | python -
```

### Find Every Caller / Reference of a Method or Field
```powershell
@'
import sys
sys.path.insert(0, r"C:\Users\Duy\Documents\csmanagersubmod\tools")
from read_clr import DotNetReader

r = DotNetReader(r"C:\Program Files (x86)\Steam\steamapps\common\CS Manager\CS Manager_Data\Managed\Assembly-CSharp.dll")
r.build_index()
mt = r.tables[0x06]
needle = "Tournament.template"

for td in r.typedefs:
    for mid in range(*td['m_range']):
        il = r.dump_method_il(mid)
        if needle in il:
            print(f"[{mid}] {td['name']}::{r.get_str(mt[mid - 1][3])}")
'@ | python -
```

### Useful `DotNetReader` Attributes
- `r.typedefs` → list of dicts: `idx`, `full`, `name`, `ns`, `f_range`, `m_range`
- `r.tables[0x02]` (TypeDef), `r.tables[0x04]` (Field), `r.tables[0x06]` (MethodDef; row `[2]=Flags`, `[3]=Name`, `[5]=ParamList`), `r.tables[0x08]` (Param; row `[1]=Sequence`, `[2]=Name`)
- `r.get_str(idx)` / `r.get_us(idx)` / `r.resolve_token(tok)` / `r.dump_method_il(mid)`

---

## 8. Suggested Starter Architecture for Your UMM Mod

1. Target **`.NET Framework 4.7.2` / `.NET Standard 2.1`** referencing:
   - `UnityModManager.dll` + `0Harmony.dll`
   - `Assembly-CSharp.dll`, `UnityEngine.CoreModule.dll`, `UnityEngine.UIElementsModule.dll`, `Newtonsoft.Json.dll`
2. Entry point: `public static bool Load(UnityModManager.ModEntry modEntry)` → `new Harmony(modEntry.Info.Id).PatchAll(Assembly.GetExecutingAssembly())`.
3. For **tournament freedom**, start by inspecting & patching:
   - `TournamentStage::CountRounds`, `GenerateMatches`, `GenerateDoubleBracketMatches`, `PopulateMatches`, `SeedParticipants` (lift power-of-2 / format / group limits)
   - `FileHandler::LoadTournamentsFromDatabase` & `LoadTournamentStagesFromDatabase` (custom JSON fields / multi-pack merging / hot-reload)
   - `Team::HasOverlappingHardStopTournament` & `Tournament::CheckIfCanSignUp` (optional overlap / region / invite bypass)
   - `DashboardManager::PruneTournaments` & `ShowFinanceSponsors` (null-safety + optional pruning toggle)
   - `DatabaseEditorManager::ShowTournament` (unlock custom template creation/editing in UI Toolkit)
