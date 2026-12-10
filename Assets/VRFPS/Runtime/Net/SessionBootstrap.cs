using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Player;
using VRFPS.Session;

namespace VRFPS.Net
{
    /// <summary>
    /// Lance la partie : hôte local par défaut (solo = partie à un joueur) ; un joueur virtuel Multiplayer Play Mode ou
    /// « -rejoindre » rejoint en client (<see cref="DesktopMode.Launch"/>).
    /// Sans casque, ou si le clavier est demandé, le joueur joue au clavier et à la souris (<see cref="DesktopPlayer"/>).
    /// </summary>
    public class SessionBootstrap : MonoBehaviour
    {
        /// <summary>Attente entre deux essais d'un client au clavier qui n'a pas (ou plus) d'hôte (s).</summary>
        public const float RetrySeconds = 2f;

        public bool AutoStart = true;
        public string Address = "127.0.0.1";
        public ushort Port = 7777;

        /// <summary>Poste du joueur de cette machine : il y revient après avoir été mis hors combat.</summary>
        public static Vector3? Home { get; private set; }

        IEnumerator Start()
        {
            var start = FindAnyObjectByType<PlayerInputs>();
            Home = start ? start.transform.position : (Vector3?)null;
            if (!AutoStart) yield break;
            yield return new WaitForSeconds(HeadsetWait.StartSeconds); // laisse OpenXR démarrer

            var launch = DesktopMode.Launch;
            bool keyboard = launch.Keyboard;
            if (!keyboard)
            {
                var state = HeadsetState.Waiting;
                HeadsetPrompt prompt = null;
                for (float waited = HeadsetWait.StartSeconds; ; waited += Time.unscaledDeltaTime)
                {
                    state = HeadsetWait.Decide(DesktopMode.HeadsetAvailable, XrDisplayRunning(), waited, prompt && prompt.KeyboardAsked);
                    if (state != HeadsetState.Waiting) break;
                    if (!prompt) prompt = gameObject.AddComponent<HeadsetPrompt>();
                    yield return null;
                }
                if (prompt) Destroy(prompt);
                keyboard = state == HeadsetState.Keyboard;
            }
            if (keyboard) DesktopMode.StopXr(); // un casque mis plus tard ne reprend pas la vue
            if (keyboard) DesktopPlayer.Attach(FindAnyObjectByType<PlayerInputs>());

            var nm = NetworkManager.Singleton;
            if (!nm) { Debug.LogError("[VRFPS] NetworkManager absent"); yield break; }
            nm.GetComponent<UnityTransport>().SetConnectionData(launch.Address ?? Address, launch.Port ?? Port);

            if (!launch.Client)
            {
                nm.StartHost();
                if (launch.Bots <= 0) yield break;
                while (nm && nm.IsListening && !(SessionSettings.Current && SessionSettings.Current.IsSpawned)) yield return null;
                if (SessionSettings.Current) SessionSettings.Current.Request(SettingId.Bots, launch.Bots);
                yield break;
            }
            nm.StartClient();
            while (nm && nm.IsListening && !nm.IsConnectedClient) yield return null;
            if (nm && nm.IsConnectedClient) TakeOwnLane(nm.LocalClientId);
            if (!keyboard) yield break;

            // Au clavier, la fenêtre reste ouverte d'une partie à l'autre : hôte absent ou parti, on recommence à zéro.
            while (nm && nm.IsListening && !nm.ShutdownInProgress) yield return null;
            yield return new WaitForSeconds(RetrySeconds);
            while (nm && nm.ShutdownInProgress) yield return null;
            if (nm) Destroy(nm.gameObject);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Invité : au poste d'à côté, pas dans le corps de l'hôte.</summary>
        static void TakeOwnLane(ulong clientId)
        {
            var rig = FindAnyObjectByType<PlayerInputs>();
            if (!rig) return;
            var body = rig.GetComponent<CharacterController>();
            if (body) body.enabled = false; // sinon il remet le joueur où il était
            rig.transform.position += SpawnSpots.Offset(clientId);
            if (Home.HasValue) Home += SpawnSpots.Offset(clientId);
            if (body) body.enabled = true;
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
