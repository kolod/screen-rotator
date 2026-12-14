# Screen Rotator

[![Firmware](https://github.com/kolod/screen-rotator/actions/workflows/firmware.yml/badge.svg)](https://github.com/kolod/screen-rotator/actions/workflows/firmware.yml)
[![PC app](https://github.com/kolod/screen-rotator/actions/workflows/software.yml/badge.svg)](https://github.com/kolod/screen-rotator/actions/workflows/software.yml)

A small USB device that makes a pivoting monitor rotate the Windows desktop on its own.
Plug it into a USB port on the monitor, turn the monitor to portrait, and the screen
orientation follows, with no hotkeys and no display settings dialog.

## How it works

```
 ┌───────────── monitor ─────────────┐
 │  USB port ── [Screen Rotator]     │        Wi-Fi         ┌──────── PC ────────┐
 │               ESP8266 + IMU  ─────┼──────────────────────▶ Screen Rotator app │
 └───────────────────────────────────┘  gravity x, y, z     │ rotates display #2 │
                                                            └────────────────────┘
```

1. The device sits in a USB port on the monitor and takes power from it. Because it moves
   with the monitor, its accelerometer sees which way the screen is turned.
2. When the monitor comes to rest in a new position, the device sends its gravity reading
   over the home Wi-Fi network to the PC.
3. The PC app runs a small server and receives the message. From the device's calibration
   it works out the screen position (0°, 90°, 180°, 270°) and rotates the one display
   that device is set up on.

The USB port only supplies power: the device needs no driver and no data connection to
the PC, so it works with any monitor that has a powered USB port.

## The device

- ESP-12F (ESP8266) Wi-Fi module and MPU-6500 motion sensor on a 20 × 28 mm board
  with a USB-A plug.
- Optional on-board USB-serial converter (CH343P) for flashing and debugging.
- Reports the direction of gravity only when the monitor is at rest, so nothing is sent
  halfway through a turn. It does not need to know how it is mounted: the PC app
  calibrates each device.

### Setup web page

On first start, or when it cannot reach its saved network, the device opens its own
Wi-Fi access point (`screen-rotator-XXXX`) with a setup page (captive portal).
From any phone or laptop the user can:

- save up to five Wi-Fi networks (home, office, phone hotspot); the device connects to
  the strongest one in range;
- find the PC app on the network automatically (mDNS) or enter its address by hand;
- register the device with the app, giving it a readable name such as "Left monitor";
- see the live sensor readings;
- update the firmware and reset the device to factory settings.

Settings are stored in the device's flash and survive power loss. After setup, the page
stays available on the home network at `http://screen-rotator-XXXX.local`.

## The PC app

A tray application for Windows that:

- runs a server on the local network and announces it over mDNS, so devices find it
  without typing an IP address;
- accepts device registration and keeps a list of known devices, each linked to one display;
- rotates a device's display when the device's reading shows a new position;
- leaves displays without a device alone: not every monitor needs a sensor;
- shows device status (online, current position, signal strength) and lets the user
  pause automatic rotation.

### Setup mode

Setup mode is a guided wizard, run once after adding a device or changing the desk layout.

**Linking a device to a display.** Each device controls one display that the user picks.
**Identify** shows a large number on every screen to help pick the right one. Displays
without a device are never rotated.

**Sensor calibration.** The USB port can be on any side of the monitor and the plug can face
either way, so the app reads the sensor once with the monitor in landscape and once in
portrait. From these two readings it knows how the device is mounted, and no firmware
change is needed for a different monitor. The app then switches the display to portrait
and asks if the picture is upright, to learn which way this monitor turns.

**Smooth cursor movement between screens.** Rotating a display swaps its width and height,
and Windows then moves it in the desktop layout. The edges of neighbouring screens stop
lining up, and the cursor gets stuck or jumps when crossing between them. In setup mode
the user arranges the screens once for each orientation they actually use. The app saves
these layouts and restores the matching one after every rotation, so the screens stay
aligned the way they stand on the desk. When no saved layout exists, the app keeps the
rotated screen centred where it was.

## Repository

| Folder | Contents |
|---|---|
| [hardware/](hardware/) | DipTrace schematic, PCB, libraries, 3D models, BOM and circuit description |
| [firmware/](firmware/) | ESP8266 firmware (PlatformIO, Arduino core) |
| [portal/](portal/) | Device setup web page (Svelte), embedded into the firmware |
| [software/](software/) | PC tray app (C#, WinUI 3) |

Gerber files are not kept in the repository; they are published with each release.

## Status

| Part | State |
|---|---|
| Hardware | First revision built and working. Known issue: MPU-6500 REGOUT capacitor missing, no I2C pull-ups (see [hardware/readme.md](hardware/readme.md)) |
| Firmware | Sensor reading, rest detection, setup web page with captive portal, up to 5 saved networks, device password, OTA updates, UDP message with the gravity vector. Registration with the PC app and firmware upload from the page not yet done |
| PC app | Tray app (WinUI 3, .NET 11): receives device messages, setup wizard (pick the monitor, Identify, landscape + portrait calibration), rotates each device's monitor, pause. Saved screen layouts, mDNS and autostart not yet done |

Opening `screen-rotator.code-workspace` in VS Code gives each part its own workspace
folder, so the PlatformIO extension picks up the firmware project.

## License

[GNU General Public License v3.0](LICENSE).
