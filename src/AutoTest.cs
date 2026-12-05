using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace PaperheadSandbox
{
    /// Developer self-test. Does nothing unless a file called autotest.flag exists in the data folder
    /// when the game starts; the file is removed immediately so it only ever runs once.
    public static class AutoTest
    {
        private const int TestSlot = 99;
        private static bool _checked, _running;
        public static bool HoldForward { get; private set; }
        public static bool Running => _running;
        private static int _step, _sub, _objectsBefore;
        private static Characters.CharacterType _characterBefore;
        private static float _at, _deadline;
        private static Vector3 _start;
        private static AI.Agents.AIAgent _moved;
        private static readonly List<string> Errors = new List<string>();

        public static void Tick()
        {
            if (!_checked)
            {
                _checked = true;
                var flag = Path.Combine(Plugin.DataDir, "autotest.flag");
                if (!File.Exists(flag)) return;
                File.Delete(flag);
                _running = true;
                _deadline = Time.realtimeSinceStartup + 330f;
                Application.logMessageReceived += OnLog;
                Log("started");
            }
            if (!_running) return;
            if (Time.realtimeSinceStartup > _deadline) { Log("TIMEOUT at step " + _step + " scene " + Game.SceneName); Finish(); return; }
            if (Time.realtimeSinceStartup < _at) return;
            try { PassContinuePrompt(); Run(); }
            catch (Exception e) { Log("FAILED at step " + _step + ": " + e); Finish(); }
        }

        private static void Run()
        {
            var controller = UnityEngine.Object.FindObjectsOfType<Controller>().FirstOrDefault()
                             ?? Resources.FindObjectsOfTypeAll<Controller>().FirstOrDefault();
            switch (_step)
            {
                case 0:
                    var states = Game.States;
                    if (Game.SceneName != "Main_Menu" || states == null || !states.IsIn<StateMachine.States.MainMenuState>()) return;
                    Next(5f);
                    break;
                case 1:
                    controller.SetMenu(true);
                    Next(1.5f);
                    break;
                case 2:
                    Shot("menu");
                    Next(1.5f);
                    break;
                case 3:
                    controller.SetMenu(false);
                    Sandbox.RequestArena();
                    Next(3f);
                    break;
                case 4:
                    if (!Sandbox.Active || !Arena.Exists) return;
                    if (!Walk("on arrival")) return;
                    Arena.Return();
                    Next(4f);
                    break;
                case 5:
                    Log("catalog: " + string.Join(", ", Catalog.Categories.Select(c => c + "=" + Catalog.In(c).Count).ToArray()));
                    var player = Game.Player;
                    Log("player height above arena floor: " + (player.transform.position.y - Arena.Origin.y).ToString("0.00"));
                    var basePoint = Arena.SpawnPoint + Vector3.forward * 12f;
                    basePoint.y = Arena.Origin.y;
                    Spawn(Catalog.Blocks, "wall", basePoint + new Vector3(-9, 2.5f, 6));
                    Spawn(Catalog.Blocks, "ramp", basePoint + new Vector3(9, 2f, 6));
                    Spawn(Catalog.Blocks, "crate", basePoint + new Vector3(-3, 3f, 0));
                    Spawn(Catalog.Objects, PPRHD_SpawnableObjects.ExplosiveBarrel.ToString(), basePoint + new Vector3(4, 1f, 0));
                    Spawn(Catalog.Enemies, PPRHD_EnemyType.Zombie.ToString(), basePoint + new Vector3(0, 0.1f, 8));
                    Spawn(Catalog.Enemies, PPRHD_EnemyType.Shooter.ToString(), basePoint + new Vector3(3, 0.1f, 8));
                    Spawn(Catalog.Pickups, PPRHD_ItemPickupType.health.ToString(), basePoint + new Vector3(2, 0.8f, -2));
                    Cheats.GiveAllWeapons();
                    Cheats.InfiniteAmmo = Cheats.InfiniteResources = Cheats.NoCooldown = Cheats.BlindEnemies = true;
                    Game.FaceNorth();
                    Next(5f);
                    break;
                case 6:
                    foreach (var o in SandboxObject.All.Where(o => o != null))
                    {
                        NavMeshHit hit;
                        bool nav = NavMesh.SamplePosition(o.transform.position, out hit, 2f, -1);
                        Log("object " + o.Category + "/" + o.Id + " at " + (o.transform.position - Arena.Origin).ToString("0.0") + " nearNavmesh=" + nav);
                    }
                    // Knock a chunk off one enemy so the health bar's damage segment shows up.
                    var hurt = Enemies().FirstOrDefault();
                    if (hurt != null) hurt.Health.Damage(new PPRHD_Damage(hurt.Health.HealthAmountMax * 0.4f, Vector3.zero, Vector3.zero, 0f, null, null));
                    Shot("arena");
                    Next(2f);
                    break;
                case 7:
                    // Enemies should walk to the player on the runtime navmesh.
                    Cheats.BlindEnemies = false;
                    foreach (var a in Enemies()) a.Sensor.IsPlayerDetected = true;
                    _start = Enemies().Select(a => a.transform.position).FirstOrDefault();
                    Next(4f);
                    break;
                case 8:
                    var walker = Enemies().FirstOrDefault();
                    if (walker != null)
                        Log("chase: enemy moved " + Vector3.Distance(_start, walker.transform.position).ToString("0.0") + "m, now " +
                            Vector3.Distance(walker.transform.position, Game.Player.transform.position).ToString("0.0") + "m from player, state " + walker.CurrentState);
                    Shot("chase");
                    Cheats.FreezeEnemies = true;
                    Next(1f);
                    break;
                case 9:
                    _start = Enemies().Select(a => a.transform.position).FirstOrDefault();
                    Next(2f);
                    break;
                case 10:
                    Log("freeze: enemy moved " + Vector3.Distance(_start, Enemies().First().transform.position).ToString("0.00") + "m while frozen");
                    Cheats.FreezeEnemies = false;
                    // Pick one up, put it somewhere else, let go.
                    var held = Enemies().First();
                    FreezeState.Set(held.gameObject, FreezeState.Reason.Held, true);
                    held.transform.position = Arena.SpawnPoint + new Vector3(15f, 3f, 30f);
                    Physics.SyncTransforms();
                    FreezeState.Set(held.gameObject, FreezeState.Reason.Held, false);
                    _moved = held;
                    held.Sensor.IsPlayerDetected = true;
                    _start = held.transform.position;
                    Next(3f);
                    break;
                case 11:
                    Log("moved enemy: now at " + (_moved.transform.position - Arena.Origin).ToString("0.0") + ", travelled " + Vector3.Distance(_start, _moved.transform.position).ToString("0.0") + "m after release");
                    Cheats.BlindEnemies = true;
                    Cheats.InvincibleEnemies = true;
                    float before = _moved.Health.HealthAmount;
                    _moved.Health.Damage(new PPRHD_Damage(20f, Vector3.zero, Vector3.zero, 0f, null, null));
                    Log("invincible enemy health " + before + " -> " + _moved.Health.HealthAmount);
                    Cheats.InvincibleEnemies = false;
                    Log("saved " + Layouts.Save(TestSlot));
                    Log(Layouts.Load(TestSlot));
                    Next(2f);
                    break;
                case 12:
                    Log("objects after load: " + SandboxObject.All.Count(o => o != null));
                    Game.Teleport(Arena.SpawnPoint + Vector3.up * 8f);
                    Cheats.Flight = true;
                    Cheats.SetTimeScale(0.5f);
                    Next(2f);
                    break;
                case 13:
                    Log("flight: height after hovering " + (Game.Player.transform.position.y - Arena.SpawnPoint.y).ToString("0.0") + " (started 8.0), timescale " + Time.timeScale);
                    Cheats.Flight = false;
                    Cheats.SetTimeScale(1f);
                    Next(3f);
                    break;
                case 14:
                    Log("flight off: height " + (Game.Player.transform.position.y - Arena.SpawnPoint.y).ToString("0.0") + ", timescale " + Time.timeScale);
                    // Ask the game to save; the guard must swallow both calls.
                    var profiles = Game.Resolve<Progress.IGameProfilesService>();
                    profiles.Current.Save();
                    profiles.Current.Save(Progress.SaveType.AutoSave, "autotest");
                    SpawnArm.Set(true);
                    SpawnArm.Select(Catalog.Find(Catalog.Blocks, "cube"));
                    Game.FaceNorth();
                    Game.Player.PlayerCamera.xRotation = 22f; // look down at the floor so the preview lands close by
                    Next(2f);
                    break;
                case 15:
                    Shot("arm_block");
                    Next(0.5f);
                    break;
                case 16:
                    SpawnArm.Select(Catalog.Find(Catalog.Enemies, PPRHD_EnemyType.Zombie.ToString()));
                    Next(1.2f);
                    break;
                case 17:
                    Shot("arm_enemy");
                    Next(0.5f);
                    break;
                case 18:
                    SpawnArm.Select(Catalog.Find(Catalog.Objects, PPRHD_SpawnableObjects.ExplosiveBarrel.ToString()));
                    Next(1.2f);
                    break;
                case 19:
                    Shot("arm_object");
                    _at = Time.realtimeSinceStartup + 0.5f;
                    _step = 101;
                    break;
                case 101:
                    _step = 19;
                    SpawnArm.Set(false);
                    controller.SetMenu(true);
                    Next(1.5f);
                    break;
                case 20:
                    string[] names = { "player", "game", "enemies", "spawn", "world", "keys" };
                    int[] tabs = { 0, 1, 2, 3, 4, 6 };
                    if (_sub < names.Length)
                    {
                        controller.ShowTab(tabs[_sub]);
                        Shot("menu_" + names[_sub]);
                        _sub++;
                        _at = Time.realtimeSinceStartup + 1f;
                        return;
                    }
                    controller.ShowTab(0);
                    Next(0.5f);
                    break;
                case 21:
                    controller.SetMenu(false);
                    Cheats.KillAllEnemies();
                    Next(2f);
                    break;
                case 22:
                    Log("living enemies after kill all: " + Enemies().Count());
                    Game.Global.RestartLevel();
                    Next(4f);
                    break;
                case 23:
                    if (!Sandbox.Active || !Arena.Exists || !Game.Playing) return;
                    Next(2f);
                    break;
                case 24:
                    if (!Walk("after restart")) return;
                    Log("restart returned to the arena, height " + (Game.Player.transform.position.y - Arena.Origin.y).ToString("0.0"));
                    Cheats.InfiniteJumps = true;
                    Cheats.SetEnabled(false);
                    Log("cheats off: invincible " + Cheats.God + ", air jumps " + Cheats.InfiniteJumps + ", player immortal " + Game.Player.Health.Immortal);
                    Next(1f);
                    break;
                case 25:
                    Log("one second later, player immortal " + Game.Player.Health.Immortal);
                    Shot("cheats_off");
                    _at = Time.realtimeSinceStartup + 0.5f;
                    _step = 100;
                    break;
                case 100:
                    _step = 25;
                    Cheats.SetEnabled(true);
                    Log("cheats back on: invincible " + Cheats.God + ", air jumps " + Cheats.InfiniteJumps);
                    var oldDifficulty = GameSetup.Difficulty;
                    var other = GameSetup.AvailableDifficulties.FirstOrDefault(d => d != oldDifficulty);
                    Log("difficulties: " + string.Join(", ", GameSetup.AvailableDifficulties.Select(d => d.ToString()).ToArray()) + "; current " + oldDifficulty);
                    bool changed = GameSetup.SetDifficulty(other);
                    Log("difficulty to " + other + ": " + changed + ", now " + GameSetup.Difficulty);
                    GameSetup.SetDifficulty(oldDifficulty);
                    Log("difficulty back to " + GameSetup.Difficulty);
                    Spawn(Catalog.Blocks, "crate", Arena.SpawnPoint + new Vector3(2f, 1f, 6f));
                    Spawn(Catalog.Blocks, "wall", Arena.SpawnPoint + new Vector3(-4f, 1.5f, 10f));
                    _objectsBefore = SandboxObject.All.Count(o => o != null && o.Id != null);
                    _characterBefore = GameSetup.Character;
                    var target = GameSetup.Characters.FirstOrDefault(c => c != _characterBefore);
                    Log("characters: " + string.Join(", ", GameSetup.Characters.Select(c => c.ToString()).ToArray()) + "; current " + _characterBefore + "; switching to " + target);
                    Log("switch accepted: " + GameSetup.SetCharacter(target));
                    Next(4f);
                    break;
                case 26:
                    if (!Sandbox.Active || !Arena.Exists || !Game.Playing) return;
                    Next(2.5f);
                    break;
                default:
                    Log("after character switch: character " + GameSetup.Character + " (was " + _characterBefore + "), objects " +
                        SandboxObject.All.Count(o => o != null && o.Id != null) + " (were " + _objectsBefore + "), infinite jumps " + Cheats.InfiniteJumps +
                        ", health " + Game.Player.Health.HealthAmount + "/" + Game.Player.Health.HealthAmountMax);
                    Shot("after_switch");
                    var path = Path.Combine(Plugin.DataDir, "layout" + TestSlot + ".json");
                    if (File.Exists(path)) File.Delete(path);
                    Log("completed");
                    Finish();
                    break;
            }
        }

        /// Levels wait on a "hold a key to continue" screen after loading, and nobody is there to hold it.
        private static void PassContinuePrompt()
        {
            var states = Game.States;
            if (states == null || !states.IsIn<StateMachine.States.ReadyToPlayState>()) return;
            var view = UnityEngine.Object.FindObjectsOfType<Controls.UI.HoldKeyView>().FirstOrDefault(v => v.isActiveAndEnabled);
            if (view == null) return;
            var done = (UnityEngine.Events.UnityEvent)HarmonyLib.AccessTools.Field(typeof(Controls.UI.HoldKeyView), "_onComplete").GetValue(view);
            Log("passing the continue prompt");
            _at = Time.realtimeSinceStartup + 2f;
            done.Invoke();
        }

        /// Holds forward for two seconds; false until that is over.
        private static bool Walk(string label)
        {
            var position = Game.Player.transform.position;
            if (!HoldForward)
            {
                HoldForward = true;
                _start = position;
                _at = Time.realtimeSinceStartup + 2f;
                return false;
            }
            HoldForward = false;
            var moved = position - _start;
            moved.y = 0f;
            Log("walk " + label + ": moved " + moved.magnitude.ToString("0.0") + "m in 2s, walking enabled " + Game.Input.WASDEnabled);
            return true;
        }

        private static System.Collections.Generic.IEnumerable<AI.Agents.AIAgent> Enemies()
        {
            return UnityEngine.Object.FindObjectsOfType<AI.Agents.AIAgent>().Where(a => a.Health != null && !a.Health.IsDead);
        }

        private static void Spawn(string category, string id, Vector3 position)
        {
            var item = Catalog.Find(category, id);
            var go = item == null ? null : item.Spawn(position, Quaternion.identity);
            Log("spawn " + category + "/" + id + (go != null ? " ok" : " FAILED"));
        }

        private static void Shot(string name)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(Plugin.DataDir, "test_" + name + ".png"));
        }

        private static void Next(float wait)
        {
            _step++;
            _at = Time.realtimeSinceStartup + wait;
        }

        private static void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error) return;
            if (Errors.Count < 60) Errors.Add("[step " + _step + "] " + message + " | " + stack.Split('\n').FirstOrDefault());
        }

        private static void Log(string text) => Plugin.Log.LogInfo("AUTOTEST " + text);

        private static void Finish()
        {
            _running = false;
            HoldForward = false;
            Application.logMessageReceived -= OnLog;
            Log("game errors seen: " + Errors.Count);
            foreach (var error in Errors) Log("  " + error);
            Application.Quit();
        }
    }
}
