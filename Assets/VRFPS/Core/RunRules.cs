using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Course. Manette : un appui sur le joystick gauche la lance, un autre l'arrête ; elle s'arrête aussi en lâchant le joystick.
    /// Clavier : tant que Maj est tenue. Vers l'avant seulement (diagonales comprises) : de côté ou à reculons, on marche.
    /// </summary>
    public sealed class RunRules
    {
        /// <summary>Marche et course (m/s), et changement d'allure (m/s²) : court, sans à-coup au casque.</summary>
        public const float Walk = 2f, Run = 4f, Change = 8f;
        /// <summary>En joue, touche de course tenue (écran) : on presse le pas sans baisser l'arme (m/s).</summary>
        public const float AimedHurry = 2.9f;
        /// <summary>Joystick poussé au moins à ce point pour courir.</summary>
        public const float MinPush = 0.6f;

        bool _toggled;
        public bool Running { get; private set; }
        public float Speed { get; private set; } = Walk;

        /// <param name="stick">Joystick de marche ; y : vers l'avant.</param>
        /// <param name="pressed">Le joystick vient d'être enfoncé (manette).</param>
        /// <param name="held">Touche de course tenue (clavier).</param>
        /// <param name="allowed">Faux : accroupi ou en visée, on marche.</param>
        public float Update(Vector2 stick, bool pressed, bool held, bool allowed, float walk, float dt)
        {
            bool moving = stick.magnitude >= MinPush;
            if (pressed) _toggled = !_toggled;
            // Reculer ou aller de côté suspend la course ; lâcher le joystick l'arrête.
            if (!moving && !pressed) _toggled = false;
            Running = allowed && moving && (_toggled || held) && stick.y >= stick.magnitude * 0.5f;
            Speed = Mathf.MoveTowards(Speed, Running ? walk * (Run / Walk) : walk, Change * dt);
            return Speed;
        }
    }
}
