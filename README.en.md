# Entrain Monitor 2.0.1

**English** · [Русский](README.md)

Connect your **ARDOR GAMING Entrain** over Bluetooth on Windows 10 or 11 x64. The app helps you pair the controller, check whether games can receive input and test both sticks and triggers.

**[Download the Windows installer](https://github.com/john25speed/Entrain/releases/download/v2.0.1/Entrain-Setup-2.0.1.exe)** · [Portable EXE](https://github.com/john25speed/Entrain/releases/download/v2.0.1/Entrain.exe) · [Release notes](https://github.com/john25speed/Entrain/releases/tag/v2.0.1)

If Windows said “Paired” and the light went out seconds later, we saw that too. Sorry our first instructions stopped at “press Home.” The 2.0 beta adds guided recovery and an input test. We verified live input on one Entrain. Reconnection after power cycling or sleep still needs more testing.

## Choose a language

**Auto • Windows** checks your Windows display language at startup. The app uses Russian for Russian Windows and English for other display languages. Click the language button next to Entrain or right-click the tray icon and select **Language / Язык**. Choose **English**, **Русский** or **Auto • Windows**. Changes take effect immediately and are saved in your Windows profile.

Setup has a separate language selector. Both guides are installed in the Start menu. New log entries use the selected language. Earlier entries remain unchanged.

## Install

1. If an older version is running, right-click the tray icon and choose **Exit** (Выход). Closing the window hides it in the tray.
2. Run **Entrain-Setup-2.0.1.exe**. Leave **Open Entrain Monitor** checked on the final screen. You can install over an earlier version. Keep the startup option checked to run at sign-in.
3. Turn on Bluetooth in Windows. Close the Windows Add a device dialog before searching in Entrain. If the controller already works, leave it paired.

Setup includes the application, both guides and diagrams. No Python, batch files or extra drivers are required to run it. The build is unsigned. Compare the output of `Get-FileHash .\Entrain-Setup-2.0.1.exe` in PowerShell with the [SHA-256 checksums](https://github.com/john25speed/Entrain/releases/download/v2.0.1/SHA256SUMS.txt).

## Find Y, X and SYNC

![Hold the left face button, then press SYNC to the left of USB-C](guide-en.png)

Hold the controller with the sticks facing up and the USB-C port pointing away from you. With the controller off, hold **the leftmost of the four face buttons on the right**. Keep holding it while you press the small **SYNC button to the left of USB-C** for about two seconds. Release both when the light flashes rapidly.

| Position on the right-hand cluster | Our Entrain | Xbox layout |
| --- | --- | --- |
| **Left, closest to the center** | **Y** | **X** |
| Top | X | Y |
| Right | A | B |
| Bottom | B | A |

<details>
<summary>My left face button says X. Show the Xbox layout</summary>

![Xbox layout with the left X and the top-edge SYNC button highlighted](xbox-en.png)

</details>

**Labels** changes only the diagram. On our unit, holding the left Y and then pressing SYNC worked. The [manufacturer’s manual](https://drv.dns-shop.ru/drivers%2Foth%2FA%2Fardor-gaming-entrain_instrukcia_104851_06092024.pdf#page=12) lists SYNC + X. Check the layout on your revision. Look for **Xbox Wireless Controller**. If you see Gamepad or Pro Controller, check the mode in your manual.

## Pair and test

1. Keep one controller on. If already connected as Xbox, skip the button combination. Click **Find Xbox** and confirm your device. If unsure about the address, click **No**.
2. Once XInput appears, move both sticks and press both triggers. The wireless test requires 35 seconds of continuous monitoring, active Bluetooth and HID for the selected controller and one XInput slot. You can check the charts over USB separately.
3. Next time, briefly press **Home**. If the connection drops, click **Repair**. To switch devices, right-click the tray icon and choose **Select another Xbox**.

![Example stick and trigger readings using simulated input](preview-en.png)

## If the connection drops

- **Bluetooth connected, no XInput.** The app checks the HID input service and can request activation. Background recovery targets the selected address. Disable it in the tray menu if needed.
- **Missing or broken pairing.** The wizard asks you to enter pairing mode. Removing the old pairing requires explicit confirmation and a fresh sighting of your controller. If pairing fails, make the light flash rapidly again and retry.
- **Code 87** means Windows rejected a parameter in the HID request. **Code 258** means the operation timed out. Open **Log** and see the [full troubleshooting guide](Entrain-Guide-EN.txt). Save your work before restarting Windows manually.
- With multiple controllers, XInput may come from another device. A green tray icon indicates an active slot. Check that the charts respond to your controller.

Entrain Monitor does not reboot your computer, reset the adapter, install drivers or change USB power settings. You still need to press the physical buttons.

## Feedback and privacy

[Report an issue](https://github.com/john25speed/Entrain/issues/new). Include your Windows version, adapter model, left face button label, LED behavior, error code and what happens after pressing Home. Leave out personal information and Bluetooth addresses.

No telemetry. The app stores the selected address and preferences in your Windows profile. The local log at `%LOCALAPPDATA%\EntrainMonitor\events-v2.txt` records connection events, test results and error codes. It does not record individual button presses or stick movements.

## Build and uninstall

On Windows x64 with .NET Framework 4.8, run `build.cmd` to compile `build\Entrain.exe`, check XInput and language selection, and generate the diagrams. Run `python -X utf8 test_recovery.py` with Python 3.9+ for 14 simulated recovery cases. Compile `Setup.iss` with Inno Setup 6.7 and the Russian language pack to create the installer.

To uninstall, choose **Exit** from the tray menu and remove the app in Windows Settings. For the portable version, disable startup before deleting the executable. The local log can be removed separately.

Independent project. [MIT license](LICENSE).
