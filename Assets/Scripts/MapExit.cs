using UnityEngine;
using UnityEngine.SceneManagement;

namespace GnomesDay
{
    // Trigger at the end of a map (Blender empty GD_Exit / GD_Exit_<Scene>): walking into it loads the next world,
    // so the biomes chain upward toward the Sky Isle.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class MapExit : MonoBehaviour
    {
        public string nextScene;
        private bool used;

        private void Reset() => GetComponent<BoxCollider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (used || string.IsNullOrEmpty(nextScene)) return;
            if (!other.GetComponentInParent<RowanTraversal>()) return;
            if (!Application.CanStreamedLevelBeLoaded(nextScene)) { Debug.LogWarning("MapExit: scene not in build: " + nextScene); return; }
            used = true;
            PlayerPrefs.SetInt("GnomesDay.startNew", 1);
            SceneManager.LoadScene(nextScene);
        }
    }
}
