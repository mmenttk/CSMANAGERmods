# CS Manager Mods Suite (BepInEx 5 + Harmony 2)

A modular suite of **5 independent, drop-in BepInEx 5 plugins** for **CS Manager (`1.12013`, Unity `6000.0.71f1`, Mono x64)** sharing a single root solution ([CSManagerMods.sln](CSManagerMods.sln)) and zero cross-plugin dependencies.

---

## Included Plugins

| Plugin | GUID / Config File | Purpose |
|---|---|---|
| **[TournamentExpansion](TournamentExpansion/)** | `com.csmanager.tournamentexpansion.cfg` | Seeded single-elim & odd-league byes, Full Double Elim & GSL groups (4-team, 8-team Top-2, 8-team IEM Top-3), cross-tournament qualifiers, crash-free Major modding, dynamic edition naming, fixed Spring/Fall locations, Intel Grand Slam (IGS), in-game DB Editor `Expansion` tab & validation harness, and sponsor null-guard. |
| **[BetterRatingsAndAwards](BetterRatingsAndAwards/)** | `com.csmanager.betterratings.cfg` | Recalibrated HLTV Rating 2.1-style maths (normalized `27`-dmg assists, non-double-counted Impact, `All maps` 13-field aggregation), prestige-tiered MVP/EVP selection with playoff weighting, and balanced HLTV-style Top 20 Players of the Year. Standalone (reads optional `awardRules` / `majorOverrides.template` from `tournament_extensions.json` if present). |
| **[BetterTransfers](BetterTransfers/)** | `com.csmanager.bettertransfers.cfg` | Fixes vanilla `Team.GetCommonPlayerScore` (`absoluteNumber: true` bug that rewarded below-ideal skill & triggered `+12` bargain exploits), fixes `Team.FillPlayerTransferInterests` sniper/role-score typos, adds `CalmAiVultures` downgrade-signing guard, mid-tournament user-team raid protection, plus optional `ProtectUserStarters` / `FreezeAllAiTransfers`. |
| **[MatchEngineFixesAndBalance](MatchEngineFixesAndBalance/)** | `com.csmanager.matchenginefixes.cfg` | Confirmed `1.12013` core & Quick Sim bugfixes (Bugs 1–10: multi-man fights, cover roll, round momentum, utility in fights, sniper kills, flash assists, composure floor, skill cap `20`, timeout hijack, 2D LOS hesitation) + **Realistic Match Variance / Anti-Snowball** (dampens mood/cohesion/mapComfort/burnout cliffs, centers `consistency` around `1.0`, optional removal of silent `-10%` IGL nerf, compresses `CheckIfBulletHits` skill multiplier). |
| **[MR15Mode](MR15Mode/)** | `com.csmanager.mr15mode.cfg` | Brings back classic CS:GO **MR15** (15-round halves, first to 16, MR3 OT at 15–15 with configurable `$10,000` OT cash and optional `$1400` pre-2019 loss bonus) across Quick Sim, 2D Match Engine, economy resets, timelines, and live odds. Toggle **MR15** and **OT start cash (`$10,000` / `$16,000`)** directly in-game under **Settings → Match Engine**. Stats stay clean automatically (per-round calculations divide by `baseMatchRounds.Count`), with mid-save fallback for pre-existing finished MR12 maps. |

---

## Installation (For Players)

1. Install **BepInEx 5.4.x (`win_x64`)** from [BepInEx Releases](https://github.com/BepInEx/BepInEx/releases) into your `CS Manager` game folder (next to `CS Manager.exe`).
2. Download `CSManagerMods-v0.1.0-All.zip` (or any individual mod zip) from the **Releases** page.
3. Extract the zip and **double-click `Install.bat`** — it auto-detects your Steam `CS Manager` folder and lets you install all mods, pick individual mods, or uninstall cleanly. *(Manual option: drag the `BepInEx` folder straight into your `CS Manager` folder.)*

---

## Build, Release Packaging & Unit Tests

```powershell
# Build & auto-deploy all 5 DLLs to BepInEx/plugins/<PluginName>/
dotnet build CSManagerMods.sln -c Release

# Package ready-to-upload release folder (All-in-One + 5 individual zips with Install.bat)
powershell -ExecutionPolicy Bypass -File .\package-release.ps1 -Version 0.1.0

# Run pure-logic unit tests across all 5 plugins (no Unity runtime needed)
dotnet run --project TournamentExpansion.Tests\TournamentExpansion.Tests.csproj -c Release --no-restore
```

Each plugin deploys automatically to `C:\Program Files (x86)\Steam\steamapps\common\CS Manager\BepInEx\plugins\<AssemblyName>\` via [CSManagerPlugin.props](CSManagerPlugin.props).

---

## Sidecar Files (`TournamentExpansion`, 100% Vanilla-Safe)

| File | Location | Purpose |
|---|---|---|
| `tournament_extensions.json` | `<PersistentData>\Databases\<dbName>\tournament_extensions.json` (or Workshop DB root) | Per-DB config for `stages`, `qualifierLinks`, `namingRules`, `locationRules`, `igsConfig`, `awardRules`, `majorOverrides`, and `settings`. |
| `<SaveName>.tmod.json` | `<PersistentData>\TournamentExpansionSaves\<SaveName>.tmod.json` | Per-save multi-edge `matchRoutes`, runtime `stageConfigs`, qualifier ledgers, formatted names, and IGS state. Kept **outside** `SavedGames/`. |

See [tournament_extensions.example.json](tournament_extensions.example.json) for a copy-paste template.

### Stage Modes (`mode`)
- `"default"` — vanilla behavior (odd leagues & non-power-of-2 single brackets still auto-use byes safely)
- `"leagueWithByes"` — force Circle Method scheduler
- `"singleElimWithByes"` — force seeded single-elim bye DAG
- `"fullDoubleElim"` — full UB + LB + optional Grand Final (`playGrandFinal: true`)
- `"gslDoubleElim"` — double-elim group stage without Grand Final (`advanceCountPerGroup: 2` or `3`)

---

## Default Key Toggles

- **`MR15Mode`**:
  - `Format.RoundsPerHalf = 15` (first to 16)
  - `Format.OvertimeRoundsPerHalf = 3` (MR3 OT)
  - `Economy.OvertimeStartMoney = 10000`
  - `Economy.ClassicLossBonusStart = false` (`$1900` default; `true` = `$1400`)
- **`MatchEngineFixesAndBalance` (`RealisticMatchVariance`)**:
  - `EnableAntiSnowballVariance = true`
  - `RemoveIglSkillNerf = true`
  - `CompressBulletHitVariance = true`
- **`BetterTransfers` (`TransferBugfixes` / `AiTransferSanity`)**:
  - `FixTransferEvaluationBugs = true`
  - `ProtectUserMidTournament = true`
  - `CalmAiVultures = true`
  - `ProtectUserStarters = false`
  - `FreezeAllAiTransfers = false`
- **`BetterRatingsAndAwards`**:
  - `Ratings.EnableRating21Maths = true`
  - `Awards.EnableWeightedMvpAndTop20 = true`
- **`TournamentExpansion`**:
  - `Stability.EnableSponsorNullGuard = true`
  - `Qualifiers.RelaxQualifierOverlapHardStop = true`
  - `DatabaseEditor.EnableDatabaseEditorUnlocks = true`
  - `CompetitiveSystems.EnableIgsSystem = true`
