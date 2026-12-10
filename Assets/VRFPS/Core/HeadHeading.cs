using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Cap du joueur (degrés) lu sur le casque : seule une vraie rotation à l'horizontale le change. Il suit la part
    /// verticale de chaque rotation du casque ; tête à l'endroit, il se recale en douceur sur
    /// <see cref="HolsterLayout.HeadYaw"/>. Tête à l'envers (en boule par terre), le cap lu directement sauterait d'un
    /// demi-tour au moindre tremblement : seule la rotation compte alors.
    /// </summary>
    public sealed class HeadHeading
    {
        /// <summary>Vitesse du recalage, tête à l'endroit (degrés/s).</summary>
        public const float SettleSpeed = 360f;

        public float Yaw { get; private set; }
        Quaternion _last;
        bool _ready;

        public float Update(Quaternion head, float dt)
        {
            float read = HolsterLayout.HeadYaw(head);
            if (!_ready) Yaw = read;
            else
            {
                Yaw += VerticalTurn(head * Quaternion.Inverse(_last));
                if ((head * Vector3.up).y > 0f) Yaw = Mathf.MoveTowardsAngle(Yaw, read, SettleSpeed * dt);
                Yaw = Mathf.Repeat(Yaw, 360f);
            }
            _ready = true;
            _last = head;
            return Yaw;
        }

        /// <summary>Part d'une rotation (repère monde) autour de la verticale, en degrés.</summary>
        static float VerticalTurn(Quaternion delta)
        {
            if (delta.w < 0f) delta = new Quaternion(-delta.x, -delta.y, -delta.z, -delta.w);
            float sin = Mathf.Sqrt(delta.x * delta.x + delta.y * delta.y + delta.z * delta.z);
            return sin < 1e-7f ? 0f : 2f * Mathf.Atan2(sin, delta.w) * Mathf.Rad2Deg * delta.y / sin;
        }
    }
}
