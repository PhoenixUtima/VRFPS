using System;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Adresse d'un bot.</summary>
    public sealed class BotSkill
    {
        /// <summary>Temps entre voir et tirer (s).</summary>
        public float Reaction = 0.6f;
        /// <summary>Erreur de visée (degrés) : en découvrant la cible, puis après <see cref="SettleSeconds"/>.</summary>
        public float FirstError = 4f, SettledError = 1.2f, SettleSeconds = 2.5f;
        /// <summary>Balles d'une rafale et pause entre deux (s).</summary>
        public int BurstMin = 2, BurstMax = 4;
        public float PauseMin = 0.7f, PauseMax = 1.6f;
        /// <summary>Portée de vue (m) et demi-angle de vue (degrés) ; de plus près, il entend dans tous les sens.</summary>
        public float Sight = 90f, HalfView = 75f, HearDistance = 5f;
    }

    /// <summary>Décide quand un bot tire et avec quelle erreur. Pur : l'hôte lui dit ce qu'il voit.</summary>
    public sealed class BotBrain
    {
        readonly BotSkill _skill;
        readonly System.Random _rng;
        readonly float _interval, _reloadSeconds;
        readonly int _magazine;
        float _seenSince = -1f, _nextShot, _reloadUntil = -1f;
        int _burst;

        public int Rounds { get; private set; }
        public bool Reloading(float now) => now < _reloadUntil;
        /// <summary>Il a sa cible en tête depuis assez longtemps pour la viser.</summary>
        public bool Engaged(float now) => _seenSince >= 0f && now - _seenSince >= _skill.Reaction;

        public BotBrain(WeaponSpec weapon, BotSkill skill, int seed)
        {
            _skill = skill;
            _rng = new System.Random(seed);
            _interval = Mathf.Max(0.1f, weapon.ShotInterval);
            _magazine = Rounds = weapon.MagazineSize;
            _reloadSeconds = weapon.ReloadSeconds;
        }

        /// <summary>Ce bot peut-il voir un point : assez près, devant lui (ou tout près). Le décor est vérifié à part.</summary>
        public static bool CanNotice(BotSkill skill, Pose eyes, Vector3 point)
        {
            var to = point - eyes.position;
            float d = to.magnitude;
            return d <= skill.HearDistance || (d <= skill.Sight && Vector3.Angle(eyes.rotation * Vector3.forward, to) <= skill.HalfView);
        }

        /// <summary>Erreur de visée actuelle (degrés).</summary>
        public float Error(float now) => _seenSince < 0f ? _skill.FirstError
            : Mathf.Lerp(_skill.FirstError, _skill.SettledError, (now - _seenSince) / _skill.SettleSeconds);

        /// <summary>À chaque image. Vrai : une balle part maintenant.</summary>
        public bool Tick(float now, bool seesTarget)
        {
            if (_reloadUntil >= 0f && now >= _reloadUntil) { _reloadUntil = -1f; Rounds = _magazine; }
            if (!seesTarget) { _seenSince = -1f; _burst = 0; return false; }
            if (_seenSince < 0f) _seenSince = now;
            if (!Engaged(now) || Reloading(now) || now < _nextShot) return false;
            if (_burst <= 0) _burst = _rng.Next(_skill.BurstMin, _skill.BurstMax + 1);
            _burst--;
            Rounds--;
            _nextShot = now + (_burst > 0 ? _interval : Mathf.Lerp(_skill.PauseMin, _skill.PauseMax, (float)_rng.NextDouble()));
            if (Rounds <= 0) { _reloadUntil = now + _reloadSeconds; _burst = 0; }
            return true;
        }

        /// <summary>Direction du tir : vers la cible, à côté de l'erreur actuelle au plus.</summary>
        public Vector3 Aim(float now, Vector3 toTarget)
        {
            float angle = Error(now) * Mathf.Sqrt((float)_rng.NextDouble()), turn = 360f * (float)_rng.NextDouble();
            var look = Quaternion.LookRotation(toTarget);
            return look * Quaternion.AngleAxis(turn, Vector3.forward) * Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward;
        }
    }
}
