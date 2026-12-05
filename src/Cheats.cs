using System;
using System.Linq;
using AI.Agents;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PaperheadSandbox
{
    public static class Cheats
    {
        public static bool God;
        public static bool InfiniteAmmo;
        public static bool InfiniteResources;
        public static bool NoCooldown;
        public static bool InfiniteJumps;
        public static bool Flight;
        public static bool Noclip;
        public static bool BlindEnemies;
        public static bool FreezeEnemies;
        public static bool InvincibleEnemies;
        public static float TimeScale = 1f;
        public static float SunLight;

        /// The master switch. Off puts every cheat back to normal play and remembers the choices for later.
        public static bool Enabled { get; private set; } = true;
        private static bool[] _remembered;
        private static float _rememberedSpeed = 1f;

        private static bool _godApplied;
        private static bool _flying;
        private static bool _freezeApplied;
        private static float _appliedTimeScale = 1f;
        private static float _nextFreezeScan;
        private static GameObject _sun;

        private static readonly PPRHD_ResourceType[] Ammo =
        {
            PPRHD_ResourceType.ammo_pistol, PPRHD_ResourceType.ammo_shotgun, PPRHD_ResourceType.ammo_machinegun,
            PPRHD_ResourceType.ammo_railgun, PPRHD_ResourceType.ammo_grenades, PPRHD_ResourceType.ammo_rockets,
            PPRHD_ResourceType.ammo_nuke
        };

        public static void SetEnabled(bool on)
        {
            if (on == Enabled) return;
            if (!on)
            {
                _remembered = new[] { God, InfiniteAmmo, InfiniteResources, NoCooldown, InfiniteJumps, Flight, Noclip, BlindEnemies, FreezeEnemies, InvincibleEnemies };
                _rememberedSpeed = TimeScale;
                God = InfiniteAmmo = InfiniteResources = NoCooldown = InfiniteJumps = false;
                Flight = Noclip = BlindEnemies = FreezeEnemies = InvincibleEnemies = false;
                SetTimeScale(1f);
            }
            else if (_remembered != null)
            {
                var r = _remembered;
                God = r[0]; InfiniteAmmo = r[1]; InfiniteResources = r[2]; NoCooldown = r[3]; InfiniteJumps = r[4];
                Flight = r[5]; Noclip = r[6]; BlindEnemies = r[7]; FreezeEnemies = r[8]; InvincibleEnemies = r[9];
                SetTimeScale(_rememberedSpeed);
            }
            Enabled = on;
        }

        /// Everything the player has switched on, so a restart can bring it back.
        public class Snapshot
        {
            public bool[] Flags;
            public float Speed, Sun;
            public bool Enabled;
            public bool[] Remembered;
            public float RememberedSpeed;
        }

        public static Snapshot Capture() => new Snapshot
        {
            Flags = new[] { God, InfiniteAmmo, InfiniteResources, NoCooldown, InfiniteJumps, Flight, Noclip, BlindEnemies, FreezeEnemies, InvincibleEnemies },
            Speed = TimeScale, Sun = SunLight, Enabled = Enabled, Remembered = _remembered, RememberedSpeed = _rememberedSpeed
        };

        public static void Apply(Snapshot s)
        {
            if (s == null) return;
            var r = s.Flags;
            God = r[0]; InfiniteAmmo = r[1]; InfiniteResources = r[2]; NoCooldown = r[3]; InfiniteJumps = r[4];
            Flight = r[5]; Noclip = r[6]; BlindEnemies = r[7]; FreezeEnemies = r[8]; InvincibleEnemies = r[9];
            SetTimeScale(s.Speed);
            SunLight = s.Sun;
            Enabled = s.Enabled;
            _remembered = s.Remembered;
            _rememberedSpeed = s.RememberedSpeed;
        }

        public static void Reset()
        {
            Enabled = true;
            _remembered = null;
            God = InfiniteAmmo = InfiniteResources = NoCooldown = InfiniteJumps = false;
            Flight = Noclip = BlindEnemies = FreezeEnemies = InvincibleEnemies = false;
            _godApplied = _flying = _freezeApplied = false;
            SunLight = 0f;
            if (_sun != null) Object.Destroy(_sun);
            _sun = null;
            SetTimeScale(1f);
            ApplyTimeScale();
        }

        public static void SetTimeScale(float value) => TimeScale = value;

        public static void Tick()
        {
            ApplyTimeScale();
            if (!Sandbox.Active || !Game.InLevel) return;
            var player = Game.Player;

            if (God)
            {
                player.Health.Immortal = true;
                _godApplied = true;
            }
            else if (_godApplied)
            {
                player.Health.Immortal = false;
                _godApplied = false;
            }

            if (InfiniteJumps) player.AllowDoubleJump();

            var inventory = PPRHD_player_inventory.Instance;
            if (inventory != null)
            {
                if (InfiniteAmmo)
                {
                    foreach (var type in Ammo) Fill(inventory, type);
                    RefillMagazine();
                }
                if (InfiniteResources)
                {
                    Fill(inventory, PPRHD_ResourceType.blood);
                    Fill(inventory, PPRHD_ResourceType.ink);
                    var stamina = PPRHD_PlayerStaminaController.Instance;
                    if (stamina != null) stamina.AddStamina(10f);
                }
            }

            if (_freezeApplied != FreezeEnemies || (FreezeEnemies && Time.unscaledTime >= _nextFreezeScan))
            {
                _nextFreezeScan = Time.unscaledTime + 0.5f;
                _freezeApplied = FreezeEnemies;
                foreach (var agent in Object.FindObjectsOfType<AIAgent>())
                    FreezeState.Set(agent.gameObject, FreezeState.Reason.AllEnemies, FreezeEnemies);
            }

            if (_flying && !Flight && !Noclip) StopFlight(player);

            // Anything that falls off the arena comes back.
            if (Arena.Exists && player.transform.position.y < Arena.Origin.y - 40f)
                Game.Teleport(Arena.SpawnPoint);

            ApplySun();
        }

        private static void Fill(PPRHD_player_inventory inventory, PPRHD_ResourceType type)
        {
            try
            {
                var resource = inventory.Get(type);
                if (resource != null && resource.Amount < resource.MaxAmount)
                    resource.Add(resource.MaxAmount - resource.Amount);
            }
            catch (Exception e)
            {
                Plugin.Log.LogDebug("Fill " + type + ": " + e.Message);
            }
        }

        private static void RefillMagazine()
        {
            var weapons = PPRHD_player_weapon_manager.Instance;
            var gun = weapons == null ? null : weapons.EquippedWeapon as PPRHD_WPN_Shootable;
            if (gun != null && gun.ammoMaxInMagazine > 0)
                AccessTools.Field(typeof(PPRHD_WPN_Shootable), "_ammoCurrentInMagazine").SetValue(gun, gun.ammoMaxInMagazine);
        }

        /// Runs after the game's own movement step and overrides velocity while flying.
        public static void DriveFlight(PPRHD_player_locomotion_rb player)
        {
            if (!Sandbox.Active || (!Flight && !Noclip) || player.rb == null || player.rb.isKinematic) return;
            if (!_flying)
            {
                _flying = true;
                SetFlyField(player, true);
            }
            player.rb.useGravity = false;
            SetCollider(player, !Noclip);

            var input = Game.Input;
            var camera = Camera.main;
            if (input == null || camera == null) return;
            Vector2 move = input.WASDEnabled ? input.GetMovementInput() : Vector2.zero;
            Vector3 wish = camera.transform.forward * move.y + camera.transform.right * move.x;
            if (input.WASDEnabled)
            {
                if (input.GetKey(Controls.GameKey.Jump)) wish += Vector3.up;
                if (input.GetKey(Controls.GameKey.Crouch)) wish += Vector3.down;
            }
            float speed = UnityEngine.Input.GetKey(KeyCode.LeftShift) ? 35f : 14f;
            player.rb.linearVelocity = Vector3.ClampMagnitude(wish, 1f) * speed;
        }

        private static void StopFlight(PPRHD_player_locomotion_rb player)
        {
            _flying = false;
            SetFlyField(player, false);
            SetCollider(player, true);
            player.rb.useGravity = true;
        }

        private static void SetFlyField(PPRHD_player_locomotion_rb player, bool value)
        {
            AccessTools.Field(typeof(PPRHD_player_locomotion_rb), "_flyMode").SetValue(player, value);
        }

        private static void SetCollider(PPRHD_player_locomotion_rb player, bool enabled)
        {
            var collider = AccessTools.Field(typeof(PPRHD_player_locomotion_rb), "_collider").GetValue(player) as Collider;
            if (collider != null) collider.enabled = enabled;
        }

        private static void ApplyTimeScale()
        {
            if (Mathf.Approximately(_appliedTimeScale, TimeScale)) return;
            var states = Game.States;
            if (states == null) return;
            float? value = Mathf.Approximately(TimeScale, 1f) ? (float?)null : TimeScale;
            AccessTools.Field(typeof(StateMachine.GameStateMachine), "_debugTimeScale").SetValue(states, value);
            states.ChangeTimeScale(1f, false);
            _appliedTimeScale = TimeScale;
        }

        private static void ApplySun()
        {
            if (SunLight <= 0.01f)
            {
                if (_sun != null) _sun.SetActive(false);
                return;
            }
            try
            {
                if (_sun == null)
                {
                    _sun = new GameObject("SandboxSun");
                    UnityEngine.Rendering.HighDefinition.GameObjectExtension.AddHDLight(_sun, LightType.Directional);
                    _sun.transform.rotation = Quaternion.Euler(55f, 30f, 0f);
                }
                _sun.SetActive(true);
                _sun.GetComponent<Light>().intensity = SunLight;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Sun light failed: " + e.Message);
                SunLight = 0f;
            }
        }

        public static void Heal()
        {
            var player = Game.Player;
            if (player != null) player.Health.Heal(200f);
        }

        public static void GiveAllWeapons()
        {
            var weapons = PPRHD_player_weapon_manager.Instance;
            var inventory = PPRHD_player_inventory.Instance;
            if (weapons == null || inventory == null) return;
            var abilities = Game.Resolve<IAbilities>();
            foreach (var type in new[]
            {
                PPRHD_weapon_type.Pencil, PPRHD_weapon_type.Pistol, PPRHD_weapon_type.Shotgun,
                PPRHD_weapon_type.MachineGun, PPRHD_weapon_type.RailGun, PPRHD_weapon_type.RocketLauncher,
                PPRHD_weapon_type.Nuke
            })
                Safe("pick up " + type, () => weapons.PickUp(type));
            if (abilities != null)
                foreach (var ability in new[] { AbilityType.Pencil_Use, AbilityType.Pencil_Bomb, AbilityType.Pencil_Erase, AbilityType.Heal, AbilityType.Flashlight })
                    Safe("unlock " + ability, () => abilities.Unlock(ability));
            Safe("pencil powers", () =>
            {
                var pencil = weapons.Get<PPRHD_WPN_Pencil>();
                pencil.UnlockDrawing(PPRHD_Pencil_mode.RealityHacker);
                pencil.UnlockDrawing(PPRHD_Pencil_mode.Bombs);
                pencil.UnlockDrawing(PPRHD_Pencil_mode.Vandalism);
            });
            foreach (var type in Ammo) Fill(inventory, type);
            Fill(inventory, PPRHD_ResourceType.ink);
            Fill(inventory, PPRHD_ResourceType.blood);
        }

        public static void ToggleThirdPerson()
        {
            var features = Game.Resolve<Features.IFeaturesAvailabilityService>();
            if (features == null) return;
            bool on = !features.IsAvailable(Features.FeatureType.ThirdPerson);
            features.AffectAvailability(Features.FeatureType.ThirdPerson, on);
        }

        public static void KillAllEnemies()
        {
            foreach (var agent in Object.FindObjectsOfType<AIAgent>().ToList())
            {
                var health = agent.Health;
                if (health == null || health.IsDead) continue;
                FreezeState.Clear(agent.gameObject);
                bool invincible = InvincibleEnemies;
                InvincibleEnemies = false;
                Safe("kill " + agent.name, () => health.Damage(new PPRHD_Damage(999999f, Vector3.zero, Vector3.zero, 0f, null, null)));
                InvincibleEnemies = invincible;
            }
        }

        public static void RemoveAllEnemies()
        {
            foreach (var agent in Object.FindObjectsOfType<AIAgent>().ToList())
                SandboxObject.Remove(agent.gameObject);
        }

        public static void RemoveCorpses()
        {
            foreach (var corpse in Object.FindObjectsOfType<PPRHD_Corpse>().ToList())
                if (corpse != null) SandboxObject.Remove(corpse.gameObject);
            foreach (var corpse in Object.FindObjectsOfType<PPRHD_ai_corpse>().ToList())
                if (corpse != null) SandboxObject.Remove(corpse.gameObject);
        }

        public static void StopLevelSpawners()
        {
            foreach (var spawner in Object.FindObjectsOfType<PPRHD_AI_Spawner>())
                spawner.gameObject.SetActive(false);
        }

        private static void Safe(string what, Action action)
        {
            try { action(); }
            catch (Exception e) { Plugin.Log.LogWarning("Failed to " + what + ": " + e.Message); }
        }
    }
}
