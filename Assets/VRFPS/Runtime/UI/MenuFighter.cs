using UnityEngine;
using VRFPS.Core;
using VRFPS.Combat;
using VRFPS.Weapons;

namespace VRFPS.UI
{
    /// <summary>Combattant qui monte la garde dans le décor du menu : il respire, tourne lentement la tête, jette un œil au joueur.</summary>
    public class MenuFighter : MonoBehaviour
    {
        public Transform Visual;
        public WeaponView Weapon;
        public int Figure;
        public int Outfit;
        [Tooltip("Vers quoi il se tourne de temps en temps.")]
        public Transform Glance;
        FighterPuppet _puppet;
        float _yaw;

        void Wake()
        {
            _puppet = new FighterPuppet(Visual);
            _puppet.Body.Figure = Figure;
            _puppet.Body.OutfitColor = OutfitPalette.Color(Outfit);
            _puppet.Arm(Weapon);
            _yaw = transform.eulerAngles.y;
        }

        void LateUpdate() => Pose(Time.time, Time.deltaTime);

        /// <summary>Public pour les captures de l'éditeur.</summary>
        public void Pose(float t, float dt)
        {
            if (_puppet == null) Wake();
            float own = transform.eulerAngles.y;
            float want = own + 16f * Mathf.Sin(t * 0.21f) + 7f * Mathf.Sin(t * 0.47f + 1f);
            // Un regard vers le joueur toutes les vingt secondes environ.
            if (Glance && Mathf.Repeat(t, 21f) > 16.5f)
                want = own + Mathf.Clamp(Mathf.DeltaAngle(own, Quaternion.LookRotation(Glance.position - transform.position).eulerAngles.y), -65f, 65f);
            _yaw = Mathf.LerpAngle(_yaw, want, 1f - Mathf.Exp(-1.6f * dt));
            float breath = Mathf.Sin(t * 1.5f);
            var eyes = new Pose(transform.position + new Vector3(0.012f * Mathf.Sin(t * 0.4f), BodyDims.ReferenceEye - 0.012f + 0.005f * breath, 0f),
                Quaternion.Euler(4f + breath * 0.5f, _yaw, 0f));
            // Le buste ne suit la tête qu'à moitié.
            _puppet.Pose(eyes, Quaternion.Euler(0f, Mathf.LerpAngle(own, _yaw, 0.35f), 0f), 0f, dt);
        }
    }
}
