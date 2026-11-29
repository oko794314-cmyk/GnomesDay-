using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GnomesDay.Puzzles
{
    public class PressurePlate : PuzzleInput
    {
        public float heavyMass = 20f;
        public float travel = .07f;
        private readonly HashSet<Collider> on = new HashSet<Collider>();
        private Transform visual;
        private Vector3 rest;
        public override bool Solved => on.Count > 0;

        private void Awake()
        {
            visual = transform.childCount > 0 ? transform.GetChild(0) : null;
            if (visual) rest = visual.localPosition;
        }

        private static bool Counts(Collider c, float heavy)
        {
            if (c.GetComponentInParent<RowanTraversal>()) return true;
            var body = c.attachedRigidbody;
            return body && !body.isKinematic && body.mass >= heavy;
        }

        private void OnTriggerEnter(Collider other) { if (Counts(other, heavyMass)) on.Add(other); }
        private void OnTriggerExit(Collider other) { on.Remove(other); }

        private void Update()
        {
            on.RemoveWhere(c => !c || !c.enabled);
            if (visual) visual.localPosition = Vector3.Lerp(visual.localPosition, rest - Vector3.up * (Solved ? travel : 0), Time.deltaTime * 12);
        }
    }
}
