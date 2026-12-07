namespace VRFPS.Core
{
    /// <summary>
    /// Modes de tir, cadence et minutage du rechargement d'une arme. Temps en secondes. Ne touche pas aux munitions :
    /// l'appelant dit si une cartouche est chambrée et consomme lui-même.
    /// </summary>
    public sealed class FireControl
    {
        public const int BurstCount = 3;

        readonly WeaponSpec _spec;
        int _modeIndex;
        float _nextShotTime = float.NegativeInfinity;
        bool _wasHeld;
        int _burstRemaining;
        float _reloadEnd;

        public FireControl(WeaponSpec spec)
        {
            _spec = spec;
            SetMode(FireMode.Semi);
        }

        public FireMode Mode => _spec.FireModes[_modeIndex];
        public bool IsReloading { get; private set; }

        public FireMode CycleMode()
        {
            _modeIndex = (_modeIndex + 1) % _spec.FireModes.Count;
            _burstRemaining = 0;
            return Mode;
        }

        /// <summary>Force un mode (état venu du réseau). Ignoré si l'arme ne l'a pas.</summary>
        public void SetMode(FireMode mode)
        {
            for (int i = 0; i < _spec.FireModes.Count; i++)
                if (_spec.FireModes[i] == mode) { _modeIndex = i; _burstRemaining = 0; return; }
        }

        /// <summary>Lance le minuteur de rechargement si l'échange est possible (<paramref name="canSwap"/>).</summary>
        public bool BeginReload(float now, bool canSwap)
        {
            if (IsReloading || !canSwap) return false;
            IsReloading = true;
            _reloadEnd = now + _spec.ReloadSeconds;
            _burstRemaining = 0;
            return true;
        }

        public void CancelReload() => IsReloading = false;

        /// <summary>À appeler chaque frame. Renvoie le nombre de tirs (0 ou 1) à effectuer.</summary>
        public int Tick(float now, bool triggerHeld, bool chambered)
        {
            bool pressed = triggerHeld && !_wasHeld;
            _wasHeld = triggerHeld;
            if (Mode == FireMode.Safe) { _burstRemaining = 0; return 0; }

            if (IsReloading)
            {
                if (now < _reloadEnd) return 0;
                IsReloading = false;
            }

            bool wantShot;
            switch (Mode)
            {
                case FireMode.Auto:
                    wantShot = triggerHeld;
                    break;
                case FireMode.Burst:
                    if (pressed && _burstRemaining == 0) _burstRemaining = BurstCount;
                    wantShot = _burstRemaining > 0;
                    break;
                default:
                    wantShot = pressed;
                    break;
            }

            if (!wantShot || now < _nextShotTime) return 0;
            if (!chambered) { _burstRemaining = 0; return 0; }

            _nextShotTime = now + _spec.ShotInterval;
            if (_burstRemaining > 0) _burstRemaining--;
            return 1;
        }
    }
}
