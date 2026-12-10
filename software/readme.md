# PC app

Windows tray app that receives orientation messages from the devices and rotates the
linked monitors. Windows 10 (2004) and Windows 11.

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

1. `DeviceListener` receives UDP datagrams on port 4210:
   `{"id":"screen-rotator-b9c4","rotation":90}` (see `firmware/readme.md`).
2. `DeviceRegistry` keeps each device's last rotation and address; a device is offline
   after 15 s without a message (devices send one every 5 s).
3. When a device reports a new rotation, `RotationCoordinator` rotates the monitor it is
   linked to through `DisplayService` (`ChangeDisplaySettingsEx`).
   Monitors without a linked device are never touched.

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
| `src/ScreenRotator.Core` | Platform-independent logic: message parser, device registry, settings |
| `src/ScreenRotator.App` | WinUI app: tray, window, UDP listener, display rotation |
| `tests/ScreenRotator.Core.Tests` | Unit tests for Core |

## Not done yet

- Setup mode: identify which monitor a device is on, two-point sensor calibration,
  saved screen layouts for smooth cursor movement (see the project README).
- mDNS announcement, so devices find the PC without an address.
- Start with Windows.
- Installer / signed release.
- Confirm on hardware that the device's 90° matches Windows' "Portrait" (`DMDO_90`);
  calibration in setup mode will make this per monitor.
- Windows Firewall: the first start may ask to allow incoming connections; UDP 4210
  must be allowed on private networks.
