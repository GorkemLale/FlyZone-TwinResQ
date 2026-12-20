using UnityEngine;

namespace FlyZone.Core
{
    /// <summary>Leaves the game: closes the player, or stops Play mode in the editor.</summary>
    public static class GameExit
    {
        /// <summary>What leaving does. Tests swap it.</summary>
        internal static System.Action Leave = () =>
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        };

        public static void Quit() => Leave();
    }
}
