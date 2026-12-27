using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Poids de l'arme en joue, pour qui n'a pas de vraies mains (écran, bots) : elle suit le regard avec un léger retard, traîne quand on part,
    /// s'arrête ou change de direction, et bouge au rythme des pas ; à l'arrêt elle revient seule dans l'axe. Les balles partent où pointe le
    /// canon : le tireur voit pourquoi il rate. Au casque, jamais : les vraies mains font déjà tout cela.
    /// </summary>
    public sealed class WeaponWeight
    {
        /// <summary>Raideur (1/s) et amortissement du retour : dans l'axe en 0,3 s environ, avec un rien de dépassement.</summary>
        const float Stiffness = 14f, Damping = 0.7f;
        /// <summary>Écart le plus grand à l'axe (degrés) : dans une rotation rapide, le réticule sort du viseur, comme en vrai.</summary>
        public const float MaxAngle = 11f;
        /// <summary>Élan donné par un changement d'allure (degrés/s par m/s), part d'une rotation perdue, écart par mètre de balancement (degrés).</summary>
        const float StartKick = 42f, TurnShare = 0.34f, GaitDegrees = 62f;
        /// <summary>Le regard peut tourner jusqu'à tant de degrés par seconde sans que l'arme traîne (ajuster son tir), et traîne pleinement à tant.</summary>
        const float FineTurn = 20f, FastTurn = 140f;
        /// <summary>D'un coup (degrés en une image) : le regard a été posé ailleurs, il n'a pas tourné.</summary>
        const float Jump = 45f;
        const float CrouchFactor = 0.6f, ProneFactor = 0.35f;
        /// <summary>Épaule, vue de l'œil (m, x du côté de la main de tir) : l'arme pivote autour.</summary>
        static readonly Vector3 Shoulder = new Vector3(0.10f, -0.16f, -0.05f);
        /// <summary>Glissement en plus du pivot (m par degré, et au plus) : l'œil n'est plus en face, l'ombre mange un bord de la lunette, puis tout si on tourne vite.</summary>
        const float SlipPerDegree = 0.0055f, MaxSlip = 0.03f;

        /// <summary>x : à droite, y : en haut (degrés) ; z : vers l'avant (cm).</summary>
        Vector3 _at, _speed;
        Vector2 _look;
        Vector3 _pace;
        bool _known;

        /// <summary>Écart du canon à l'axe du regard (degrés) : à droite, en haut.</summary>
        public Vector2 Offset => Vector2.ClampMagnitude(_at, MaxAngle);

        /// <summary>Part de l'effet pour cette arme : légère au pistolet, forte au fusil de précision.</summary>
        public static float Heft(WeaponId id) => id switch
        {
            WeaponId.Pistol => 0.55f, WeaponId.Smg => 0.7f, WeaponId.Shotgun => 1.1f, WeaponId.Sniper => 1.35f, WeaponId.Dmr => 1.2f, WeaponId.Carbine => 0.8f, _ => 1f,
        };

        /// <summary>Charge qui se voit dans la démarche : rien jusqu'au fusil court, 1 au fusil de précision.</summary>
        public static float Load(WeaponId id) => Mathf.InverseLerp(0.8f, 1.35f, Heft(id));

        /// <summary>Temps pour épauler puis poser la joue (s) : une arme lourde monte moins vite.</summary>
        public static float AimSeconds(WeaponId id) => id switch
        {
            WeaponId.Pistol => 0.17f, WeaponId.Smg => 0.20f, WeaponId.Shotgun => 0.32f, WeaponId.Sniper => 0.50f, WeaponId.Dmr => 0.38f, WeaponId.Carbine => 0.20f, _ => 0.23f,
        };

        /// <param name="look">Regard (degrés) : lacet vers la droite, puis hauteur vers le haut.</param>
        /// <param name="velocity">Vitesse du corps au sol (monde, m/s).</param>
        /// <param name="bob">Balancement du corps au rythme des pas (m) : <see cref="FeetState.Bob"/>.</param>
        public void Step(Vector2 look, Vector3 velocity, Vector2 bob, WeaponId id, bool crouched, float dt, bool prone = false)
        {
            if (dt <= 0f) return;
            float heft = Heft(id) * (prone ? ProneFactor : crouched ? CrouchFactor : 1f);
            if (_known)
            {
                var turned = new Vector2(Mathf.DeltaAngle(_look.x, look.x), look.y - _look.y);
                if (turned.magnitude < Jump)
                    _at -= (Vector3)(turned * (TurnShare * heft * Mathf.InverseLerp(FineTurn, FastTurn, turned.magnitude / dt)));
                var push = Quaternion.Euler(0f, -look.x, 0f) * (velocity - _pace);
                _speed -= new Vector3(push.x, push.z * 0.6f, 0f) * (StartKick * heft);
            }
            _known = true;
            _look = look;
            _pace = velocity;
            _at = Clamp(_at);
            var goal = (Vector3)(bob * (GaitDegrees * heft));
            // Pas courts et égaux : pareil à 30 et à 144 images par seconde.
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.004f), 1, 60);
            float h = Mathf.Min(dt, 0.24f) / steps;
            for (int i = 0; i < steps; i++)
            {
                _speed += ((goal - _at) * (Stiffness * Stiffness) - _speed * (2f * Damping * Stiffness)) * h;
                _at += _speed * h;
            }
            _at = Clamp(_at);
        }

        static Vector3 Clamp(Vector3 at)
        {
            var flat = Vector2.ClampMagnitude(at, MaxAngle);
            return new Vector3(flat.x, flat.y, Mathf.Clamp(at.z, -2f, 2f));
        }

        /// <summary>La crosse vient de toucher l'épaule : petit choc, puis l'arme se pose.</summary>
        public void Seat(WeaponId id) => _speed += new Vector3(6f, -26f, -32f) * Heft(id);

        /// <summary>Le canon pointe là, tout de suite (bot qui tire) ; il reviendra seul dans l'axe.</summary>
        public void PointAt(Pose eye, Vector3 direction)
        {
            var d = Quaternion.Inverse(eye.rotation) * direction.normalized;
            _at = Clamp(new Vector3(Mathf.Atan2(d.x, d.z), Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)), 0f) * Mathf.Rad2Deg);
        }

        public void Rest()
        {
            _at = _speed = Vector3.zero;
            _known = false;
        }

        /// <summary>Arme en joue, telle que son poids la laisse. <paramref name="sights"/> : parfaitement alignée.</summary>
        public Pose Apply(Pose eye, Pose sights, bool rightHand)
        {
            var off = Offset;
            var turn = eye.rotation * Quaternion.Euler(-off.y, off.x, 0f) * Quaternion.Inverse(eye.rotation);
            var shoulder = Shoulder;
            if (!rightHand) shoulder.x = -shoulder.x;
            var pivot = eye.position + eye.rotation * shoulder;
            var slip = (Vector3)Vector2.ClampMagnitude(off * SlipPerDegree, MaxSlip) + Vector3.forward * (_at.z * 0.01f);
            return new Pose(pivot + turn * (sights.position - pivot) + eye.rotation * slip, turn * sights.rotation);
        }

        /// <summary>
        /// Geste de la mise en joue, entre la hanche (0) et l'épaule (1), rien aux deux bouts : l'arme se couche un peu, part vers l'avant et
        /// passe sous la ligne, bouche un peu haute, puis se redresse derrière l'œil.
        /// </summary>
        public static Pose Shouldering(Pose eye, Pose weapon, Vector3 gripLocal, bool rightHand, float k)
        {
            if (k <= 0f || k >= 1f) return weapon;
            float bell = Mathf.Sin(Mathf.PI * k);
            var turn = eye.rotation * Quaternion.Euler(-4.5f * bell, 0f, (rightHand ? 9f : -9f) * bell) * Quaternion.Inverse(eye.rotation);
            var grip = weapon.position + weapon.rotation * gripLocal;
            var moved = grip + eye.rotation * new Vector3(0f, -0.018f, 0.025f) * bell;
            return new Pose(moved + turn * (weapon.position - grip), turn * weapon.rotation);
        }
    }
}
