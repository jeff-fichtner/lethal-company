using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Save.Tools;

/// <summary>
/// JSON as the game's save library writes it. It puts a backslash before a slash, which JSON allows, and before a
/// curly quote, which JSON does not.
/// </summary>
internal static partial class GameText
{
    public static string ToJson(string text)
    {
        return EscapedCharacter().Replace(text, pair => pair.Value[1] is '“' or '”' ? pair.Value[1..] : pair.Value);
    }

    public static string Write(JToken token)
    {
        var text = new StringBuilder();
        Write(text, token);
        return text.ToString();
    }

    private static void Write(StringBuilder text, JToken token)
    {
        switch (token)
        {
            case JObject thing:
                WriteList(text, '{', '}', thing.Properties(), property =>
                {
                    WriteString(text, property.Name);
                    text.Append(':');
                    Write(text, property.Value);
                });
                break;
            case JArray list:
                WriteList(text, '[', ']', list, entry => Write(text, entry));
                break;
            case JValue { Type: JTokenType.String } value:
                WriteString(text, (string)value!);
                break;
            default:
                text.Append(token.ToString(Formatting.None));
                break;
        }
    }

    private static void WriteList<T>(StringBuilder text, char open, char close, IEnumerable<T> entries, Action<T> write)
    {
        text.Append(open);
        var first = true;
        foreach (var entry in entries)
        {
            if (!first)
            {
                text.Append(',');
            }
            first = false;
            write(entry);
        }
        text.Append(close);
    }

    private static void WriteString(StringBuilder text, string value)
    {
        text.Append('"');
        foreach (var c in value)
        {
            _ = c switch
            {
                '"' or '/' or '\\' or '“' or '”' => text.Append('\\').Append(c),
                '\b' => text.Append("\\b"),
                '\f' => text.Append("\\f"),
                '\n' => text.Append("\\n"),
                '\r' => text.Append("\\r"),
                '\t' => text.Append("\\t"),
                _ => text.Append(c),
            };
        }
        text.Append('"');
    }

    [GeneratedRegex(@"\\.", RegexOptions.Singleline)]
    private static partial Regex EscapedCharacter();
}
