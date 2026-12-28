# Cheap Mic

## [↓ Download Cheap Mic 2.2.0 for Windows (.exe)](https://github.com/turkcomp-cyber/Cheap-Mic/releases/download/v2.2.0/Cheap-Mic-Setup-EN.exe)

Windows 10 / 11 x64 · .NET Framework 4.8 · [Release notes](https://github.com/turkcomp-cyber/Cheap-Mic/releases/tag/v2.2.0) · [SHA-256](https://github.com/turkcomp-cyber/Cheap-Mic/releases/download/v2.2.0/Cheap-Mic-Setup-EN.exe.sha256)

A real-time cheap microphone effect for Discord, Zoom and other calling apps on Windows 10 and 11 x64. Ordinary speech sounds a little boxy and raspy. Loud syllables break up with crackle and rumble.

## Install

1. Run **Cheap-Mic-Setup-EN.exe** as a standard user. Cheap Mic requires .NET Framework 4.8. This installer is unsigned.
2. Open Cheap Mic. If you already have an active VB-CABLE or VAC Line 1, skip this step. Otherwise, choose **Install virtual microphone** to open the bundled VAC Lite 4.71 wizard. Only the driver requires administrator approval. Review the license. Windows may need internet access to check signatures and may change your default devices.
3. Select your physical microphone and a preset, then click **Start microphone**.
4. In Discord, open Voice and Video. Choose the input listed in Cheap Mic. Typically this is **Line 1 (Virtual Audio Cable)** for VAC Lite or **CABLE Output** for VB-CABLE. Keep your headphones as the output.

If Windows changes your default devices, reselect your headphones and physical microphone in Windows sound settings. If the virtual input is missing, refresh devices, restart Discord and restart Windows if needed. You can reopen driver setup from Cheap Mic if you skipped it.

## Controls

- Choose **Light crunch**, **Just bad** or **Wrecked**.
- Increase sensitivity by 2–3 dB to get more crackle at a comfortable speaking volume. Adjust output volume separately.
- **Ctrl + Alt + B** toggles the effect. Your voice still goes through when the effect is off. Click **Stop** to stop transmission.
- If your speech cuts out, try reducing noise suppression in the calling app. Do not route other participants back into the same virtual input.

Cheap Mic processes audio locally. It does not save your voice or send it over the network. Settings are stored in %LOCALAPPDATA%\CheapMic\settings.txt. Remove Cheap Mic from Windows Installed apps. The virtual audio driver has its own uninstaller and stays available to other applications.

The app starts with the mic off. Locking Windows or suspending stops transmission. Start it again manually. Any app listening to the same virtual input may hear your audio. Removing Cheap Mic leaves your preferences and the shared driver intact. Uninstall Virtual Audio Cable separately only if other apps no longer need it.

## Build

After building, run test.cmd to check package integrity, signature verification, routing, signal limits and the interface without installing the driver.

Run build.cmd on Windows x64 with .NET Framework 4.8. The first build downloads dependencies from NuGet and the VAC developer's site and checks SHA-256 digests. Subsequent builds reuse the local cache. The dist folder contains the English installer and its SHA-256 file. App installation works offline. Windows may need a connection to verify driver certificates. Use Get-FileHash .\Cheap-Mic-Setup-EN.exe in PowerShell to verify a download.

## Third-party components

- [NAudio 2.2.1](https://github.com/naudio/NAudio/tree/v2.2.1) by Mark Heath. See NAudio-LICENSE.txt for the MIT license.
- [Inno Setup](https://jrsoftware.org/isinfo.php) 6.7.3 by Jordan Russell and Martijn Laan.
- Virtual Audio Cable is a registered trademark of Eugene Muzychenko. This free installer includes the unmodified [official VAC Lite ZIP](https://vac.muzychenko.net/en/download.htm). **VAC Lite is for private home use without income generation only.** The [distribution terms](https://vac.muzychenko.net/en/manual/distrib.htm) require keeping the package intact and distributing it without commercial purposes. See license.txt in vac471lite.zip. Do not sell this bundle. For other settings, use a suitably licensed driver.
- Existing [VB-CABLE](https://vb-audio.com/Cable/) installations are supported. VB-CABLE is not distributed with Cheap Mic.
