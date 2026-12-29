@echo off
setlocal
cd /d "%~dp0"
call check.cmd || exit /b 1
if not exist dist mkdir dist
set "fx=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "core=.cache\naudio.core\lib\netstandard2.0\NAudio.Core.dll"
set "wasapi=.cache\naudio.wasapi\lib\netstandard2.0\NAudio.Wasapi.dll"
"%fx%\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:App.ico /r:netstandard.dll /r:System.Net.Http.dll "/r:%core%" "/r:%wasapi%" "/r:%fx%\WPF\WindowsBase.dll" "/r:%fx%\WPF\PresentationFramework.dll" "/r:%fx%\WPF\PresentationCore.dll" /r:System.Xaml.dll /out:dist\Cheap-Mic-2.3.exe /resource:Main.xaml,Main.xaml "/resource:%core%,NAudio.Core.dll" "/resource:%wasapi%,NAudio.Wasapi.dll" /resource:NAudio-LICENSE.txt,NAudio-LICENSE.txt App.cs CableDownload.cs Audio.cs Dsp.cs || exit /b 1
.cache\BuildTools.exe dist\Cheap-Mic-2.3.exe || exit /b 1
