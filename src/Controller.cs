using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PaperheadSandbox
{
    /// Per-frame driver and the on-screen interface.
    public class Controller : MonoBehaviour
    {
        private static readonly string[] Tabs = { "Player", "Game", "Enemies", "Spawn", "World", "Layouts", "Keys" };
        private static readonly float[] Speeds = { 0.1f, 0.25f, 0.5f, 1f, 1.5f, 2f };

        private bool _menu;
        private int _tab;
        private string _category = Catalog.Enemies;
        private string _search = "";
        private string _status = "";
        private float _statusUntil;
        private Vector2 _scroll, _levelScroll;
        private bool _savedCamera, _savedGameplay;
        private float _savedTimeScale = 1f;
        private bool _inputTaken;
        private bool _pauseWhileOpen = true;
        private List<string> _levels = new List<string>();
        private float _nextError;
        private float _contentWidth = 800f;
        private ConfigEntry<KeyCode> _rebinding;
        private readonly List<EventSystem> _blocked = new List<EventSystem>();

        public bool MenuOpen => _menu;

        public void ShowTab(int tab) => _tab = tab;

        public void OnSceneChanged(string scene)
        {
            // The old scene is gone, so there is nothing to restore into it.
            _menu = false;
            _inputTaken = false;
            _status = "";
            _rebinding = null;
            BlockGameUi(false);
            Game.ForgetScene();
            SpawnArm.Forget();
            HealthBars.Forget();
            Sandbox.OnSceneChanged(scene);
        }

        private void Update()
        {
            try
            {
                if (_rebinding == null)
                {
                    if (Input.GetKeyDown(Plugin.MenuKey.Value)) SetMenu(!_menu);
                    if (_menu && Input.GetKeyDown(KeyCode.Escape)) SetMenu(false);
                }
                if (!_menu && Game.Playing)
                {
                    if (Input.GetKeyDown(Plugin.ArmKey.Value)) SpawnArm.Toggle();
                    if (Sandbox.Active && Input.GetKeyDown(Plugin.NoclipKey.Value))
                    {
                        if (!Cheats.Enabled) Game.Message("CHEATS ARE OFF");
                        else
                        {
                            Cheats.Noclip = !Cheats.Noclip;
                            Game.Message(Cheats.Noclip ? "NOCLIP ON" : "NOCLIP OFF");
                        }
                    }
                    SpawnArm.Tick();
                }
                Sandbox.Tick();
                Cheats.Tick();
                Arena.Tick();
                AutoTest.Tick();
            }
            catch (Exception e)
            {
                if (Time.unscaledTime < _nextError) return;
                _nextError = Time.unscaledTime + 5f;
                Plugin.Log.LogError(e);
            }
        }

        private void LateUpdate()
        {
            if (!_menu) return;
            BlockGameUi(true);
            UnityEngine.Cursor.visible = true;
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            if (!_inputTaken) return;
            var input = Game.Input;
            if (input != null)
            {
                input.CameraEnabled = false;
                input.GameplayEnabled = false;
            }
            if (_pauseWhileOpen) Time.timeScale = 0f;
        }

        public void SetMenu(bool open)
        {
            if (open == _menu) return;
            _menu = open;
            _rebinding = null;
            BlockGameUi(open);
            var input = Game.Input;
            if (open)
            {
                _status = "";
                var levels = Game.Resolve<Progress.ILevelsConfig>();
                if (levels != null) _levels = levels.Levels.Where(l => !string.IsNullOrEmpty(l) && l != "Main_Menu").ToList();
                if (Game.Playing && input != null)
                {
                    _savedCamera = input.CameraEnabled;
                    _savedGameplay = input.GameplayEnabled;
                    _savedTimeScale = Time.timeScale;
                    _inputTaken = true;
                }
            }
            else if (_inputTaken)
            {
                _inputTaken = false;
                if (_pauseWhileOpen) Time.timeScale = _savedTimeScale > 0f ? _savedTimeScale : 1f;
                if (input != null)
                {
                    input.CameraEnabled = _savedCamera;
                    input.GameplayEnabled = _savedGameplay;
                }
                UnityEngine.Cursor.visible = false;
                UnityEngine.Cursor.lockState = CursorLockMode.Locked;
            }
        }

        /// Stops clicks on the sandbox menu from also pressing the game's buttons behind it.
        private void BlockGameUi(bool block)
        {
            if (block)
            {
                var current = EventSystem.current;
                if (current == null) return;
                current.enabled = false;
                if (!_blocked.Contains(current)) _blocked.Add(current);
                return;
            }
            foreach (var system in _blocked)
                if (system != null) system.enabled = true;
            _blocked.Clear();
        }

        private void Say(string text)
        {
            _status = text;
            _statusUntil = Time.unscaledTime + 6f;
        }

        // ------------------------------------------------------------------ drawing

        private void OnGUI()
        {
            Ui.Init();
            float scale = Mathf.Max(1f, Screen.height / 800f) * Mathf.Clamp(Plugin.UiScale.Value, 0.6f, 2f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale, height = Screen.height / scale;

            try
            {
                HealthBars.Draw(scale);
                if (_menu)
                {
                    CatchRebind();
                    DrawWindow(width, height);
                    return;
                }
                DrawHud();
                if (SpawnArm.On && Game.Playing) DrawArm(width, height);
            }
            catch (Exception e)
            {
                if (e is ExitGUIException) throw;
                if (Time.unscaledTime < _nextError) return;
                _nextError = Time.unscaledTime + 5f;
                Plugin.Log.LogError(e);
            }
        }

        private void CatchRebind()
        {
            var e = Event.current;
            if (_rebinding == null || e.type != EventType.KeyDown || e.keyCode == KeyCode.None) return;
            if (e.keyCode != KeyCode.Escape)
            {
                _rebinding.Value = e.keyCode;
                Say(_rebinding.Definition.Key + " is now " + Ui.Key(e.keyCode) + ".");
            }
            _rebinding = null;
            e.Use();
        }

        private void DrawWindow(float width, float height)
        {
            float w = Mathf.Min(880f, width - 24f), h = Mathf.Min(640f, height - 24f);
            var r = new Rect(Mathf.Round((width - w) / 2f), Mathf.Round((height - h) / 2f), w, h);

            Ui.Fill(new Rect(0, 0, width, height), new Color(0f, 0f, 0f, 0.35f));
            Ui.Fill(new Rect(r.x + 3, r.y + 6, r.width, r.height), new Color(0f, 0f, 0f, 0.5f), 10f);
            Ui.Fill(r, Ui.Panel, 10f);

            // Header
            Ui.Fill(new Rect(r.x, r.y, r.width, 58f), Ui.Header, 10f);
            Ui.Fill(new Rect(r.x, r.y + 40f, r.width, 18f), Ui.Header);
            Ui.Fill(new Rect(r.x, r.y + 58f, r.width, 2f), Ui.Accent);
            GUI.Label(new Rect(r.x + 20, r.y + 8, 400, 28), "PAPERHEAD  <color=#DC2929>SANDBOX</color>", Ui.Title);
            GUI.Label(new Rect(r.x + 21, r.y + 34, 400, 18), "v" + Plugin.Version + "   ·   " + Ui.Key(Plugin.MenuKey.Value) + " or Esc to close", Ui.Small);

            float cx = r.xMax - 52f;
            if (GUI.Button(new Rect(r.xMax - 44f, r.y + 14f, 30f, 30f), "X", Ui.Button)) SetMenu(false);
            if (SaveGuard.Locked) cx -= ChipWidth("SAVING OFF UNTIL RESTART") + 6f;
            float chipX = cx;
            if (SaveGuard.Locked) Ui.DrawChip(chipX, r.y + 20f, "SAVING OFF UNTIL RESTART", new Color(0.35f, 0.25f, 0.05f), Ui.Warn);
            if (Game.InLevel)
            {
                string state = Sandbox.Active ? "SANDBOX ON" : "SANDBOX OFF";
                chipX -= ChipWidth(state) + 6f;
                Ui.DrawChip(chipX, r.y + 20f, state, Sandbox.Active ? Ui.Accent : Ui.Raised);
            }

            // Body
            var footerY = r.yMax - 40f;
            _contentWidth = r.width - 40;
            GUILayout.BeginArea(new Rect(r.x + 20, r.y + 72, r.width - 40, footerY - r.y - 80));
            if (!SaveGuard.Verified)
                GUILayout.Label("The save guard could not be installed (probably a game update), so the sandbox is switched off to protect your saves. Details are in BepInEx/LogOutput.log.", Ui.Wrap);
            else if (Game.SceneName == "Main_Menu") DrawMainMenu();
            else if (Game.InLevel) DrawLevelMenu();
            else GUILayout.Label("Wait for the level to finish loading.", Ui.Wrap);
            GUILayout.EndArea();

            // Footer
            Ui.Fill(new Rect(r.x + 20, footerY - 6, r.width - 40, 1), new Color(1f, 1f, 1f, 0.07f));
            if (_status.Length > 0 && Time.unscaledTime < _statusUntil)
                GUI.Label(new Rect(r.x + 20, footerY + 4, r.width - 200, 24), _status, Ui.Label);
            else
                GUI.Label(new Rect(r.x + 20, footerY + 6, r.width - 200, 22), Hint(), Ui.Small);
            if (GUI.Button(new Rect(r.xMax - 140, footerY, 120, 30), "Close", Ui.Button)) SetMenu(false);
        }

        private static float ChipWidth(string text) => Ui.Chip.CalcSize(new GUIContent(text)).x;

        private string Hint()
        {
            if (Game.SceneName == "Main_Menu") return "Tip: the arena is built high above a level, so nothing from the campaign gets in the way.";
            if (!Sandbox.Active) return "Normal play is untouched until you turn the sandbox on.";
            return Ui.Key(Plugin.ArmKey.Value) + " spawner arm   ·   " + Ui.Key(Plugin.NoclipKey.Value) + " noclip   ·   Settings: BepInEx/config/local.paperhead.sandbox.cfg";
        }

        private void DrawMainMenu()
        {
            GUILayout.BeginHorizontal();

            GUILayout.BeginVertical(GUILayout.Width(330));
            GUILayout.Space(4);
            if (GUILayout.Button("PLAY EMPTY ARENA", Ui.AccentButton, GUILayout.Height(60)))
            {
                SetMenu(false);
                Sandbox.RequestArena();
                return;
            }
            GUILayout.Space(6);
            GUILayout.Label("A flat 120 m grid arena with every cheat ready. Spawn enemies, build cover, freeze things mid-air.", Ui.MutedWrap);
            Ui.Section("Controls");
            KeyRow(Plugin.MenuKey.Value, "Sandbox menu");
            KeyRow(Plugin.ArmKey.Value, "Spawner arm");
            KeyRow(Plugin.NoclipKey.Value, "Noclip");
            Ui.Section("Your saves are safe");
            GUILayout.Label("Using the sandbox switches off saving, achievements and leaderboards until you restart PAPERHEAD.", Ui.MutedWrap);
            GUILayout.EndVertical();

            GUILayout.Space(20);

            GUILayout.BeginVertical();
            Ui.Section("Play a level in sandbox mode");
            _levelScroll = GUILayout.BeginScrollView(_levelScroll, GUIStyle.none, GUI.skin.verticalScrollbar);
            foreach (var level in _levels)
            {
                bool host = level == Plugin.ArenaHostLevel.Value;
                var row = GUILayoutUtility.GetRect(10f, 36f, GUILayout.ExpandWidth(true));
                if (row.Contains(Event.current.mousePosition)) Ui.Fill(row, new Color(1f, 1f, 1f, 0.04f), 4f);
                if (host)
                {
                    GUI.Label(new Rect(row.x + 8, row.y + 1, row.width, 20), Ui.LevelName(level), Ui.Label);
                    GUI.Label(new Rect(row.x + 8, row.y + 18, row.width, 18), "The arena is built over this level", Ui.Small);
                }
                else GUI.Label(new Rect(row.x + 8, row.y + 8, row.width, 20), Ui.LevelName(level), Ui.Label);
                if (GUI.Button(new Rect(row.xMax - 74, row.y + 4, 70, 28), "Play", Ui.Button))
                {
                    SetMenu(false);
                    Sandbox.RequestLevel(level);
                }
                if (!host && GUI.Button(new Rect(row.xMax - 186, row.y + 4, 108, 28), "Use for arena", Ui.Button))
                {
                    Plugin.ArenaHostLevel.Value = level;
                    Say("The arena will now be built over " + Ui.LevelName(level) + ".");
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
        }

        private static void KeyRow(KeyCode key, string action)
        {
            var row = GUILayoutUtility.GetRect(10f, 26f, GUILayout.ExpandWidth(true));
            Ui.DrawChip(row.x, row.y + 4, Ui.Key(key), Ui.Raised, Ui.Text);
            GUI.Label(new Rect(row.x + 70, row.y + 2, row.width - 70, 22), action, Ui.Label);
        }

        private void DrawLevelMenu()
        {
            if (!Sandbox.Active)
            {
                GUILayout.Space(10);
                GUILayout.Label("The sandbox is off in this level.", Ui.Title);
                GUILayout.Space(4);
                GUILayout.Label("Turning it on gives you the cheats, spawner arm and editing tools here. Saving, achievements and leaderboards stay off until you restart PAPERHEAD.", Ui.MutedWrap);
                GUILayout.Space(16);
                if (GUILayout.Button("TURN SANDBOX ON HERE", Ui.AccentButton, GUILayout.Height(50), GUILayout.Width(380))) Sandbox.Enable();
                GUILayout.Space(6);
                if (GUILayout.Button("Turn sandbox on and go to the empty arena", Ui.Button, GUILayout.Height(40), GUILayout.Width(380)))
                {
                    // Close first: closing puts the old input state back, which would undo the arena freeing the player.
                    SetMenu(false);
                    Sandbox.OpenArena();
                }
                return;
            }
            _tab = GUILayout.Toolbar(_tab, Tabs, Ui.Tab, GUILayout.Height(34));
            GUILayout.Space(8);
            switch (_tab)
            {
                case 0: DrawPlayer(); break;
                case 1: DrawGame(); break;
                case 2: DrawEnemies(); break;
                case 3: DrawSpawn(); break;
                case 4: DrawWorld(); break;
                case 5: DrawLayouts(); break;
                default: DrawKeys(); break;
            }
        }

        private void DrawPlayer()
        {
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(400));
            bool enabled = Ui.Toggle(Cheats.Enabled, "Cheats on", Cheats.Enabled ? "Switch off to play normally; your picks come back later" : "Everything below is paused");
            if (enabled != Cheats.Enabled) { Cheats.SetEnabled(enabled); _savedTimeScale = Cheats.TimeScale; Say(enabled ? "Cheats are back on." : "Cheats are off: normal rules apply."); }
            Ui.Section("Cheats");
            BeginCheats();
            Cheats.God = Ui.Toggle(Cheats.God, "Invincible");
            Cheats.InfiniteAmmo = Ui.Toggle(Cheats.InfiniteAmmo, "Infinite ammo", "Magazines refill too");
            Cheats.InfiniteResources = Ui.Toggle(Cheats.InfiniteResources, "Infinite blood, ink and stamina");
            Cheats.NoCooldown = Ui.Toggle(Cheats.NoCooldown, "No weapon cooldown");
            Cheats.InfiniteJumps = Ui.Toggle(Cheats.InfiniteJumps, "Infinite air jumps");
            Cheats.Flight = Ui.Toggle(Cheats.Flight, "Flight", "Jump / crouch to go up and down, Shift for speed");
            Cheats.Noclip = Ui.Toggle(Cheats.Noclip, "Noclip", "Fly through walls (" + Ui.Key(Plugin.NoclipKey.Value) + ")");
            EndCheats();
            GUILayout.EndVertical();

            GUILayout.Space(24);
            GUILayout.BeginVertical();
            Ui.Section("Actions");
            if (Ui.Btn("Give all weapons and pencil powers", GUILayout.Height(34))) { Cheats.GiveAllWeapons(); Say("All weapons and pencil powers given."); }
            if (Ui.Btn("Heal", GUILayout.Height(34))) { Cheats.Heal(); Say("Healed."); }
            if (Ui.Btn("Toggle third person", GUILayout.Height(34))) Cheats.ToggleThirdPerson();
            if (Arena.Exists && Ui.Btn("Back to the arena start", GUILayout.Height(34)))
            {
                SetMenu(false);
                Arena.Return();
            }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        private void DrawGame()
        {
            Ui.Section("Character");
            GUILayout.Label("Switching restarts the level. Everything you placed and every cheat you had on comes back.", Ui.MutedWrap);
            GUILayout.Space(4);
            var current = GameSetup.Character;
            var characters = GameSetup.Characters;
            const int columns = 4;
            float cell = Mathf.Floor((_contentWidth - 4f) / columns) - 4f;
            for (int i = 0; i < characters.Count; i += columns)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < i + columns && j < characters.Count; j++)
                {
                    var c = characters[j];
                    if (!GUILayout.Button(GameSetup.Name(c), c == current ? Ui.Selected : Ui.Button, GUILayout.Height(38), GUILayout.Width(cell))) continue;
                    if (c == current) continue;
                    SetMenu(false);
                    if (!GameSetup.SetCharacter(c)) Say("Couldn't switch to " + GameSetup.Name(c) + ".");
                }
                GUILayout.EndHorizontal();
            }

            Ui.Section("Difficulty");
            GUILayout.Label("Takes effect straight away, like the game's own options menu.", Ui.MutedWrap);
            GUILayout.Space(4);
            var difficulty = GameSetup.Difficulty;
            GUILayout.BeginHorizontal();
            foreach (var d in GameSetup.AvailableDifficulties)
            {
                if (!GUILayout.Button(Ui.Pretty(d.ToString()), d == difficulty ? Ui.Selected : Ui.Button, GUILayout.Height(38))) continue;
                Say(GameSetup.SetDifficulty(d) ? "Difficulty is now " + Ui.Pretty(d.ToString()) + "." : "Couldn't change the difficulty.");
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(10);
            GUILayout.Label("Neither change is saved: your profile goes back to normal when you restart PAPERHEAD.", Ui.MutedWrap);
        }

        /// Greys out cheat controls while the master switch is off.
        private static void BeginCheats()
        {
            GUI.enabled = Cheats.Enabled;
            if (!Cheats.Enabled) GUI.color = new Color(1f, 1f, 1f, 0.35f);
        }

        private static void EndCheats()
        {
            GUI.enabled = true;
            GUI.color = Color.white;
        }

        private void DrawEnemies()
        {
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(400));
            Ui.Section("Behaviour");
            BeginCheats();
            Cheats.BlindEnemies = Ui.Toggle(Cheats.BlindEnemies, "Blind enemies", "They won't notice you");
            Cheats.FreezeEnemies = Ui.Toggle(Cheats.FreezeEnemies, "Freeze all enemies", "Stops AI, animation and physics");
            Cheats.InvincibleEnemies = Ui.Toggle(Cheats.InvincibleEnemies, "Invincible enemies", "Damage still shows hit effects");
            EndCheats();
            Ui.Section("Health bars");
            var mode = Plugin.HealthBars.Value;
            bool on = Ui.Toggle(mode != HealthBarMode.Off, "Show enemy health bars");
            bool always = on && Ui.Toggle(mode == HealthBarMode.Always, "Also in normal play", "Outside the sandbox too; doesn't affect saving");
            var next = !on ? HealthBarMode.Off : always ? HealthBarMode.Always : HealthBarMode.SandboxOnly;
            if (next != mode) Plugin.HealthBars.Value = next;
            GUILayout.EndVertical();

            GUILayout.Space(24);
            GUILayout.BeginVertical();
            Ui.Section("Actions");
            int alive = FindObjectsOfType<AI.Agents.AIAgent>().Count(a => a.Health != null && !a.Health.IsDead);
            GUILayout.Label(alive == 1 ? "1 enemy alive" : alive + " enemies alive", Ui.Small);
            if (Ui.Btn("Kill all enemies", GUILayout.Height(34))) { Cheats.KillAllEnemies(); Say("Killed every enemy."); }
            if (Ui.Btn("Remove all enemies", GUILayout.Height(34))) { Cheats.RemoveAllEnemies(); Say("Removed every enemy."); }
            if (Ui.Btn("Clean up corpses", GUILayout.Height(34))) Cheats.RemoveCorpses();
            if (Ui.Btn("Switch off the level's spawners", GUILayout.Height(34))) { Cheats.StopLevelSpawners(); Say("Level spawners switched off."); }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        private void DrawSpawn()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button((SpawnArm.On ? "Put the spawner arm away" : "Take out the spawner arm") + "  (" + Ui.Key(Plugin.ArmKey.Value) + ")",
                    SpawnArm.On ? Ui.Selected : Ui.Button, GUILayout.Height(34), GUILayout.Width(300)))
                SpawnArm.Toggle();
            GUILayout.Space(12);
            GUILayout.Label("Search", Ui.SmallMid, GUILayout.Width(46), GUILayout.Height(34));
            _search = GUILayout.TextField(_search, Ui.Field, GUILayout.Height(34));
            GUILayout.EndHorizontal();
            GUILayout.Space(6);

            int index = Array.IndexOf(Catalog.Categories, _category);
            int next = GUILayout.Toolbar(index, Catalog.Categories, Ui.Tab, GUILayout.Height(30));
            if (next != index) { _category = Catalog.Categories[next]; _scroll = Vector2.zero; }
            if (_category == Catalog.Props)
                GUILayout.Label("Level props are the game's raw prefabs. Some need level scripting and may do nothing.", Ui.MutedWrap);
            GUILayout.Space(4);

            var items = Catalog.In(_category).Where(i => _search.Length == 0 || i.Label.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (items.Count == 0) GUILayout.Label("Nothing matches \"" + _search + "\".", Ui.MutedWrap);
            const int columns = 4;
            float cell = Mathf.Floor((_contentWidth - 22f) / columns) - 4f;
            _scroll = GUILayout.BeginScrollView(_scroll, GUIStyle.none, GUI.skin.verticalScrollbar);
            for (int i = 0; i < items.Count; i += columns)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < i + columns; j++)
                {
                    if (j >= items.Count) break;
                    var item = items[j];
                    bool chosen = SpawnArm.Selected != null && SpawnArm.Selected.Category == item.Category && SpawnArm.Selected.Id == item.Id && SpawnArm.Selected.Label == item.Label;
                    if (!GUILayout.Button(item.Label, chosen ? Ui.Selected : Ui.Button, GUILayout.Height(34), GUILayout.Width(cell))) continue;
                    SpawnArm.Set(true);
                    SpawnArm.Select(item);
                    SetMenu(false);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
        }

        private void DrawWorld()
        {
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(400));
            Ui.Section("Arena");
            if (Ui.Btn(Arena.Exists ? "Back to the arena start" : "Go to the empty arena", GUILayout.Height(34)))
            {
                SetMenu(false);
                if (Arena.Exists) Arena.Return();
                else Sandbox.OpenArena();
            }
            if (Ui.Btn("Delete everything I spawned", GUILayout.Height(34))) { SandboxObject.RemoveSpawned(); Say("Cleared everything you spawned."); }
            Ui.Section("Menu");
            _pauseWhileOpen = Ui.Toggle(_pauseWhileOpen, "Pause the game while this menu is open");
            GUILayout.EndVertical();

            GUILayout.Space(24);
            GUILayout.BeginVertical();
            Ui.Section("Game speed  ·  " + Cheats.TimeScale.ToString("0.##") + "x");
            GUILayout.BeginHorizontal();
            BeginCheats();
            foreach (var speed in Speeds)
            {
                bool current = Mathf.Approximately(speed, Cheats.TimeScale);
                if (GUILayout.Button(speed + "x", current ? Ui.Selected : Ui.Button, GUILayout.Height(32)))
                {
                    Cheats.SetTimeScale(speed);
                    _savedTimeScale = speed;
                }
            }
            EndCheats();
            GUILayout.EndHorizontal();
            Ui.Section("Extra light  ·  " + Cheats.SunLight.ToString("0.#"));
            GUILayout.Label("Adds a sun. Turn it right up for full bright.", Ui.Small);
            GUILayout.Space(6);
            float log = GUILayout.HorizontalSlider(Mathf.Log10(Cheats.SunLight + 1f), 0f, 4.5f);
            float light = Mathf.Pow(10f, log) - 1f;
            if (Mathf.Abs(light - Cheats.SunLight) > 0.05f) Cheats.SunLight = light < 0.05f ? 0f : light;
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        private void DrawLayouts()
        {
            GUILayout.Label("A layout keeps everything you placed: enemies, blocks and props, with their position, rotation, size and whether they are frozen.", Ui.MutedWrap);
            GUILayout.Space(8);
            for (int slot = 1; slot <= 6; slot++)
            {
                var row = GUILayoutUtility.GetRect(10f, 44f, GUILayout.ExpandWidth(true));
                Ui.Fill(new Rect(row.x, row.y + 2, row.width, row.height - 4), new Color(1f, 1f, 1f, 0.035f), 5f);
                GUI.Label(new Rect(row.x + 14, row.y + 6, 200, 20), "Slot " + slot, Ui.Label);
                GUI.Label(new Rect(row.x + 14, row.y + 23, 300, 18), Layouts.Describe(slot), Ui.Small);
                if (GUI.Button(new Rect(row.xMax - 210, row.y + 8, 96, 28), "Save", Ui.Button)) Say("Saved " + Layouts.Save(slot) + " objects to slot " + slot + ".");
                if (GUI.Button(new Rect(row.xMax - 106, row.y + 8, 96, 28), "Load", Ui.Button)) Say(Layouts.Load(slot));
            }
        }

        private void DrawKeys()
        {
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(400));
            Ui.Section("Sandbox keys (click to change)");
            RebindRow(Plugin.MenuKey, "Sandbox menu");
            RebindRow(Plugin.ArmKey, "Spawner arm");
            RebindRow(Plugin.NoclipKey, "Noclip");
            GUILayout.Space(4);
            GUILayout.Label(_rebinding != null ? "Press a key for " + _rebinding.Definition.Key + ", or Esc to cancel." : "Changes are saved straight away.", _rebinding != null ? Ui.Wrap : Ui.MutedWrap);
            Ui.Section("Interface size");
            GUILayout.BeginHorizontal();
            foreach (var size in new[] { 0.8f, 1f, 1.2f, 1.4f })
                if (GUILayout.Button(Mathf.RoundToInt(size * 100) + "%", Mathf.Approximately(size, Plugin.UiScale.Value) ? Ui.Selected : Ui.Button, GUILayout.Height(30)))
                    Plugin.UiScale.Value = size;
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.Space(24);
            GUILayout.BeginVertical();
            Ui.Section("Spawner arm");
            HelpRow("1 / 2 / 3", "Spawn, move or alter mode");
            HelpRow("Click", "Place / grab / freeze");
            HelpRow("Wheel", "Change item, distance or size");
            HelpRow("R  /  T", "Turn / tilt");
            HelpRow("Right click", "Leave frozen (move), delete (alter)");
            HelpRow("C", "Copy what you aim at (alter)");
            HelpRow("X", "Delete what you aim at");
            HelpRow("Z", "Undo the last spawn");
            HelpRow("G", "Snap to grid on / off");
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        private void RebindRow(ConfigEntry<KeyCode> entry, string action)
        {
            var row = GUILayoutUtility.GetRect(10f, 36f, GUILayout.ExpandWidth(true));
            GUI.Label(new Rect(row.x + 4, row.y + 7, 200, 22), action, Ui.Label);
            bool waiting = _rebinding == entry;
            if (GUI.Button(new Rect(row.xMax - 150, row.y + 3, 146, 30), waiting ? "press a key..." : Ui.Key(entry.Value), waiting ? Ui.Selected : Ui.Button))
                _rebinding = waiting ? null : entry;
        }

        private static void HelpRow(string keys, string action)
        {
            var row = GUILayoutUtility.GetRect(10f, 25f, GUILayout.ExpandWidth(true));
            Ui.DrawChip(row.x, row.y + 3, keys, Ui.Raised, Ui.Text);
            GUI.Label(new Rect(row.x + 104, row.y + 1, row.width - 104, 22), action, Ui.Label);
        }

        // ------------------------------------------------------------------ HUD

        private void DrawHud()
        {
            float x = 14f, y = 12f;
            if (Game.SceneName == "Main_Menu")
            {
                x += Ui.DrawChip(x, y, "SANDBOX", Ui.Accent) + 6f;
                Ui.Shadowed(new Rect(x, y, 400, 20), "Press " + Ui.Key(Plugin.MenuKey.Value) + " to open", Ui.Label);
                if (SaveGuard.Locked) Ui.Shadowed(new Rect(14, y + 22, 600, 20), "Saving is off until you restart the game.", Ui.Small, Ui.Warn);
                return;
            }
            if (!Game.Playing) return;
            if (!Sandbox.Active)
            {
                if (SaveGuard.Locked) Ui.Shadowed(new Rect(x, y, 600, 20), "Sandbox was used: saving is off until you restart the game.", Ui.Small, Ui.Warn);
                return;
            }

            x += Ui.DrawChip(x, y, "SANDBOX", Ui.Accent) + 5f;
            if (!Cheats.Enabled) x += Ui.DrawChip(x, y, "CHEATS OFF", Ui.Raised, Ui.Muted) + 4f;
            var dark = new Color(0f, 0f, 0f, 0.6f);
            foreach (var flag in ActiveFlags())
                x += Ui.DrawChip(x, y, flag, dark, Ui.Text) + 4f;
            Ui.Shadowed(new Rect(14, y + 22, 700, 18),
                Ui.Key(Plugin.MenuKey.Value) + " menu    " + Ui.Key(Plugin.ArmKey.Value) + " spawner arm    " + Ui.Key(Plugin.NoclipKey.Value) + " noclip    ·    saving off until restart",
                Ui.Small);
        }

        private static IEnumerable<string> ActiveFlags()
        {
            if (Cheats.God) yield return "GOD";
            if (Cheats.Noclip) yield return "NOCLIP";
            else if (Cheats.Flight) yield return "FLIGHT";
            if (Cheats.InfiniteAmmo) yield return "INF AMMO";
            if (Cheats.NoCooldown) yield return "NO COOLDOWN";
            if (Cheats.FreezeEnemies) yield return "AI FROZEN";
            if (Cheats.BlindEnemies) yield return "AI BLIND";
            if (Cheats.InvincibleEnemies) yield return "AI INVINCIBLE";
            if (!Mathf.Approximately(Cheats.TimeScale, 1f)) yield return Cheats.TimeScale.ToString("0.##") + "x SPEED";
        }

        private void DrawArm(float width, float height)
        {
            // Crosshair
            float cx = Mathf.Round(width / 2f), cy = Mathf.Round(height / 2f);
            Ui.Fill(new Rect(cx - 7, cy - 1.5f, 14, 3), new Color(0, 0, 0, 0.6f));
            Ui.Fill(new Rect(cx - 1.5f, cy - 7, 3, 14), new Color(0, 0, 0, 0.6f));
            Ui.Fill(new Rect(cx - 6, cy - 0.5f, 12, 1), Color.white);
            Ui.Fill(new Rect(cx - 0.5f, cy - 6, 1, 12), Color.white);

            var box = new Rect(Mathf.Round(width / 2f - 290f), 44f, 580f, 86f);
            Ui.Fill(box, new Color(0.06f, 0.06f, 0.07f, 0.88f), 8f);
            Ui.Fill(new Rect(box.x, box.y, box.width, 2f), Ui.Accent, 1f);

            string[] modes = { "1  SPAWN", "2  MOVE", "3  ALTER" };
            float segment = 96f, mx = box.x + 12f;
            for (int i = 0; i < modes.Length; i++)
            {
                bool current = (int)SpawnArm.Current == i;
                var seg = new Rect(mx + i * (segment + 4f), box.y + 10f, segment, 22f);
                Ui.Fill(seg, current ? Ui.Accent : Ui.Raised, 4f);
                var style = Ui.Chip;
                var old = style.normal.textColor;
                style.normal.textColor = current ? Color.white : Ui.Muted;
                GUI.Label(seg, modes[i], style);
                style.normal.textColor = old;
            }
            float right = box.xMax - 12f;
            string snap = "SNAP " + (SpawnArm.Snap ? "ON" : "OFF") + "  (G)";
            right -= ChipWidth(snap);
            Ui.DrawChip(right, box.y + 12f, snap, SpawnArm.Snap ? new Color(0.15f, 0.35f, 0.18f) : Ui.Raised, Ui.Text);

            string target;
            if (SpawnArm.Current == SpawnArm.Mode.Spawn) target = SpawnArm.Selected == null ? "Nothing selected" : SpawnArm.Selected.Label;
            else target = SpawnArm.Aimed != null ? Ui.Pretty(SpawnArm.Aimed.name.Replace("(Clone)", "").Trim()) : "Aim at something";
            GUI.Label(new Rect(box.x + 14, box.y + 36, box.width - 28, 22), target, Ui.Bold);

            string help;
            switch (SpawnArm.Current)
            {
                case SpawnArm.Mode.Spawn: help = "Click place   ·   Wheel change item   ·   R rotate   ·   Z undo   ·   X delete aimed"; break;
                case SpawnArm.Mode.Move: help = "Hold click drag   ·   Wheel distance   ·   R / T turn / tilt   ·   Right click leave frozen"; break;
                default: help = "Click freeze   ·   Right click delete   ·   Wheel resize   ·   R / T turn / tilt   ·   C copy"; break;
            }
            GUI.Label(new Rect(box.x + 14, box.y + 60, box.width - 28, 20), help, Ui.Small);
        }
    }
}
