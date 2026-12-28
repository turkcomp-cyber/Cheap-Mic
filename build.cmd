@echo off
setlocal
cd /d "%~dp0"
if not exist ".cache" mkdir ".cache"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:.cache\BuildTools.exe /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll BuildTools.cs || exit /b 1
if not exist "dist" mkdir "dist"
".cache\BuildTools.exe" naudio.core https://api.nuget.org/v3-flatcontainer/naudio.core/2.2.1/naudio.core.2.2.1.nupkg 794645DBFD30E4880663D52D9D9224D55C301FA54228FF623C95D572C7887347 || exit /b 1
".cache\BuildTools.exe" naudio.wasapi https://api.nuget.org/v3-flatcontainer/naudio.wasapi/2.2.1/naudio.wasapi.2.2.1.nupkg C8396B8DBAB86A2619EDFD9158BEAF18C21CB86677099B5594950FD8651B9D1A || exit /b 1
".cache\BuildTools.exe" inno https://api.nuget.org/v3-flatcontainer/tools.innosetup/6.7.3/tools.innosetup.6.7.3.nupkg F780898E402FF80612CC8D9FCB8C6E02932BD1CB4C900FFDAA31F9341CFB49F4 || exit /b 1
".cache\BuildTools.exe" vac471lite https://software.muzychenko.net/freeware/vac471lite.zip 1ED42A7E763BF6237438FB62191AE88B2922F014B37658B29D7801D72C9D5357 || exit /b 1
set "fx=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "core=.cache\naudio.core\lib\netstandard2.0\NAudio.Core.dll"
set "wasapi=.cache\naudio.wasapi\lib\netstandard2.0\NAudio.Wasapi.dll"
set "refs=/r:netstandard.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:%core% /r:%wasapi%"
call :compile EN ".\" CheapMic Cheap-Mic || exit /b 1
exit /b 0

:compile
set "src=%~2"
"%fx%\csc.exe" /nologo /utf8output /optimize+ /target:winexe /platform:x64 /win32icon:App.ico /out:dist\%3-%1.exe %refs% /r:"%fx%\WPF\WindowsBase.dll" /r:"%fx%\WPF\PresentationFramework.dll" /r:"%fx%\WPF\PresentationCore.dll" /r:System.Xaml.dll /resource:%src%Main.xaml,Main.xaml /resource:%core%,NAudio.Core.dll /resource:%wasapi%,NAudio.Wasapi.dll /resource:NAudio-LICENSE.txt,NAudio.LICENSE.txt %src%App.cs %src%Audio.cs Dsp.cs Package.cs %src%Driver.cs || exit /b 1
".cache\inno\tools\ISCC.exe" /Qp Setup-%1.iss || exit /b 1
".cache\BuildTools.exe" dist\%4-Setup-%1.exe
exit /b %errorlevel%
