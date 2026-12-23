using System.Collections;
using Live.Protocol;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Live.Tools
{
    public static class SessionTools
    {
        [LiveTool("start_session", "From the launch screen or the main menu: hosts a game on this machine only, without Steam, on one of the bot's own three save files.")]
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
            yield return new Answer(StateTools.Now());
        }
    }
}
