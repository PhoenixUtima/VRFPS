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
            get => _launch ??= ReadLaunch();
            set // tests
            {
                _launch = value;
                Keyboard = null;
            }
        }

        /// <summary>Le joueur est au clavier (vrai) ou au casque ; null : pas encore décidé (<see cref="HeadsetStart"/>).</summary>
        public static bool? Keyboard { get; set; }

        /// <summary>Ce que demandent la ligne de commande, le joueur virtuel ou, dans l'éditeur principal, le menu VRFPS.</summary>
        public static LaunchOptions ReadLaunch()
        {
#if UNITY_EDITOR
            if (CurrentPlayer.IsMainEditor && EditorKeyboard) return new LaunchOptions(true, false); // héberge : Player 2 le rejoint
#endif
            return LaunchOptions.Parse(Environment.GetCommandLineArgs() ?? Array.Empty<string>(), !CurrentPlayer.IsMainEditor && Application.isEditor,
                CurrentPlayer.ReadOnlyTags());
        }

#if UNITY_EDITOR
        const string EditorKeyboardKey = "VRFPS.Clavier";

        /// <summary>Bouton Play de l'éditeur : clavier-souris au lieu du casque (menu VRFPS, gardé pour ce projet).</summary>
        public static bool EditorKeyboard
        {
            get => UnityEditor.EditorUserSettings.GetConfigValue(EditorKeyboardKey) == "1";
            set => UnityEditor.EditorUserSettings.SetConfigValue(EditorKeyboardKey, value ? "1" : "0");
        }
#endif

        /// <summary>Un logiciel de casque a répondu : le casque peut encore démarrer.</summary>
        public static bool HeadsetAvailable
        {
            get
            {
                var settings = XRGeneralSettings.Instance;
                return settings && settings.Manager && settings.Manager.activeLoader;
            }
        }

        static XRManagerSettings _removed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void BeforeXr()
        {
            Keyboard = null;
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

        /// <summary>Annule <see cref="StopXr"/> : le joueur veut finalement le casque.</summary>
        public static void AllowXr() => GiveBack();

        static void GiveBack()
        {
            Application.quitting -= GiveBack;
            if (_removed && XRGeneralSettings.Instance) XRGeneralSettings.Instance.Manager = _removed;
            _removed = null;
        }
    }
}
