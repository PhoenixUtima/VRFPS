using System.Collections.Generic;
using System.Globalization;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Combat;
using VRFPS.Core;

namespace VRFPS.Net
{
    /// <summary>
    /// Mesure d'une liaison (« -mesure », des deux côtés) : l'hôte renvoie les demandes et envoie un flux à chaque pas réseau ;
    /// l'invité mesure l'aller-retour et les trous du flux, écrit un résumé au journal et quitte. Les deux mesurent leurs images.
    /// </summary>
    public class NetworkProbe : MonoBehaviour
    {
        const string Ask = "VRFPS.Mesure.Demande", Answer = "VRFPS.Mesure.Retour", Flow = "VRFPS.Mesure.Flux";
        /// <summary>Entre deux demandes (s) ; début de partie laissé de côté (s).</summary>
        const float AskEvery = 0.05f, Settle = 3f;

        /// <summary>Aller-retour des messages pressés (position, tir) et sûrs (chargeur, ramassage) ; trous du flux (ms).</summary>
        public readonly LinkStats Fast = new LinkStats(), Safe = new LinkStats(), Gaps = new LinkStats();
        /// <summary>Durée des images (ms), écran non attendu.</summary>
        public readonly LinkStats Frames = new LinkStats();

        NetworkManager _nm;
        BridgeLink _bridge;
        int _seconds, _asked, _flowSeq, _flowSeen, _flowFirst = -1, _flowLast;
        double _start, _next, _lastFlow;
        float _walked;
        long _in, _out;
        bool _quit;
        readonly HashSet<ulong> _guests = new HashSet<ulong>();
        readonly Dictionary<Bot, Vector3> _bots = new Dictionary<Bot, Vector3>();

        public bool Done { get; private set; }

        static double Now => Time.realtimeSinceStartupAsDouble;

        /// <summary>À appeler une fois connecté. <paramref name="quit"/> : fermer le jeu à la fin de la mesure.</summary>
        public static NetworkProbe Attach(NetworkManager nm, int seconds, BridgeLink bridge = null, bool quit = false)
        {
            var p = nm.gameObject.AddComponent<NetworkProbe>();
            p._nm = nm;
            p._seconds = seconds;
            p._bridge = bridge;
            p._quit = quit;
            p._start = Now + Settle;
            QualitySettings.vSyncCount = 0; // la vraie durée d'une image, pas celle de l'écran
            if (Application.isBatchMode) Application.targetFrameRate = 60; // invité sans affichage : ne pas prendre tout un cœur
            var m = nm.CustomMessagingManager;
            if (nm.IsServer)
            {
                m.RegisterNamedMessageHandler(Ask, p.OnAsk);
                nm.NetworkTickSystem.Tick += p.SendFlow;
            }
            else
            {
                m.RegisterNamedMessageHandler(Answer, p.OnAnswer);
                m.RegisterNamedMessageHandler(Flow, p.OnFlow);
            }
            return p;
        }

        void OnDestroy()
        {
            if (_nm && _nm.NetworkTickSystem != null) _nm.NetworkTickSystem.Tick -= SendFlow;
        }

        static NetworkDelivery Delivery(bool safe) => safe ? NetworkDelivery.ReliableSequenced : NetworkDelivery.Unreliable;

        void OnAsk(ulong from, FastBufferReader reader)
        {
            reader.ReadValueSafe(out bool safe);
            reader.ReadValueSafe(out double sent);
            if (_guests.Add(from)) // un de plus : les images de l'hôte se mesurent une fois tout le monde là
            {
                _start = Now + Settle;
                Frames.Clear();
            }
            Send(Answer, from, safe, sent);
        }

        void Send(string message, ulong to, bool safe, double sent)
        {
            using var w = new FastBufferWriter(16, Allocator.Temp);
            w.WriteValueSafe(safe);
            w.WriteValueSafe(sent);
            _nm.CustomMessagingManager.SendNamedMessage(message, to, w, Delivery(safe));
        }

