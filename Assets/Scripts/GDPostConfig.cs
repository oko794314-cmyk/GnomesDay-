using UnityEngine;
using UnityEngine.Rendering;

namespace GnomesDay
{
    // Resources/GDPostConfig.asset: the day / night URP Volume profiles (Assets/Art/Post).
    // Created by Gnomes Day/Setup Post Processing (GDPostSetup); tweak the profiles in the inspector.
    [CreateAssetMenu(menuName = "Gnomes Day/Post Config")]
    public sealed class GDPostConfig : ScriptableObject
    {
        public VolumeProfile day, night;
        public int volumeLayer = 0;
    }
}
