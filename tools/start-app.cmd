@echo off
setlocal

set "SCRIPT_DIR=%~dp0"
for %%I in ("%SCRIPT_DIR%..") do set "REPO_ROOT=%%~fI"
set "PROJECT=%REPO_ROOT%\src\FundMarket\FundMarket.Desktop\FundMarket.Desktop.csproj"
set "EXE_PATH=%REPO_ROOT%\src\FundMarket\FundMarket.Desktop\bin\Debug\net9.0-windows\FundMarket.Desktop.exe"

if not "%~1"=="" set "FinnhubStockApiKey=%~1"

if "%FinnhubStockApiKey%"=="" (
  echo FinnhubStockApiKey environment variable is not set.
  echo Set it before running or pass it as an argument:
  echo   tools\start-app.cmd YOUR_API_KEY
  pause
  exit /b 1
)

echo Building FundMarket.Desktop...
dotnet build "%PROJECT%" --nologo -v minimal

if errorlevel 1 (
  echo.
  echo Build failed with exit code %errorlevel%.
  pause
  exit /b %errorlevel%
)

start "" "%EXE_PATH%"
endlocal
exit /b 0
