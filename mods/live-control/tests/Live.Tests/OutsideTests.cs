using Live.Host.Thinking;

namespace Live.Tests;

public class OutsideTests
{
    [Theory]
    [InlineData("https://cdp.cloud.unity3d.com/v1/events")]
    [InlineData("http://192.168.1.5/")]
    [InlineData("ftp://files.example/list")]
    [InlineData("http://localhost.example/")]
    [InlineData(@"\\server\share\sound.wav")]
    [InlineData("file://server/share/sound.wav")]
    public void AnotherMachine_IsOutside(string address)
    {
        Assert.True(Outside.Is(new Uri(address)));
    }

    [Theory]
    [InlineData("file:///C:/mods/sound.wav")]
    [InlineData(@"C:\mods\sound.wav")]
    [InlineData("http://127.0.0.1:8897/health")]
    [InlineData("http://localhost/")]
    [InlineData("http://[::1]/")]
    public void ThisMachine_IsNot(string address)
    {
        Assert.False(Outside.Is(new Uri(address)));
    }
}
