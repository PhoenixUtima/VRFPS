using System.Collections;
using System.Net;
using System.Net.Sockets;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Player;
using VRFPS.Session;
using VRFPS.Urban;

namespace VRFPS.Net
{
    /// <summary>Partie demandée par le menu de démarrage : à créer, ou à rejoindre.</summary>
    public sealed class MatchRequest
    {
        public MatchSetup Setup = MatchSetup.Range;
        public bool Client;
        /// <summary>Au stand, dans le magasin.</summary>
        public bool Shop;
        /// <summary>Au stand, avec les consignes de l'entraînement (<see cref="Desktop.Training"/>).</summary>
        public bool Training;
        /// <summary>Invité : adresse de l'hôte, ou nom de domaine de son pont (<see cref="Bridge"/>).</summary>
        public string Address;
        public ushort? Port;
        public bool Bridge;
        public string Code;
    }

    /// <summary>
    /// Lance la partie dans la scène de jeu : celle du menu (<see cref="Request"/>), sinon celle de la ligne de commande ou du
    /// joueur virtuel (<see cref="DesktopMode.Launch"/>), sinon un stand sur ce PC.
    /// Sans casque, ou si le clavier est demandé, le joueur joue au clavier et à la souris (<see cref="DesktopPlayer"/>).
    /// </summary>
    public class SessionBootstrap : MonoBehaviour
    {
        public const string MenuScene = "Menu", GameScene = "Range";
        /// <summary>Attente entre deux essais d'un client au clavier qui n'a pas (ou plus) d'hôte (s).</summary>
        public const float RetrySeconds = 2f;
        /// <summary>Invité venu du menu : essais d'une seconde avant de dire que l'hôte ne répond pas.</summary>
        const int JoinTries = 12;

        public bool AutoStart = true;
        public string Address = "127.0.0.1";
        public ushort Port = 7777;

        /// <summary>Partie choisie au menu ; gardée tant qu'on n'y est pas revenu.</summary>
        public static MatchRequest Request;
        /// <summary>Pourquoi on est revenu au menu ; montré puis oublié par celui-ci. Vide : départ voulu. Null : premier lancement.</summary>
        public static string BackToMenu;

        /// <summary>Le joueur est à sa place et la carte est debout : l'écran de chargement peut s'effacer.</summary>
        public static bool Arrived;

        /// <summary>Place du joueur de cette machine : il y revient après avoir été mis hors combat.</summary>
        public static Vector3? Home { get; private set; }

        /// <summary>Pose le joueur de cette machine à cette place, qui devient la sienne ; en ville, son râtelier le suit.</summary>
        public static void Settle(Pose place)
        {
            var rig = FindAnyObjectByType<PlayerInputs>();
            if (!rig) return;
            Home = place.position;
            var body = rig.GetComponent<CharacterController>();
            if (body) body.enabled = false; // sinon il remet le joueur où il était
            rig.transform.SetPositionAndRotation(place.position, place.rotation);
            if (rig.TryGetComponent<Desktop.DesktopPlayer>(out var screen)) screen.FaceAhead(); // sinon le regard d'avant s'ajoute : face au mur de l'abri
            if (body) body.enabled = true;
            LastPlace = place.position;
            if (City.Playing) City.Furnish(place);
        }

        /// <summary>Dernière place où ce joueur a été posé.</summary>
        public static Vector3 LastPlace { get; private set; }

        /// <summary>Partie en ville : attendre qu'elle soit debout, puis aller à sa place de départ.</summary>
        static IEnumerator EnterCity(NetworkManager nm)
        {
            while (nm && nm.IsListening && City.Pending) yield return null;
            if (City.Playing && !s_inCity) ToSpawn();
            Arrived = true;
        }

        static Pose s_stand;
        static bool s_inCity;

        /// <summary>Poste de tir de cette place, au stand.</summary>
        public static Pose Stand(int spot) => new Pose(s_stand.position + SpawnSpots.Offset(spot), s_stand.rotation);

        /// <summary>La ville vient de se dresser autour du joueur : à son abri. Une manche en cours le placera ensuite où il faut.</summary>
        public static void ToSpawn()
        {
            if (!City.Playing || !PlayerAvatar.Local) return;
            s_inCity = true;
            Settle(City.Current.Home ?? City.Current.Spawn(PlayerAvatar.Local.Spot));
        }

