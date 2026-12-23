using System.Diagnostics;
using Newtonsoft.Json.Linq;

namespace Save.Tests;

/// <summary>The server as a client runs it: a program of its own, over standard input and output.</summary>
public sealed class ServerTests : IDisposable
{
    private readonly MadeUp _made = new();

    public void Dispose()
    {
        _made.Dispose();
    }

    [Fact]
    public async Task AnEdit_FromListToCopy()
    {
        var save = _made.Put().Path;
        using var server = Start(_made.Copies);
        var tools = await Ask(server, "tools/list", new { });
        Assert.Equal(["edit_save", "list_saves", "names", "read_save"], tools["tools"]!.Select(t => (string?)t["name"]));

        var listed = await Call(server, "list_saves", new { });
        Assert.Equal(save, (string?)listed[0]!["save"]);

        var edit = await Call(server, "edit_save", new { save, credits = 5000, addItems = new[] { new { item = "Mug", value = 60 } } });
        Assert.Equal(603, (int)edit["Changed"]!.Single(c => (string?)c["Key"] == "GroupCredits")["Old"]!);

        var copy = await Call(server, "read_save", new { save = (string?)edit["Copy"] });
        Assert.Equal(5000, (int)copy["credits"]!);
        Assert.Equal("Mug (worth 60)", (string?)copy["items"]![4]!["item"]);

        var refusal = await Ask(server, "tools/call", new { name = "edit_save", arguments = new { save, moon = "Endor" } });
        Assert.True((bool)refusal["isError"]!);

        foreach (var arguments in new object[] { new { save, credits = 4999.6 }, new { save, credits = true }, new { save, removeItems = new[] { 0.6 } } })
        {
            refusal = await Ask(server, "tools/call", new { name = "edit_save", arguments });
            Assert.Contains("whole number", (string?)refusal["content"]![0]!["text"]);
        }

        var all = await Call(server, "read_save", new { save, all = true });
        Assert.Equal("3.34631729", all["values"]!["shipGrabbableItemPos"]![0]!["x"]!.ToString(Newtonsoft.Json.Formatting.None));

        server.StandardInput.Close();
        await server.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, server.ExitCode);
    }

    [Fact]
    public async Task WithoutItsFolders_ItStopsAndSaysWhichSetting()
    {
        using var server = Start("");
        var said = await server.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await server.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, server.ExitCode);
        Assert.Contains("LC_SAVE_COPIES is not set", said);
    }

    private Process Start(string copies)
    {
        var start = new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "Save.Tools.dll")])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.Environment["LC_SAVES"] = _made.Saves;
        start.Environment["LC_SAVE_COPIES"] = copies;
        return Process.Start(start)!;
    }

    private static async Task<JToken> Call(Process server, string name, object arguments)
    {
        var result = await Ask(server, "tools/call", new { name, arguments });
        var text = (string)result["content"]![0]!["text"]!;
        Assert.True(result["isError"] == null, text);
        return JToken.Parse(text);
    }

    private static async Task<JToken> Ask(Process server, string method, object parameters)
    {
        var message = new JObject { ["jsonrpc"] = "2.0", ["id"] = 1, ["method"] = method, ["params"] = JObject.FromObject(parameters) };
        await server.StandardInput.WriteLineAsync(message.ToString(Newtonsoft.Json.Formatting.None));
        var reply = await server.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken);
        return JObject.Parse(reply!)["result"]!;
    }
}
