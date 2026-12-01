using System;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using Unity.Services.Multiplayer;

namespace GnomesDay.Net
{
    // Multiplayer entry point (Netcode for GameObjects). Solo play needs nothing; co-op is host + up to 3 clients:
    //   Host(port) / Join(ip, port)        direct connection (LAN, or the internet with port forwarding)
    //   HostWithCode() / JoinWithCode(c)   Relay through Unity Multiplayer Services (needs the project linked to Unity Cloud)
    // The host owns the expedition seed and sends it to every client on connect; clients report a hash of the
    // world they generated so a mismatch is caught. Command line: -gdhost [port], -gdjoin <ip> [port].
    [DefaultExecutionOrder(-2000)]
    public sealed class NetSession : MonoBehaviour
    {
        public const int MaxPlayers = 4, DefaultPort = 7777;
        public static NetSession Instance { get; private set; }
        public static int Seed { get; set; } = DateTime.Now.Year * 1000 + DateTime.Now.DayOfYear;
        public static Func<int> WorldHash;            // set by the world generator
        public string Status { get; private set; } = "Одиночна гра";
        public string JoinCode { get; private set; }
        public NetworkManager Manager { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (Instance) return;
            var go = new GameObject("Net session");
            DontDestroyOnLoad(go);
            go.AddComponent<NetSession>();
        }

