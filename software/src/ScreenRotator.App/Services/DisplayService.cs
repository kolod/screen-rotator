using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using ScreenRotator.Core;
using Windows.Win32;
using Windows.Win32.Graphics.Gdi;

namespace ScreenRotator.App.Services;

/// <param name="AdapterName">GDI device name, e.g. <c>\\.\DISPLAY1</c>. Can change between sessions.</param>
/// <param name="MonitorId">Monitor device interface path: stable, used to link devices to monitors.</param>
/// <param name="X">Left edge on the desktop, in physical pixels.</param>
/// <param name="Y">Top edge on the desktop, in physical pixels.</param>
public sealed record DisplayInfo(
    string AdapterName,
    string MonitorId,
    string Name,
    Rotation Rotation,
    int X,
    int Y,
    int Width,
    int Height,
    bool IsPrimary);

/// <summary>Lists the active displays and changes their orientation (GDI display settings API).</summary>
public sealed partial class DisplayService(ILogger<DisplayService> logger)
{
    public async Task<IReadOnlyList<DisplayInfo>> GetDisplaysAsync()
    {
        var displays = new List<DisplayInfo>();
        foreach (var (adapter, monitorId, primary) in EnumerateMonitors())
        {
            if (!TryGetCurrentMode(adapter, out var mode)) continue;
            displays.Add(new DisplayInfo(
                adapter,
                monitorId,
                await GetFriendlyNameAsync(monitorId) ?? adapter,
                FromOrientation(mode.Anonymous1.Anonymous2.dmDisplayOrientation),
                mode.Anonymous1.Anonymous2.dmPosition.x,
                mode.Anonymous1.Anonymous2.dmPosition.y,
                (int)mode.dmPelsWidth,
                (int)mode.dmPelsHeight,
                primary));
        }
        return displays;
    }

    /// <summary>
    /// Rotates the monitor. Returns true when the display already had this rotation or was rotated.
    /// </summary>
    public bool SetRotation(string monitorId, Rotation rotation)
    {
        var adapter = EnumerateMonitors().FirstOrDefault(m => m.MonitorId == monitorId).Adapter;
        if (adapter is null)
        {
            LogMonitorNotFound(monitorId);
            return false;
        }
        if (!TryGetCurrentMode(adapter, out var mode)) return false;

        var current = FromOrientation(mode.Anonymous1.Anonymous2.dmDisplayOrientation);
        if (current == rotation) return true;

        // Portrait <-> landscape: the resolution swaps width and height.
        if (current.IsPortrait() != rotation.IsPortrait())
        {
            (mode.dmPelsWidth, mode.dmPelsHeight) = (mode.dmPelsHeight, mode.dmPelsWidth);
        }
        mode.Anonymous1.Anonymous2.dmDisplayOrientation = ToOrientation(rotation);
        mode.dmFields = DEVMODE_FIELD_FLAGS.DM_DISPLAYORIENTATION | DEVMODE_FIELD_FLAGS.DM_PELSWIDTH | DEVMODE_FIELD_FLAGS.DM_PELSHEIGHT;

        var result = ChangeMode(adapter, ref mode);
        if (result != DISP_CHANGE.DISP_CHANGE_SUCCESSFUL)
        {
            LogRotateFailed(adapter, (int)rotation, (int)result);
            return false;
        }
        LogRotated(adapter, (int)rotation);
        return true;
    }

    private static unsafe DISP_CHANGE ChangeMode(string adapter, ref DEVMODEW mode)
    {
        fixed (char* name = adapter)
        fixed (DEVMODEW* pMode = &mode)
        {
            return PInvoke.ChangeDisplaySettingsEx(name, pMode, default, CDS_TYPE.CDS_UPDATEREGISTRY, null);
        }
    }

