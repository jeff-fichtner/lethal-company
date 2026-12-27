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

        /// <summary>Every call that did something in the counted game, one a line.</summary>
        public const string CallsName = "counted-calls.txt";

        // What only shows how the game stands: open after its end as well, and not worth writing down.
        private static readonly string[] OnlyShow = { "fair_run", "fair_known", "screenshot" };

        // Behind the commit of a build with changes that no commit has.
        private const string NotCommitted = "-changed";

        private readonly string _file;
        private readonly string _calls;
        private readonly string _build;
        private readonly string _commit;
        private readonly string[] _mods;
        private JObject? _written;
        private string? _spoiledBy;
        private bool _newSave;

        /// <param name="folder">The folder of the saves.</param>
        /// <param name="build">What tells this build of the mod from every other one.</param>
        /// <param name="commit">The commit the mod was built from.</param>
        /// <param name="mods">The files of every mod in the game.</param>
        public CountedGame(string folder, string build, string commit, string[] mods)
        {
            _file = Path.Combine(folder, FileName);
            _calls = Path.Combine(folder, CallsName);
            _build = build;
            _commit = commit;
            _mods = mods;
            _written = File.Exists(_file) ? JObject.Parse(File.ReadAllText(_file)) : null;
        }

        /// <summary>The one of the running game; the host sets it before any tool can be called.</summary>
        public static CountedGame? Now { get; set; }

        public bool Locked => _written != null;

        public int? Save => (int?)_written?["save"];

        /// <summary>What the file says, or null when no game is counted.</summary>
        public JObject? About => _written;

        /// <summary>Tells one build from another: every library the game loads for the mods, by content.</summary>
        public static string BuildOf(params string[] files)
        {
            using var sha = SHA256.Create();
            var all = files
                .OrderBy(Path.GetFileName, StringComparer.Ordinal)
                .Select(f => $"{Path.GetFileName(f)} {Hash(sha, File.ReadAllBytes(f))}");
            return Hash(sha, Encoding.UTF8.GetBytes(string.Join("\n", all)));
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
            if (!fair)
            {
                return $"This is a counted game: {tool} stays shut";
            }
            return Ended && !OnlyShow.Contains(tool) ? "The crew of this counted game was fired: it is over" : null;
        }

        /// <summary>Writes down a call that is let through.</summary>
        public void Note(string tool, string arguments)
        {
            if (Locked && !OnlyShow.Contains(tool))
            {
                File.AppendAllText(_calls, $"{Moment()} {tool} {arguments}\n");
            }
        }

        /// <summary>Begins to count.</summary>
        /// <param name="save">The number of the save file played on.</param>
        /// <param name="run">The name of the run.</param>
        /// <param name="notNew">What shows that the game on it isn't a new one, or null.</param>
        public void Begin(int save, string run, string? notNew)
        {
            if (Locked)
            {
                throw new ToolException("This game is counted already");
            }
            if (_spoiledBy != null)
            {
                throw new ToolException($"{_spoiledBy} was called since the game started; close it, start it again and count before anything else");
            }
            if (!_newSave)
            {
                throw new ToolException("Only a new game is counted: start_session has to open a save that isn't there yet");
            }
            if (notNew != null)
            {
                throw new ToolException($"Only a new game is counted: {notNew}");
            }
            if (_commit.EndsWith(NotCommitted, StringComparison.Ordinal))
            {
                throw new ToolException("This build holds changes that no commit has: commit, publish and start the game again");
            }
            _written = new JObject
            {
                ["run"] = run,
                ["commit"] = _commit,
                ["mods"] = new JArray(_mods.Select(m => (object)Path.GetFileName(m))),
                ["save"] = save,
                ["build"] = _build,
                ["begun"] = Moment(),
                ["saved"] = null,
                ["loads"] = new JArray(),
                ["fired"] = null,
            };
            Write();
        }

        /// <summary>Before a save is opened: refuses any but the counted one.</summary>
        /// <param name="save">The number of the save file to open.</param>
        /// <param name="isThere">Whether the file is there already.</param>
        public void Open(int save, bool isThere)
        {
            if (Locked && save != Save)
            {
                throw new ToolException($"The counted game is on save file {Save}");
            }
            _newSave = !isThere;
        }

        /// <summary>Writes down that the save was opened again.</summary>
        /// <param name="holds">What the run holds then: days, quota, credits, scrap.</param>
        public void Loaded(string holds)
        {
            if (_written == null)
            {
                return;
            }
            ((JArray)_written["loads"]!).Add(new JObject
            {
                ["at"] = Moment(),
                ["holds"] = holds,
                ["asLastSaved"] = holds == (string?)_written["saved"],
            });
            Write();
        }

        /// <summary>Writes down what the run holds at a save.</summary>
        public void Saved(string holds)
        {
            if (_written == null)
            {
                return;
            }
            _written["saved"] = holds;
            Write();
        }

        /// <summary>The crew is fired, which ends the counted game.</summary>
        public void Fired()
        {
            if (_written == null || Ended)
            {
                return;
            }
            _written["fired"] = Moment();
            Write();
        }

        private bool Ended => _written?["fired"]?.Type == JTokenType.String;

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
