using System;
using System.Collections;
using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Session;

namespace VRFPS.Net
{
    /// <summary>
    /// Hôte d'une partie : qui peut entrer (code, version, places), bots aux places vides, réponse au réseau local, pont et
    /// annuaire pour Internet. La partie se joue pendant que le pont s'ouvre ; un échec ne l'arrête pas.
    /// </summary>
    public class MatchHost : MonoBehaviour
    {
        const float RenewSeconds = 180f, RetrySeconds = 10f, CheckSeconds = 10f;
        const int MaxBridgeTries = 3;

        NetworkManager _nm;
        MatchSetup _setup;
        ushort _port;
        bool _needsCode;
        string _key;
        LanBeacon _beacon;
        BridgeHost _bridge;

        /// <summary>Code de la partie ; null : pas (encore) de code.</summary>
        public string Code { get; private set; }
        public BridgeState? Bridge => _bridge?.State;

        /// <summary>À appeler avant <c>StartHost</c>. <paramref name="code"/> : code imposé (ligne de commande), ou null.</summary>
        public static MatchHost Attach(NetworkManager nm, MatchSetup setup, ushort port, string code = null)
        {
            var h = nm.gameObject.AddComponent<MatchHost>();
            h._nm = nm;
            h._setup = setup;
            h._port = port;
            h.Code = code ?? (setup.Access == MatchAccess.Lan ? NewCode() : null);
            h._needsCode = h.Code != null || setup.Access == MatchAccess.Internet;
            nm.NetworkConfig.ConnectionApproval = true;
            nm.ConnectionApprovalCallback = h.Approve;
            SessionSettings.Match = setup;
            MatchStatus.Show(h.Code);
            return h;
        }

        static string NewCode()
        {
            using var random = System.Security.Cryptography.RandomNumberGenerator.Create();
            var four = new byte[4];
            return JoinCode.Create(max =>
            {
                random.GetBytes(four);
                return (int)(BitConverter.ToUInt32(four, 0) % (uint)max);
            });
        }

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            var answer = request.ClientNetworkId == NetworkManager.ServerClientId ? JoinAnswer.Welcome
                : _needsCode && Code == null ? JoinAnswer.WrongCode // pont ouvert, code pas encore reçu : personne ne peut l'avoir
                : JoinTicket.Check(request.Payload, Code, Application.buildGUID, _nm.ConnectedClientsIds.Count, _setup.Places);
            response.Approved = response.CreatePlayerObject = answer == JoinAnswer.Welcome;
            response.Reason = JoinTicket.Reason(answer);
        }

        /// <summary>La partie tourne : s'annoncer au réseau local, ou ouvrir le pont.</summary>
        public void Open()
        {
            if (_setup.Access == MatchAccess.Lan)
                try { _beacon = new LanBeacon(Code, _port); }
                catch (System.Net.Sockets.SocketException e)
                {
                    Debug.LogWarning("[VRFPS] réseau local : " + e.Message);
                    MatchStatus.Show(Code, "Le réseau local ne peut pas trouver cette partie (port " + LanCall.Port + " déjà pris).");
                }
            else if (_setup.Access == MatchAccess.Internet) StartCoroutine(KeepBridge());
        }

