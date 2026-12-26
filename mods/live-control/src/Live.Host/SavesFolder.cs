using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Live.Host
{
    /// <summary>
    /// Sends the game's save library to a folder of this game's own. It keeps its folder in a read-only field,
    /// set when the library is first touched, so this has to run before the game loads anything.
    /// </summary>
    internal static class SavesFolder
    {
        /// <summary>What closed-game.ps1 calls the maker in the copy, so that Unity keeps its folder and settings apart from the player's.</summary>
        private const string BotCompany = "LethalBotRun";

        public static void Use(string folder)
        {
            if (Application.companyName != BotCompany)
            {
                throw new InvalidOperationException("This is not the copy closed-game.ps1 makes: it would share the player's settings");
            }
            Directory.CreateDirectory(folder);
            var path = folder.Replace('\\', '/').TrimEnd('/');
            var field = typeof(ES3).Assembly
                .GetType("ES3Internal.ES3IO", throwOnError: true)
                .GetField("persistentDataPath", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                ?? throw new MissingFieldException("ES3IO", "persistentDataPath");
            field.SetValue(null, path);

            var used = new ES3Settings("probe").FullPath;
            if (!used.StartsWith(path, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"The game would still save to {used}; the bot only plays on saves of its own");
            }
        }
    }
}
