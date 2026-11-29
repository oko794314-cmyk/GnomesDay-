using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GnomesDay.Puzzles
{
    public class PuzzleDoor : MonoBehaviour
    {
        public string group;
        public PuzzleInput[] inputs = new PuzzleInput[0];
        public float lift = 3.2f;
        public bool latch = true;
        public bool open;
        private Vector3 rest;
        private void Awake() => rest = transform.localPosition;
        private void Update()
        {
            bool solved = inputs.Length > 0 && inputs.All(i => i && i.Solved);
            if (solved) open = true; else if (!latch) open = false;
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, rest + Vector3.up * (open ? lift : 0), Time.deltaTime * 1.6f);
        }
    }
}
