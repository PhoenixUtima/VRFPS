namespace VRFPS.Core
{
    /// <summary>
    /// Verrou (fusil de précision, E9) : le levier tourne de <see cref="Angle"/> autour de l'axe du canon, puis le verrou
    /// recule de <see cref="Travel"/>. Il ne recule que levé d'au moins <see cref="ActionRules.BoltLiftOk"/> ; reculé, le
    /// levier ne se rabaisse pas. Au seuil : éjection (<see cref="ActionEvent.Opened"/>) ; poussé en place après :
    /// chambrage (<see cref="ActionEvent.Closed"/>) ; rabaissé sous <see cref="ActionRules.LockedDeg"/> : fermé
    /// (<see cref="ActionEvent.Locked"/>). Un seul évènement par pas : le suivant vient au pas d'après.
    /// </summary>
    public sealed class BoltThrow
    {
        readonly ActionRule _rule;
        bool _opened, _lifted, _locked = true;

        public BoltThrow(ActionRule rule) => _rule = rule;

        public float Angle { get; private set; }
        public float Travel { get; private set; }

        /// <summary>Levier levé ou verrou reculé : la gâchette ne fait rien.</summary>
        public bool IsOpen => Angle > ActionRules.LockedDeg || Travel > ActionRules.HomeEpsilon;
        /// <summary>Verrou entrouvert sans avoir atteint le seuil : la chambre se voit, rien n'est éjecté.</summary>
        public bool PressCheck => Travel > ActionRules.HomeEpsilon && !_opened;
        /// <summary>Seuil franchi depuis la dernière fermeture (balle ou douille éjectée).</summary>
        public bool Ejected => _opened;
        /// <summary>Lâché tout en avant, levier levé : il retombe seul (tolérance). Reculé, il reste où il est.</summary>
        public bool FallsWhenReleased => Travel <= ActionRules.HomeEpsilon && Angle > 0f;

        public ActionEvent Step(float angle, float travel)
        {
            float a = System.Math.Clamp(angle, 0f, _rule.LiftDeg);
            float t = System.Math.Clamp(travel, 0f, _rule.MaxTravel);
            if (a < ActionRules.BoltLiftOk && Travel <= ActionRules.HomeEpsilon) t = 0f; // pas levé : il ne recule pas
            if (t > ActionRules.HomeEpsilon) a = System.Math.Max(a, ActionRules.BoltLiftOk); // reculé : le levier reste levé
            Angle = a;
            Travel = t;

            if (!_opened && t >= _rule.Threshold) { _opened = true; return ActionEvent.Opened; }
            if (_opened && t <= ActionRules.HomeEpsilon) { _opened = false; return ActionEvent.Closed; }
            if (!_lifted && a >= ActionRules.BoltLiftOk) { _lifted = true; _locked = false; return ActionEvent.Lifted; }
            if (a > ActionRules.LockedDeg) _locked = false;
            if (!_locked && a <= ActionRules.LockedDeg && t <= ActionRules.HomeEpsilon)
            {
                _locked = true;
                _lifted = false;
                return ActionEvent.Locked;
            }
            return ActionEvent.None;
        }
    }
}
