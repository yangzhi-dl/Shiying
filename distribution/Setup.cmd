@echo off
setlocal EnableExtensions DisableDelayedExpansion
chcp 65001 >nul
cd /d "%SystemRoot%\System32"
set "CHECKONLY=0"
if /i "%~1"=="--check" set "CHECKONLY=1"
set "WG=%LOCALAPPDATA%\Microsoft\WindowsApps\winget.exe"
if not exist "%WG%" for %%W in (winget.exe) do set "WG=%%~$PATH:W"
set "ROOT=%USERPROFILE%\AppData\Local\Microsoft\WinGet"
echo.
echo   拾影 StudyDrop   /   首次配置
echo   检查本机下载组件，不读取账号信息。
echo.
call :scan
if "%MISSING%"=="0" goto ready
if "%CHECKONLY%"=="1" exit /b 2
if not defined WG goto nowinget
if not exist "%WG%" goto nowinget
echo.
echo   将通过 WinGet 安装上方标为缺少的组件。请用普通权限运行。
echo   视频和字幕会保存在当前用户自己的电脑上。
"%SystemRoot%\System32\choice.exe" /C YN /N /M "  继续安装吗？ [Y 确认 / N 取消] "
if not "%ERRORLEVEL%"=="1" goto cancelled
if "%YTDLP%"=="1" "%WG%" install --source winget --id yt-dlp.yt-dlp --exact
call :scan
if "%FF%"=="1" "%WG%" install --source winget --id yt-dlp.FFmpeg --exact
if "%DENO%"=="1" "%WG%" install --source winget --id DenoLand.Deno --exact
echo.
echo   重新检查
call :scan
if "%MISSING%"=="0" goto ready
echo.
echo   仍缺少组件。请查看上面的安装提示，关闭后重新双击 Setup.cmd 再检查。
echo   如果提示管理员上下文错误，请勿以管理员身份运行。
pause
exit /b 2

:ready
echo.
echo   组件已就绪。关闭此窗口，双击 StudyDrop.exe 开始使用。
if "%CHECKONLY%"=="0" pause
exit /b 0

:nowinget
echo.
echo   找不到 WinGet。请从 Microsoft Store 安装或更新“应用安装程序”
echo   App Installer，然后重新运行 Setup.cmd。
pause
exit /b 3

:cancelled
echo   已取消，没有安装任何组件。
pause
exit /b 1

:scan
set "MISSING=0"
set "YTDLP=0"
set "DENO=0"
set "FF=0"
call :probe yt-dlp yt-dlp.yt-dlp YTDLP
call :probe ffmpeg yt-dlp.FFmpeg FF
call :probe ffprobe yt-dlp.FFmpeg FF
call :probe deno DenoLand.Deno DENO
exit /b 0

:probe
for %%T in (%~1.exe) do if not "%%~$PATH:T"=="" goto found
if exist "%ROOT%\Links\%~1.exe" goto found
for /D %%D in ("%ROOT%\Packages\%~2_*") do (
    if exist "%%~fD\%~1.exe" goto found
    for /D %%B in ("%%~fD\ffmpeg*") do if exist "%%~fB\bin\%~1.exe" goto found
)
echo   [缺少]  %~1.exe    (%~2)
set "%~3=1"
set "MISSING=1"
exit /b 0
:found
echo   [就绪]  %~1.exe
exit /b 0
