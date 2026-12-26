using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Sélecteur de tir de l'arme affichée : la pièce tourne (ou coulisse) jusqu'au mode choisi, poussée par le pouce de la main de tir. Le pouce
    /// la rejoint, la tourne, puis revient ; <see cref="Player.Hands.HandVisual"/> lit <see cref="Hold"/> et <see cref="At"/>. Ne coûte rien au repos.
    /// </summary>
    public sealed class FireSelector : MonoBehaviour
    {
        /// <summary>Le pouce y va, tourne, revient (s).</summary>
        public const float Reach = 0.09f, Turn = 0.12f, Back = 0.17f;

        public WeaponId Id;
        public Transform Moving;
        public Vector3 Rest;
        [Tooltip("Où le pouce appuie, à gauche, dans le repère de la pièce.")]
        public Vector3 Tip;

        float _at, _from, _hold;
        int _to;
        bool _known;

        /// <summary>Pouce sur la pièce, 0 à 1.</summary>
        public float Hold => _hold * _hold * (3f - 2f * _hold);
        /// <summary>Cran montré, entre deux pendant le mouvement.</summary>
        public float At => _at;

        /// <summary>Mode de l'arme. <paramref name="now"/>, ou la première fois : sans geste (arme qui apparaît).</summary>
        public void Set(FireMode mode, bool now = false)
        {
            int i = SelectorRules.IndexOf(Id, mode);
            if (_known && i == _to && !now) return;
            _to = i;
            if (now || !_known)
            {
                _known = true;
                _at = i;
                _hold = 0f;
                enabled = false;
                Place(_at);
                return;
            }
            _from = _at;
            enabled = true;
        }

        void Update() => Step(Time.deltaTime);

        public void Step(float dt)
        {
            if (!Mathf.Approximately(_at, _to))
            {
                if (_hold < 1f) { _hold = Mathf.Min(1f, _hold + dt / Reach); return; }
                _at = Mathf.MoveTowards(_at, _to, dt * Mathf.Max(1f, Mathf.Abs(_to - _from)) / Turn);
                Place(_at);
                return;
            }
            _hold = Mathf.MoveTowards(_hold, 0f, dt / Back);
            if (_hold <= 0f) enabled = false;
        }

        public void Place(float at)
        {
            if (!Moving) return;
            Moving.localPosition = Rest + Vector3.right * SelectorRules.Slide(Id, at);
            Moving.localRotation = Quaternion.Euler(SelectorRules.Degrees(Id, at), 0f, 0f);
        }
    }
}
