@echo off
setlocal
cd /d "%~dp0"
if not exist ".cache" mkdir ".cache"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:.cache\BuildTools.exe /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll BuildTools.cs || exit /b 1
".cache\BuildTools.exe" naudio.core https://api.nuget.org/v3-flatcontainer/naudio.core/2.2.1/naudio.core.2.2.1.nupkg 794645DBFD30E4880663D52D9D9224D55C301FA54228FF623C95D572C7887347 || exit /b 1
".cache\BuildTools.exe" naudio.wasapi https://api.nuget.org/v3-flatcontainer/naudio.wasapi/2.2.1/naudio.wasapi.2.2.1.nupkg C8396B8DBAB86A2619EDFD9158BEAF18C21CB86677099B5594950FD8651B9D1A || exit /b 1
set "fx=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "tmpdir=.cache\test-%RANDOM%-%RANDOM%"
mkdir "%tmpdir%" || exit /b 1
copy /y ".cache\naudio.core\lib\netstandard2.0\NAudio.Core.dll" "%tmpdir%\" >nul || exit /b 1
copy /y ".cache\naudio.wasapi\lib\netstandard2.0\NAudio.Wasapi.dll" "%tmpdir%\" >nul || exit /b 1
"%fx%\csc.exe" /nologo /platform:x64 /r:netstandard.dll /r:System.Net.Http.dll /r:"%tmpdir%\NAudio.Core.dll" /r:"%tmpdir%\NAudio.Wasapi.dll" /r:"%fx%\WPF\WindowsBase.dll" /r:"%fx%\WPF\PresentationFramework.dll" /r:"%fx%\WPF\PresentationCore.dll" /r:System.Xaml.dll /out:"%tmpdir%\SafetyTests.exe" /main:SafetyTests /resource:Main.xaml,Main.xaml App.cs CableDownload.cs Audio.cs Dsp.cs SafetyTests.cs || exit /b 1
"%tmpdir%\SafetyTests.exe"
exit /b %errorlevel%
