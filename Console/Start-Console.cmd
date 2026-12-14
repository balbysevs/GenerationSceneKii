@echo off
setlocal
chcp 65001 >nul
pushd "%~dp0.." || exit /b 1
where dotnet >nul 2>nul
if errorlevel 1 (
  echo Для запуска из исходников нужен .NET 8 SDK. Команда dotnet не найдена.
  pause
  popd
  exit /b 1
)
echo Сборка RadarPlacement...
dotnet build "Console\src\RadarPlacement.Console\RadarPlacement.Console.csproj" --configuration Release --disable-build-servers -m:1 --nologo --verbosity quiet
if errorlevel 1 (
  echo Сборка не удалась. Проверьте сообщения выше и наличие .NET 8 SDK.
  pause
  popd
  exit /b 1
)
dotnet "Console\src\RadarPlacement.Console\bin\Release\net8.0\RadarPlacement.Console.dll" %*
set "sceneGenExitCode=%errorlevel%"
popd
exit /b %sceneGenExitCode%