    private static unsafe List<(string Adapter, string MonitorId, bool Primary)> EnumerateMonitors()
    {
        var result = new List<(string, string, bool)>();
        for (uint i = 0; ; i++)
        {
            var adapter = new DISPLAY_DEVICEW { cb = (uint)sizeof(DISPLAY_DEVICEW) };
            if (!PInvoke.EnumDisplayDevices(null, i, &adapter, 0)) break;
            if (!adapter.StateFlags.HasFlag(DISPLAY_DEVICE_STATE_FLAGS.DISPLAY_DEVICE_ATTACHED_TO_DESKTOP)) continue;

            var adapterName = adapter.DeviceName.ToString();
            var monitor = new DISPLAY_DEVICEW { cb = (uint)sizeof(DISPLAY_DEVICEW) };
            fixed (char* name = adapterName)
            {
                if (!PInvoke.EnumDisplayDevices(name, 0, &monitor, PInvoke.EDD_GET_DEVICE_INTERFACE_NAME)) continue;
            }
            var primary = adapter.StateFlags.HasFlag(DISPLAY_DEVICE_STATE_FLAGS.DISPLAY_DEVICE_PRIMARY_DEVICE);
            result.Add((adapterName, monitor.DeviceID.ToString(), primary));
        }
        return result;
    }

    private static unsafe bool TryGetCurrentMode(string adapter, out DEVMODEW mode)
    {
        mode = new DEVMODEW { dmSize = (ushort)sizeof(DEVMODEW) };
        fixed (char* name = adapter)
        fixed (DEVMODEW* pMode = &mode)
        {
            return PInvoke.EnumDisplaySettingsEx(name, ENUM_DISPLAY_SETTINGS_MODE.ENUM_CURRENT_SETTINGS, pMode, 0);
        }
    }

    /// <summary>Monitor model name from EDID via WinRT, e.g. "DELL U2720Q".</summary>
    private async Task<string?> GetFriendlyNameAsync(string monitorId)
    {
        try
        {
            var monitor = await Windows.Devices.Display.DisplayMonitor.FromInterfaceIdAsync(monitorId);
            return string.IsNullOrWhiteSpace(monitor?.DisplayName) ? null : monitor.DisplayName;
        }
        catch (COMException e)
        {
            LogNameFailed(monitorId, e);
            return null;
        }
    }

    // DMDO_90 is what Windows Settings calls "Portrait". Which portrait matches which way the monitor
    // turns is asked once per device during setup (Calibration.PortraitAs).
    private static Rotation FromOrientation(DEVMODE_DISPLAY_ORIENTATION o) => o switch
    {
        DEVMODE_DISPLAY_ORIENTATION.DMDO_90 => Rotation.Portrait,
        DEVMODE_DISPLAY_ORIENTATION.DMDO_180 => Rotation.LandscapeFlipped,
        DEVMODE_DISPLAY_ORIENTATION.DMDO_270 => Rotation.PortraitFlipped,
        _ => Rotation.Landscape,
    };

    private static DEVMODE_DISPLAY_ORIENTATION ToOrientation(Rotation r) => r switch
    {
        Rotation.Portrait => DEVMODE_DISPLAY_ORIENTATION.DMDO_90,
        Rotation.LandscapeFlipped => DEVMODE_DISPLAY_ORIENTATION.DMDO_180,
        Rotation.PortraitFlipped => DEVMODE_DISPLAY_ORIENTATION.DMDO_270,
        _ => DEVMODE_DISPLAY_ORIENTATION.DMDO_DEFAULT,
    };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Monitor {MonitorId} is not connected")]
    private partial void LogMonitorNotFound(string monitorId);

    // result: DISP_CHANGE code (0 = success, -1 = restart required, -2 = failed, -3 = bad mode, ...)
    [LoggerMessage(Level = LogLevel.Error, Message = "Rotating {Adapter} to {Degrees} deg failed: DISP_CHANGE {Result}")]
    private partial void LogRotateFailed(string adapter, int degrees, int result);

    [LoggerMessage(Level = LogLevel.Information, Message = "Rotated {Adapter} to {Degrees} deg")]
    private partial void LogRotated(string adapter, int degrees);

    [LoggerMessage(Level = LogLevel.Debug, Message = "No friendly name for {MonitorId}")]
    private partial void LogNameFailed(string monitorId, Exception e);
}
