#nullable enable
namespace Live.Tools.Thinking
{
    /// <summary>Names of keys as a caller writes them.</summary>
    public static class KeyNames
    {
        /// <summary>
        /// The keyboard's own name for a key: a digit is Digit1. Null for what is no name, as another number would be
        /// taken for a key's place in the list.
        /// </summary>
        public static string? Of(string key)
        {
            if (key.Length == 1 && key[0] >= '0' && key[0] <= '9')
            {
                return "Digit" + key;
            }
            return key.Length > 0 && char.IsLetter(key[0]) ? key : null;
        }
    }
}
