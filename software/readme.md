# PC app

Windows tray app that receives sensor readings from the devices and rotates the monitor
each device is set up on. Windows 10 (2004) and Windows 11.

## Stack

| Part | Technology |
|---|---|
| Runtime | .NET 11, C# latest |
| UI | WinUI 3 (Windows App SDK 2.7), Mica, Windows 11 style cards |
| Tray icon | H.NotifyIcon.WinUI |
| MVVM | CommunityToolkit.Mvvm source generators |
| Services, DI, logging | Microsoft.Extensions.Hosting |
| Win32 interop | CsWin32 source generator (display settings API) |
| Monitor names | WinRT `Windows.Devices.Display.DisplayMonitor` |
| Tests | MSTest 4, `FakeTimeProvider` |

Packages are versioned centrally in `Directory.Packages.props`.
The app is unpackaged (no MSIX) and carries the Windows App SDK runtime with it,
so it runs without installing anything else.

## Build and run

```sh
dotnet build ScreenRotator.slnx
dotnet test ScreenRotator.slnx
dotnet run --project src/ScreenRotator.App
```

Publish a standalone build: `dotnet publish src/ScreenRotator.App -c Release -p:Platform=x64`.

## How it works

1. `DeviceListener` receives UDP datagrams on port 4210 with the device's gravity vector:
   `{"id":"screen-rotator-b9c4","g":[-0.922,-0.367,-0.122]}` (see `firmware/readme.md`).
2. `DeviceRegistry` keeps each device's last reading and address; a device is offline
   after 15 s without a message (devices send one every 5 s).
3. `RotationCoordinator` turns the reading into a rotation with the device's calibration
   and, when it differs from the last one, rotates the device's monitor through
   `DisplayService` (`ChangeDisplaySettingsEx`). A device controls only its own monitor;
   monitors without a device are never touched.

### Setting up a device

The device can be plugged into a USB port on any side of the monitor, so its axes mean
nothing until it has been set up. **Set up** on the device card opens a wizard:

1. Pick the monitor the device is plugged into. **Identify** shows each monitor's number
   on its screen.
2. Turn the monitor to landscape, with the screen vertical (not tilted), and press **Capture**.
3. Turn it to portrait, still vertical, and press **Capture**. The two readings must be 60 to 120 degrees
   apart.
4. The app switches the monitor to portrait and asks if the picture is upright. If not,
   the monitor was turned the other way and the app flips it.

The two readings span the plane the monitor turns in (`Calibration`). A new reading is
projected onto that plane and its angle from landscape picks the rotation: about 0° is
landscape, about 90° the calibrated portrait, about 180° landscape flipped, and about 270°
the other portrait. A reading more than 30° from all four, or one with the monitor lying
nearly flat, leaves the rotation as it is.

Turning the monitor around the vertical axis (swivel) and changing its height do not change
the reading, so nothing happens. Tilting it back or forward does change it, but the projection
removes most of the tilt. How well that works depends on the tilt during setup. With a
vertical screen at setup, the angle is exact at any later tilt. Two readings of a tilted screen
cannot tell its true turning axis, which leaves an error that grows with the tilt change:

| Tilt during setup | Error, landscape and calibrated portrait | Error, the two flipped positions |
|---|---|---|
| 0° | 0° | 0° |
| 15° | up to 9° | up to 17° |
| 25° | up to 15° | up to 34° (past the 30° limit: no change) |

(Later tilt from −10° to +35°.) That is why the wizard asks for a vertical screen. A third
reading in a flipped position would remove the error but is not implemented.

The monitor is rotated only when the result changes, so a rotation changed by hand in
Windows settings stays until the monitor is turned. While a device is being set up, its
monitor is not rotated automatically. A monitor is controlled by one device: setting up
a second device on it replaces the first.

Links are stored by the monitor's device interface path, which stays the same when
Windows renumbers displays. Settings: `%LOCALAPPDATA%\ScreenRotator\settings.json`.

## Behaviour

- Starts in the tray. The window opens on first run (nothing linked yet), from the tray
  icon (double-click or menu), or when the exe is started again.
- Only one instance runs; a second start hands over to the first and exits.
- Closing the window hides it; **Exit** in the tray menu quits.
- Tray menu: open, pause/resume automatic rotation, exit.

## Structure

| Project | Contents |
|---|---|
| `src/ScreenRotator.Core` | Platform-independent logic: message parser, device registry, calibration, rotation tracking, settings |
| `src/ScreenRotator.App` | WinUI app: tray, window, setup wizard, Identify overlay, UDP listener, display rotation |
| `tests/ScreenRotator.Core.Tests` | Unit tests for Core |

## Not done yet

- Saved screen layouts for smooth cursor movement (see the project README).
- mDNS announcement, so devices find the PC without an address.
- Start with Windows.
- Installer / signed release.
- Windows Firewall: the first start may ask to allow incoming connections; UDP 4210
  must be allowed on private networks.
