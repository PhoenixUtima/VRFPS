using System;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Sons des manœuvres à la main (glissière, levier, verrou, chargeur, cartouches, prises au plastron) : joués chez le
    /// joueur qui manœuvre et envoyés aux autres, qui les entendent au même endroit.
    /// </summary>
    public class ManeuverSounds : NetworkBehaviour
    {
        /// <summary>Copie d'un autre joueur : un son de manœuvre reçu (tests).</summary>
        public event Action<SoundId> Heard;

        /// <summary>Joue le son ici ; si <paramref name="from"/> est le joueur local, l'envoie aussi aux autres.</summary>
        public static void Play(Component from, SoundId id, Vector3 position, float volume = 1f)
        {
            Sfx.Play(id, position, volume);
            var s = from ? from.GetComponent<ManeuverSounds>() : null;
            if (s && s.IsSpawned && s.IsOwner) s.SoundRpc((int)id, position, volume);
        }

        [Rpc(SendTo.NotOwner)]
        void SoundRpc(int id, Vector3 position, float volume)
        {
            Sfx.Play((SoundId)id, position, volume);
            Heard?.Invoke((SoundId)id);
        }
    }
}
