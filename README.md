# 8Bitdo 2C Unlocker: Switch 2 Bluetooth mod for the 8BitDo Ultimate 2C Wireless (81HD)

Use an **8BitDo Ultimate 2C Wireless** controller, model **81HD**, directly with a **Nintendo Switch 2** over Bluetooth, with no dongle. The Windows app updates the controller, backs it up, installs the mod and can put the original firmware back.

Unofficial. Not made, endorsed or supported by 8BitDo or Nintendo. Changing firmware carries some risk.

<p>
  <img src="docs/images/app-shop.png" width="380" alt="8Bitdo 2C Unlocker main menu, with Rivet the cat mechanic behind a shop counter">
  <img src="docs/images/app-working.png" width="380" alt="The app installing the mod, with a small spaceship above a progress bar">
</p>

**[Download the beta for Windows](https://github.com/DigBickChado/8bit-Ultimate-2C-Wireless-Bluetooth-Switch-2-Mod/releases)**

## Is this your controller?

| | |
| --- | --- |
| Name | 8BitDo Ultimate 2C Wireless Controller |
| Model on the label | **81HD** |
| Internal model | `301B` |
| USB ID | `2DC8:310A` (normal), `2DC8:3208` (recovery mode) |
| Firmware | 1.09. The app updates older versions first, but that step hasn't been tried on a real controller yet. To play it safe, update to 1.09 with [8BitDo Ultimate Software V2](https://app.8bitdo.com/Ultimate-Software-V2) first. |

**Not supported:** the Ultimate 2C Wired, the Ultimate 2C Bluetooth edition and the Ultimate 2 Wireless. They use different firmware. Check the label first; the app also reads the internal model and stops if it isn't `301B`.

After the mod, the rear switch's **BT** position connects to the Switch 2 and no longer works as the original Android Bluetooth mode. **2.4G** keeps the original dongle code, though playing through the dongle after the mod hasn't been tested. Restoring the original firmware brings the Android mode back.

## Install with the app

1. Download `8Bitdo-2C-Unlocker.exe` from the [releases page](https://github.com/DigBickChado/8bit-Ultimate-2C-Wireless-Bluetooth-Switch-2-Mod/releases). It needs 64-bit Windows 10 or 11 and nothing else installed. Windows may warn about an unknown publisher, because the app isn't signed. You can also [build it yourself](#build-the-app-yourself).
2. Close Steam, GameSir Connect and 8BitDo's software. Keep a laptop on its charger.
3. Unplug any 8BitDo dongle, then connect the controller with a USB data cable without holding any buttons.
4. Open the app and choose **Mod controller for Switch 2**.
5. Leave it plugged in until the app says **All done!** This takes a few minutes. If it asks for help, unplug the controller, hold **LB + RB** while plugging it back in, then let go.

<p>
  <img src="docs/images/app-confirm.png" width="380" alt="Confirmation screen explaining the job and its risk before anything is written">
  <img src="docs/images/app-done.png" width="380" alt="All done screen with Switch 2 pairing steps">
</p>

The app checks the model, updates to 1.09 if needed, reads the whole controller twice for a backup, installs the mod, then reads everything back to check it. You don't need 8BitDo's software for this. If an update is needed, the app gets the 1.09 file from 8BitDo and checks it first.

### Put the original firmware back

Connect the controller and choose **Put original firmware back**. The app uses that controller's own backup from `%USERPROFILE%\PadDock\backups`, or asks for the file if it's somewhere else. A backup only works on the controller it came from. Keep it private, because it contains pairing keys.

### Check the USB dongle

This is optional, because the mod doesn't use the dongle. The app only reads its version. If there's an update, it opens 8BitDo's Ultimate Software V2 or helps you get it.

## Use it on the Switch 2

1. For first registration, open **Controllers → Change Grip/Order**. Unplug the controller from USB, select **BT**, tap **Home**, and hold the top **Pair** button for about three seconds. Press **L + R** when the console shows the controller.
2. For later connections, select **BT** and tap **Home** once. The front light blinks while connecting and the current build requests a solid light once the console has enabled input.
3. To find the connected controller, open **Controllers → Search by Controller Rumble** and hold its icon. The two vibration motors respond to the console's Search command.

If the console says the controller is paired but ignores **L + R**, turn the controller off and on, then press **L + R** again.

## What has been tested

| | Real controller | Simulator |
| --- | --- | --- |
| Mod install, pairing and buttons | Yes | Install only |
| App: backup, automatic recovery mode, mod and final check | Yes, one controller already on 1.09 | Yes |
| App: dongle version check | Yes | No |
| App: updating an older controller to 1.09 | **Not yet** | Yes |
| App: putting the original firmware back | **Not yet** | Yes |

Two 81HD controllers were modded on 2026-12-27. The first was updated from 1.06 to 1.09 with 8BitDo's Ultimate Software V2, then modded with the command-line tools. The second was already on 1.09 and was modded with the app. Both pair with a Switch 2 and all buttons work. The original author's results are in [compatibility and test evidence](docs/COMPATIBILITY.md).

The mod supports both sticks, digital triggers, all primary buttons, battery level and rumble. It does not support NFC, motion controls, headset audio, or waking a sleeping controller from the console's Search.

## Other ways to install

These use the command-line tools instead of the app, and the controller must already be on 1.09.

- **By hand:** follow the [installation and recovery guide](docs/INSTALL.md).
- **With a coding agent:** clone this repository on a Windows PC, open the folder in an agent with terminal and USB access, connect the controller and paste this prompt:

> Help me install this mod on my own controller. Read AGENTS.md and docs/INSTALL.md. Run the Windows tools yourself. Identify my controller, save and verify my own full backup, build the image, and show me the target and recovery result before asking me to approve the flash. Ask me only for physical cable, button or console steps. Verify the installed bytes after restart and help me pair and test it. Keep all backups, keys and diagnostics private.

### Build the app yourself

With the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) and Git on 64-bit Windows:

```powershell
git clone https://github.com/DigBickChado/8bit-Ultimate-2C-Wireless-Bluetooth-Switch-2-Mod.git
cd 8bit-Ultimate-2C-Wireless-Bluetooth-Switch-2-Mod
dotnet publish app/PadDock.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o "build/8Bitdo 2C Unlocker"
```

This repository contains source code and a patch recipe, not 8BitDo's firmware. The original firmware and calibration come from your own controller.

## Source and credits

- [About the 8Bitdo 2C Unlocker app](app/README.md)
- [Build and verify from source](docs/BUILD.md)
- [Firmware architecture and stock bindings](docs/STOCK_ABI.md)
- [Project attributions and third-party notices](THIRD_PARTY.md)

The original firmware modifications, build scripts and documentation use the [MIT license](LICENSE). The app and the Windows utilities link Pad8Lab code under [GPL-3.0](host/vendor/Pad8Lab/LICENSE). tiny-AES-c retains [the Unlicense](firmware/vendor/tiny-aes/unlicense.txt). This independent project is unaffiliated with 8BitDo and Nintendo.
