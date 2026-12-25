@echo off
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set MD=%WINDIR%\System32\WinMetadata
set SP=%WINDIR%\Microsoft.NET\assembly\GAC_MSIL\System.Speech\v4.0_4.0.0.0__31bf3856ad364e35\System.Speech.dll
set RT=%WINDIR%\Microsoft.NET\assembly\GAC_MSIL\System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll
taskkill /im IslaFlotante.exe /f >nul 2>&1
"%FW%\csc.exe" /nologo /target:winexe /optimize+ /utf8output /codepage:65001 /out:IslaFlotante.exe ^
 /r:"%FW%\WPF\PresentationFramework.dll" /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\WindowsBase.dll" ^
 /r:"%FW%\System.Xaml.dll" /r:"%FW%\System.Management.dll" /r:"%FW%\Microsoft.CSharp.dll" /r:"%SP%" /r:"%RT%" ^
 /r:"%MD%\Windows.Foundation.winmd" /r:"%MD%\Windows.Media.winmd" /r:"%MD%\Windows.Storage.winmd" ^
 /resource:src\Island.xaml,Island.xaml src\*.cs > compilar.log 2>&1
if errorlevel 1 (
  type compilar.log
  echo.
  echo No se pudo compilar. El detalle quedo en compilar.log
  pause
  exit /b 1
)
start "" IslaFlotante.exe
