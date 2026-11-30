using System.Linq;
using UnityEngine;

namespace GnomesDay.Net
{
    // Minimal co-op panel (F2 on the title screen or in game; hidden until opened): create a game, join by IP or by code, leave.
    // A styled lobby screen comes with the UI pass; this keeps co-op testable now.
    public sealed class NetMenu : MonoBehaviour
    {
        private bool open;
        private string ip = "127.0.0.1", code = "";
        private GUIStyle box, button, label, field;

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F2)) open = !open;
        }

        private void Styles()
        {
            if (box != null) return;
            box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(14, 14, 12, 12) };
            button = new GUIStyle(GUI.skin.button) { fontSize = 18, fixedHeight = 36 };
            label = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
            field = new GUIStyle(GUI.skin.textField) { fontSize = 18, fixedHeight = 32 };
        }

        private void OnGUI()
        {
            var s = NetSession.Instance;
            if (!s) return;
            Styles();
            bool title = TrailFrontEnd.BlocksGameplay;
            // closed by default everywhere (title screen too): a small hint, the panel opens with F2
            if (!open)
            {
                if (s.Manager.IsListening || title)
                    GUI.Label(new Rect(Screen.width - 430, 10, 420, 26), s.Manager.IsListening ? $"{s.Status} · F2 — кооп" : "F2 — кооператив",
                        new GUIStyle(label) { alignment = TextAnchor.UpperRight, fontSize = 15 });
                return;
            }
            var r = new Rect(Screen.width - 380, title ? Screen.height - 420 : 60, 360, 360);
            GUILayout.BeginArea(r, box);
            GUILayout.Label("<b>Кооператив (1–4 гноми)</b>", new GUIStyle(label) { richText = true, fontSize = 20 });
            GUILayout.Label(s.Status, label);
            // what the friend types: this PC's address in the local network (port 7777)
            GUILayout.Label("Твій IP (дай другові): " + LocalIp(), new GUIStyle(label) { fontSize = 16 });
            if (!s.Manager.IsListening)
            {
                if (GUILayout.Button("Створити гру (хост)", button)) { s.Host(); Begin(); }
                GUILayout.Space(6);
                GUILayout.BeginHorizontal();
                ip = GUILayout.TextField(ip, field, GUILayout.Width(190));
                if (GUILayout.Button("За IP", button)) { s.Join(ip); Begin(); }
                GUILayout.EndHorizontal();
                // join by code (Relay) needs the project linked to Unity Cloud: hidden until then
                GUILayout.Label("Друг вводить твій IP і тисне «За IP».", new GUIStyle(label) { fontSize = 15 });
            }
            else
            {
                if (!string.IsNullOrEmpty(s.JoinCode)) GUILayout.Label($"Код для друзів: <b>{s.JoinCode}</b>", new GUIStyle(label) { richText = true, fontSize = 22 });
                GUILayout.Label($"Гномів у грі: {NetworkGnome.Count}", label);
                if (GUILayout.Button("Вийти з коопу", button)) s.Leave();
            }
            GUILayout.EndArea();
        }

        private static string localIp;

        private static string LocalIp()
        {
            if (localIp != null) return localIp;
            try
            {
                var ips = System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName());
                localIp = string.Join(", ", System.Array.FindAll(ips, a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                    !System.Net.IPAddress.IsLoopback(a)).Select(a => a.ToString()));
            }
            catch { localIp = ""; }
            if (string.IsNullOrEmpty(localIp)) localIp = "127.0.0.1";
            return localIp;
        }

        private void Begin()
        {
            open = false;
            var fe = FindFirstObjectByType<TrailFrontEnd>();
            if (fe && !fe.Started) fe.Play(false);
        }
    }
}
