@echo off
rem Called from the repository root within the parent script's setlocal.
rem Some OEM Windows installations set Platform, which changes MSBuild's output layout.
set "Platform=AnyCPU"
set "DOTNET_CLI_HOME=%CD%\.cache\dotnet-home"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1"
set "DOTNET_GENERATE_ASPNET_CERTIFICATE=false"
set "NUGET_PACKAGES=%CD%\.cache\packages"
set "DOTNET=%CD%\.tools\dotnet\dotnet.exe"
if exist "%DOTNET%" (
  "%DOTNET%" --version 2>nul && exit /b 0
)
for %%D in (dotnet.exe) do set "DOTNET=%%~$PATH:D"
if defined DOTNET (
  "%DOTNET%" --version && exit /b 0
)
echo Install the Windows x64 .NET SDK required by global.json on PATH or in .tools\dotnet. 1>&2
exit /b 1
