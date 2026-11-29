using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GnomesDay.Puzzles
{
    public abstract class PuzzleInput : MonoBehaviour
    {
        public string group;
        public abstract bool Solved { get; }
    }
}
