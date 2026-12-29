@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1
set "FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FX%\csc.exe" (
    echo The 64-bit .NET Framework C# compiler was not found.
    popd
    exit /b 1
)
"%FX%\csc.exe" /nologo /optimize+ /codepage:65001 /platform:anycpu /target:winexe /out:StudyDrop.exe ^
 /r:"%FX%\WPF\WindowsBase.dll" /r:"%FX%\WPF\PresentationCore.dll" /r:"%FX%\WPF\PresentationFramework.dll" ^
 /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Core.dll /r:System.dll /r:System.Xml.dll /r:System.Net.Http.dll ^
 /resource:src\Main.xaml,Main.xaml /resource:src\Row.xaml,Row.xaml /resource:src\app.ico,app.ico ^
 /win32icon:src\app.ico /win32manifest:src\app.manifest src\Core.cs src\Engine.cs src\Bilingual.cs src\App.cs
set "RC=%ERRORLEVEL%"
if "%RC%"=="0" echo Created StudyDrop.exe
popd
exit /b %RC%
