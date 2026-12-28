@echo off
rem Builds "dist\H Desktop Clock.exe" with the C# compiler from Visual Studio Build Tools.
rem Nothing is downloaded: .NET Framework 4.8 is part of Windows 10 (1903 and later) and Windows 11.
setlocal
cd /d "%~dp0"
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
set "CSC="
if exist "%VSWHERE%" for /f "usebackq delims=" %%i in (`"%VSWHERE%" -latest -products * -find MSBuild\**\Roslyn\csc.exe`) do set "CSC=%%i"
if not defined CSC echo Visual Studio Build Tools with the C# compiler were not found. & exit /b 1
if not exist dist mkdir dist
if not exist build mkdir build
set REFS=/r:"%FW%\System.dll" /r:"%FW%\System.Core.dll" /r:"%FW%\System.Xml.dll" /r:"%FW%\System.Runtime.Serialization.dll" /r:"%FW%\System.Xaml.dll" /r:"%FW%\WPF\WindowsBase.dll" /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\PresentationFramework.dll" /r:"%FW%\WPF\UIAutomationTypes.dll"
set OPTS=/nologo /noconfig /nostdlib /r:"%FW%\mscorlib.dll" %REFS% /optimize+ /debug- /platform:x64 /utf8output /warn:4 /warnaserror /resource:src\UI\Styles.xaml,Styles.xaml

if /i "%~1"=="test" (
  "%CSC%" %OPTS% /target:exe /main:DesktopClock.Tests.Runner /win32manifest:src\app.manifest /out:build\tests.exe /recurse:src\*.cs /recurse:tests\*.cs || exit /b 1
  if /i "%~2"=="only" exit /b 0
  build\tests.exe %2 %3
  exit /b
)
"%CSC%" %OPTS% /target:winexe /win32manifest:src\app.manifest /win32icon:assets\app.ico "/out:dist\H Desktop Clock.exe" /recurse:src\*.cs || exit /b 1
echo Built "dist\H Desktop Clock.exe"
