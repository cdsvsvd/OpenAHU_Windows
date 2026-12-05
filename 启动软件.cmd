@echo off
setlocal

for /r "%~dp0" %%F in (OpenAHU.Desktop.exe) do (
    if exist "%%~dpFOpenAHU.Api.exe" (
        if exist "%%~dpFappsettings.json" (
            start "" "%%~fF"
            exit /b 0
        )
    )
)

echo ERROR: OpenAHU files not found.
echo Check Desktop.exe, Api.exe and appsettings.json.
pause
exit /b 1
