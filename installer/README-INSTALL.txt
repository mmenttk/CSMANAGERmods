CS Manager Mods Suite (BepInEx 5 + Harmony 2) — 16 Modular Plugins
=================================================================

Prerequisites
-------------
1. CS Manager (v1.12013, Windows x64)
2. BepInEx 5.4.x (win_x64)
   Download: https://github.com/BepInEx/BepInEx/releases
   Extract BepInEx directly into your CS Manager game folder (next to "CS Manager.exe").

Option A — One-Click Install (Recommended)
------------------------------------------
1. Extract this ENTIRE zip file anywhere (e.g. Desktop or Downloads).
2. Close CS Manager if it is running.
3. Double-click "Install.bat".
4. Confirm your detected CS Manager folder (or drag/paste it).
5. Choose [1] to install all bundled mods (or [2] to pick individual mods).
   Install.bat automatically detects every plugin DLL and copies any bundled
   plugin assets\ folder (for example, ShotgunArsenal icons and firing sounds).

Option B — Manual Install
-------------------------
1. Close CS Manager.
2. Drag the included "BepInEx" folder directly into your CS Manager game folder
   (next to "CS Manager.exe"), merging folders when prompted.

Configuration & Saves
---------------------
- Launch CS Manager once after installing.
- BepInEx automatically creates config files inside:
    <CS Manager>\BepInEx\config\com.csmanager.*.cfg
- If ModSettingsTab is installed, you can toggle mod features and tune numeric
  settings directly in-game under Settings -> Mods.
  (Optional mods SmartEventScheduler, PlayerRetraining, DynamicRivalries, and
  EconomyRebalancer ship with their main feature toggle OFF by default.)
- Existing saves are never mutated or corrupted. All TournamentExpansion sidecar
  files stay outside SavedGames\ (in TournamentExpansionSaves\ and Databases\<DB>\).
- To uninstall, re-run Install.bat and choose the Uninstall option, or delete
  the mod folder(s) inside <CS Manager>\BepInEx\plugins\.

Logs / Troubleshooting
----------------------
Check <CS Manager>\BepInEx\LogOutput.log to confirm each plugin loaded cleanly.
