@echo off
setlocal
cd /d "%~dp0"
set "fx=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "tmpdir=.cache\test-%RANDOM%-%RANDOM%"
mkdir "%tmpdir%" || exit /b 1
copy /y ".cache\naudio.core\lib\netstandard2.0\NAudio.Core.dll" "%tmpdir%\" >nul || exit /b 1
copy /y ".cache\naudio.wasapi\lib\netstandard2.0\NAudio.Wasapi.dll" "%tmpdir%\" >nul || exit /b 1
"%fx%\csc.exe" /nologo /platform:x64 /r:netstandard.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:"%tmpdir%\NAudio.Core.dll" /r:"%tmpdir%\NAudio.Wasapi.dll" /r:"%fx%\WPF\WindowsBase.dll" /r:"%fx%\WPF\PresentationFramework.dll" /r:"%fx%\WPF\PresentationCore.dll" /r:System.Xaml.dll /out:"%tmpdir%\SafetyTests.exe" Audio.cs Dsp.cs Package.cs SafetyTests.cs || exit /b 1
"%tmpdir%\SafetyTests.exe"
exit /b %errorlevel%
