namespace VRFPS.Core
{
    /// <summary>
    /// Geste linéaire (culasse, levier, pompe) : la pièce recule de <see cref="Travel"/>. Atteindre le seuil ouvre
    /// (éjection), revenir en place après l'ouverture ferme (chambrage). Une course plus courte ne fait que montrer la
    /// chambre.
    /// </summary>
    public sealed class ActionStroke
    {
        readonly ActionRule _rule;
        bool _opened;

        public ActionStroke(ActionRule rule) => _rule = rule;

        public float Travel { get; private set; }
        public bool IsOpen => Travel > ActionRules.HomeEpsilon;
        /// <summary>Pièce entrouverte sans avoir atteint le seuil : la chambre se voit, rien n'est éjecté.</summary>
        public bool PressCheck => IsOpen && !_opened;

        public ActionEvent Step(float travel)
        {
            Travel = System.Math.Clamp(travel, 0f, _rule.MaxTravel);
            if (!_opened && Travel >= _rule.Threshold)
            {
                _opened = true;
                return ActionEvent.Opened;
            }
            if (_opened && Travel <= ActionRules.HomeEpsilon)
            {
                _opened = false;
                return ActionEvent.Closed;
            }
            return ActionEvent.None;
        }
    }
}
