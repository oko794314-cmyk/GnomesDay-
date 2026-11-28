using UnityEngine;

namespace GnomesDay
{
    public sealed class ClimbSurface : MonoBehaviour { }

    // Put on anything Rowan must not grab (ice, thorns, moving platforms). Everything else solid can be climbed.
    public sealed class NoClimb : UnityEngine.MonoBehaviour { }
}