        IEnumerator KeepBridge()
        {
            for (int tries = 1; tries <= MaxBridgeTries; tries++)
            {
                MatchStatus.Show(null, "Ouverture sur Internet…");
                var program = BridgeHost.Find();
                if (program == null) { MatchStatus.Show(null, UnityEngine.Application.isMobilePlatform ? BridgeHost.OnPhone : BridgeHost.Missing); yield break; }
                Debug.Log("[VRFPS] pont : " + program);
                try { _bridge = BridgeHost.Open(program, _port); }
                catch (System.ComponentModel.Win32Exception e) { Debug.LogWarning("[VRFPS] pont : " + e.Message); }
                while (_bridge != null && _bridge.State == BridgeState.Opening) yield return null;
                if (_bridge != null && _bridge.State == BridgeState.Open)
                {
                    // Le code seulement quand un ami peut entrer : l'adresse arrive parfois plusieurs minutes après.
                    float asked = Time.realtimeSinceStartup;
                    for (bool reachable = false; !reachable && _bridge.State == BridgeState.Open;)
                    {
                        var ask = BridgeEdge.Reachable(_bridge.HostName);
                        while (!ask.IsCompleted) yield return null;
                        reachable = ask.Result;
                        if (reachable)
                        {
                            Debug.Log($"[VRFPS] pont joignable après {Time.realtimeSinceStartup - asked:F0} s : {_bridge.HostName}");
                            break;
                        }
                        MatchStatus.Show(null, "Cloudflare prépare l'adresse : le code arrive, parfois après plusieurs minutes. Tu peux déjà jouer.");
                        for (float end = Time.realtimeSinceStartup + CheckSeconds; Time.realtimeSinceStartup < end && _bridge.State == BridgeState.Open;) yield return null;
                    }
                    tries = 0; // il a marché : s'il tombe plus tard, on retente autant de fois
                    yield return KeepCode(_bridge.HostName);
                }
                Forget();
                MatchStatus.Show(null, BridgeHost.Refused + " Nouvel essai…");
                yield return new WaitForSecondsRealtime(RetrySeconds);
            }
            MatchStatus.Show(null, BridgeHost.Refused + " Reviens au menu pour réessayer.");
        }

        /// <summary>Demande un code pour ce pont, puis le garde valable. Se termine quand le pont tombe.</summary>
        IEnumerator KeepCode(string hostName)
        {
            while (_bridge.State == BridgeState.Open)
            {
                var ask = _key == null ? CodeBook.Open(hostName) : CodeBook.Renew(Code, _key);
                while (!ask.IsCompleted) yield return null;
                var answer = ask.Result;
                float wait = RenewSeconds;
                if (_key == null && answer.Error == null)
                {
                    Code = answer.Code;
                    _key = answer.Key;
                    Debug.Log("[VRFPS] partie ouverte sur Internet, code " + Code);
                    MatchStatus.Show(Code);
                }
                else if (_key == null)
                {
                    MatchStatus.Show(null, answer.Error + " Nouvel essai…");
                    wait = RetrySeconds;
                }
                else if (answer.Unknown) // oublié (PC en veille) : un autre code
                {
                    Code = _key = null;
                    continue;
                }
                else if (answer.Error != null) wait = RetrySeconds; // le code est encore bon quelques minutes
                for (float end = Time.realtimeSinceStartup + wait; Time.realtimeSinceStartup < end && _bridge.State == BridgeState.Open;) yield return null;
            }
        }

        /// <summary>Ferme le pont et rend le code.</summary>
        Task Forget()
        {
            _bridge?.Dispose();
            _bridge = null;
            var closing = _key != null ? CodeBook.Close(Code, _key) : Task.CompletedTask;
            if (_setup.Access == MatchAccess.Internet) Code = null;
            _key = null;
            return closing;
        }

        bool _leveled;

        void Update()
        {
            if (!_nm || !_nm.IsListening || !_nm.IsServer || !MatchRules.SetsBots(_setup.Opposition)) return;
            var settings = SessionSettings.Current;
            if (!settings || !settings.IsSpawned) return;
            if (!_leveled) { _leveled = true; settings.Request(SettingId.BotLevel, (int)_setup.Level); }
            int want = MatchRules.Bots(_setup, _nm.ConnectedClientsIds.Count);
            if (settings.Values.Get(SettingId.Bots) != want) settings.SetBots(want);
        }

        void OnDestroy()
        {
            _beacon?.Dispose();
            Forget().Wait(800); // le jeu se ferme peut-être : laisser partir la demande ; sinon l'annuaire oublie seul
            SessionSettings.Match = MatchSetup.Range;
            MatchStatus.Clear();
        }
    }

    /// <summary>Ligne à montrer pendant la partie (tablette, écran du PC) : le code à donner, ou ce qui ne va pas.</summary>
    public static class MatchStatus
    {
        public static string Line { get; private set; } = "";

        public static void Show(string code, string trouble = null) =>
            Line = trouble ?? (string.IsNullOrEmpty(code) ? "" : "Code de la partie : " + JoinCode.Pretty(code));

        public static void Clear() => Line = "";
    }
}
