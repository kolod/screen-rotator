using System.Net;
using System.Numerics;
using Microsoft.Extensions.Time.Testing;
using ScreenRotator.Core.Devices;
using ScreenRotator.Core.Protocol;

namespace ScreenRotator.Core.Tests;

[TestClass]
public sealed class DeviceRegistryTests
{
    private static readonly IPAddress Address = IPAddress.Parse("192.168.1.42");

    [TestMethod]
    public void FirstMessageIsNew()
    {
        var registry = new DeviceRegistry(new FakeTimeProvider());
        Assert.IsTrue(registry.Process(new DeviceMessage("a", Vector3.UnitX), Address).IsNew);
        Assert.IsFalse(registry.Process(new DeviceMessage("a", Vector3.UnitX), Address).IsNew);
    }

    [TestMethod]
    public void KeepsLatestGravity()
    {
        var registry = new DeviceRegistry(new FakeTimeProvider());
        registry.Process(new DeviceMessage("a", Vector3.UnitX), Address);
        registry.Process(new DeviceMessage("a", Vector3.UnitY), Address);
        Assert.AreEqual(Vector3.UnitY, registry.Find("a")!.Gravity);
        Assert.IsNull(registry.Find("b"));
    }

    [TestMethod]
    public void RaisesEventForEveryMessage()
    {
        var registry = new DeviceRegistry(new FakeTimeProvider());
        var updates = new List<DeviceUpdate>();
        registry.DeviceUpdated += (_, u) => updates.Add(u);
        registry.Process(new DeviceMessage("a", Vector3.UnitX), Address);
        registry.Process(new DeviceMessage("a", Vector3.UnitX), Address);
        Assert.HasCount(2, updates);
    }

    [TestMethod]
    public void GoesOfflineWithoutMessages()
    {
        var time = new FakeTimeProvider();
        var registry = new DeviceRegistry(time);
        registry.Process(new DeviceMessage("a", Vector3.UnitX), Address);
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
        registry.Process(new DeviceMessage("b", Vector3.UnitX), Address);
        registry.Process(new DeviceMessage("a", Vector3.UnitX), Address);
        Assert.AreEqual("a,b", string.Join(",", registry.Devices.Select(d => d.Id)));
    }
}
