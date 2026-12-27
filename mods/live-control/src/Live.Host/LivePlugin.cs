using System;
using System.IO;
using System.Linq;
using BepInEx;
using Live.Protocol;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Live.Host
{
    /// <summary>The part of the mod that stays loaded: it answers Claude and runs the tools on the game's own thread.</summary>
    [BepInPlugin("live.control", "Live control", "1.0.0")]
    [BepInProcess("Lethal Company.exe")]
    public sealed class LivePlugin : BaseUnityPlugin
    {
        private const string Instructions =
            "The running Lethal Company game, played by a bot through the game's own controls. "
            + "When no tool fits, get_value, set_value and call_function reach anything in the game by name.";

        private LiveSettings? _settings;

        private MainThread? _game;
        private ToolHost? _tools;
        private HttpServer? _server;

        private void Awake()
        {
            try
            {
                Background.Start();
                NothingOut.Close();
                _settings = LiveSettings.Load(Path.GetDirectoryName(Info.Location)!);
                SavesFolder.Use(_settings.SavesFolder);
            }
            catch (Exception e)
            {
                Logger.LogFatal($"The game is closed, as it could send something out, play on the player's saves or take the keyboard: {e}");
                System.Diagnostics.Process.GetCurrentProcess().Kill();
                return;
            }
            Logger.LogInfo($"Saves: {_settings.SavesFolder}");
            // The tools answer while another window is in front.
            Application.runInBackground = true;
            _game = new MainThread(this);
            _tools = new ToolHost(_settings.ToolsFolder);
            try
            {
                Logger.LogInfo($"Tools: {_tools.Reload()}");
            }
            catch (Exception e)
            {
                // The server still starts, so that reload_tools can load a repaired build.
                Logger.LogError($"The tools didn't load: {e}");
            }
            var mods = new[] { Paths.PluginPath, Paths.PatcherPluginPath }
                .Where(Directory.Exists)
                .SelectMany(folder => Directory.GetFiles(folder, "*.dll", SearchOption.AllDirectories))
                .Concat(_tools.LoadedFile == null ? new string[0] : new[] { _tools.LoadedFile })
                .ToArray();
            CountedGame.Now = new CountedGame(_settings.SavesFolder, CountedGame.BuildOf(mods), _tools.Commit, mods);
            var endpoint = new McpEndpoint("lethal-ai", Info.Metadata.Version.ToString(), Instructions, _tools.List, Call);
            _server = new HttpServer(_settings.Port, _settings.Token, endpoint, Health, Logger);
            _server.Start();
            Logger.LogInfo($"Listening on http://127.0.0.1:{_settings.Port}/mcp");
        }

        private void Update()
        {
            _game?.Drain();
            if (StartOfRound.Instance != null && StartOfRound.Instance.firingPlayersCutsceneRunning)
            {
                CountedGame.Now?.Fired();
            }
        }

        private void LateUpdate()
        {
            Background.Mute();
        }

        private void OnDestroy()
        {
            _server?.Dispose();
            _tools?.Unload();
        }

        private Answer Call(string name, JObject arguments)
        {
            return _game!.Run(() => _tools!.Call(name, arguments));
        }

        private string Health()
        {
            return new JObject
            {
                ["game"] = "Lethal Company",
                ["tools"] = _tools!.Count,
                ["loaded"] = _tools.Loaded,
                ["commit"] = _tools.Commit,
                ["counted"] = CountedGame.Now!.About?.DeepClone(),
                ["nothingOut"] = true,
                ["refused"] = NothingOut.Refused,
                ["background"] = Background.On,
                ["keptBehind"] = Background.Refused,
                ["gaveKeyboardBack"] = Background.GaveBack,
            }.ToString(Newtonsoft.Json.Formatting.None);
        }
    }
}
