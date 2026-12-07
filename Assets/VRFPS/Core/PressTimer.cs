namespace VRFPS.Core
{
    public enum PressKind { None, Short, Long }

    /// <summary>
    /// Appui sur un bouton : court s'il est relâché avant <see cref="LongSeconds"/> (signalé au relâchement),
    /// long dès que le seuil est atteint, sans attendre le relâchement (signalé une fois par <see cref="Tick"/>).
    /// </summary>
    public sealed class PressTimer
    {
        public const float LongSeconds = 0.5f;

        float _downAt;
        bool _longFired;

        public bool IsDown { get; private set; }

        public void Down(float time)
        {
            IsDown = true;
            _downAt = time;
            _longFired = false;
        }

        /// <summary>Vrai à l'image où l'appui devient long.</summary>
        public bool Tick(float time)
        {
            if (!IsDown || _longFired || time - _downAt < LongSeconds) return false;
            _longFired = true;
            return true;
        }

        /// <summary>Relâchement : court ; long si le seuil a été atteint sans <see cref="Tick"/> ; rien si le long a déjà été signalé.</summary>
        public PressKind Up(float time)
        {
            if (!IsDown) return PressKind.None;
            IsDown = false;
            if (_longFired) return PressKind.None;
            return time - _downAt >= LongSeconds ? PressKind.Long : PressKind.Short;
        }

        public void Cancel() => IsDown = false;
    }
}
