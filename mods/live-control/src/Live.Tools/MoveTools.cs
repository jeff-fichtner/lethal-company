using System;
using System.Collections;
using System.Linq;
using Live.Protocol;
using UnityEngine;

namespace Live.Tools
{
    /// <summary>Single moves by hand, to try the bot's hands and feet out.</summary>
    public static class MoveTools
    {
        private static int _latest;

        [LiveTool("walk_to", "Walks to a place, over the walkable map or in a straight line.")]
        public static IEnumerator WalkTo(float x, float y, float z, float within = 0.6f, bool straight = false)
        {
            _ = Controls.Body;
            var end = new Outcome();
            var goal = new Vector3(x, y, z);
            var mine = ++_latest;
            yield return straight
                ? Moves.WalkStraight(goal, within, end)
                : Moves.WalkTo(goal, within, end, () => _latest == mine ? null : "another order came");
            yield return Told(end);
        }

        [LiveTool("look_at", "Turns the view to a place and keeps it there until stop or the next move.")]
        public static IEnumerator LookAt(float x, float y, float z)
        {
            _ = Controls.Body;
            var place = new Vector3(x, y, z);
            Controls.LookAt(place);
            yield return new WaitForSeconds(1f);
            yield return new Answer(new { offBy = Controls.OffTarget(place) });
        }

        [LiveTool("stop", "Ends the walk under way and lets go of every key.")]
        public static object Stop()
        {
            _latest++;
            Controls.LetGo();
            return new { at = StateTools.Round(Here.Feet) };
        }

        [LiveTool("use", "Uses a trigger of the game by its object's name: looks at it and presses or holds E. The player has to stand in reach.")]
        public static IEnumerator Use([Arg("The trigger's object name, or part of its tip")] string name, float seconds = 3)
        {
            _ = Controls.Body;
            var trigger = UnityEngine.Object
                .FindObjectsByType<InteractTrigger>(FindObjectsSortMode.None)
                .Where(t => t.name == name || (t.hoverTip != null && t.hoverTip.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0))
                .OrderBy(t => Vector3.Distance(t.transform.position, Here.Feet))
                .FirstOrDefault() ?? throw new ToolException($"There is no trigger named {name}");
            var used = false;
            UnityEngine.Events.UnityAction<GameNetcodeStuff.PlayerControllerB> mark = _ => used = true;
            trigger.onInteract.AddListener(mark);
            var end = new Outcome();
            yield return Moves.Use(trigger, () => used, end, seconds);
            trigger.onInteract.RemoveListener(mark);
            yield return Told(end);
        }

        [LiveTool("triggers", "The things in reach or near that E can be used on.")]
        public static object Triggers(float within = 6)
        {
            return UnityEngine.Object
                .FindObjectsByType<InteractTrigger>(FindObjectsSortMode.None)
                .Select(t => (trigger: t, far: Vector3.Distance(t.transform.position, Here.Feet)))
                .Where(t => t.far < within)
                .OrderBy(t => t.far)
                .Select(t => new { t.trigger.name, tip = t.trigger.hoverTip, t.far, at = StateTools.Round(t.trigger.transform.position), t.trigger.interactable, hold = t.trigger.holdInteraction ? t.trigger.timeToHold : 0, ladder = t.trigger.isLadder, withBothHandsFull = WalkableMap.WithBothHandsFull(t.trigger) });
        }

        [LiveTool("drop_all", "Puts down everything the player carries, one by one.")]
        public static IEnumerator DropAll()
        {
            _ = Controls.Body;
            var end = new Outcome();
            yield return Moves.DropAll(end);
            yield return Told(end);
        }

        private static Answer Told(Outcome end)
        {
            return new Answer(new { end.Ok, end.Why, at = StateTools.Round(Here.Feet), time = Here.ClockText() });
        }
    }
}
