using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Live.Protocol;
using Newtonsoft.Json.Linq;

namespace Live.Host
{
    /// <summary>
    /// Holds the tools in use and swaps them while the game runs. The library is read into memory, so a
    /// new build can be written beside it, and each build has its own assembly name, because the game's
    /// runtime gives back the library it already has when a name comes a second time.
    /// </summary>
    internal sealed class ToolHost
    {
        private readonly string _folder;
        private ToolCatalog? _tools;

        public ToolHost(string folder)
        {
            _folder = folder;
        }

        public string? Loaded { get; private set; }

        /// <summary>The library the tools in use came from.</summary>
        public string? LoadedFile { get; private set; }

        /// <summary>The commit the tools in use were built from, as publish.ps1 writes it into them.</summary>
        public string Commit { get; private set; } = "none";

        public int Count => _tools?.Count ?? 0;

        /// <summary>Loads the newest build of the tools. When that fails, the ones in use stay.</summary>
        public JObject Reload()
        {
            var file = new DirectoryInfo(_folder)
                .GetFiles("Live.Tools*.dll")
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .FirstOrDefault() ?? throw new FileNotFoundException($"There are no tools in {_folder}. publish.ps1 puts them there.");
            if (_tools != null && Path.GetFileNameWithoutExtension(file.Name) == Loaded)
            {
                // The runtime gives the same library back, whose parts were just put away.
                return new JObject { ["loaded"] = Loaded, ["tools"] = _tools.Count, ["note"] = "This is the newest build, and it was loaded already" };
            }
            var symbols = Path.ChangeExtension(file.FullName, ".pdb");
            var assembly = File.Exists(symbols)
                ? Assembly.Load(File.ReadAllBytes(file.FullName), File.ReadAllBytes(symbols))
                : Assembly.Load(File.ReadAllBytes(file.FullName));
            var tools = ToolCatalog.From(assembly);
            _tools?.Unload();
            _tools = tools;
            Loaded = assembly.GetName().Name;
            LoadedFile = file.FullName;
            Commit = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "none";
            return new JObject { ["loaded"] = Loaded, ["tools"] = tools.Count };
        }

        public JArray List()
        {
            var list = Current().List();
            list.Add(new JObject
            {
                ["name"] = "reload_tools",
                ["description"] = "Loads the newest build of these tools into the running game, without a restart. The old ones go when the new ones are in.",
                ["inputSchema"] = new JObject { ["type"] = "object", ["properties"] = new JObject() },
            });
            return list;
        }

        public object? Call(string name, JObject arguments)
        {
            if (name != "reload_tools")
            {
                return Current().Call(name, arguments, CountedGame.Now);
            }
            var refusal = CountedGame.Now?.Refusal(name, fair: false);
            return refusal == null ? new Answer(Reload()) : throw new ToolException(refusal);
        }

        public void Unload()
        {
            _tools?.Unload();
            _tools = null;
        }

        private ToolCatalog Current()
        {
            return _tools ?? throw new ToolException("No tools are loaded; the game's BepInEx log says why. reload_tools tries again.");
        }
    }
}
