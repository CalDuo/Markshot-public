@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0.." || exit /b 1
call scripts\dotnet-env.cmd || goto :failed
"%DOTNET%" build src\Markshot\Markshot.csproj -c Release --nologo || goto :failed
"%DOTNET%" run --project tests\Markshot.Checks\Markshot.Checks.csproj -c Release --no-launch-profile || goto :failed
popd
exit /b 0

:failed
popd
exit /b 1
