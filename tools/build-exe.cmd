@echo off
setlocal

set "SCRIPT_DIR=%~dp0"
for %%I in ("%SCRIPT_DIR%.") do set "OUTPUT_DIR=%%~fI"
for %%I in ("%SCRIPT_DIR%..") do set "REPO_ROOT=%%~fI"

set "CONFIGURATION=%~1"
if "%CONFIGURATION%"=="" set "CONFIGURATION=Release"

set "RID=%~2"
if "%RID%"=="" set "RID=win-x64"

set "PROJECT=%REPO_ROOT%\src\FundMarket\FundMarket.Desktop\FundMarket.Desktop.csproj"

echo Publishing FundMarket.Desktop (%CONFIGURATION%, %RID%)...
dotnet publish "%PROJECT%" ^
  -c %CONFIGURATION% ^
  -r %RID% ^
  --self-contained true ^
  -p:PublishSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true ^
  -p:DebugType=None ^
  -p:DebugSymbols=false ^
  -o "%OUTPUT_DIR%"

if errorlevel 1 (
  echo.
  echo Build failed with exit code %errorlevel%.
  exit /b %errorlevel%
)

echo.
echo Executable created at:
echo   %OUTPUT_DIR%\FundMarket.Desktop.exe
endlocal
