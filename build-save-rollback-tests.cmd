@echo off
setlocal
set "ROOT=%~dp0"
set "OUT=%ROOT%test-output\save-rollback"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%OUT%" mkdir "%OUT%"
"%CSC%" -nologo -target:winexe -platform:x64 -optimize+ -out:"%OUT%\IsolatedTrayApp.exe" -r:System.dll -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll "%ROOT%src\Models.cs" "%ROOT%src\NativeMethods.cs" "%ROOT%src\SettingsStore.cs" "%ROOT%src\TrayManager.cs" "%ROOT%tests\IsolatedTrayApp.cs"
if errorlevel 1 exit /b 1
"%CSC%" -nologo -target:winexe -platform:x64 -optimize+ -out:"%OUT%\UiSaveRollbackTests.exe" -r:System.dll -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.Web.Extensions.dll -r:Microsoft.CSharp.dll -r:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll" -r:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll" -r:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationFramework.dll" -r:System.Xaml.dll "%ROOT%src\AssemblyInfo.cs" "%ROOT%src\Models.cs" "%ROOT%src\LatestOnlyRunner.cs" "%ROOT%src\NativeMethods.cs" "%ROOT%src\SettingsStore.cs" "%ROOT%src\TrayManager.cs" "%ROOT%src\WpfStyles.cs" "%ROOT%src\TrayRow.cs" "%ROOT%src\HotkeyWindow.cs" "%ROOT%src\ShellWindow.cs" "%ROOT%tests\UiSaveRollbackTests.cs"
if errorlevel 1 exit /b 1
"%OUT%\UiSaveRollbackTests.exe" "%OUT%\IsolatedTrayApp.exe" "%OUT%"
if errorlevel 1 exit /b 1