        void SendFlow()
        {
            _guests.IntersectWith(_nm.ConnectedClientsIds);
            if (_guests.Count == 0) return;
            _flowSeq++;
            foreach (var g in _guests)
            {
                using var w = new FastBufferWriter(8, Allocator.Temp);
                w.WriteValueSafe(_flowSeq);
                _nm.CustomMessagingManager.SendNamedMessage(Flow, g, w, NetworkDelivery.Unreliable);
            }
        }

        bool Measuring => !Done && Now >= _start;

        void OnAnswer(ulong from, FastBufferReader reader)
        {
            reader.ReadValueSafe(out bool safe);
            reader.ReadValueSafe(out double sent);
            if (Measuring && sent >= _start) (safe ? Safe : Fast).Add((float)((Now - sent) * 1000.0));
        }

        void OnFlow(ulong from, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int seq);
            if (!Measuring) return;
            double now = Now;
            if (_flowFirst < 0) _flowFirst = seq;
            else if (now - _lastFlow > 0.0005) Gaps.Add((float)((now - _lastFlow) * 1000.0)); // même image : arrivés ensemble
            _lastFlow = now;
            _flowLast = Mathf.Max(_flowLast, seq);
            _flowSeen++;
        }

        void Update()
        {
            if (!_nm || Done) return;
            double now = Now;
            if (now >= _start) Frames.Add(Time.unscaledDeltaTime * 1000f);
            if (_nm.IsServer)
            {
                if (_guests.Count == 0 || now < _start + _seconds) return;
                Done = true;
                Debug.Log($"[VRFPS] mesure hôte : {_nm.ConnectedClientsIds.Count} joueurs, " + FrameSummary());
                return;
            }
            if (!_nm.IsConnectedClient) return;
            if (now >= _next)
            {
                _next = now + AskEvery;
                if (now >= _start && now < _start + _seconds - 1) _asked++; // les dernières ont le temps de revenir
                Send(Ask, NetworkManager.ServerClientId, false, now);
                Send(Ask, NetworkManager.ServerClientId, true, now);
            }
            if (now < _start)
            {
                if (_bridge != null) (_in, _out) = (_bridge.BytesIn, _bridge.BytesOut);
                return;
            }
            foreach (var b in FindObjectsByType<Bot>(FindObjectsSortMode.None))
            {
                var at = b.transform.position;
                if (_bots.TryGetValue(b, out var before)) _walked += Mathf.Min(1f, Vector3.Distance(before, at));
                _bots[b] = at;
            }
            if (now < _start + _seconds) return;
            Done = true;
            Debug.Log("[VRFPS] mesure : " + Summary());
            if (_quit) Application.Quit();
        }

        string FrameSummary() => string.Format(CultureInfo.InvariantCulture, "images {0}, médiane {1:0.0} ms, 99 % sous {2:0.0}, pire {3:0.0}",
            Frames.Count, Frames.Percentile(50), Frames.Percentile(99), Frames.Percentile(100));

        public string Summary()
        {
            var c = CultureInfo.InvariantCulture;
            string Line(LinkStats s) => string.Format(c, "médiane {0:0} ms, 95 % sous {1:0}, 99 % sous {2:0}, pire {3:0}",
                s.Percentile(50), s.Percentile(95), s.Percentile(99), s.Percentile(100));
            int sentFlow = _flowFirst < 0 ? 0 : _flowLast - _flowFirst + 1;
            var text = string.Format(c, "{0} s ; pressés {1} reçus sur {2} environ, {3} ; sûrs {4} reçus, {5} ; flux {6} reçus sur {7}, trous {8}, "
                + "plus de 50 ms : {9}, plus de 100 ms : {10} ; objets {11}, bots {12}, marche {13:0} m",
                _seconds, Fast.Count, _asked, Line(Fast), Safe.Count, Line(Safe), _flowSeen, sentFlow, Line(Gaps), Gaps.Above(50f), Gaps.Above(100f),
                _nm.SpawnManager.SpawnedObjects.Count, _bots.Count, _walked);
            if (_bridge != null)
                text += string.Format(c, " ; débit reçu {0:0.0} Ko/s, envoyé {1:0.0} Ko/s", (_bridge.BytesIn - _in) / 1024.0 / _seconds,
                    (_bridge.BytesOut - _out) / 1024.0 / _seconds);
            return text + " ; " + FrameSummary();
        }
    }
}
