using System;
using System.Globalization;
using System.Text;

namespace VRFPS.Core
{
    /// <summary>Recherche d'une partie sur le réseau local : « qui a ce code ? », « moi, sur ce port ».</summary>
    public static class LanCall
    {
        /// <summary>Port où les hôtes écoutent les recherches.</summary>
        public const int Port = 47777;
        const string Ask = "VRFPS?", Answer = "VRFPS!";

        public static byte[] Question(string code) => Encoding.ASCII.GetBytes(Ask + code);

        /// <summary>Réponse de l'hôte à ce message ; null : message étranger, ou un autre code (on se tait).</summary>
        public static byte[] Reply(byte[] message, string code, ushort gamePort) =>
            JoinCode.IsComplete(code) && Text(message) == Ask + code
                ? Encoding.ASCII.GetBytes(Answer + code + ":" + gamePort.ToString(CultureInfo.InvariantCulture)) : null;

        public static bool TryReadReply(byte[] message, string code, out ushort gamePort)
        {
            gamePort = 0;
            var head = Answer + code + ":";
            var text = Text(message);
            return text.StartsWith(head, StringComparison.Ordinal)
                && ushort.TryParse(text.Substring(head.Length), NumberStyles.None, CultureInfo.InvariantCulture, out gamePort) && gamePort > 0;
        }

        static string Text(byte[] m) => m == null || m.Length > 64 ? "" : Encoding.ASCII.GetString(m);
    }
}
