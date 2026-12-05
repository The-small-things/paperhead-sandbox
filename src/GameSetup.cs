using System;
using System.Collections.Generic;
using System.Linq;
using Characters;
using Difficulties;

namespace PaperheadSandbox
{
    /// Switching character and difficulty mid-game. Both live on the player's profile, which the save
    /// guard keeps from being written while the sandbox is in use, so the campaign never sees the change.
    public static class GameSetup
    {
        private static readonly CharacterType[] Fallback =
        {
            CharacterType.Classic, CharacterType.Hp1, CharacterType.Jeb, CharacterType.Golden,
            CharacterType.Ghost, CharacterType.Speedrunner, CharacterType.Otherworlder
        };

        private static Progress.IGameProfile Profile => Game.Resolve<Progress.IGameProfile>();

        public static bool CanChange => Sandbox.Active && SaveGuard.Locked && Profile != null;

        public static CharacterType Character
        {
            get
            {
                try { var p = Profile; return p == null ? CharacterType.None : p.CurrentCharacter; }
                catch { return CharacterType.None; }
            }
        }

        public static IList<CharacterType> Characters
        {
            get
            {
                var configs = Game.Resolve<CharactersConfigs>();
                var list = configs != null && configs.AvailableCampaignCharacters != null
                    ? configs.AvailableCampaignCharacters.Where(c => c != CharacterType.None && c != CharacterType.Survival).Distinct().ToList()
                    : null;
                return list != null && list.Count > 0 ? list : Fallback.ToList();
            }
        }

        public static string Name(CharacterType c)
        {
            switch (c)
            {
                case CharacterType.Hp1: return "1 HP";
                case CharacterType.Classic: return "Classic";
                default: return Ui.Pretty(c.ToString());
            }
        }

        /// Switches character and restarts the level, since the game sets a character up when the level starts.
        public static bool SetCharacter(CharacterType c)
        {
            if (!CanChange || c == Character) return false;
            try
            {
                Profile.CurrentCharacter = c;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Could not switch character: " + e.Message);
                return false;
            }
            if (Character != c) return false;
            Plugin.Log.LogInfo("Character switched to " + c);
            Sandbox.Restart();
            return true;
        }

        private static IDifficultiesService Difficulties => Game.Resolve<IDifficultiesService>() ?? DifficultiesService.Instance;

        public static IList<DifficultyType> AvailableDifficulties
        {
            get
            {
                var service = Difficulties;
                var list = service == null ? null : service.AvailableDifficulties.ToList();
                return list != null && list.Count > 0 ? list : new List<DifficultyType> { DifficultyType.Story, DifficultyType.Normal, DifficultyType.Hardcore, DifficultyType.Nightmare };
            }
        }

        public static DifficultyType Difficulty
        {
            get
            {
                var service = Difficulties;
                return service == null ? DifficultyType.None : service.CurrentDifficulty;
            }
        }

        /// Takes effect straight away, the same way as the game's own options menu.
        public static bool SetDifficulty(DifficultyType d)
        {
            var service = Difficulties;
            if (!CanChange || service == null) return false;
            service.CurrentDifficulty = d;
            Plugin.Log.LogInfo("Difficulty switched to " + d);
            return service.CurrentDifficulty == d;
        }
    }
}
