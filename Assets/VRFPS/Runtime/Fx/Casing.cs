using System;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Fx
{
    /// <summary>
    /// Douille éjectée (physique). Signale ses premiers rebonds pour le tintement (agent « sons »).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Casing : MonoBehaviour
    {
        /// <summary>
        /// Une douille rebondit (point de contact, arme). Levé sur les MaxBounceEvents premiers rebonds assez
        /// francs de chaque douille, sur chaque machine (les douilles sont locales, non synchronisées).
        /// </summary>
        public static event Action<Vector3, WeaponId> CasingBounced;

        public Rigidbody Body;
        public CapsuleCollider Collider;
        public MeshFilter Filter;
        public MeshRenderer Renderer;

        [NonSerialized] public WeaponId Weapon;
        [NonSerialized] public float Born;
        public int Bounces { get; private set; }
        /// <summary>Tenue en main : cinématique, sans collision, n'expire pas et n'est pas recyclée.</summary>
        public bool Held { get; private set; }

        /// <summary>Prise en main : la douille suit la main (l'appelant la place), sans physique.</summary>
        public void Hold()
        {
            Held = true;
            Body.isKinematic = true;
            // Sans interpolation : sinon le moteur physique la ramène chaque image à son ancienne pose avant Place.
            Body.interpolation = RigidbodyInterpolation.None;
            if (Collider) Collider.enabled = false;
        }

        /// <summary>Remet la douille en jeu à cette pose, avec cette vitesse et cette rotation.</summary>
        public void Launch(WeaponId weapon, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angularVelocity, float now)
        {
            Weapon = weapon;
            Born = now;
            Bounces = 0;
            Held = false;
            if (Collider) Collider.enabled = true;
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = Vector3.one;
            Body.position = position;
            Body.rotation = rotation;
            Body.isKinematic = false;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.linearVelocity = velocity;
            Body.angularVelocity = angularVelocity;
            Body.WakeUp();
        }

        void OnCollisionEnter(Collision c)
        {
            float speed = c.relativeVelocity.magnitude;
            if (!FxRules.CountsAsBounce(Bounces, speed)) return;
            Bounces++;
            var point = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
            CasingBounced?.Invoke(point, Weapon);
        }
    }
}
