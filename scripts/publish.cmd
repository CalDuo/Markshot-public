@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "OUTPUT=%~f1"
pushd "%~dp0.." || exit /b 1
if not defined OUTPUT set "OUTPUT=%CD%\artifacts\Markshot-portable"
if exist "%OUTPUT%" (
  echo Refusing to overwrite an existing output folder. Choose a new folder as the first argument. 1>&2
  goto :failed
)
call scripts\dotnet-env.cmd || goto :failed
"%DOTNET%" publish src\Markshot\Markshot.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false --nologo -o "%OUTPUT%" || goto :failed
copy /y PORTABLE-README.txt "%OUTPUT%\README.txt" || goto :failed
copy /y LICENSE "%OUTPUT%\LICENSE.txt" || goto :failed
copy /y docs\REVIEWS.md "%OUTPUT%\REVIEWS.md" || goto :failed

rem Use the runtime versions actually shipped, even when the SDK rolls forward.
mkdir "%OUTPUT%\licenses" || goto :failed
powershell.exe -NoProfile -NonInteractive -Command ^
  "$ErrorActionPreference = 'Stop';" ^
  "$config = Get-Content -Raw -LiteralPath (Join-Path $env:OUTPUT 'Markshot.runtimeconfig.json') | ConvertFrom-Json;" ^
  "$packs = @{}; foreach ($f in $config.runtimeOptions.includedFrameworks) { $packs[$f.name] = Join-Path $env:NUGET_PACKAGES ($f.name + '.Runtime.win-x64\' + $f.version) };" ^
  "$licenses = Join-Path $env:OUTPUT 'licenses';" ^
  "Copy-Item -LiteralPath (Join-Path $packs['Microsoft.NETCore.App'] 'LICENSE.TXT') -Destination (Join-Path $licenses 'DOTNET-RUNTIME-LICENSE.txt');" ^
  "Copy-Item -LiteralPath (Join-Path $packs['Microsoft.WindowsDesktop.App'] 'LICENSE') -Destination (Join-Path $licenses 'DOTNET-DESKTOP-LICENSE.txt');" ^
  "Copy-Item -LiteralPath (Join-Path $packs['Microsoft.NETCore.App'] 'THIRD-PARTY-NOTICES.TXT') -Destination (Join-Path $licenses 'DOTNET-THIRD-PARTY-NOTICES.txt')"
if errorlevel 1 goto :failed
echo Portable build ready at "%OUTPUT%"
popd
exit /b 0

:failed
popd
exit /b 1