        /// <summary>Retour à la salle de préparation.</summary>
        public static void ToStand()
        {
            s_inCity = false;
            if (PlayerAvatar.Local) Settle(Stand(PlayerAvatar.Local.Spot));
        }

        static SessionBootstrap s_current;
        BridgeLink _bridge;
        bool _leaving;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Request = null;
            BackToMenu = null;
        }

        void Awake() => s_current = this;

        void OnDestroy()
        {
            if (s_current == this) s_current = null;
            _bridge?.Dispose();
        }

        /// <summary>Une partie tourne et on peut la quitter pour le menu.</summary>
        public static bool CanLeave => s_current && s_current.AutoStart && !s_current._leaving;

        /// <summary>Quitte la partie (l'hôte la ferme pour tous) et revient au menu, avec la raison s'il y en a une.</summary>
        public static void Leave(string reason = "")
        {
            if (!CanLeave) return;
            s_current._leaving = true;
            s_current.StopAllCoroutines();
            s_current.StartCoroutine(s_current.GoTo(MenuScene, reason));
        }

        IEnumerator GoTo(string scene, string reason)
        {
            if (scene == MenuScene) UI.LoadingScreen.Cover();
            var nm = NetworkManager.Singleton;
            if (nm)
            {
                nm.Shutdown();
                while (nm && nm.ShutdownInProgress) yield return null;
                if (nm) Destroy(nm.gameObject);
            }
            if (scene == MenuScene)
            {
                Request = null;
                BackToMenu = reason ?? "";
            }
            SceneManager.LoadScene(scene);
        }

        IEnumerator Start()
        {
            var start = FindAnyObjectByType<PlayerInputs>();
            Home = start ? start.transform.position : (Vector3?)null;
            s_inCity = false;
            if (start) s_stand = new Pose(start.transform.position, start.transform.rotation);
            if (!AutoStart) yield break;
            yield return HeadsetStart.Choose(gameObject);
            bool keyboard = DesktopMode.Keyboard == true;
            if (keyboard) DesktopPlayer.Attach(FindAnyObjectByType<PlayerInputs>());

            var nm = NetworkManager.Singleton;
            if (!nm) { Debug.LogError("[VRFPS] NetworkManager absent"); yield break; }
            var launch = DesktopMode.Launch;
            var request = Request ?? new MatchRequest
            {
                Setup = launch.Mode == MatchMode.Free ? new MatchSetup(Opposition.Range, MatchRules.MaxPlaces, launch.Access)
                    : new MatchSetup(launch.Bots > 0 ? Opposition.PlayersAndBots : Opposition.PlayersOnly,
                        launch.Bots > 0 ? launch.Bots + 1 : MatchRules.MaxPlaces, launch.Access, mode: launch.Mode),
                Client = launch.Client, Address = launch.Address, Port = launch.Port, Bridge = launch.Bridge, Code = launch.Code,
            };
            if (request.Client) yield return Join(nm, request, launch, keyboard);
            else yield return HostMatch(nm, request, launch);
        }

        IEnumerator HostMatch(NetworkManager nm, MatchRequest request, LaunchOptions launch)
        {
            var transport = nm.GetComponent<UnityTransport>();
            // Un pont de la ligne de commande est tenu par l'essai, pas par le jeu : la partie n'ouvre rien elle-même.
            bool webSocket = request.Bridge || request.Setup.Access == MatchAccess.Internet;
            ushort port = request.Port ?? (Request == null ? Port : FreePort(Port, webSocket));
            transport.UseWebSockets = webSocket;
            // N'écouter que ce PC, sauf si la partie est ouverte au réseau local : le pont aussi arrive par ce PC.
            transport.SetConnectionData(true, "127.0.0.1", port, request.Setup.Access == MatchAccess.Lan ? "0.0.0.0" : "127.0.0.1");
            var host = MatchHost.Attach(nm, request.Setup, port, request.Code);
            if (!nm.StartHost())
            {
                Debug.LogError("[VRFPS] la partie ne démarre pas (port " + port + ")");
                if (Request != null) Leave("La partie n'a pas pu démarrer.");
                yield break;
            }
            host.Open();
            yield return EnterCity(nm);
            // « -magasin 0|1|2 » : droit à cette page (essais du jeu construit).
            var args = System.Environment.GetCommandLineArgs();
            int page = System.Array.IndexOf(args, "-magasin");
            if (page >= 0) { request.Shop = true; if (page + 1 < args.Length && byte.TryParse(args[page + 1], out byte wanted)) Shop.ShopRoom.FirstPage = (Shop.ShopPage)(wanted % 3); }
            if (request.Shop && Shop.ShopRoom.Current)
            {
                Settle(new Pose(Shop.ShopRoom.Current.Entry.position, Shop.ShopRoom.Current.Entry.rotation));
                Shop.ShopRoom.OpenOnArrival = DesktopMode.Keyboard == true;
            }
            if ((request.Training || System.Array.IndexOf(args, "-entrainement") >= 0) && DesktopMode.Keyboard == true) VRFPS.Desktop.Training.Begin();
            if (launch.MeasureSeconds > 0) NetworkProbe.Attach(nm, launch.MeasureSeconds);
            if (Request != null || launch.Bots <= 0) yield break;
            while (nm && nm.IsListening && !(SessionSettings.Current && SessionSettings.Current.IsSpawned)) yield return null;
            if (SessionSettings.Current) SessionSettings.Current.Request(SettingId.Bots, launch.Bots);
        }

