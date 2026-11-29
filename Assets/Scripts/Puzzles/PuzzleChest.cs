using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GnomesDay.Puzzles
{
    public class PuzzleChest : MonoBehaviour
    {
        public PuzzleDoor door;
        public Transform lid;
        public float angle = -105f;
        private Quaternion rest;
        private void Awake() { if (lid) rest = lid.localRotation; }
        private void Update()
        {
            if (lid && door && door.open)
                lid.localRotation = Quaternion.Slerp(lid.localRotation, rest * Quaternion.Euler(angle, 0, 0), Time.deltaTime * 2);
        }
    }
}
