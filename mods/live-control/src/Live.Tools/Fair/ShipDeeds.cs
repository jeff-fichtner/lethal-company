using System;
using System.Collections;
using System.Linq;
using Live.Protocol;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Live.Tools.Fair
{
    /// <summary>What a player does aboard: fly somewhere, land, take off, buy.</summary>
    public static class ShipDeeds
    {
        [LiveTool("fair_ship", "Works the ship as a player does: fly (to a moon), land, take_off, or type (commands into the terminal).", Fair = true)]
        public static IEnumerator Work([Arg("fly, land, take_off or type")] string act, string moon = "", string commands = "")
        {
            _ = Controls.Body;
            switch (act)
            {
                case "fly":
                    var name = moon.Equals("company", StringComparison.OrdinalIgnoreCase) ? "gordion" : moon;
                    if (Orbits())
                    {
                        yield return new Answer(new { Here.Round.currentLevel.PlanetName });
                        yield break;
                    }
                    var typing = TerminalTools.Type($"{moon}; confirm");
                    object? told = null;
                    while (typing.MoveNext())
                    {
                        told = typing.Current;
                        if (!(told is Answer))
                        {
                            yield return told;
                        }
                    }
                    var until = Time.time + 30;
                    while (Time.time < until && (!Orbits() || Here.Round.travellingToNewLevel))
                    {
                        yield return null;
                    }
                    if (!Orbits())
                    {
                        throw new ToolException($"The ship didn't fly to {moon}");
                    }
                    yield return new Answer(new { Here.Round.currentLevel.PlanetName });
                    break;

                    bool Orbits()
                    {
                        return Here.Round.currentLevel.PlanetName.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                case "land":
                case "take_off":
                    var lever = Object.FindObjectOfType<StartMatchLever>();
                    var trigger = lever.triggerScript;
                    var end = new Outcome();
                    var before = StateTools.Phase(Here.Round);
                    var stand = trigger.transform.position + ((Here.Round.middleOfShipNode.position - trigger.transform.position).normalized * 1.3f);
                    yield return Moves.WalkStraight(new Vector3(stand.x, Here.Feet.y, stand.z), 0.5f, end);
                    for (var tries = 0; tries < 4 && StateTools.Phase(Here.Round) == before; tries++)
                    {
                        yield return Moves.Use(trigger, () => StateTools.Phase(Here.Round) != before, end, 5);
                    }
                    if (!end.Ok)
                    {
                        throw new ToolException($"The lever wasn't pulled: {end.Why}");
                    }
                    yield return new Answer(new { phase = StateTools.Phase(Here.Round) });
                    break;
                case "type":
                    yield return TerminalTools.Type(commands);
                    break;
                default:
                    throw new ToolException("act is fly, land, take_off or type");
            }
        }
    }
}
