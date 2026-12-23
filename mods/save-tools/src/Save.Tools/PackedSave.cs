using System.Security.Cryptography;
using System.Text;
using Live.Protocol;

namespace Save.Tools;

/// <summary>
/// How the game's save library (Easy Save 3) packs a file: 16 random bytes, then the text under AES-128 in
/// CBC mode. The key comes from the password and those 16 bytes, so the same bytes give the same file.
/// </summary>
public static class PackedSave
{
    public const int StartLength = 16;

    private const int KeyLength = 16;

    private const int KeyRounds = 100;

    /// <summary>The password every copy of the game uses; open save editors publish it.</summary>
    private const string Password = "lcslime14a5";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static (byte[] Start, string Text) Unpack(byte[] file, string name)
    {
        if (file.Length < StartLength * 2 || file.Length % StartLength != 0)
        {
            throw new ToolException($"{name} is not a save of this game: {file.Length} bytes is not a length its packing gives");
        }
        var start = file[..StartLength];
        try
        {
            using var aes = Cipher(start);
            var text = aes.DecryptCbc(file.AsSpan(StartLength), start);
            return (start, Utf8.GetString(text));
        }
        catch (Exception e) when (e is CryptographicException || e is DecoderFallbackException)
        {
            throw new ToolException($"{name} can't be unpacked: it is damaged, or not a save of this game");
        }
    }

    public static byte[] Pack(byte[] start, string text)
    {
        using var aes = Cipher(start);
        var packed = aes.EncryptCbc(Utf8.GetBytes(text), start);
        return [.. start, .. packed];
    }

    public static byte[] NewStart()
    {
        return RandomNumberGenerator.GetBytes(StartLength);
    }

    private static Aes Cipher(byte[] start)
    {
        var aes = Aes.Create();
        aes.Key = Rfc2898DeriveBytes.Pbkdf2(Password, start, KeyRounds, HashAlgorithmName.SHA1, KeyLength);
        return aes;
    }
}
