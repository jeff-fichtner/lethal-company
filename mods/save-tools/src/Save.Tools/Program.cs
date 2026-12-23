using System.Text;
using Save.Tools;

// An MCP server over standard input and output: one message a line, answers the same way.
SaveSettings settings;
try
{
    settings = SaveSettings.Load(Environment.GetEnvironmentVariable);
}
catch (InvalidOperationException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
using var input = new StreamReader(Console.OpenStandardInput(), utf8);
using var output = new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true, NewLine = "\n" };
var endpoint = ToolSet.Endpoint(settings);
while (input.ReadLine() is string line)
{
    if (line.Length > 0 && endpoint.Handle(line) is string reply)
    {
        output.WriteLine(reply);
    }
}
return 0;
