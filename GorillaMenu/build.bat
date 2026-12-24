@echo off
rem Change this line if Gorilla Tag is installed somewhere else.
set "GAME=C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag"
cd /d "%~dp0"
dotnet build GorillaMenu.csproj -c Release "-p:GameDir=%GAME%"
if errorlevel 1 goto fail
if not exist "%GAME%\BepInEx\plugins\GorillaMenu" mkdir "%GAME%\BepInEx\plugins\GorillaMenu"
copy /y "bin\Release\netstandard2.1\GorillaMenu.dll" "%GAME%\BepInEx\plugins\GorillaMenu\"
if errorlevel 1 goto fail
echo.
echo Installed. Start Gorilla Tag through SteamVR.
pause
exit /b 0
:fail
echo.
echo Build failed. Copy the error text above and send it back for a fix.
pause
exit /b 1
