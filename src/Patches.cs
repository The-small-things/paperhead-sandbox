using System;
using HarmonyLib;

namespace PaperheadSandbox
{
    public static class Patches
    {
        public static void Install(Harmony harmony)
        {
            Try(harmony, typeof(PPRHD_AI_Sensor), "Update", prefix: nameof(SensorUpdate));
            Try(harmony, typeof(PPRHD_AI_Health), "Damage", prefix: nameof(EnemyDamagePre), postfix: nameof(EnemyDamagePost));
            Try(harmony, typeof(PPRHD_WPN_Base), "BoostedWait", postfix: nameof(FireWait));
            Try(harmony, typeof(PPRHD_player_locomotion_rb), "FixedUpdate", postfix: nameof(PlayerFixed));
            Try(harmony, typeof(GameGlobal), "RestartLevel", prefix: nameof(Restart));
            Try(harmony, typeof(Controls.GameInput), "GetMovementInput", postfix: nameof(Movement));
        }

        private static void Try(Harmony harmony, Type type, string name, string prefix = null, string postfix = null)
        {
            try
            {
                var method = AccessTools.Method(type, name);
                if (method == null) throw new MissingMethodException(type.FullName, name);
                harmony.Patch(method,
                    prefix: prefix == null ? null : new HarmonyMethod(typeof(Patches), prefix),
                    postfix: postfix == null ? null : new HarmonyMethod(typeof(Patches), postfix));
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Could not patch " + type.Name + "." + name + ": " + e.Message);
            }
        }

        private static bool SensorUpdate(PPRHD_AI_Sensor __instance)
        {
            if (!Cheats.BlindEnemies) return true;
            __instance.IsPlayerDetected = false;
            __instance.DetectedObjects.Clear();
            return false;
        }

        private static void EnemyDamagePre(PPRHD_AI_Health __instance, out bool __state)
        {
            __state = __instance.Immortal;
            if (Cheats.InvincibleEnemies) __instance.Immortal = true;
        }

        private static void EnemyDamagePost(PPRHD_AI_Health __instance, bool __state)
        {
            if (Cheats.InvincibleEnemies) __instance.Immortal = __state;
        }

        private static void FireWait(ref float __result)
        {
            if (Cheats.NoCooldown) __result = Math.Min(__result, 0.05f);
        }

        private static void PlayerFixed(PPRHD_player_locomotion_rb __instance)
        {
            Cheats.DriveFlight(__instance);
        }

        private static void Movement(ref UnityEngine.Vector2 __result)
        {
            // Lets the self-test hold "forward" while still going through the game's own input locks.
            if (AutoTest.HoldForward) __result = UnityEngine.Vector2.up;
        }

        private static bool Restart()
        {
            // Restarting from the arena should come back to the arena, not to a campaign save.
            if (!Sandbox.Active || !Arena.Exists) return true;
            Sandbox.RequestArena();
            return false;
        }
    }
}
