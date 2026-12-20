using System;
using FlyZone.Core.Text;
using UnityEngine;

namespace FlyZone.Hangar.Stands
{
    /// <summary>Signs in every language: the same boards, with that language's paint.</summary>
    public sealed class WorkshopSign : MonoBehaviour
    {
        [SerializeField] Renderer[] boards = Array.Empty<Renderer>();
        [SerializeField] Material english, turkish, arabic;

        public void Configure(Renderer[] signs, Material en, Material tr, Material ar)
        {
            (boards, english, turkish, arabic) = (signs, en, tr, ar);
            Repaint();
        }

        void OnEnable()
        {
            Loc.Changed += Repaint;
            Repaint();
        }

        void OnDisable() => Loc.Changed -= Repaint;

        internal void Repaint()
        {
            var paint = Loc.Current switch { Language.Arabic => arabic, Language.Turkish => turkish, _ => english };
            foreach (var board in boards)
                if (board) board.sharedMaterial = paint;
        }
    }
}
