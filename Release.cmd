@echo off
setlocal
cd /d "%~dp0"
rem Only committed project files enter the source archive and clean build.
git rev-parse --verify HEAD >nul || exit /b 1
git diff --quiet HEAD -- || (
  echo Commit tracked changes before packaging a release.
  exit /b 1
)
for /f "delims=" %%i in ('git ls-files --others --exclude-standard') do (
  echo Check untracked project files before packaging a release.
  exit /b 1
)
set "STAGE=build\release-%RANDOM%-%RANDOM%"
mkdir "%STAGE%" || exit /b 1
git archive --format=zip --output="%STAGE%\source.zip" HEAD || exit /b 1
powershell.exe -NoProfile -Command "$ErrorActionPreference='Stop'; Expand-Archive -LiteralPath ($env:STAGE+'\source.zip') -DestinationPath ($env:STAGE+'\src')" || exit /b 1
pushd "%STAGE%\src" || exit /b 1
call Build.cmd test
if errorlevel 1 (
  popd
  exit /b 1
)
popd
for /f %%v in ('powershell.exe -NoProfile -Command "(Get-Item -LiteralPath ($env:STAGE+'\src\build\ExileLedger.exe')).VersionInfo.ProductVersion"') do set "RELEASE_VERSION=%%v"
if not defined RELEASE_VERSION exit /b 1
set "OUT=dist\v%RELEASE_VERSION%"
set "BASE=ExileLedger-%RELEASE_VERSION%"
if not exist "%OUT%" mkdir "%OUT%" || exit /b 1
copy /y "%STAGE%\src\build\ExileLedger.exe" "%OUT%\ExileLedger.exe" >nul || exit /b 1
copy /y "%STAGE%\source.zip" "%OUT%\%BASE%-source.zip" >nul || exit /b 1
pushd "%STAGE%\src" || exit /b 1
powershell.exe -NoProfile -Command "$ErrorActionPreference='Stop'; Compress-Archive -LiteralPath 'build\ExileLedger.exe','README.md','CHANGELOG.md','docs' -DestinationPath '..\portable.zip'"
if errorlevel 1 (
  popd
  exit /b 1
)
popd
copy /y "%STAGE%\portable.zip" "%OUT%\%BASE%-windows.zip" >nul || exit /b 1
pushd "%OUT%" || exit /b 1
powershell.exe -NoProfile -Command "$ErrorActionPreference='Stop'; Get-FileHash -LiteralPath 'ExileLedger.exe',($env:BASE+'-windows.zip'),($env:BASE+'-source.zip') | ForEach-Object { $_.Hash.ToLowerInvariant()+'  '+(Split-Path -Leaf $_.Path) } | Set-Content -LiteralPath 'SHA256SUMS.txt' -Encoding ASCII"
if errorlevel 1 (
  popd
  exit /b 1
)
type SHA256SUMS.txt
popd
echo Release files are in %OUT%
exit /b 0
