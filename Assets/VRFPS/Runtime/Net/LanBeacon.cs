using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Net
{
    /// <summary>Hôte ouvert au réseau local : répond à ceux qui cherchent son code (<see cref="LanCall"/>).</summary>
    public sealed class LanBeacon : IDisposable
    {
        readonly UdpClient _socket;
        readonly string _code;
        readonly ushort _gamePort;
        volatile bool _closed;

        /// <exception cref="SocketException">Port déjà pris par un autre programme.</exception>
        public LanBeacon(string code, ushort gamePort, int port = LanCall.Port)
        {
            _code = code;
            _gamePort = gamePort;
            _socket = new UdpClient(AddressFamily.InterNetwork);
            _socket.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            try { _socket.Client.Bind(new IPEndPoint(IPAddress.Any, port)); }
            catch { _socket.Close(); throw; }
            new Thread(Listen) { IsBackground = true, Name = "réseau local : réponses" }.Start();
        }

        void Listen()
        {
            while (!_closed)
            {
                try
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    var reply = LanCall.Reply(_socket.Receive(ref from), _code, _gamePort);
                    if (reply != null) _socket.Send(reply, reply.Length, from);
                }
                catch (ObjectDisposedException) { return; }
                catch (SocketException) { if (!_closed) Thread.Sleep(20); } // un chercheur est parti avant la réponse
            }
        }

        public void Dispose()
        {
            _closed = true;
            _socket.Close();
        }

        /// <summary>Invité : cherche ce code autour de lui. Null : personne n'a répondu à temps.</summary>
        public static Task<IPEndPoint> Search(string code, float seconds = 1.2f, int port = LanCall.Port) => Task.Run(() =>
        {
            try
            {
                using var socket = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true };
                var question = LanCall.Question(code);
                var places = Around();
                var end = DateTime.UtcNow.AddSeconds(seconds);
                var again = DateTime.MinValue;
                while (DateTime.UtcNow < end)
                {
                    if (DateTime.UtcNow >= again)
                    {
                        again = DateTime.UtcNow.AddSeconds(0.3);
                        foreach (var place in places)
                            try { socket.Send(question, question.Length, new IPEndPoint(place, port)); }
                            catch (SocketException) { /* carte réseau sans diffusion */ }
                    }
                    try
                    {
                        if (!socket.Client.Poll(50_000, SelectMode.SelectRead)) continue;
                        var from = new IPEndPoint(IPAddress.Any, 0);
                        if (LanCall.TryReadReply(socket.Receive(ref from), code, out var gamePort)) return new IPEndPoint(from.Address, gamePort);
                    }
                    catch (SocketException) { /* « personne sur ce port » de ce PC : continuer */ }
                }
            }
            catch (Exception e) { Debug.LogWarning("[VRFPS] recherche locale : " + e.Message); }
            return null;
        });

        /// <summary>Ce PC, la diffusion générale, et celle de chaque carte réseau (VPN et cartes virtuelles avalent la générale).</summary>
        static List<IPAddress> Around()
        {
            var all = new List<IPAddress> { IPAddress.Loopback, IPAddress.Broadcast };
            try
            {
                foreach (var card in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (card.OperationalStatus != OperationalStatus.Up || card.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var a in card.GetIPProperties().UnicastAddresses)
                    {
                        if (a.Address.AddressFamily != AddressFamily.InterNetwork || a.IPv4Mask == null) continue;
                        byte[] ip = a.Address.GetAddressBytes(), mask = a.IPv4Mask.GetAddressBytes();
                        for (int i = 0; i < 4; i++) ip[i] |= (byte)~mask[i];
                        var place = new IPAddress(ip);
                        if (!all.Contains(place)) all.Add(place);
                    }
                }
            }
            catch (Exception e) when (e is NetworkInformationException || e is NotImplementedException) { /* la diffusion générale suffit souvent */ }
            return all;
        }
    }
}
