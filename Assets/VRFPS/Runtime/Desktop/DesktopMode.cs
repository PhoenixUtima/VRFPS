using System;
using Unity.Multiplayer.PlayMode;
using UnityEngine;
using UnityEngine.XR.Management;
using VRFPS.Core;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Choix au lancement (<see cref="LaunchOptions"/>). Une instance au clavier ne démarre pas OpenXR : le casque reste à
    /// l'autre instance.
    /// </summary>
    public static class DesktopMode
    {
        static LaunchOptions? _launch;

        public static LaunchOptions Launch
        {
            get => _launch ??= LaunchOptions.Parse(Environment.GetCommandLineArgs(), !CurrentPlayer.IsMainEditor && Application.isEditor,
                CurrentPlayer.ReadOnlyTags());
            set => _launch = value; // tests
        }

        static XRManagerSettings _removed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void BeforeXr()
        {
            _launch = null; // éditeur : les tags ont pu changer depuis la partie d'avant
            if (Launch.Keyboard) StopXr();
        }

        /// <summary>Empêche OpenXR de démarrer, ou l'arrête s'il tourne déjà. Rendu à la fin de la partie (éditeur).</summary>
        public static void StopXr()
        {
            var settings = XRGeneralSettings.Instance;
            var manager = settings ? settings.Manager : null;
            if (!manager) return;
            if (manager.activeLoader)
            {
                manager.StopSubsystems();
                manager.DeinitializeLoader();
            }
            _removed = manager;
            settings.Manager = null;
            Application.quitting -= GiveBack;
            Application.quitting += GiveBack;
        }

        static void GiveBack()
        {
            Application.quitting -= GiveBack;
            if (_removed && XRGeneralSettings.Instance) XRGeneralSettings.Instance.Manager = _removed;
            _removed = null;
        }
    }
}
