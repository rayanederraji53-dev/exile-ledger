@echo off
setlocal
cd /d "%~dp0"
set "FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FX%\csc.exe" set "FX=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%FX%\WPF\PresentationFramework.dll" (
  echo Windows with .NET Framework 4.8 and WPF is required.
  exit /b 1
)
if not exist "build" mkdir "build"
set CORE=/nologo /optimize+ /codepage:65001 /r:System.Web.Extensions.dll /resource:gold.tsv,gold.tsv
set DESKTOP=/win32manifest:app.manifest /r:"%FX%\WPF\PresentationFramework.dll" /r:"%FX%\WPF\PresentationCore.dll" /r:"%FX%\WPF\WindowsBase.dll" /r:System.Xaml.dll /resource:Main.xaml,Main.xaml /resource:sample.json,sample /resource:reference.json,reference WindowFit.cs
set SRC=AssemblyInfo.cs Market.cs Optimizer.cs Feeds.cs
"%FX%\csc.exe" /target:winexe /out:build\ExileLedger.exe /win32icon:Ledger.ico %CORE% %DESKTOP% %SRC% Desktop.cs
if errorlevel 1 exit /b 1
echo Built build\ExileLedger.exe
if /i not "%1"=="test" exit /b 0
"%FX%\csc.exe" /target:exe /out:build\Check.exe %CORE% %SRC% Check.cs
if errorlevel 1 exit /b 1
build\Check.exe
if errorlevel 1 exit /b 1
"%FX%\csc.exe" /target:exe /out:build\Preview.exe /main:ExileLedger.Preview /r:System.Windows.Forms.dll /r:System.Drawing.dll %CORE% %DESKTOP% %SRC% Desktop.cs Preview.cs
if errorlevel 1 exit /b 1
build\Preview.exe
exit /b %errorlevel%
