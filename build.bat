@echo off
net session >nul 2>&1 || (powershell -Command "Start-Process -Verb RunAs -FilePath '%~f0'" & exit /b)
cd /d "%~dp0"
where dotnet >nul 2>&1 || (echo Install the .NET 10 SDK first: winget install Microsoft.DotNet.SDK.10 & pause & exit /b)
mkdir models 2>nul
call :model en vosk-model-small-en-us-0.15 || goto :fail
call :model fa vosk-model-small-fa-0.42 || goto :fail
if not exist update\repo.txt call :askrepo
pushd tools
dotnet run release.cs -- keys
set ERR=%errorlevel%
popd
if not "%ERR%"=="0" goto :fail
dotnet publish MiniPlayer.csproj -c Release -o "%~dp0dist" || goto :fail
pushd tools
dotnet run release.cs -- sign
set ERR=%errorlevel%
popd
if not "%ERR%"=="0" goto :fail
taskkill /im MiniPlayer.exe /f >nul 2>&1
if exist "%ProgramFiles%\MiniPlayer" rmdir /s /q "%ProgramFiles%\MiniPlayer"
start "" "%~dp0dist\MiniPlayer.exe"
echo Done. Upload dist\MiniPlayer.exe and dist\version.json to a GitHub release.
pause
exit /b

:fail
echo Build failed. Take a screenshot of this window.
pause
exit /b 1

:askrepo
set /p REPO=Type your GitHub repository as username/name, for example ali/MiniPlayer: 
>update\repo.txt echo %REPO%
exit /b

:model
if exist "models\%1.br" exit /b 0
echo Downloading %1 voice model...
curl -L -f -o "models\%2.zip" https://alphacephei.com/vosk/models/%2.zip || exit /b 1
echo Compressing %1 voice model, this can take a few minutes...
pushd tools
dotnet run pack.cs -- "..\models\%2.zip" "..\models\%1.br"
set ERR=%errorlevel%
popd
exit /b %ERR%
