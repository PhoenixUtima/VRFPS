using System;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Audio
{
    /// <summary>
    /// API des sons pour le reste du jeu. Le lecteur (SfxPlayer) se crée tout seul au lancement ;
    /// hors du mode Play, tous les appels sont sans effet.
    /// <code>
    /// Sfx.Play(SoundId.OpticAttach, rail.position);
    /// Sfx.Play2D(SoundId.MenuOpen);
    /// </code>
    /// </summary>
    public static class Sfx
    {
        /// <summary>Nombre maximal de voix simultanées (vent et nuit compris).</summary>
        public const int MaxVoices = 25;

        /// <summary>Volume général des effets (0..1).</summary>
        public static float MasterVolume = 1f;
        /// <summary>Pluie derrière la brèche de l'accueil, où il n'y a pas de ville (0 à 1).</summary>
        public static float HideoutRain;

        /// <summary>Vent et oiseaux. Peut être coupé (tests, menus).</summary>
        public static bool AmbienceEnabled = true;

        /// <summary>
        /// Tant que vrai, le lecteur simule lui-même le tintement des douilles après chaque tir.
        /// Passe à faux dès que <see cref="PlayCasing"/> est appelé de l'extérieur (douilles physiques branchées).
        /// </summary>
        public static bool AutoCasings = true;

        /// <summary>Levé quand un son démarre réellement (identifiant, position ; position nulle pour un son 2D).</summary>
        public static event Action<SoundId, Vector3> Played;

        internal static void RaisePlayed(SoundId id, Vector3 position) => Played?.Invoke(id, position);

        /// <summary>Son 3D immédiat à une position du monde.</summary>
        public static void Play(SoundId id, Vector3 position, float volume = 1f) =>
            SfxPlayer.Ensure()?.PlayNow(id, position, volume, true, 1f);

        /// <summary>Son 2D immédiat (interface), sans spatialisation.</summary>
        public static void Play2D(SoundId id, float volume = 1f) =>
            SfxPlayer.Ensure()?.PlayNow(id, Vector3.zero, volume, false, 1f);

        /// <summary>Son 3D joué après le temps de propagation (distance à l'auditeur / 343 m/s).</summary>
        public static void PlayPropagated(SoundId id, Vector3 position, float volume = 1f) =>
            SfxPlayer.Ensure()?.PlayPropagated(id, position, volume);

        /// <summary>Son 3D joué après un délai donné (secondes).</summary>
        public static void PlayDelayed(SoundId id, Vector3 position, float delay, float volume = 1f) =>
            SfxPlayer.Ensure()?.Schedule(id, position, delay, volume);

        /// <summary>
        /// Tir d'une arme à la bouche du canon : mélange des versions proche et lointaine selon la distance,
        /// retard de propagation, passe-bas selon la distance.
        /// </summary>
        public static void PlayShot(WeaponId weapon, Vector3 muzzle, float volume = 1f) =>
            SfxPlayer.Ensure()?.PlayShot(weapon, muzzle, volume);

        /// <summary>Coupe tous les effets en cours et en attente (le vent continue).</summary>
        public static void StopAll() => SfxPlayer.Instance?.StopAll();

        /// <summary>
        /// Douille qui touche le sol (laiton, ou plastique pour le fusil à pompe). À brancher sur l'événement
        /// des douilles physiques ; le premier appel coupe la simulation automatique (<see cref="AutoCasings"/>).
        /// </summary>
        public static void PlayCasing(Vector3 position, WeaponId weapon)
        {
            AutoCasings = false;
            SfxPlayer.Ensure()?.PlayCasingNow(position, weapon);
        }
    }
}
