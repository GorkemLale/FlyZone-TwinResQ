using System;

namespace FlyZone.Hangar.Cameras
{
    public sealed class HangarState
    {
        readonly int count;
        readonly bool ignoreInputWhileBlending;
        public int? Stand { get; private set; } // null is overview

        public HangarState(int count, bool ignoreInputWhileBlending)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            this.count = count;
            this.ignoreInputWhileBlending = ignoreInputWhileBlending;
        }

        public bool AcceptsInput(bool blending) => !blending || !ignoreInputWhileBlending;

        public bool Select(int index, bool blending)
        {
            if (index < 0 || index >= count) throw new ArgumentOutOfRangeException(nameof(index));
            return Move(index, blending);
        }

        public bool Back(bool blending) => Move(null, blending);
        public bool Next(bool blending) => Move(((Stand ?? -1) + 1) % count, blending);
        public bool Previous(bool blending) => Move(((Stand ?? 0) + count - 1) % count, blending);

        bool Move(int? destination, bool blending)
        {
            if (!AcceptsInput(blending) || Stand == destination) return false;
            Stand = destination;
            return true;
        }
    }
}
