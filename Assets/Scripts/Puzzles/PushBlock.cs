using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GnomesDay.Puzzles
{
    public class PushBlock : MonoBehaviour
    {
        private void Reset() => Setup(GetComponent<Rigidbody>());
        public static void Setup(Rigidbody body)
        {
            body.mass = 80f; body.linearDamping = 2.5f; body.angularDamping = 5f;
            body.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;
        }
    }
}
