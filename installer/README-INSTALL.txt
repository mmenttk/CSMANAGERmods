CS Manager Mods Suite (BepInEx 5 + Harmony 2)
===============================================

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
- Existing saves are never mutated or corrupted. All TournamentExpansion sidecar
  files stay outside SavedGames\ (in TournamentExpansionSaves\ and Databases\<DB>\).
- To uninstall, re-run Install.bat and choose the Uninstall option, or delete
  the mod folder(s) inside <CS Manager>\BepInEx\plugins\.

Logs / Troubleshooting
----------------------
Check <CS Manager>\BepInEx\LogOutput.log to confirm each plugin loaded cleanly.
