using System.Numerics;
using System.Text;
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
        Assert.IsTrue(Parse("""{"id":"screen-rotator-b9c4","g":[-0.922,-0.367,-0.122]}""", out var message));
        Assert.AreEqual("screen-rotator-b9c4", message!.Id);
        Assert.AreEqual(new Vector3(-0.922f, -0.367f, -0.122f), message.Gravity);
    }

    [TestMethod]
    public void IgnoresUnknownProperties()
    {
        Assert.IsTrue(Parse("""{"version":"0.3","id":"a","extra":{"x":[1,2]},"g":[0,1,0],"rotation":90}""", out var message));
        Assert.AreEqual(Vector3.UnitY, message!.Gravity);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("not json")]
    [DataRow("[1,2]")]
    [DataRow("""{"g":[0,1,0]}""")]                  // no id
    [DataRow("""{"id":"","g":[0,1,0]}""")]          // empty id
    [DataRow("""{"id":"a"}""")]                     // no gravity
    [DataRow("""{"id":"a","rotation":90}""")]       // old firmware
    [DataRow("""{"id":"a","g":[0,1]}""")]           // two axes
    [DataRow("""{"id":"a","g":[0,1,0,0]}""")]       // four axes
    [DataRow("""{"id":"a","g":[0,"1",0]}""")]       // string, not number
    [DataRow("""{"id":"a","g":[0,9,0]}""")]         // beyond the sensor range
    [DataRow("""{"id":"a","g":[0,1e40,0]}""")]      // not a finite float
    [DataRow("""{"id":42,"g":[0,1,0]}""")]
    [DataRow("""{"id":"a","g":[0,1,0]""")]          // truncated
    public void RejectsInvalidMessages(string json)
    {
        Assert.IsFalse(Parse(json, out var message));
        Assert.IsNull(message);
    }

    [TestMethod]
    public void RejectsOversizedId()
    {
        var id = new string('x', DeviceMessageParser.MaxIdLength + 1);
        Assert.IsFalse(Parse($$"""{"id":"{{id}}","g":[0,1,0]}""", out _));
    }
}
