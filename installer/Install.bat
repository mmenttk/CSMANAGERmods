@echo off
setlocal EnableDelayedExpansion
title CS Manager Mods - One-Click Installer

set "SCRIPT_DIR=%~dp0"
set "PLUGIN_SRC=%SCRIPT_DIR%BepInEx\plugins"

echo ========================================================
echo   CS Manager Mods - One-Click Installer (BepInEx 5)
echo ========================================================
echo.

if not exist "%PLUGIN_SRC%" (
    echo [ERROR] Could not find bundled plugins folder:
    echo   %PLUGIN_SRC%
    echo Make sure you extracted the entire zip before running Install.bat.
    echo.
    pause
    exit /b 1
)

rem --- Detect which mods are bundled in this package ---
set "MOD_COUNT=0"
for /d %%D in ("%PLUGIN_SRC%\*") do (
    if exist "%%~fD\%%~nxD.dll" (
        set /a MOD_COUNT+=1
        set "MOD_!MOD_COUNT!=%%~nxD"
    )
)

if "%MOD_COUNT%"=="0" (
    echo [ERROR] No plugin DLLs were found inside:
    echo   %PLUGIN_SRC%
    echo.
    pause
    exit /b 1
)

echo Bundled mod(s) found (%MOD_COUNT%):
for /L %%I in (1,1,%MOD_COUNT%) do (
    echo   - !MOD_%%I!
)
echo.

rem --- Auto-detect CS Manager install directory ---
set "GAME_DIR="

if exist "C:\Program Files (x86)\Steam\steamapps\common\CS Manager\CS Manager.exe" (
    set "GAME_DIR=C:\Program Files (x86)\Steam\steamapps\common\CS Manager"
)

if not defined GAME_DIR (
    for %%D in (C D E F G H) do (
        if not defined GAME_DIR if exist "%%D:\SteamLibrary\steamapps\common\CS Manager\CS Manager.exe" (
            set "GAME_DIR=%%D:\SteamLibrary\steamapps\common\CS Manager"
        )
        if not defined GAME_DIR if exist "%%D:\Steam\steamapps\common\CS Manager\CS Manager.exe" (
            set "GAME_DIR=%%D:\Steam\steamapps\common\CS Manager"
        )
    )
)

if not defined GAME_DIR (
    for /f "usebackq delims=" %%P in (`powershell -NoProfile -Command "$sp=(Get-ItemProperty -Path 'HKCU:\Software\Valve\Steam' -Name SteamPath -ErrorAction SilentlyContinue).SteamPath; if($sp){ $cands=@($sp); $vdf=Join-Path $sp 'steamapps\libraryfolders.vdf'; if(Test-Path $vdf){ foreach($m in [regex]::Matches((Get-Content $vdf -Raw),'\"path\"\s+\"([^\"]+)\"')){ $cands+=($m.Groups[1].Value -replace '\\\\','\') } }; foreach($c in $cands){ $p=Join-Path $c 'steamapps\common\CS Manager'; if(Test-Path (Join-Path $p 'CS Manager.exe')){ Write-Output $p; break } } }"`) do (
        if not defined GAME_DIR set "GAME_DIR=%%P"
    )
)

:ASK_GAME_DIR
if defined GAME_DIR (
    echo Detected CS Manager folder:
    echo   %GAME_DIR%
    echo.
    set "USER_DIR="
    set /p "USER_DIR=Press ENTER to use this folder, or paste/drag another path: "
    if not "!USER_DIR!"=="" set "GAME_DIR=!USER_DIR!"
) else (
    echo Could not auto-detect CS Manager.
    set /p "GAME_DIR=Paste or drag your CS Manager game folder here: "
)

rem Strip surrounding quotes and trailing backslash
set "GAME_DIR=!GAME_DIR:"=!"
if "!GAME_DIR:~-1!"=="\" set "GAME_DIR=!GAME_DIR:~0,-1!"

if not exist "!GAME_DIR!\CS Manager.exe" (
    echo.
    echo [ERROR] CS Manager.exe was not found in:
    echo   !GAME_DIR!
    echo Please try again.
    echo.
    set "GAME_DIR="
    goto ASK_GAME_DIR
)

echo.
echo Using game folder: !GAME_DIR!

rem --- Check BepInEx 5 ---
if not exist "!GAME_DIR!\BepInEx\core\BepInEx.dll" (
    echo.
    echo [NOTICE] BepInEx 5 was not detected in this game folder!
    echo   Download BepInEx 5.4.x win_x64 from:
    echo     https://github.com/BepInEx/BepInEx/releases
    echo   Extract it into:
    echo     !GAME_DIR!
    echo   The plugin DLLs can still be copied now so everything is ready.
)

