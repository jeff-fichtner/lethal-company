using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Live.Protocol
{
    /// <summary>
    /// A counted game: from its first day on, only fair tools answer, on one save and one build. It is written into a file
    /// beside the saves, so it holds over a restart of the game, until a person takes that file away.
    /// </summary>
    public sealed class CountedGame
    {
        public const string FileName = "counted-game.json";

        private readonly string _file;
        private readonly string _build;
        private JObject? _written;
        private string? _spoiledBy;

        /// <param name="folder">The folder of the saves.</param>
        /// <param name="build">What tells this build of the mod from every other one.</param>
        public CountedGame(string folder, string build)
        {
            _file = Path.Combine(folder, FileName);
            _build = build;
            _written = File.Exists(_file) ? JObject.Parse(File.ReadAllText(_file)) : null;
        }

        /// <summary>The one of the running game; the host sets it before any tool can be called.</summary>
        public static CountedGame? Now { get; set; }

        public bool Locked => _written != null;

        public int? Save => (int?)_written?["save"];

        /// <summary>Tells one build from another: every library the game loads for the mods, by content.</summary>
        public static string BuildOf(params string[] files)
        {
            using var sha = SHA256.Create();
            var all = files
                .OrderBy(Path.GetFileName, StringComparer.Ordinal)
                .Select(f => $"{Path.GetFileName(f)} {Hash(sha, File.ReadAllBytes(f))}");
            return Hash(sha, Encoding.UTF8.GetBytes(string.Join("\n", all)));
        }

        public static string HashOf(string file)
        {
            using var sha = SHA256.Create();
            return Hash(sha, File.ReadAllBytes(file));
        }

        /// <summary>Why a tool can't be called now, or null when it can. A tool that isn't fair spoils an uncounted game for counting.</summary>
        public string? Refusal(string tool, bool fair)
        {
            if (_written == null)
            {
                _spoiledBy ??= fair ? null : tool;
                return null;
            }
            if ((string?)_written["build"] != _build)
            {
                return "This is a counted game, and it was begun on another build of the mod: no tool answers on this one";
            }
            return fair ? null : $"This is a counted game: {tool} stays shut";
        }

        /// <summary>Begins to count.</summary>
        /// <param name="save">The number of the save file played on.</param>
        /// <param name="notNew">What shows that the game on it isn't a new one, or null.</param>
        public void Begin(int save, string? notNew)
        {
            if (Locked)
            {
                throw new ToolException("This game is counted already");
            }
            if (_spoiledBy != null)
            {
                throw new ToolException($"{_spoiledBy} was called since the game started; close it, start it again and count before anything else");
            }
            if (notNew != null)
            {
                throw new ToolException($"Only a new game is counted: {notNew}");
            }
            _written = new JObject
            {
                ["save"] = save,
                ["build"] = _build,
                ["begun"] = Moment(),
                ["saved"] = null,
                ["loads"] = new JArray(),
            };
            Write();
        }

        /// <summary>Writes down that the save is opened again; refuses any other one.</summary>
        /// <param name="save">The number of the save file to open.</param>
        /// <param name="hash">What the file holds now.</param>
        public void Load(int save, string? hash)
        {
            if (_written == null)
            {
                return;
            }
            if (save != Save)
            {
                throw new ToolException($"The counted game is on save file {Save}");
            }
            ((JArray)_written["loads"]!).Add(new JObject
            {
                ["at"] = Moment(),
                // The game saves by itself too, so a file that differs is told, not refused.
                ["asLastSaved"] = hash != null && hash == (string?)_written["saved"],
            });
            Write();
        }

        /// <summary>Writes down what the save holds after it was saved.</summary>
        public void Saved(string hash)
        {
            if (_written == null)
            {
                return;
            }
            _written["saved"] = hash;
            Write();
        }

        private static string Moment()
        {
            return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        private static string Hash(SHA256 sha, byte[] bytes)
        {
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", string.Empty).ToLowerInvariant();
        }

        private void Write()
        {
            File.WriteAllText(_file, _written!.ToString(Formatting.Indented));
        }
    }
}
