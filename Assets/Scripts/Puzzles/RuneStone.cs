using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GnomesDay.Puzzles
{
    public class RuneStone : PuzzleInput, IInteractable
    {
        public int step;
        public int target;
        public int faces = 4;
        private Quaternion rest;
        private float shown;
        public override bool Solved => step % faces == target % faces;
        public string Prompt => "Повернути руну";
        public Vector3 InteractPoint => transform.position + Vector3.up * .6f;
        public bool CanInteract(RowanTraversal gnome) => true;
        public void Interact(RowanTraversal gnome) => step = (step + 1) % faces;
        private void Awake() => rest = transform.localRotation;
        private void Update()
        {
            shown = Mathf.MoveTowardsAngle(shown, step * 360f / faces, Time.deltaTime * 240f);
            transform.localRotation = rest * Quaternion.AngleAxis(shown, Vector3.up);
        }
    }
}
