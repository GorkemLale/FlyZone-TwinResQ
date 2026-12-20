using System;
using FlyZone.Core.Text;
using UnityEngine;

namespace FlyZone.Hangar.Stands
{
    /// <summary>Painted signs in two languages: the same boards, with the other language's paint.</summary>
    public sealed class WorkshopSign : MonoBehaviour
    {
        [SerializeField] Renderer[] boards = Array.Empty<Renderer>();
        [SerializeField] Material english, turkish;

        public void Configure(Renderer[] signs, Material en, Material tr)
        {
            (boards, english, turkish) = (signs, en, tr);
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
            foreach (var board in boards)
                if (board) board.sharedMaterial = Loc.IsEnglish ? english : turkish;
        }
    }
}
