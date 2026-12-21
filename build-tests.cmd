@echo off
setlocal
set "ROOT=%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%ROOT%build" mkdir "%ROOT%build"
"%CSC%" -nologo -target:exe -platform:x64 -optimize+ -out:"%ROOT%build\CoreUnitTests.exe" -r:System.dll -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll "%ROOT%src\Models.cs" "%ROOT%src\LatestOnlyRunner.cs" "%ROOT%src\NativeMethods.cs" "%ROOT%src\SettingsStore.cs" "%ROOT%src\TrayManager.cs" "%ROOT%tests\CoreUnitTests.cs"
if errorlevel 1 exit /b 1
"%ROOT%build\CoreUnitTests.exe"
