using System.Linq;
using UnityEngine;

namespace PaperheadSandbox
{
    /// Whether the sandbox is on in the current level, and pending requests to open the arena.
    public static class Sandbox
    {
        public static bool Active { get; private set; }

        private static string _pendingLevel;
        private static float _readySince = -1f;
        private static bool _leftOldScene;

        public static bool Enable()
        {
            if (Active) return true;
            if (!SaveGuard.Verified || !Game.InLevel) return false;
            SaveGuard.Lock();
            Active = true;
            if (Cheats.Enabled) Cheats.God = true;
            Catalog.Invalidate();
            Game.Message("SANDBOX ON");
            Plugin.Log.LogInfo("Sandbox enabled in " + Game.SceneName);
            return true;
        }

        public static void RequestArena()
        {
            if (!SaveGuard.Verified) return;
            var global = Game.Global;
            if (global == null) return;
            var level = Plugin.ArenaHostLevel.Value;
            SaveGuard.Lock();
            _pendingLevel = level;
            _readySince = -1f;
            _leftOldScene = false;
            var profiles = Game.Resolve<Progress.IGameProfilesService>();
            int difficulty = profiles != null && profiles.Current != null ? (int)profiles.Current.CurrentDifficulty : 0;
            Plugin.Log.LogInfo("Loading arena on top of " + level);
            global.LoadLevel(level, difficulty);
        }

        public static void RequestLevel(string level)
        {
            if (!SaveGuard.Verified) return;
            var global = Game.Global;
            if (global == null) return;
            SaveGuard.Lock();
            _pendingLevel = null;
            _pendingPlainLevel = level;
            _readySince = -1f;
            _leftOldScene = false;
            var profiles = Game.Resolve<Progress.IGameProfilesService>();
            int difficulty = profiles != null && profiles.Current != null ? (int)profiles.Current.CurrentDifficulty : 0;
            global.LoadLevel(level, difficulty);
        }

        private static string _pendingPlainLevel;
        private const int RestoreSlot = 0;
        private static bool _restoreLayout;
        private static Cheats.Snapshot _restoreCheats;

        /// Reloads the current arena or level, keeping what was built and which cheats were on.
        public static void Restart()
        {
            _restoreLayout = Layouts.Save(RestoreSlot) > 0;
            _restoreCheats = Cheats.Capture();
            if (Arena.Exists) RequestArena();
            else RequestLevel(Game.SceneName);
        }

        private static void RestoreAfterRestart()
        {
            if (_restoreCheats != null) Cheats.Apply(_restoreCheats);
            _restoreCheats = null;
            if (!_restoreLayout) return;
            _restoreLayout = false;
            Plugin.Log.LogInfo("After restart: " + Layouts.Load(RestoreSlot));
        }

        public static void OnSceneChanged(string scene)
        {
            Active = false;
            Cheats.Reset();
            Arena.Dispose();
            SandboxObject.All.Clear();
            Catalog.Invalidate();
            _readySince = -1f;
            _leftOldScene = true;
            if (scene == "Main_Menu")
            {
                _restoreLayout = false;
                _restoreCheats = null;
                _pendingLevel = null;
                _pendingPlainLevel = null;
            }
        }

        /// Waits for a requested level to be fully playable, then switches the sandbox on.
        public static void Tick()
        {
            var wanted = _pendingLevel ?? _pendingPlainLevel;
            if (wanted == null || !_leftOldScene || Game.SceneName != wanted || !Game.Playing)
            {
                _readySince = -1f;
                return;
            }
            if (_readySince < 0f) _readySince = Time.realtimeSinceStartup;
            if (Time.realtimeSinceStartup - _readySince < 1.5f) return;

            bool arena = _pendingLevel != null;
            _pendingLevel = null;
            _pendingPlainLevel = null;
            if (!Enable()) return;
            if (arena) OpenArena();
            RestoreAfterRestart();
        }

        public static void OpenArena()
        {
            if (!Enable()) return;
            StopLevel();
            Arena.Build();
            Catalog.Invalidate();
        }

        /// Quietens the level underneath so it does not interfere with the arena.
        public static void StopLevel()
        {
            Cheats.StopLevelSpawners();
            int triggers = 0;
            foreach (var trigger in Object.FindObjectsOfType<PPRHD_Trigger>())
            {
                trigger.gameObject.SetActive(false);
                triggers++;
            }
            int enemies = 0;
            foreach (var agent in Object.FindObjectsOfType<AI.Agents.AIAgent>().ToList())
            {
                if (agent.GetComponent<SandboxObject>() != null) continue;
                agent.gameObject.SetActive(false);
                enemies++;
            }
            var music = Game.Resolve<IGameMusic>();
            if (music != null) music.Stop();
            Plugin.Log.LogInfo("Level quietened: " + triggers + " triggers, " + enemies + " enemies switched off");
        }
    }
}
