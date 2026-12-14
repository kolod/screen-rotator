using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ScreenRotator.Core.Devices;
using ScreenRotator.Core.Protocol;

namespace ScreenRotator.App.Services;

/// <summary>
/// Receives device messages on the UDP port from the settings and feeds them to the
/// <see cref="DeviceRegistry"/>. A port change takes effect after a restart.
/// </summary>
public sealed partial class DeviceListener(
    DeviceRegistry registry,
    SettingsService settings,
    ILogger<DeviceListener> logger) : BackgroundService
{
    public int Port { get; } = settings.Current.Port;

    /// <summary>Null while listening; the error text when the port could not be opened.</summary>
    public string? Error { get; private set; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var udp = new UdpClient(AddressFamily.InterNetwork);
        try
        {
            udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            udp.Client.Bind(new IPEndPoint(IPAddress.Any, Port));
        }
        catch (SocketException e)
        {
            Error = e.Message;
            LogBindFailed(Port, e);
            return;
        }
        LogListening(Port);

        while (!stoppingToken.IsCancellationRequested)
        {
            UdpReceiveResult result;
            try
            {
                result = await udp.ReceiveAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException e)
            {
                // e.g. ICMP "port unreachable" echoes; keep listening.
                LogReceiveFailed(e);
                continue;
            }

            if (DeviceMessageParser.TryParse(result.Buffer, out var message))
            {
                var update = registry.Process(message, result.RemoteEndPoint.Address);
                if (update.IsNew) LogNewDevice(message.Id, result.RemoteEndPoint.Address);
                LogGravity(message.Id, message.Gravity.X, message.Gravity.Y, message.Gravity.Z);
            }
            else
            {
                LogInvalid(result.RemoteEndPoint);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Listening for devices on UDP port {Port}")]
    private partial void LogListening(int port);

    [LoggerMessage(Level = LogLevel.Error, Message = "Cannot listen on UDP port {Port}")]
    private partial void LogBindFailed(int port, Exception e);

    [LoggerMessage(Level = LogLevel.Warning, Message = "UDP receive failed")]
    private partial void LogReceiveFailed(Exception e);

    [LoggerMessage(Level = LogLevel.Information, Message = "Device {Id} found at {Address}")]
    private partial void LogNewDevice(string id, IPAddress address);

    [LoggerMessage(Level = LogLevel.Trace, Message = "Device {Id}: g = [{X:0.000}, {Y:0.000}, {Z:0.000}]")]
    private partial void LogGravity(string id, float x, float y, float z);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Ignored invalid datagram from {EndPoint}")]
    private partial void LogInvalid(IPEndPoint endPoint);
}
