using System;
using System.Collections;
using System.Collections.Generic;
using Live.Protocol;
using UnityEngine;

namespace Live.Tools
{
    public static class TerminalTools
    {
        [LiveTool("terminal", "Walks to the ship's terminal, types commands into it and steps away again. Gives what the screen says after each: \"moons\", \"assurance; confirm\", \"company; confirm\".")]
        public static IEnumerator Type([Arg("The commands, separated by semicolons")] string commands)
        {
            _ = Controls.Body;
            var terminal = UnityEngine.Object.FindObjectOfType<Terminal>();
            var trigger = terminal.GetComponent<InteractTrigger>();
            var end = new Outcome();
            yield return Moves.WalkStraight(trigger.playerPositionNode.position, 0.5f, end);
            if (!end.Ok)
            {
                throw new ToolException($"Can't get to the terminal: {end.Why}");
            }
            yield return Moves.Use(trigger, () => terminal.terminalInUse, end);
            if (!end.Ok)
            {
                throw new ToolException($"Can't use the terminal: {end.Why}");
            }
            yield return new WaitForSeconds(1.5f);
            var screens = new List<object>();
            foreach (var part in commands.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var command = part.Trim();
                foreach (var letter in command)
                {
                    terminal.screenText.text += letter;
                    yield return null;
                }
                terminal.OnSubmit();
                yield return new WaitForSeconds(1f);
                screens.Add(new { command, screen = terminal.screenText.text.Trim() });
            }
            terminal.QuitTerminal();
            yield return new WaitForSeconds(0.5f);
            yield return new Answer(new { screens, orbiting = Here.Round.currentLevel.PlanetName, credits = terminal.groupCredits });
        }
    }
}
