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
        /// <summary>Erreur multipliée d'autant : arrêté, et en marchant (son arme bouge).</summary>
        public float StillFactor = 0.75f, MovingFactor = 1.25f;
        /// <summary>Balles d'une rafale et pause entre deux (s).</summary>
        public int BurstMin = 2, BurstMax = 4;
        public float PauseMin = 0.7f, PauseMax = 1.6f;
        /// <summary>Portée de vue (m) et demi-angle de vue (degrés) ; de plus près, il entend dans tous les sens.</summary>
        public float Sight = 60f, HalfView = 70f, HearDistance = 5f;
        /// <summary>Il voit à <see cref="Sight"/> droit devant (à tant de degrés près), et seulement à <see cref="SideSight"/> (m) du coin de l'œil.</summary>
        public float Straight = 12f, SideSight = 20f;
        /// <summary>Accroupi, on se voit et s'entend de moins loin.</summary>
        public float CrouchFactor = 0.55f;
        /// <summary>Allongé, immobile : dans l'herbe, et en terrain nu ; en rampant. Parts de sa vue : 20, 30 et 35 m pour un bot normal.</summary>
        public const float LyingInGrass = 0.33f, LyingInTheOpen = 0.5f, Crawling = 0.585f;
        /// <summary>Un tir trahit le tireur : on le voit comme s'il était debout, tant de secondes. Un silencieux cache le bruit, pas tout à fait la lueur.</summary>
        public const float ShotShows = 3f, SilencedShare = 0.7f;
        /// <summary>Quelqu'un qui rampe s'entend d'aussi près (m), même dans le dos.</summary>
        public const float HearCrawl = 3f;
        /// <summary>Couché après avoir été visé : il tire encore là où il l'a vu, tant de secondes.</summary>
        public const float FiresBlind = 2.5f;
        /// <summary>Celui qu'il vise déjà se suit de plus loin.</summary>
        public const float Followed = 1.35f;
        /// <summary>Temps en vue avant d'être remarqué (s) : de tout près, et à la limite de sa vue.</summary>
        public float NoticeNear = 0.1f, NoticeFar = 1.4f;
        /// <summary>Un tir s'entend jusque-là (m) : il va voir.</summary>
        public float HearShot = 55f;
        /// <summary>Une lampe en plein dans les yeux multiplie son erreur d'autant, le temps que ça passe.</summary>
        public float Glare = 3f;

        /// <summary>Part de sa vue pour quelqu'un dans cette posture. <paramref name="loud"/> : force de son dernier tir (0 : pas tiré).</summary>
        public float Share(Posture posture, bool grass, bool moves, float loud, bool followed)
        {
            float share = posture == Posture.Standing ? 1f : posture == Posture.Crouched ? CrouchFactor : moves ? Crawling : grass ? LyingInGrass : LyingInTheOpen;
            if (loud > 0f) share = Mathf.Max(share, loud < 0.99f ? SilencedShare : 1f);
            return followed ? Followed : share; // repéré, il ne disparaît pas en se baissant
        }

        /// <summary>Jusqu'où il remarque quelqu'un à tant de degrés de son regard (m).</summary>
        public float SightAt(float angle) => angle > HalfView ? 0f : Mathf.Lerp(Sight, SideSight, Mathf.InverseLerp(Straight, HalfView, angle));
    }

    public enum Posture : byte { Standing, Crouched, Lying }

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
        /// <param name="factor">Portée multipliée d'autant : cible accroupie, ou déjà repérée.</param>
        /// <param name="heard">Ce qu'on entend de lui, de tous les côtés (m).</param>
        public static bool CanNotice(BotSkill skill, Pose eyes, Vector3 point, float factor = 1f, float heard = 0f)
        {
            var to = point - eyes.position;
            float d = to.magnitude;
            return d <= Mathf.Max(heard, skill.HearDistance * Mathf.Min(1f, factor)) || d <= skill.SightAt(Vector3.Angle(eyes.rotation * Vector3.forward, to)) * factor;
        }

        /// <summary>Temps à rester en vue avant qu'il réagisse (s).</summary>
        public static float NoticeSeconds(BotSkill skill, float distance) =>
            Mathf.Lerp(skill.NoticeNear, skill.NoticeFar, Mathf.InverseLerp(skill.HearDistance, skill.Sight, distance));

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
        /// <param name="pace">0 : arrêté, 1 : en marche.</param>
        /// <param name="dazzle">Ébloui, 0 à 1.</param>
        public Vector3 Aim(float now, Vector3 toTarget, float pace, float dazzle = 0f)
        {
            float angle = Error(now) * Mathf.Lerp(_skill.StillFactor, _skill.MovingFactor, pace) * Mathf.Lerp(1f, _skill.Glare, dazzle) * Mathf.Sqrt((float)_rng.NextDouble()), turn = 360f * (float)_rng.NextDouble();
            var look = Quaternion.LookRotation(toTarget);
            return look * Quaternion.AngleAxis(turn, Vector3.forward) * Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward;
        }
    }
}
