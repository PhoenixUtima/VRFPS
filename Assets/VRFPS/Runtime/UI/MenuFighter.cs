using UnityEngine;
using VRFPS.Core;
using VRFPS.Combat;
using VRFPS.Weapons;

namespace VRFPS.UI
{
    /// <summary>Combattant qui monte la garde dans le décor du menu : il va d'un poste à l'autre, guette, lève parfois son arme, jette un œil au joueur.</summary>
    public class MenuFighter : MonoBehaviour
    {
        public Transform Visual;
        public WeaponView Weapon;
        public int Figure;
        public byte Camp;
        public int Outfit;
        public GuardStop[] Round = new GuardStop[0];
        [Tooltip("Vers quoi il se tourne de temps en temps.")]
        public Transform Glance;
        FighterPuppet _puppet;
        GuardWalk _walk;
        float _yaw;
        public bool Walking => _walk != null && _walk.Walking;
        public Vector2 At => _walk?.At ?? new Vector2(transform.position.x, transform.position.z);

        void Wake()
        {
            _puppet = new FighterPuppet(Visual);
            _puppet.Body.Figure = Figure;
            _puppet.Body.TeamColor = Camps.Outfit(Camp, Outfit);
            _puppet.Body.GearColor = Camps.Gear(Camp);
            _puppet.Body.Armband = Camps.Armband(Camp);
            var here = transform.position;
            _walk = new GuardWalk(Round.Length > 0 ? Round : new[] { new GuardStop(here.x, here.z, transform.eulerAngles.y, 1e9f) }, Application.isPlaying ? System.Environment.TickCount + Figure : 5 + Figure);
            _puppet.Arm(Weapon);
            _yaw = transform.eulerAngles.y;
        }

        void LateUpdate() => Pose(Time.time, Time.deltaTime);

        /// <summary>Public pour les captures de l'éditeur.</summary>
        public void Pose(float t, float dt)
        {
            if (_puppet == null) Wake();
            _walk.Step(Mathf.Min(dt, 0.1f));
            float own = _walk.Yaw, calm = (_walk.Walking ? 0.4f : 1f) * (1f - 0.7f * _walk.Aim); // en marche ou en joue, il regarde devant lui
            float want = own + calm * (16f * Mathf.Sin(t * 0.21f) + 7f * Mathf.Sin(t * 0.47f + 1f));
            var at = new Vector3(_walk.At.x, transform.position.y, _walk.At.y);
            // Un regard vers le joueur toutes les vingt secondes environ.
            if (Glance && !_walk.Walking && _walk.Aim <= 0f && Mathf.Repeat(t, 21f) > 16.5f)
                want = own + Mathf.Clamp(Mathf.DeltaAngle(own, Quaternion.LookRotation(Glance.position - at).eulerAngles.y), -65f, 65f);
            _yaw = Mathf.LerpAngle(_yaw, want, 1f - Mathf.Exp(-(_walk.Walking ? 4f : 1.6f) * dt));
            float breath = Mathf.Sin(t * 1.5f);
            var eyes = new Pose(at + new Vector3(0.012f * Mathf.Sin(t * 0.4f), BodyDims.ReferenceEye - 0.012f + 0.005f * breath, 0f),
                Quaternion.Euler(4f * (1f - _walk.Aim) + breath * 0.5f, _yaw, 0f));
            // Le buste ne suit la tête qu'à moitié.
            _puppet.Pose(eyes, Quaternion.Euler(0f, Mathf.LerpAngle(own, _yaw, 0.35f + 0.65f * _walk.Aim), 0f), _walk.Aim, dt);
        }
    }
}
