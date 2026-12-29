# Cheap Mic

[GitHub release 2.5.0](https://github.com/turkcomp-cyber/Cheap-Mic/releases/tag/v2.5.0)

**Cheap Mic 2.5.0 · Windows x64 · .NET Framework 4.8**

> [!WARNING]
> Earlier releases were withdrawn after unresolved antivirus detections. This version shares their audio and download code. It is unsigned. Do not run it if your security software flags it. Keep protection enabled.

**Cheap-Mic.exe** runs without an app installer or administrator privileges.

1. Open Cheap Mic. If both ends of VB-CABLE or VAC Line 1 are active, the mixer opens immediately.
2. If no cable is detected, Cheap Mic asks before downloading [Virtual Audio Cable Lite 4.71](https://vac.muzychenko.net/en/download.htm). Choose **Yes** to save the ZIP to Downloads. You can cancel or exit. The app verifies the archive against a pinned SHA-256 and never starts a driver installer.
3. Extract the ZIP and install the driver separately. Return to Cheap Mic to refresh devices automatically or select **Check connection**. VAC Lite is for private home use without income generation.
4. Select your microphone and click **Start microphone**. In Discord or Zoom select the input shown by Cheap Mic. Keep the app open during the call. Ctrl + Alt + B toggles the effect.

The .sha256 file is a checksum for verifying the download. It cannot establish software safety.

Run `check.cmd` for tests or `build.cmd` for a local build.
