# Cheap Mic 2.3.0 for Windows

[Download from GitHub Releases](../../releases/latest)

**Windows x64 · .NET Framework 4.8**  

Download **Cheap-Mic-2.3.exe** and run it as a standard user. No installer is required. If no compatible cable is detected, the app offers to download VAC Lite 4.71 from its developer. The download requires confirmation and can be cancelled. The app verifies the ZIP against its SHA-256 checksum. Driver installation is manual. VAC Lite is for personal, non-commercial home use.

After installing the cable, refresh devices, select your microphone and start it. In Discord or Zoom, choose the input shown in the app. Ctrl + Alt + B toggles the effect.

**Security**  
Do not run legacy 2.1 or 2.2 installers. The cause of the 2.2.0 warnings remains unresolved. The new EXE is unsigned. If Windows blocks it, do not bypass the warning. Compare the output of PowerShell `Get-FileHash .\Cheap-Mic-2.3.exe` with the .sha256 file.

Run `build.cmd` from the repository root to test and build. The build checks the SHA-256 hashes of both NAudio 2.2.1 packages from NuGet.
