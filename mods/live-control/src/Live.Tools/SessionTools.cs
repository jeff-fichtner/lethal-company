using System;
using System.Collections;
using System.IO;
using System.Linq;
using Live.Protocol;
using Live.Tools.Thinking;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Live.Tools
{
    public static class SessionTools
    {
        [LiveTool("start_session", "From the launch screen or the main menu: hosts a game on this machine only, without Steam, on one of the bot's own three save files.", Fair = true)]
        public static IEnumerator StartSession([Arg("Save file 1, 2 or 3")] int file = 1)
        {
            if (file < 1 || file > 3)
            {
                throw new ToolException("The save files are 1, 2 and 3");
            }
            if (StartOfRound.Instance != null)
            {
                throw new ToolException("A game is already running");
            }
            CountedGame.Now!.Open(file, File.Exists(new ES3Settings($"LCSaveFile{file}").FullPath));
            var launch = Object.FindObjectOfType<PreInitSceneScript>();
            if (launch != null)
            {
                launch.ChooseLaunchOption(online: false);
            }
            var skipped = false;
            var limit = Time.realtimeSinceStartup + 60;
            while (SceneManager.GetActiveScene().name != "MainMenu")
            {
                if (Time.realtimeSinceStartup > limit)
                {
                    throw new ToolException($"The main menu didn't come; the scene is {SceneManager.GetActiveScene().name}");
                }
                if (!skipped && Object.FindObjectOfType<InitializeGame>() != null)
                {
                    skipped = true;
                    yield return new WaitForSeconds(1f);
                    SceneManager.LoadScene("MainMenu");
                }
                yield return null;
            }
            yield return new WaitForSeconds(2f);
            var menu = Object.FindObjectOfType<MenuManager>();
            var manager = GameNetworkManager.Instance;
            if (!manager.disableSteam)
            {
                throw new ToolException("The game started in online mode; the bot only plays in LAN mode");
            }
            menu.LAN_HostSetLocal();
            manager.saveFileNum = file - 1;
            manager.currentSaveFileName = $"LCSaveFile{file}";
            manager.lobbyHostSettings = new HostSettings("Bot", false);
            manager.StartHost();
            limit = Time.realtimeSinceStartup + 60;
            while (StartOfRound.Instance == null || manager.localPlayerController == null || !manager.localPlayerController.isPlayerControlled)
            {
                if (Time.realtimeSinceStartup > limit)
                {
                    throw new ToolException("The ship didn't load within a minute");
                }
                yield return null;
            }
            yield return new WaitForSeconds(3f);
            // Nobody else is in the bot's game, and its voice chat would record this machine's microphone.
            StartOfRound.Instance.voiceChatModule.enabled = false;
            // Behind other windows, or with the screen asleep, the screen's rhythm comes a few times a second only, and the
            // game would wait for it at every frame.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            CountedGame.Now.Loaded(Holds());
            // The whole state holds the seed, which no player sees; a counted game tells how it stands with fair_run.
            yield return new Answer(CountedGame.Now.Locked ? new { hosted = file } : StateTools.Now());
        }

        /// <summary>What tells one state of the run from another.</summary>
        internal static string Holds()
        {
            var clock = Here.Clock;
            var credits = Object.FindObjectOfType<Terminal>().groupCredits;
            return $"{Here.Round.gameStats.daysSpent} days, {clock.quotaFulfilled} of {clock.profitQuota} sold, {clock.timesFulfilledQuota} quotas met, {clock.daysUntilDeadline} days left, {credits} credits, {Here.Stored.Count} pieces worth {Here.Stored.Sum(i => i.scrapValue)} aboard";
        }

        [LiveTool("save_game", "Saves the run now, as the game itself does it, into the file it was started from. In orbit only, as the game saves nowhere else.", Fair = true)]
        public static object SaveGame()
        {
            var round = Here.Round;
            var manager = GameNetworkManager.Instance;
            var refusal = Saving.Refusal(manager.isHostingGame, round.isChallengeFile, round.inShipPhase, round.beganLoadingNewLevel || RoundManager.Instance.dungeonIsGenerating);
            if (refusal != null)
            {
                throw new ToolException(refusal);
            }
            var file = new ES3Settings(manager.currentSaveFileName).FullPath;
            var began = DateTime.UtcNow;
            // Where the game fails halfway it only says so in its log, with the first half written.
            string? error = null;
            Application.logMessageReceived += Hear;
            try
            {
                manager.SaveGame();
            }
            finally
            {
                Application.logMessageReceived -= Hear;
            }
            if (error != null)
            {
                throw new ToolException($"The game reported an error while saving: {error}");
            }
            var written = File.Exists(file) && File.GetLastWriteTimeUtc(file) >= began.AddSeconds(-2);
            var credits = Object.FindObjectOfType<Terminal>().groupCredits;
            var saved = written ? ES3.Load("GroupCredits", manager.currentSaveFileName, -1) : -1;
            if (!written || saved != credits)
            {
                throw new ToolException($"The save failed: {(written ? $"it holds {saved} credits, the game {credits}" : "the file wasn't written")}. The game's log says why.");
            }
            CountedGame.Now!.Saved(Holds());
            return new { file = manager.currentSaveFileName, credits, quota = Here.Clock.profitQuota, daysLeft = Here.Clock.daysUntilDeadline, moon = round.currentLevel.PlanetName };

            void Hear(string text, string stack, LogType kind)
            {
                if (Saving.IsFailure(text))
                {
                    error ??= text;
                }
            }
        }
    }
}
