using System.Net;
using Microsoft.Extensions.Time.Testing;
using ScreenRotator.Core;
using ScreenRotator.Core.Devices;
using ScreenRotator.Core.Protocol;

namespace ScreenRotator.Core.Tests;

[TestClass]
public sealed class DeviceRegistryTests
{
    private static readonly IPAddress Address = IPAddress.Parse("192.168.1.42");

    [TestMethod]
    public void FirstMessageIsNewAndChangesRotation()
    {
        var registry = new DeviceRegistry(new FakeTimeProvider());
        var update = registry.Process(new DeviceMessage("a", Rotation.Landscape), Address);
        Assert.IsTrue(update.IsNew);
        Assert.IsTrue(update.RotationChanged);
    }

    [TestMethod]
    public void HeartbeatWithSameRotationIsNotAChange()
    {
        var registry = new DeviceRegistry(new FakeTimeProvider());
        registry.Process(new DeviceMessage("a", Rotation.Landscape), Address);
        var update = registry.Process(new DeviceMessage("a", Rotation.Landscape), Address);
        Assert.IsFalse(update.IsNew);
        Assert.IsFalse(update.RotationChanged);
    }

    [TestMethod]
    public void NewRotationIsAChange()
    {
        var registry = new DeviceRegistry(new FakeTimeProvider());
        registry.Process(new DeviceMessage("a", Rotation.Landscape), Address);
        var update = registry.Process(new DeviceMessage("a", Rotation.Portrait), Address);
        Assert.IsTrue(update.RotationChanged);
        Assert.AreEqual(Rotation.Portrait, registry.Devices.Single().Rotation);
    }

    [TestMethod]
    public void RaisesEventForEveryMessage()
    {
        var registry = new DeviceRegistry(new FakeTimeProvider());
        var updates = new List<DeviceUpdate>();
        registry.DeviceUpdated += (_, u) => updates.Add(u);
        registry.Process(new DeviceMessage("a", Rotation.Landscape), Address);
        registry.Process(new DeviceMessage("a", Rotation.Landscape), Address);
        Assert.HasCount(2, updates);
    }

    [TestMethod]
    public void GoesOfflineWithoutMessages()
    {
        var time = new FakeTimeProvider();
        var registry = new DeviceRegistry(time);
        registry.Process(new DeviceMessage("a", Rotation.Landscape), Address);
        var device = registry.Devices.Single();

        time.Advance(DeviceRegistry.OfflineAfter - TimeSpan.FromSeconds(1));
        Assert.IsTrue(registry.IsOnline(device));
        time.Advance(TimeSpan.FromSeconds(2));
        Assert.IsFalse(registry.IsOnline(device));
    }

    [TestMethod]
    public void ListsDevicesSortedById()
    {
        var registry = new DeviceRegistry(new FakeTimeProvider());
        registry.Process(new DeviceMessage("b", Rotation.Landscape), Address);
        registry.Process(new DeviceMessage("a", Rotation.Landscape), Address);
        Assert.AreEqual("a,b", string.Join(",", registry.Devices.Select(d => d.Id)));
    }
}