        IEnumerator Join(NetworkManager nm, MatchRequest request, LaunchOptions launch, bool keyboard)
        {
            var transport = nm.GetComponent<UnityTransport>();
            transport.UseWebSockets = request.Bridge;
            if (request.Bridge)
            {
                _bridge = new BridgeLink(request.Address);
                transport.SetConnectionData(true, "127.0.0.1", _bridge.Port); // « -port » ne concerne pas le relais
            }
            else transport.SetConnectionData(request.Address ?? Address, request.Port ?? Port);
            if (Request != null) transport.MaxConnectAttempts = JoinTries;
            nm.NetworkConfig.ConnectionApproval = true; // comme l'hôte : réglages comparés à la connexion
            nm.NetworkConfig.ConnectionData = JoinTicket.Write(request.Code, Application.buildGUID);

            float asked = Time.realtimeSinceStartup;
            nm.StartClient();
            while (nm && nm.IsListening && !nm.IsConnectedClient) yield return null;
            bool entered = nm && nm.IsConnectedClient;
            if (entered)
            {
                Debug.Log($"[VRFPS] connecté en {(Time.realtimeSinceStartup - asked) * 1000f:0} ms{(request.Bridge ? " par le pont" : "")}");
                MatchStatus.Show(request.Code);
                while (nm && nm.IsConnectedClient && !PlayerAvatar.Local) yield return null;
                if (PlayerAvatar.Local) TakeOwnSpot(PlayerAvatar.Local.Spot);
                yield return EnterCity(nm);
                if (launch.MeasureSeconds > 0) NetworkProbe.Attach(nm, launch.MeasureSeconds, _bridge, quit: true);
            }
            if (Request == null && !keyboard) yield break;

            while (nm && nm.IsListening && !nm.ShutdownInProgress) yield return null;
            var reason = nm ? JoinTicket.Refusal(nm.DisconnectReason) : null;
            MatchStatus.Clear();
            if (Request != null)
            {
                Leave(reason != null ? reason
                    : entered ? "La partie est terminée : l'hôte est parti ou la connexion est coupée."
                    : "L'hôte ne répond pas. Vérifie que vous avez la même version du jeu.");
                yield break;
            }
            // Au clavier, lancé par la ligne de commande : la fenêtre reste ouverte d'une partie à l'autre, on recommence à zéro.
            if (reason != null) Debug.LogWarning("[VRFPS] refusé : " + reason);
            yield return new WaitForSeconds(RetrySeconds);
            yield return GoTo(GameScene, null);
        }

        /// <summary>Le port voulu s'il est libre, sinon un autre : deux parties peuvent tourner sur ce PC.</summary>
        static ushort FreePort(ushort wanted, bool tcp)
        {
            foreach (int port in new[] { wanted, 0 })
                try
                {
                    using var s = tcp ? new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)
                        : new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                    s.ExclusiveAddressUse = true;
                    s.Bind(new IPEndPoint(IPAddress.Any, port));
                    return (ushort)((IPEndPoint)s.LocalEndPoint).Port;
                }
                catch (SocketException) { /* pris : le suivant */ }
            return wanted;
        }

        /// <summary>Invité : à la place donnée par l'hôte, pas dans le corps d'un autre.</summary>
        static void TakeOwnSpot(int spot)
        {
            var rig = FindAnyObjectByType<PlayerInputs>();
            if (rig && Home.HasValue) Settle(new Pose(Home.Value + SpawnSpots.Offset(spot), rig.transform.rotation));
        }
    }
}
