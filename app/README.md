# 8Bitdo 2C Unlocker

Unofficial. Not made, endorsed or supported by 8BitDo or Nintendo.

A one-click Windows app for the 8BitDo Ultimate 2C Wireless controller, model 81HD (internal model 301B). To install and use it, start with the [main README](../README.md). All artwork, characters and music are original and generated in code.

| Job | What happens |
| --- | --- |
| Mod controller | Updates 1.06-era firmware to 1.09, reads the whole controller twice for a backup, installs the mod, then reads it back. |
| Put original firmware back | Restores stock 1.09 from that same controller's own backup. |
| Check the USB dongle | Reads the dongle's version. Updating it is left to 8BitDo's own software; if that is missing or still zipped, the app walks you through getting it. |

Backups and logs are kept in `%USERPROFILE%\PadDock` (the app's earlier name, kept so existing backups are still found). Backups contain pairing keys, so keep them private. Nothing there is ever deleted by the app.

## Safety

- The mod and the restore use the project's existing `FlashImage` and `FlashWriter` without changes.
- 8BitDo's 1.09 file is not included. It comes from an unpacked copy of Ultimate Software V2 in Downloads, or from 8BitDo's server, and must match a pinned SHA-256.
- The 1.09 update sends the same 1,714 reports as 8BitDo's software. Until the last step, the controller keeps its old firmware.
- The app stops on battery power, or while Steam, GameSir Connect or 8BitDo's software is open. It can't be closed while it writes.
- The dongle isn't written because the only documented update stream skips part of the image, and there is no known way to put a dongle into recovery mode on purpose.

**Status:** on 2026-12-27 the backup, automatic recovery-mode entry, mod install and readback worked on one real controller already on 1.09. The 1.09 update and the restore have only been run against a simulated controller.

## Build and test

```powershell
dotnet publish app/PadDock.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o "build/8Bitdo 2C Unlocker"
dotnet run --project app/tests -c Release -- private/controller-original.bin <8BitDo 1.09 .dat>
```

`"8Bitdo 2C Unlocker.exe" --demo` rehearses the screens without opening any USB device. Add `--no-software` to rehearse a PC without 8BitDo's software, or `--look-in <folder>` to search only that folder. Add `--online` to the tests to check the 1.09 download.

The update stream was documented by [jgus-org/8bitdo-2c-re-flake](https://github.com/jgus-org/8bitdo-2c-re-flake) and [GalaxyXYZ888/8bitdo-ultimate-2c-battery](https://github.com/GalaxyXYZ888/8bitdo-ultimate-2c-battery) (MIT). The app links Pad8Lab code and is GPL-3.0-or-later.
