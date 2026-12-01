using UnityEngine;

namespace GnomesDay.World
{
    // Windmill sails / waterwheel: a steady turn with a slow breath in speed (gusts, current).
    public sealed class OakSpin : MonoBehaviour
    {
        public Vector3 axis = Vector3.forward;
        public float speed = 20f;
        private float seed;
        private void Start() => seed = Random.value * 10f;
        private void Update() => transform.Rotate(axis, speed * (0.85f + 0.3f * Mathf.PerlinNoise(Time.time * .15f, seed)) * Time.deltaTime, Space.Self);
    }
}
