using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace FlyZone.UI
{
    /// <summary>
    /// Tells the menus where the mouse is after a change of scene. They forget it together with the old scene's panels and hear
    /// of it again only when the mouse moves. Until then a click counted as one in the corner of the screen, so the button under
    /// a mouse that lay still did nothing.
    /// </summary>
    internal static class PointerWake
    {
        // The new scene's panels start to listen within its first frames.
        const int Frames = 6;
        // Enough for the menus to take it for a movement, too little to see.
        const float Pixels = .25f;

        static int left;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Watch()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            left = Frames;
            InputSystem.onAfterUpdate -= Step;
            InputSystem.onAfterUpdate += Step;
        }

        static void Step()
        {
            if (left <= 0) InputSystem.onAfterUpdate -= Step;
            else if (Mouse.current != null) Nudge(Mouse.current, left % 2 == 0 ? Pixels : -Pixels);
            left--;
        }

        /// <summary>Moves the mouse's reported place; twice, there and back, and it is where it was.</summary>
        internal static void Nudge(Mouse mouse, float pixels) =>
            InputState.Change(mouse.position, mouse.position.ReadValue() + new Vector2(pixels, 0f));
    }
}
