using System;
using System.Linq;
using UnityEngine;
using Zenject;

namespace PaperheadSandbox
{
    /// Access to the game's services (it uses Zenject for dependency injection).
    public static class Game
    {
        private static SceneContext _sceneContext;

        public static string SceneName => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

        public static void ForgetScene() => _sceneContext = null;

        public static DiContainer Container
        {
            get
            {
                if (_sceneContext == null)
                {
                    var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                    _sceneContext = UnityEngine.Object.FindObjectsOfType<SceneContext>()
                        .FirstOrDefault(c => c.gameObject.scene == active);
                }
                if (_sceneContext != null && _sceneContext.Container != null) return _sceneContext.Container;
                return ProjectContext.HasInstance ? ProjectContext.Instance.Container : null;
            }
        }

        public static T Resolve<T>() where T : class
        {
            try
            {
                var container = Container;
                return container == null ? null : container.TryResolve<T>();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Resolve " + typeof(T).Name + " failed: " + e.Message);
                return null;
            }
        }

        public static StateMachine.IGameStateMachine States => Resolve<StateMachine.IGameStateMachine>();
        public static Controls.IInput Input => Resolve<Controls.IInput>();
        public static IGameGlobal Global => Resolve<IGameGlobal>();

        public static PPRHD_player_locomotion_rb Player => PPRHD_player_locomotion_rb.Instance;

        public static bool IsGameplayScene
        {
            get
            {
                var n = SceneName;
                return n != "Init" && n != "Main_Menu";
            }
        }

        public static bool InLevel => IsGameplayScene && Player != null;

        public static bool Playing
        {
            get
            {
                var states = States;
                return InLevel && states != null && states.IsPlaying;
            }
        }

        public static void Message(string text)
        {
            var feedback = PPRHD_player_feedback.Instance;
            if (feedback != null) feedback.DrawMessageGameplay(text);
        }

        public static void Teleport(Vector3 position)
        {
            var player = Player;
            if (player == null) return;
            player.Stop();
            player.transform.position = position;
            player.rb.position = position;
        }

        /// Undoes whatever the level was doing to the player. The first level's intro, for one, switches
        /// walking off until the flashlight is turned on, which would otherwise follow the player into the arena.
        public static void FreePlayer()
        {
            var player = Player;
            var input = Input;
            if (player == null || input == null) return;
            if (!input.WASDEnabled || !input.GameplayEnabled || !input.CameraEnabled || player.rb.isKinematic || player.transform.parent != null)
                Plugin.Log.LogInfo("Releasing player: walking " + input.WASDEnabled + ", gameplay input " + input.GameplayEnabled
                                   + ", camera " + input.CameraEnabled + ", kinematic " + player.rb.isKinematic
                                   + ", parent " + (player.transform.parent != null ? player.transform.parent.name : "none"));
            input.WASDEnabled = true;
            input.GameplayEnabled = true;
            input.CameraEnabled = true;
            player.transform.SetParent(null);
            player.rb.isKinematic = false;
        }

        public static void FaceNorth()
        {
            var player = Player;
            if (player == null || player.PlayerCamera == null) return;
            player.PlayerCamera.yRotation = 0f;
            player.PlayerCamera.xRotation = 0f;
            player.transform.rotation = Quaternion.identity;
            player.PlayerCamera.transform.forward = Vector3.forward;
        }
    }
}
