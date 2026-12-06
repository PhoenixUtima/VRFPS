using System.Collections;
using System.Collections.Generic;
using Unity.Multiplayer.PlayMode;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.XR;

namespace VRFPS.Net
{
    /// <summary>
    /// Lance la partie : hôte local par défaut (solo = partie à un joueur).
    /// Un joueur virtuel Multiplayer Play Mode tagué « Client » rejoint en client.
    /// Sans casque détecté, active le simulateur de casque.
    /// </summary>
    public class SessionBootstrap : MonoBehaviour
    {
        public const string ClientTag = "Client";

        public bool AutoStart = true;
        public GameObject SimulatorPrefab;
        public string Address = "127.0.0.1";
        public ushort Port = 7777;

        IEnumerator Start()
        {
            if (!AutoStart) yield break;
            yield return new WaitForSeconds(0.5f); // laisse OpenXR démarrer

            if (!XrDisplayRunning() && SimulatorPrefab)
                Instantiate(SimulatorPrefab);

            var nm = NetworkManager.Singleton;
            if (!nm) { Debug.LogError("[VRFPS] NetworkManager absent"); yield break; }
            nm.GetComponent<UnityTransport>().SetConnectionData(Address, Port);

            if (IsClientPlayer()) nm.StartClient();
            else nm.StartHost();
        }

        static bool IsClientPlayer()
        {
            foreach (var tag in CurrentPlayer.ReadOnlyTags())
                if (tag == ClientTag) return true;
            return false;
        }

        static bool XrDisplayRunning()
        {
            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            foreach (var d in displays) if (d.running) return true;
            return false;
        }
    }
}
