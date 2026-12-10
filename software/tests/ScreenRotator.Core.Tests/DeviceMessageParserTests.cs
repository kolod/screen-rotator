using System.Text;
using ScreenRotator.Core;
using ScreenRotator.Core.Protocol;

namespace ScreenRotator.Core.Tests;

[TestClass]
public sealed class DeviceMessageParserTests
{
    private static bool Parse(string json, out DeviceMessage? message) =>
        DeviceMessageParser.TryParse(Encoding.UTF8.GetBytes(json), out message);

    [TestMethod]
    public void ParsesFirmwareMessage()
    {
        Assert.IsTrue(Parse("""{"id":"screen-rotator-b9c4","rotation":90}""", out var message));
        Assert.AreEqual(new DeviceMessage("screen-rotator-b9c4", Rotation.Portrait), message);
    }

    [TestMethod]
    public void IgnoresUnknownProperties()
    {
        Assert.IsTrue(Parse("""{"version":"0.3","id":"a","extra":{"x":[1,2]},"rotation":270}""", out var message));
        Assert.AreEqual(Rotation.PortraitFlipped, message!.Rotation);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("not json")]
    [DataRow("[1,2]")]
    [DataRow("""{"rotation":90}""")]                      // no id
    [DataRow("""{"id":"","rotation":90}""")]              // empty id
    [DataRow("""{"id":"a"}""")]                           // no rotation
    [DataRow("""{"id":"a","rotation":-1}""")]             // unknown rotation
    [DataRow("""{"id":"a","rotation":45}""")]
    [DataRow("""{"id":"a","rotation":"90"}""")]           // string, not number
    [DataRow("""{"id":42,"rotation":90}""")]
    [DataRow("""{"id":"a","rotation":90""")]              // truncated
    public void RejectsInvalidMessages(string json)
    {
        Assert.IsFalse(Parse(json, out var message));
        Assert.IsNull(message);
    }

    [TestMethod]
    public void RejectsOversizedId()
    {
        var id = new string('x', DeviceMessageParser.MaxIdLength + 1);
        Assert.IsFalse(Parse($$"""{"id":"{{id}}","rotation":0}""", out _));
    }
}