echo.
if "%MOD_COUNT%"=="1" goto SINGLE_MENU

echo Choose an action:
echo   [1] Install ALL bundled mods  [Recommended]
echo   [2] Pick mods individually    [Y/N per mod]
echo   [3] Uninstall bundled mods from CS Manager
echo.
set "CHOICE="
set /p "CHOICE=Enter 1, 2, or 3 [default 1]: "
if "!CHOICE!"=="" set "CHOICE=1"
if "!CHOICE!"=="1" goto INSTALL_ALL
if "!CHOICE!"=="2" goto INSTALL_PICK
if "!CHOICE!"=="3" goto UNINSTALL_ALL
echo Invalid choice. Exiting.
pause
exit /b 1

:SINGLE_MENU
echo Choose an action for !MOD_1!:
echo   [1] Install !MOD_1!
echo   [2] Uninstall !MOD_1!
echo.
set "CHOICE="
set /p "CHOICE=Enter 1 or 2 [default 1]: "
if "!CHOICE!"=="" set "CHOICE=1"
if "!CHOICE!"=="1" goto INSTALL_ALL
if "!CHOICE!"=="2" goto UNINSTALL_ALL
echo Invalid choice. Exiting.
pause
exit /b 1

:INSTALL_ALL
echo.
set "DONE_COUNT=0"
set "FAIL_COUNT=0"
for /L %%I in (1,1,%MOD_COUNT%) do (
    call :DO_INSTALL "!MOD_%%I!"
)
goto FINISH_INSTALL

:INSTALL_PICK
echo.
set "DONE_COUNT=0"
set "FAIL_COUNT=0"
for /L %%I in (1,1,%MOD_COUNT%) do (
    set "YN="
    set /p "YN=Install !MOD_%%I!? [Y/n]: "
    if "!YN!"=="" set "YN=Y"
    if /i "!YN!"=="Y" (
        call :DO_INSTALL "!MOD_%%I!"
    ) else (
        echo   [SKIP] !MOD_%%I!
    )
)
goto FINISH_INSTALL

:DO_INSTALL
set "MNAME=%~1"
set "TARGET_DIR=!GAME_DIR!\BepInEx\plugins\%MNAME%"
if not exist "%TARGET_DIR%" mkdir "%TARGET_DIR%" >nul 2>&1
copy /Y "%PLUGIN_SRC%\%MNAME%\%MNAME%.dll" "%TARGET_DIR%\%MNAME%.dll" >nul
if errorlevel 1 (
    echo   [FAIL] Could not copy %MNAME%.dll — make sure CS Manager is closed!
    set /a FAIL_COUNT+=1
    exit /b 1
)
if exist "%PLUGIN_SRC%\%MNAME%\assets" (
    xcopy /E /I /Y /Q "%PLUGIN_SRC%\%MNAME%\assets" "%TARGET_DIR%\assets\" >nul
    if errorlevel 1 (
        echo   [FAIL] Could not copy %MNAME% assets — make sure CS Manager is closed!
        set /a FAIL_COUNT+=1
        exit /b 1
    )
)
echo   [OK] Installed %MNAME%
set /a DONE_COUNT+=1
exit /b 0

:UNINSTALL_ALL
echo.
set "REM_COUNT=0"
for /L %%I in (1,1,%MOD_COUNT%) do (
    set "MNAME=!MOD_%%I!"
    set "TARGET_DIR=!GAME_DIR!\BepInEx\plugins\!MNAME!"
    if exist "!TARGET_DIR!" (
        rmdir /S /Q "!TARGET_DIR!" >nul 2>&1
        if errorlevel 1 (
            echo   [FAIL] Could not remove !MNAME! — make sure CS Manager is closed!
        ) else (
            echo   [OK] Removed !MNAME!
            set /a REM_COUNT+=1
        )
    ) else (
        echo   [SKIP] !MNAME! was not installed
    )
)
echo.
echo Uninstall complete. Removed !REM_COUNT! mod folder(s).
echo Your saves and config files in BepInEx\config\ were left untouched.
echo.
pause
exit /b 0

:FINISH_INSTALL
echo.
if !FAIL_COUNT! GTR 0 (
    echo Finished with !DONE_COUNT! installed and !FAIL_COUNT! failed.
    echo Close CS Manager if it is running and try again.
) else (
    echo Done! Installed !DONE_COUNT! mod(s) into:
    echo   !GAME_DIR!\BepInEx\plugins\
    echo.
    echo Launch CS Manager once to generate config files under:
    echo   !GAME_DIR!\BepInEx\config\
)
echo.
pause
exit /b 0
