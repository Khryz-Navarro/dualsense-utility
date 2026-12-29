# DualSense Utility

A small Windows app for the PS5 DualSense controller. Check that every button and sensor works, measure stick
drift, set the lights and the feel of the triggers, and keep an eye on the battery from the tray. Built with **C#**
and **WPF** on **.NET 10**, with no other packages.

![The main window, with a live 3D model of the controller next to the Test view](docs/screenshot.png)

> **Status:** early version (0.1) for Windows 11.
> **[Download the app](https://github.com/Khryz-Navarro/dualsense-utility/releases/latest)** or
> [run it from source](#run-from-source).

## What it does

- **Test:** a 3D model of the controller follows yours live. Buttons light up, triggers and sticks move, and your fingers
  show on the touchpad. The app counts the buttons that have worked and lists the ones that are left. Gyro and
  acceleration are shown in real units, using the calibration stored in your controller.
- **Stick drift:** flick each stick a few times and let go. The app plots every spot where the stick comes to rest,
  tells you how far off center that is, and suggests a deadzone. It only measures; it never recalibrates.
- **Lights & feel:** light bar color, the five player lights, vibration strength, and an effect for L2 and R2
  (resistance, a click, or vibration). Everything is saved in named profiles and sent again each time the controller
  connects.
- **Battery in the tray:** the level next to the clock, and one warning when it drops to about 15%.

It works over USB and Bluetooth. None of your controller's settings change until you change something in
**Lights & feel**, and nothing is ever written to its permanent memory.

## Get the app

You need 64-bit Windows 11 and a DualSense controller. The DualSense Edge should connect too, but it is untested and its
extra buttons aren't shown.

1. Download `DualSenseUtility.exe` from the [latest release](https://github.com/Khryz-Navarro/dualsense-utility/releases/latest).
   It is a single file of about 80 MB with everything inside, so there is nothing to install.
2. Put it somewhere it can stay, such as your Documents folder, and open it.
3. The app isn't signed, so Windows may say that it protected your PC. If you trust the app, choose **More info** and then
   **Run anyway**. Otherwise, build it yourself from the source below. If **Smart App Control** is on, Windows may block
   the app without offering **Run anyway**.

To remove the app, turn off **Start with Windows** in its tray menu, choose **Exit**, and delete the file. You can then
delete the folders `%APPDATA%\DualSenseUtility` (your profiles) and `%TEMP%\.net\DualSenseUtility` as well.

## Run from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/Khryz-Navarro/dualsense-utility
cd dualsense-utility
dotnet run --project src
```

To make the same single `.exe` as in the release, in the folder `dist`:

```powershell
dotnet publish src -r win-x64 -o dist
```

## Using the app

1. **Connect the controller.** Plug in the USB cable, or pair it: hold **Create** and **PS** until the light bar flashes,
   then add it in Windows under **Bluetooth & devices**. After that, pressing **PS** is enough.
2. **Closing the window** keeps the app in the tray. Click the icon to open it again; right-click for **Start with
   Windows** and **Exit**.
3. **Exit** sets the triggers and the vibration back to normal. The light color stays until the controller turns off.

## Where things are stored

- Your profiles: `%APPDATA%\DualSenseUtility\profiles.json`. If that file is ever damaged, it is renamed and kept, never
  overwritten.
- **Start with Windows** adds one entry for your user account and removes it again when you turn it off.
- The app never goes online.

## Troubleshooting

- **There is no tray icon.** Windows 11 hides new icons behind the **^** arrow. Drag it out next to the clock once.
- **My colors don't stay.** Steam also sets the light bar, and the last one to write wins. Press **Apply again**.
- **An older game stopped seeing the controller over Bluetooth.** To read the battery, touchpad and motion sensors, the
  app switches the controller to its full mode, which some older (DirectInput) games can't read. Exit the app from its
  tray icon, then turn the controller off and on. Or use the USB cable, where this doesn't happen.
- **"Another program is holding the controller."** A program such as DS4Windows has opened it for itself alone. Close it,
  and the app connects by itself.

## Known limitations

- One controller at a time.
- The controller reports its battery in steps of 10%.
- It doesn't remap buttons, and it doesn't make games see an Xbox controller.
- Sony publishes no limit for stick drift. The bands (under 5% good, over 12% strong) follow a
  [public controller tester](https://stealthygaming.com/controller-tester/).

## Development

```powershell
dotnet test
```

The tests also save a picture of every view, in light and dark, to `tests/snapshots`. The tests that make a real
controller vibrate only run when you ask for them:

```powershell
$env:DUALSENSE_TEST = 1; dotnet test
```

## Credits and legal

The 3D controller is
["Playstation 5 Dualsense"](https://sketchfab.com/3d-models/playstation-5-dualsense-878c1f882808477ab81c2fe86d5a3936) by
[AHarmlessPotato](https://sketchfab.com/AHarmlessPotato), licensed under
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The [file](model) is unchanged; the app moves and colors its
parts. Everything else in this repo is under the [MIT license](LICENSE).

What the controller's bytes mean comes from the Linux
[hid-playstation driver](https://github.com/torvalds/linux/blob/master/drivers/hid/hid-playstation.c),
[SDL](https://github.com/libsdl-org/SDL) and Nielk1's
[notes on trigger effects](https://gist.github.com/Nielk1/6d54cc2c00d2201ccb8c2720ad7538db). No code was copied from them.

DualSense and PlayStation are trademarks of Sony Interactive Entertainment. This project is not made, endorsed or
supported by Sony. Use it at your own risk.
