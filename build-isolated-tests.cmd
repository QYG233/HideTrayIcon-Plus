@echo off
setlocal
set "ROOT=%~dp0"
set "OUT=%ROOT%test-output\isolated"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%OUT%" mkdir "%OUT%"
"%CSC%" -nologo -target:winexe -platform:x64 -optimize+ -out:"%OUT%\IsolatedTrayApp.exe" -r:System.dll -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll "%ROOT%src\Models.cs" "%ROOT%src\NativeMethods.cs" "%ROOT%src\SettingsStore.cs" "%ROOT%src\TrayManager.cs" "%ROOT%tests\IsolatedTrayApp.cs"
if errorlevel 1 exit /b 1
"%CSC%" -nologo -target:exe -platform:x64 -optimize+ -out:"%OUT%\IsolatedIntegrationTests.exe" -r:System.dll -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.Web.Extensions.dll "%ROOT%src\Models.cs" "%ROOT%src\NativeMethods.cs" "%ROOT%src\SettingsStore.cs" "%ROOT%src\TrayManager.cs" "%ROOT%tests\IsolatedIntegrationTests.cs"
if errorlevel 1 exit /b 1
"%OUT%\IsolatedIntegrationTests.exe" "%OUT%\IsolatedTrayApp.exe" "%OUT%"
if errorlevel 1 exit /b 1
