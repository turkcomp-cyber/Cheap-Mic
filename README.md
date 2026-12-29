# Cheap Mic 2.3.0 for Windows

> [!WARNING]
> **Windows protected your PC?** Cheap Mic 2.3.0 is unsigned. [Microsoft Defender SmartScreen](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation) may warn when the file or publisher lacks an established reputation. This warning alone does not confirm malware.
>
> Microsoft Defender Antivirus found no threats in the EXE listed below during a local scan. A clean scan cannot guarantee safety. If Windows blocks the file or your antivirus reports a threat, do not run it or disable protection.

**Cheap-Mic-2.3.exe** · SHA-256  
`F0B77D15506A028A0AAFE2F881C0C6DDF1430FA8F094E46460AA83B0614E8D55`

A match confirms that your copy is identical to the file scanned. If the hash differs, do not run it.

[Download from GitHub Releases](https://github.com/turkcomp-cyber/Cheap-Mic/releases/tag/v2.3.0)

**Windows x64 · .NET Framework 4.8**  

Download **Cheap-Mic-2.3.exe** and run it as a standard user. No installer is required. If no compatible cable is detected, the app offers to download VAC Lite 4.71 from its developer. The download requires confirmation and can be cancelled. The app verifies the ZIP against its SHA-256 checksum. Driver installation is manual. VAC Lite is for personal, non-commercial home use.

After installing the cable, refresh devices, select your microphone and start it. In Discord or Zoom, choose the input shown in the app. Ctrl + Alt + B toggles the effect.

**Security**  
Do not run legacy 2.1 or 2.2 installers. The cause of the 2.2.0 warnings remains unresolved. The new EXE is unsigned. If Windows blocks it, do not bypass the warning. Compare the output of PowerShell `Get-FileHash .\Cheap-Mic-2.3.exe` with the .sha256 file.

Run `build.cmd` from the repository root to test and build. The build checks the SHA-256 hashes of both NAudio 2.2.1 packages from NuGet.
