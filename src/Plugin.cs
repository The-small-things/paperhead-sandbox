using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PaperheadSandbox
{
    [BepInPlugin("local.paperhead.sandbox", "Paperhead Sandbox", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Version = "1.0.0";
        public static ManualLogSource Log;
        public static ConfigEntry<HealthBarMode> HealthBars;
        public static ConfigEntry<float> UiScale;
        public static ConfigEntry<KeyCode> MenuKey;
        public static ConfigEntry<KeyCode> ArmKey;
        public static ConfigEntry<KeyCode> NoclipKey;
        public static ConfigEntry<string> ArenaHostLevel;
        public static ConfigEntry<float> ArenaLight;
        public static string DataDir;

        private static Controller _controller;

        private void Awake()
        {
            Log = Logger;
            MenuKey = Config.Bind("Keys", "Menu", KeyCode.F2, "Open the sandbox menu");
            ArmKey = Config.Bind("Keys", "SpawnerArm", KeyCode.F3, "Toggle the spawner arm");
            NoclipKey = Config.Bind("Keys", "Noclip", KeyCode.F4, "Toggle noclip while the sandbox is on");
            ArenaHostLevel = Config.Bind("Arena", "HostLevel", "ep1_lvl_1", "Level loaded underneath the empty arena");
            ArenaLight = Config.Bind("Arena", "SunLight", 3f, "Extra sun light used in the arena (HDRP lux)");
            HealthBars = Config.Bind("Interface", "HealthBars", HealthBarMode.SandboxOnly, "Floating enemy health bars: SandboxOnly, Always (also in normal play) or Off");
            UiScale = Config.Bind("Interface", "Scale", 1f, new ConfigDescription("Size of the sandbox menu and HUD", new AcceptableValueRange<float>(0.6f, 2f)));
            DataDir = System.IO.Path.Combine(Paths.ConfigPath, "PaperheadSandbox");
            System.IO.Directory.CreateDirectory(DataDir);

            SaveGuard.Install(new Harmony("local.paperhead.sandbox"));

            // The game may destroy BepInEx's own object, so the controller lives on a separate one.
            SceneManager.sceneLoaded += OnSceneLoaded;
            Log.LogInfo("Paperhead Sandbox loaded. Save guard ready: " + SaveGuard.Verified);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_controller == null)
            {
                var go = new GameObject("PaperheadSandbox");
                go.hideFlags = HideFlags.HideAndDontSave;
                Object.DontDestroyOnLoad(go);
                _controller = go.AddComponent<Controller>();
                Log.LogInfo("Controller created in scene " + scene.name);
            }
            if (mode == LoadSceneMode.Single)
                _controller.OnSceneChanged(scene.name);
        }
    }
}
