using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Combat
{
    /// <summary>Grenade partie : chaque machine calcule le même vol (<see cref="GrenadeFlight"/>). Au bout de la mèche elle éclate, et l'hôte blesse.</summary>
    public sealed class ThrownGrenade : MonoBehaviour
    {
        /// <summary>Temps avant qu'un bot réagisse à une grenade tombée près de lui (s), et distance qui l'inquiète (m).</summary>
        const float Noticed = 0.8f, Scary = 7f;

        static readonly List<ThrownGrenade> s_all = new List<ThrownGrenade>();
        static readonly RaycastHit[] s_hits = new RaycastHit[24];
        public static IReadOnlyList<ThrownGrenade> All => s_all;

        public GrenadeKind Kind { get; private set; }
        PlayerHealth _by;
        GrenadeFlight _flight;
        float _age, _left;
        Vector3 _tumble;

        public static ThrownGrenade Launch(GrenadeKind kind, Vector3 at, Vector3 speed, PlayerHealth by)
        {
            var model = GrenadeModel.Build(kind, null);
            model.Find(GrenadeModel.Pin).gameObject.SetActive(false);
            model.Find(GrenadeModel.Spoon).gameObject.SetActive(false);
            if (model.Find(GrenadeModel.Flame) is Transform flame && flame) flame.gameObject.SetActive(true);
            model.SetPositionAndRotation(at, Random.rotationUniform);
            var g = model.gameObject.AddComponent<ThrownGrenade>();
            g.Kind = kind;
            g._by = by;
            g._flight = new GrenadeFlight { At = at, Speed = speed };
            g._tumble = Random.onUnitSphere * 420f;
            return g;
        }

        void OnEnable() => s_all.Add(this);
        void OnDisable() => s_all.Remove(this);

        static (float, Vector3)? Cast(Vector3 at, Vector3 way, float far)
        {
            (float, Vector3)? best = null;
            int n = Physics.SphereCastNonAlloc(at, GrenadeRules.Radius, way, s_hits, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = s_hits[i];
                if (h.distance <= 0f || h.collider is CharacterController || (h.rigidbody && !h.rigidbody.isKinematic)) continue; // distance nulle : déjà dedans
                if (best == null || h.distance < best.Value.Item1) best = (h.distance, h.normal);
            }
            return best;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            for (_left = Mathf.Min(_left + dt, 0.2f); _left >= GrenadeFlight.Step; _left -= GrenadeFlight.Step)
            {
                var from = _flight.At;
                _flight.Move(Cast);
                var gone = _flight.At - from;
                if (GrenadeRules.OnContact(Kind) && (_flight.Hit > 0.3f || _flight.Resting)) { Go(); return; } // le même pas chez tous
                if (gone.sqrMagnitude > 1e-6f) Urban.CityOpenings.ServerShootGlass(from, gone.normalized, gone.magnitude); // elle ne brise que la vitre qu'elle traverse
            }
            transform.position = _flight.At;
            if (_flight.Hit > 0.8f)
            {
                Sfx.Play(SoundId.CasingBrass, _flight.At, Mathf.Clamp01(_flight.Hit / 5f));
                Bot.Noise(_by, _flight.At, 9f);
                _tumble = Random.onUnitSphere * (90f * _flight.Hit);
            }
            _flight.Hit = 0f;
            if (!_flight.Resting) transform.rotation = Quaternion.Euler(_tumble * dt) * transform.rotation;
            if (_age < GrenadeRules.Fuse(Kind)) return;
            Go();
        }

        void Go()
        {
            enabled = false; // le fumigène reste au sol pendant qu'il fume
            var at = _flight.At;
            var nm = NetworkManager.Singleton;
            bool host = nm && nm.IsServer;
            switch (Kind)
            {
                case GrenadeKind.Molotov: Break(); return;
                case GrenadeKind.Smoke: SmokeCloud.Open(this, at); return;
                case GrenadeKind.Flash:
                    Blast.ShowFlash(at);
                    if (host) Blast.Dazzle(at, _by);
                    break;
                default:
                    float power = Kind == GrenadeKind.Impact ? GrenadeRules.ImpactPower : 1f;
                    Blast.Show(at, power);
                    if (host) Blast.Strike(at, _by, power);
                    break;
            }
            Destroy(gameObject);
        }

        /// <summary>La bouteille casse : l'essence coule jusqu'au sol dessous, suit la pente, s'arrête aux murs, et brûle.</summary>
        void Break()
        {
            Destroy(gameObject);
            var at = _flight.At;
            Sfx.PlayPropagated(SoundId.GlassBreak, at, 0.9f);
            if (Fx.FxManager.Ensure() is Fx.FxManager fx) fx.Shatter(at, Quaternion.LookRotation(Vector3.up), new Vector2(0.2f, 0.2f), true, 0.6f);
            Bot.Noise(_by, at, 35f);
            if (!Ballistics.Scenery(at + Vector3.up * 0.1f, Vector3.down, 14f, out var floor)) return;
            Vector3? Ground(Vector3 p) => Ballistics.Scenery(p + Vector3.up * 0.5f, Vector3.down, 1.1f, out var hit) ? hit.point : (Vector3?)null;
            var cells = FireRules.Spread(floor.point, GrenadeRules.FireRadius, Ground, (a, b) => Ballistics.Clear(a + Vector3.up * 0.3f, b + Vector3.up * 0.3f));
            var city = Urban.City.Current;
            bool open = city && !Ballistics.Scenery(floor.point + Vector3.up * 0.5f, Vector3.up, 60f, out _);
            Fire.Light(cells, FireRules.Lasts(GrenadeRules.FireLasts, open ? WeatherRules.Rain(city.Weather) : 0f), _by, true);
            Fires.Burst(floor.point);
            Traces.Leave(floor.point + Vector3.up * 0.15f, new Vector3[0], 0f);
            if (city) Urban.CityGrass.Burn(city.transform, floor.point, GrenadeRules.FireRadius);
        }

        /// <summary>Hôte : une grenade va éclater près de là et se voit ; où elle est.</summary>
        public static Vector3? Fear(Vector3 eyes)
        {
            foreach (var g in s_all)
                if (g.Kind == GrenadeKind.Frag && g._age > Noticed && (g._flight.At - eyes).sqrMagnitude < Scary * Scary && Ballistics.Clear(eyes, g._flight.At + Vector3.up * 0.1f)) return g._flight.At;
            return null;
        }
    }
}