        private void Awake()
        {
            Instance = this;
            Application.runInBackground = true;   // co-op: never freeze the simulation when the window loses focus
            Manager = gameObject.AddComponent<NetworkManager>();
            var transport = gameObject.AddComponent<UnityTransport>();
            Manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                EnableSceneManagement = false,
                ConnectionApproval = true,
                TickRate = 30,
            };
            var prefab = Resources.Load<GameObject>("Network/GnomeAvatar");
            if (prefab)
            {
                Manager.NetworkConfig.PlayerPrefab = prefab;
                Manager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = prefab });
            }
            else Debug.LogWarning("NetSession: Resources/Network/GnomeAvatar prefab missing, co-op disabled.");
            Manager.ConnectionApprovalCallback = Approve;
            Manager.OnClientConnectedCallback += OnConnected;
            Manager.OnClientDisconnectCallback += id => { if (!Manager.IsServer) Status = "Відключено від хоста"; };
            gameObject.AddComponent<NetMenu>();
        }

        private void Start()
        {
            var args = Environment.GetCommandLineArgs();
            // -gdscene <name>: switch to that build scene first, then host / join (player objects live in the scene)
            int sc = Array.IndexOf(args, "-gdscene");
            if (sc >= 0 && sc + 1 < args.Length && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != args[sc + 1])
            {
                UnityEngine.SceneManagement.SceneManager.sceneLoaded += AfterSceneSwitch;
                UnityEngine.SceneManagement.SceneManager.LoadScene(args[sc + 1]);
                return;
            }
            StartFromArgs(args);
        }

        private void AfterSceneSwitch(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= AfterSceneSwitch;
            StartFromArgs(Environment.GetCommandLineArgs());
        }

        private void StartFromArgs(string[] args)
        {
            int h = Array.IndexOf(args, "-gdhost"), j = Array.IndexOf(args, "-gdjoin");
            if (h >= 0) Host(h + 1 < args.Length && int.TryParse(args[h + 1], out int hp) ? hp : DefaultPort);
            else if (j >= 0 && j + 1 < args.Length) Join(args[j + 1], j + 2 < args.Length && int.TryParse(args[j + 2], out int jp) ? jp : DefaultPort);
        }

        private void Approve(NetworkManager.ConnectionApprovalRequest req, NetworkManager.ConnectionApprovalResponse res)
        {
            res.Approved = Manager.ConnectedClientsIds.Count < MaxPlayers;
            res.CreatePlayerObject = true;
            res.Reason = res.Approved ? "" : "Експедиція вже повна (4 гноми)";
        }

        private void OnConnected(ulong id)
        {
            if (Manager.IsServer)
            {
                Status = $"Хост · гномів: {Manager.ConnectedClientsIds.Count}/{MaxPlayers}" + (JoinCode != null ? $" · код {JoinCode}" : "");
                if (id != NetworkManager.ServerClientId)
                {
                    using var w = new FastBufferWriter(8, Allocator.Temp);
                    w.WriteValueSafe(Seed);
                    Manager.CustomMessagingManager.SendNamedMessage("gd.seed", id, w);
                }
            }
            else Status = "У грі як гість";
        }

        private void RegisterHandlers()
        {
            var cm = Manager.CustomMessagingManager;
            cm.RegisterNamedMessageHandler("gd.seed", (sender, reader) =>
            {
                reader.ReadValueSafe(out int seed);
                Seed = seed;
                Debug.Log("NetSession: expedition seed from host " + seed);
                int hash = WorldHash != null ? WorldHash() : 0;
                using var w = new FastBufferWriter(8, Allocator.Temp);
                w.WriteValueSafe(hash);
                cm.SendNamedMessage("gd.worldhash", NetworkManager.ServerClientId, w);
            });
            cm.RegisterNamedMessageHandler("gd.worldhash", (sender, reader) =>
            {
                reader.ReadValueSafe(out int hash);
                int mine = WorldHash != null ? WorldHash() : 0;
                Debug.Log(hash == mine ? $"NetSession: client {sender} world matches ({hash})" : $"NetSession: WORLD MISMATCH client {sender}: {hash} vs host {mine}");
            });
        }

        public bool Host(int port = DefaultPort)
        {
            var t = (UnityTransport)Manager.NetworkConfig.NetworkTransport;
            t.SetConnectionData("0.0.0.0", (ushort)port, "0.0.0.0");
            bool ok = Manager.StartHost();
            if (ok) RegisterHandlers();
            Status = ok ? $"Хост на порту {port} · гномів: 1/{MaxPlayers}" : "Не вдалося створити гру";
            Debug.Log("NetSession: " + Status);
            return ok;
        }

        public bool Join(string ip, int port = DefaultPort)
        {
            var t = (UnityTransport)Manager.NetworkConfig.NetworkTransport;
            t.SetConnectionData(ip, (ushort)port);
            bool ok = Manager.StartClient();
            if (ok) RegisterHandlers();
            Status = ok ? $"Підключення до {ip}:{port}…" : "Не вдалося підключитися";
            Debug.Log("NetSession: " + Status);
            return ok;
        }

        public void Leave()
        {
            if (Manager.IsListening) Manager.Shutdown();
            JoinCode = null;
            Status = "Одиночна гра";
        }

        // ---------------------------------------------------------------- Relay join codes (Multiplayer Services)
        public async Task<bool> HostWithCode()
        {
            try
            {
                await Services.EnsureSignedIn();
                var session = await Unity.Services.Multiplayer.MultiplayerService.Instance.CreateSessionAsync(
                    new SessionOptions { MaxPlayers = MaxPlayers, IsPrivate = true }.WithRelayNetwork());
                JoinCode = session.Code;
                RegisterHandlers();
                Status = $"Хост · код {JoinCode}";
                return true;
            }
            catch (Exception e)
            {
                Status = "Код недоступний: проєкт не прив'язано до Unity Cloud (" + e.GetType().Name + ")";
                Debug.LogWarning("NetSession relay host: " + e.Message);
                return false;
            }
        }

        public async Task<bool> JoinWithCode(string code)
        {
            try
            {
                await Services.EnsureSignedIn();
                await Unity.Services.Multiplayer.MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant());
                RegisterHandlers();
                Status = "У грі як гість (код " + code + ")";
                return true;
            }
            catch (Exception e)
            {
                Status = "Не вдалося приєднатися за кодом (" + e.GetType().Name + ")";
                Debug.LogWarning("NetSession relay join: " + e.Message);
                return false;
            }
        }

        private static class Services
        {
            public static async Task EnsureSignedIn()
            {
                if (Unity.Services.Core.UnityServices.State != Unity.Services.Core.ServicesInitializationState.Initialized)
                    await Unity.Services.Core.UnityServices.InitializeAsync();
                if (!Unity.Services.Authentication.AuthenticationService.Instance.IsSignedIn)
                    await Unity.Services.Authentication.AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
        }
    }
}
