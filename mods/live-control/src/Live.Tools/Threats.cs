using System.Collections.Generic;
using System.Linq;
using Live.Tools.Thinking;
using UnityEngine;

namespace Live.Tools
{
    /// <summary>
    /// How far to stay from each monster, by what it is doing. The distances come from Lethal Bots by T-Rizzle12
    /// (Apache 2.0), after Lethal Internship by Szumi57 (MIT); see CREDITS.md.
    /// </summary>
    internal static class Threats
    {
        /// <summary>When one of these is this close, the bot drops its plan and leaves. Null: not to be feared now.</summary>
        public static float? PanicRange(EnemyAI enemy)
        {
            var state = enemy.currentBehaviourStateIndex;
            switch (enemy)
            {
                case CrawlerAI _: return 20;
                case ForestGiantAI _: return 30;
                case ClaySurgeonAI _: return 15;
                case FlowermanAI _: return 10;
                case PufferAI _: return 2;
                case RedLocustBees _: return 10;
                case ButlerBeesEnemyAI _: return 20;
                case BaboonBirdAI _: return 10;
                case PumaAI _: return 10;
                case CadaverBloomAI _: return 20;
                case BushWolfEnemy _: return 15;
                case RadMechAI _: return state > 0 ? 30 : (float?)null;
                case CaveDwellerAI _: return state > 0 ? 30 : (float?)null;
                case JesterAI _: return state > 0 ? float.MaxValue : (float?)null;
                case MouthDogAI dog: return dog.suspicionLevel >= 9 ? 20 : 5;
                case CentipedeAI flea: return flea.clingingToPlayer != null ? float.MaxValue : state > 1 ? 15 : 1;
                case SpringManAI _: return state > 0 ? 20 : (float?)null;
                case ButlerEnemyAI _: return state == 2 ? 20 : (float?)null;
                case HoarderBugAI _: return state == 2 ? 20 : (float?)null;
                case MaskedPlayerEnemy _: return 15;
                case SandSpiderAI _: return state == 2 ? 20 : 5;
                case NutcrackerEnemyAI _: return state == 1 ? 25 : state == 2 ? 30 : 15;
                case GiantKiwiAI _: return state == 1 ? 8 : state == 2 ? 40 : 5;
                case SandWormAI worm: return worm.inEmergingState ? 20 : 10;
                case BlobAI _: return 10;
                default: return null;
            }
        }

        /// <summary>The distance ways keep from it.</summary>
        private static float? AvoidRange(EnemyAI enemy)
        {
            var state = enemy.currentBehaviourStateIndex;
            switch (enemy)
            {
                case ForestGiantAI _: return 40;
                case ClaySurgeonAI _: return 10;
                case FlowermanAI _: return 5;
                case RedLocustBees _: return 15;
                case ButlerBeesEnemyAI _: return 15;
                case RadMechAI _: return 40;
                case JesterAI _: return state > 0 ? (float?)null : 20;
                case MouthDogAI dog: return dog.suspicionLevel > 0 ? 30 : 20;
                case ButlerEnemyAI _: return 20;
                case SandWormAI _: return 15;
                case DocileLocustBeesAI _: return null;
                default: return PanicRange(enemy);
            }
        }

        /// <summary>The nearest monster close enough to run from, on the bot's side of the door and roughly on its storey.</summary>
        public static EnemyAI? Near(float part = 1f)
        {
            var me = Here.Me;
            return Here.Enemies
                .Where(e => e.isOutside != me.isInsideFactory)
                .Select(e => (enemy: e, range: PanicRange(e), far: Vector3.Distance(e.transform.position, me.transform.position)))
                .Where(t => t.range != null && t.far < t.range * part)
                .Where(t => t.far < 8 || t.range == float.MaxValue || t.enemy.targetPlayer == me || Sees(t.enemy))
                .OrderBy(t => t.far)
                .Select(t => t.enemy)
                .FirstOrDefault();
        }

        /// <summary>What ways should go around, on the bot's side of the door.</summary>
        public static List<Danger> Around()
        {
            if (Fair.Eyes.Open)
            {
                return Fair.Eyes.Dangers();
            }
            var inside = Here.Me.isInsideFactory;
            var dangers = new List<Danger>();
            foreach (var enemy in Here.Enemies)
            {
                var range = AvoidRange(enemy);
                if (range != null && enemy.isOutside != inside)
                {
                    dangers.Add(new Danger(enemy.enemyType.enemyName, Numbers(enemy.transform.position), Mathf.Min(range.Value, 25), 4));
                }
            }
            if (inside)
            {
                foreach (var (kind, at) in StateTools.Hazards())
                {
                    var radius = kind == "mine" ? 1.9f : kind == "spikes" ? 2.2f : 9f;
                    var weight = kind == "turret" ? 8f : 60f;
                    dangers.Add(new Danger(kind, Numbers(at), radius, weight));
                }
            }
            return dangers;
        }

        public static System.Numerics.Vector3 Numbers(Vector3 v)
        {
            return new System.Numerics.Vector3(v.x, v.y, v.z);
        }

        private static bool Sees(EnemyAI enemy)
        {
            var eye = enemy.eye != null ? enemy.eye.position : enemy.transform.position + Vector3.up;
            return !Physics.Linecast(eye, Here.Me.gameplayCamera.transform.position, Here.Round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }
    }
}
