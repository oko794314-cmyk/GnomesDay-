using UnityEngine;

namespace GnomesDay
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ForageItem : MonoBehaviour
    {
        public string label = "Мухомор";
        public enum Kind { Amanita, Chanterelle, Cup, Acorn, Rope }
        public Kind kind;
        public float gripHeight = .16f;
        public Rigidbody Body => GetComponent<Rigidbody>();
        public TrailCargo Owner { get; internal set; }
        private Renderer[] renderers;
        private MaterialPropertyBlock properties;
        private static readonly int PackClip = Shader.PropertyToID("_PackClip");

        public void SetPackClip(Vector4 plane)
        {
            renderers ??= GetComponentsInChildren<Renderer>();
            properties ??= new MaterialPropertyBlock();
            foreach (Renderer visual in renderers)
            {
                visual.GetPropertyBlock(properties);
                properties.SetVector(PackClip, plane);
                visual.SetPropertyBlock(properties);
            }
        }
    }
}
