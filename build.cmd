@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo .NET 8 SDK is required. Install it first, then run this script again.
  pause
  exit /b 1
)
if not exist dist mkdir dist
if exist dist\ETS2_Twitch_Bot_Setup.exe del dist\ETS2_Twitch_Bot_Setup.exe
echo Building ETS2 Twitch Bot 1.6.0...
dotnet publish ETS2TwitchBot.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o out_full
if errorlevel 1 goto failed
echo Running self-tests...
start /wait "" "out_full\ETS2TwitchBot.exe" --selftest
set TEST_STATUS=%errorlevel%
if exist "out_full\selftest_log.txt" type "out_full\selftest_log.txt"
if not "%TEST_STATUS%"=="0" goto failed
copy /y "out_full\ETS2TwitchBot.exe" "dist\ETS2_Twitch_Bot_Setup.exe" >nul
copy /y README_RU.txt dist\README_RU.txt >nul
copy /y CHANGELOG_1.6.0.md dist\CHANGELOG_1.6.0.md >nul
if exist "out_full\selftest_log.txt" copy /y "out_full\selftest_log.txt" "dist\selftest_log.txt" >nul
echo Ready: dist\ETS2_Twitch_Bot_Setup.exe
pause
exit /b 0
:failed
echo Build or self-test failed; no installer was created.
pause
exit /b 1
