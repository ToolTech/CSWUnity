@echo off
setlocal EnableExtensions

rem Builds the CSWUnity programmer's manual with the CSW manual runner
rem (%CSW%\build\make\make_manuals_all.bat), which takes the pinned tools,
rem the Pandoc filter and the theme from %GIZMOSDK%. CSW and GIZMOSDK default
rem to the CSW_Intern and GizmoSDK checkouts beside this repository.
rem Usage: build\make_manuals.bat [list|all|flow...|component <manual>]

for %%I in ("%~dp0..") do set "MANUAL_REPO_ROOT=%%~fI"
if not defined CSW for %%I in ("%MANUAL_REPO_ROOT%\..\CSW_Intern") do set "CSW=%%~fI"
if not defined GIZMOSDK for %%I in ("%MANUAL_REPO_ROOT%\..\GizmoSDK") do set "GIZMOSDK=%%~fI"
if not exist "%CSW%\build\make\make_manuals_all.bat" (
  echo [FAILED] Set CSW to the CSW checkout with build\make\make_manuals_all.bat.
  exit /b 2
)
set "MANUAL_LIST=%MANUAL_REPO_ROOT%\build\build\manual_lists\cswunity.lst"
set "MANUAL_FLOW_FILE=%MANUAL_REPO_ROOT%\build\make\manual_flows\windows.lst"
set "MANUAL_PRODUCT=CSWUnity"
rem The version is the newest release heading of CHANGELOG.md.
for /f "usebackq delims=" %%V in (`powershell -NoProfile -Command "$m = Select-String -LiteralPath '%MANUAL_REPO_ROOT%\CHANGELOG.md' -Pattern '^## (\d[\d.]*)' | Select-Object -First 1; if ($m) { $m.Matches[0].Groups[1].Value }"`) do set "MANUAL_VERSION=%%V"
if not defined MANUAL_VERSION (
  echo [FAILED] No version heading in "%MANUAL_REPO_ROOT%\CHANGELOG.md".
  exit /b 2
)
call "%CSW%\build\make\make_manuals_all.bat" %*
exit /b %ERRORLEVEL%
