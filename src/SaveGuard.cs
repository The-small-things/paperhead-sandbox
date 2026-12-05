using System;
using Cysharp.Threading.Tasks;
using HarmonyLib;

namespace PaperheadSandbox
{
    /// Once the sandbox has been used, nothing is written to the profile and nothing is
    /// sent to Steam until the game is restarted. This protects the campaign save.
    public static class SaveGuard
    {
        public static bool Locked { get; private set; }
        public static bool Verified { get; private set; }

        public static void Lock()
        {
            if (Locked) return;
            Locked = true;
            Plugin.Log.LogInfo("Save guard ON: saves, achievements and leaderboards blocked until restart.");
        }

        public static void Install(Harmony harmony)
        {
            try
            {
                var block = new HarmonyMethod(typeof(SaveGuard), nameof(Block));
                var blockTask = new HarmonyMethod(typeof(SaveGuard), nameof(BlockTask));
                var blockBool = new HarmonyMethod(typeof(SaveGuard), nameof(BlockBool));

                Patch(harmony, typeof(Progress.GameProfilesService), "Save", null, block);
                Patch(harmony, typeof(Progress.GameProfile), "Save", new[] { typeof(Progress.SaveType), typeof(string) }, block);
                Patch(harmony, typeof(Progress.GameProfile), "TryDeleteSave", null, blockBool);
                Patch(harmony, typeof(Steam), "UnlockAchievement", null, block);
                Patch(harmony, typeof(Steam), "ResetAllAchievements", null, block);
                Patch(harmony, typeof(Steam), "SubmitLevelTime", null, blockTask);
                Patch(harmony, typeof(Steam), "SubmitLevelScore", null, blockTask);
                Verified = true;
            }
            catch (Exception e)
            {
                Verified = false;
                Plugin.Log.LogError("Save guard could not be installed, sandbox is disabled: " + e);
                return;
            }

            // Gameplay patches are separate so a failure here never weakens the guard.
            Patches.Install(harmony);
        }

        private static void Patch(Harmony harmony, Type type, string name, Type[] args, HarmonyMethod prefix)
        {
            var method = AccessTools.Method(type, name, args);
            if (method == null) throw new MissingMethodException(type.FullName, name);
            harmony.Patch(method, prefix: prefix);
        }

        private static bool Block()
        {
            return !Locked;
        }

        private static bool BlockBool(ref bool __result)
        {
            if (!Locked) return true;
            __result = false;
            return false;
        }

        private static bool BlockTask(ref UniTask __result)
        {
            if (!Locked) return true;
            __result = UniTask.CompletedTask;
            return false;
        }
    }
}
