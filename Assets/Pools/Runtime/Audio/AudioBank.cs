using UnityEngine;

namespace Pools
{
    [CreateAssetMenu(menuName = "Pools/Audio Bank")]
    public sealed class AudioBank : ScriptableObject
    {
        public AudioClip[] stepDry, stepWet, stepWater, wade, stroke, drip;
        public AudioClip enterSmall, enterBig, exit, submerge, surface, hum, airHall, airCorridor, airTank, lapping, underwater, drain;
    }
}
