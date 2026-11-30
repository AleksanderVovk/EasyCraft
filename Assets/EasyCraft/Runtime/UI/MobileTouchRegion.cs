using UnityEngine;

namespace EasyCraft
{
    internal enum MobileAction
    {
        Look,
        Ignore,
        Move,
        Jump,
        Attack,
        Use,
        Sprint,
        Down,
        Exit,
        Slot,
    }

    public sealed class MobileTouchRegion : MonoBehaviour
    {
        internal MobileAction Action;
        internal int Slot;
    }
}
