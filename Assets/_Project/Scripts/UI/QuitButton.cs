using FlyZone.Core;
using FlyZone.Core.Text;
using UnityEngine.UIElements;

namespace FlyZone.UI
{
    /// <summary>
    /// A button that leaves the game. It asks first, on the button itself: one wrong click must not throw a learner out
    /// of the game. The question goes away by itself after a moment.
    /// </summary>
    public sealed class QuitButton
    {
        const long AskForMs = 4000;

        readonly Button button;
        IVisualElementScheduledItem forget;

        /// <summary>True while the next click leaves the game.</summary>
        public bool Asking { get; private set; }

        public static string Text(bool asking) => asking ? Loc.T("Click again to quit") : Loc.T("Quit game");

        public QuitButton(Button target)
        {
            button = target;
            button.focusable = false; // Space and Enter belong to the game
            button.clicked += Click;
            Redraw();
        }

        public void Detach()
        {
            button.clicked -= Click;
            Reset();
        }

        internal void Click()
        {
            if (Asking)
            {
                Reset();
                GameExit.Quit();
                return;
            }
            Asking = true;
            forget?.Pause();
            forget = button.schedule.Execute(Reset);
            forget.ExecuteLater(AskForMs);
            Redraw();
        }

        public void Reset()
        {
            forget?.Pause();
            Asking = false;
            Redraw();
        }

        public void Redraw()
        {
            button.text = Text(Asking);
            button.EnableInClassList("is-asking", Asking);
        }
    }
}
