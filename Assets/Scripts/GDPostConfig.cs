using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace GnomesDay
{
    // Resources/GDPostConfig.asset: the post-processing resources and the day/night Global Volume profiles.
    // Created by Gnomes Day/Setup Post Processing; tweak the profiles (Assets/Art/Post) in the inspector.
    [CreateAssetMenu(menuName = "Gnomes Day/Post Config")]
    public sealed class GDPostConfig : ScriptableObject
    {
        public PostProcessResources resources;
        public PostProcessProfile day, night;
        public int volumeLayer = 0;
    }
}
