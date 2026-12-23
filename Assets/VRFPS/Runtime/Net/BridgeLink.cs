using System;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Net
{
    /// <summary>
    /// Invité d'un pont Cloudflare : relais sur ce PC. Le jeu s'y connecte en WebSocket simple ; le relais chiffre, annonce le
    /// nom de domaine (<see cref="BridgeRules.WithHost"/>, ce qu'Unity Transport ne sait pas faire), puis passe les octets
    /// tels quels dans les deux sens.
    /// </summary>
    public sealed class BridgeLink : IDisposable
    {
        const int MaxHello = 4096;

        readonly string _hostName;
        readonly int _remotePort;
        readonly bool _secure;
        readonly TcpListener _listener;
        TcpClient _near, _far;
        volatile bool _closed;
        long _bytesIn, _bytesOut;

        /// <summary>Port de ce PC où le jeu se connecte (127.0.0.1 seulement).</summary>
        public ushort Port { get; }

        /// <summary>Octets reçus de l'hôte et envoyés vers lui, avant chiffrement.</summary>
        public long BytesIn => Interlocked.Read(ref _bytesIn);
        public long BytesOut => Interlocked.Read(ref _bytesOut);

        /// <param name="secure">Faux : essais automatiques, sans certificat.</param>
        public BridgeLink(string hostName, int remotePort = BridgeRules.SecurePort, bool secure = true)
        {
            _hostName = hostName;
            _remotePort = remotePort;
            _secure = secure;
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start(1);
            Port = (ushort)((IPEndPoint)_listener.LocalEndpoint).Port;
            Run(Accept, "pont : attente");
        }

        static void Run(ThreadStart work, string name) => new Thread(work) { IsBackground = true, Name = name }.Start();

        void Accept()
        {
            while (!_closed)
            {
                TcpClient near;
                try { near = _listener.AcceptTcpClient(); }
                catch (Exception) when (_closed) { return; }
                catch (SocketException) { continue; }
                Serve(near); // un seul jeu par relais : une nouvelle connexion attend la fin de la précédente
            }
        }

        void Serve(TcpClient near)
        {
            TcpClient far = null;
            _near = near;
            try
            {
                var address = BridgeEdge.Resolve(_hostName);
                _far = far = new TcpClient(address.AddressFamily);
                if (_closed) return;
                near.NoDelay = far.NoDelay = true; // petits messages : partir tout de suite
                far.Connect(address, _remotePort);
                Stream outside = far.GetStream();
                if (_secure)
                {
                    var tls = new SslStream(outside);
                    tls.AuthenticateAsClient(_hostName); // refuse un certificat qui n'est pas celui du nom demandé
                    outside = tls;
                }
                var inside = near.GetStream();
                var hello = ReadHello(inside);
                if (hello == null) return;
                outside.Write(hello, 0, hello.Length);
                outside.Flush();
                Run(() => Pump(outside, inside, near, far, ref _bytesIn), "pont : retour");
                Pump(inside, outside, near, far, ref _bytesOut);
            }
            catch (Exception e)
            {
                if (!_closed) Debug.LogWarning("[VRFPS] pont vers " + _hostName + " : " + e.Message);
            }
            finally
            {
                near.Close();
                far?.Close();
            }
        }

        byte[] ReadHello(Stream inside)
        {
            var buffer = new byte[MaxHello];
            int length = 0;
            while (length < buffer.Length)
            {
                int n = inside.Read(buffer, length, buffer.Length - length);
                if (n <= 0) return null;
                length += n;
                var hello = BridgeRules.WithHost(buffer, length, _hostName);
                if (hello != null) return hello;
            }
            return null;
        }

        static void Pump(Stream from, Stream to, TcpClient near, TcpClient far, ref long count)
        {
            var buffer = new byte[16 * 1024];
            try
            {
                int n;
                while ((n = from.Read(buffer, 0, buffer.Length)) > 0)
                {
                    to.Write(buffer, 0, n);
                    to.Flush();
                    Interlocked.Add(ref count, n);
                }
            }
            catch (Exception) { /* un côté est parti : fermer l'autre, le jeu voit la coupure */ }
            near.Close();
            far.Close();
        }

        public void Dispose()
        {
            _closed = true;
            _listener.Stop();
            _near?.Close();
            _far?.Close();
        }
    }
}
