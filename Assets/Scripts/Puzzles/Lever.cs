using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GnomesDay.Puzzles
{
    public class Lever : PuzzleInput, IInteractable
    {
        public bool on;
        public bool wantOn = true;
        public float swing = 70f;
        private Quaternion rest;
        public override bool Solved => on == wantOn;
        public string Prompt => on ? "Опустити важіль" : "Підняти важіль";
        public Vector3 InteractPoint => transform.position + transform.up * .45f;
        public bool CanInteract(RowanTraversal gnome) => true;
        public void Interact(RowanTraversal gnome) => on = !on;
        private void Awake() => rest = transform.localRotation;
        private void Update()
        {
            var target = rest * Quaternion.Euler(on ? -swing * .5f : swing * .5f, 0, 0);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, target, Time.deltaTime * 10);
        }
    }
}
