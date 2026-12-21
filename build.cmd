@echo off
setlocal
set "ROOT=%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%ROOT%assets\HideTrayIconPlus.ico" powershell.exe -NoProfile -Command "[IO.File]::WriteAllBytes('%ROOT%assets\HideTrayIconPlus.ico', [Convert]::FromBase64String([IO.File]::ReadAllText('%ROOT%assets\HideTrayIconPlus.ico.base64')))"
if errorlevel 1 exit /b 1
if not exist "%ROOT%build" mkdir "%ROOT%build"
"%CSC%" -nologo -target:winexe -platform:x64 -optimize+ -win32icon:"%ROOT%assets\HideTrayIconPlus.ico" -out:"%ROOT%build\HideTrayIconPlus.exe" -r:System.dll -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.Web.Extensions.dll -r:Microsoft.CSharp.dll -r:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll" -r:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll" -r:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationFramework.dll" -r:System.Xaml.dll "%ROOT%src\AssemblyInfo.cs" "%ROOT%src\Models.cs" "%ROOT%src\LatestOnlyRunner.cs" "%ROOT%src\NativeMethods.cs" "%ROOT%src\SettingsStore.cs" "%ROOT%src\TrayManager.cs" "%ROOT%src\WpfStyles.cs" "%ROOT%src\TrayRow.cs" "%ROOT%src\HotkeyWindow.cs" "%ROOT%src\ShellWindow.cs" "%ROOT%src\WpfProgram.cs"
if errorlevel 1 exit /b 1
echo Built: %ROOT%build\HideTrayIconPlus.exe
