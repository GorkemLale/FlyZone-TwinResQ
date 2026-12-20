using System;

namespace FlyZone.Hangar.Cameras
{
    public sealed class HangarState
    {
        readonly int count;
        readonly bool ignoreInputWhileBlending, hasBench;
        int? at; // null is overview; count is the assembly bench

        public int? Stand => at < count ? at : null;
        public bool Bench => hasBench && at == count;

        public HangarState(int count, bool ignoreInputWhileBlending, bool hasBench = false)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            this.count = count;
            this.ignoreInputWhileBlending = ignoreInputWhileBlending;
            this.hasBench = hasBench;
        }

        int Views => count + (hasBench ? 1 : 0);

        /// <summary>The view from afar, over the whole garage.</summary>
        public bool Overview => at == null;

        public bool AcceptsInput(bool blending) => !blending || !ignoreInputWhileBlending;

        public bool Select(int index, bool blending)
        {
            if (index < 0 || index >= count) throw new ArgumentOutOfRangeException(nameof(index));
            return Move(index, blending);
        }

        public bool ShowBench(bool blending) => hasBench && Move(count, blending);
        public bool Back(bool blending) => Move(null, blending);
        // Arrow keys browse the stands and then the bench, in a loop.
        public bool Next(bool blending) => Move(((at ?? -1) + 1) % Views, blending);
        public bool Previous(bool blending) => Move(((at ?? 0) + Views - 1) % Views, blending);

        bool Move(int? destination, bool blending)
        {
            if (!AcceptsInput(blending) || at == destination) return false;
            at = destination;
            return true;
        }
    }
}
