using System.Collections.Generic;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Fx;

namespace VRFPS.Combat
{
    /// <summary>
    /// Nuage d'un fumigène. Il cache des bots (<see cref="Hides"/>) comme des joueurs. La lunette thermique ne dessine que ce qui est opaque :
    /// elle voit au travers.
    /// </summary>
    public sealed class SmokeCloud : MonoBehaviour
    {
        static readonly List<SmokeCloud> s_all = new List<SmokeCloud>();
        public static int Count => s_all.Count;

        /// <summary>Des gris différents : le nuage a du relief.</summary>
        static Color32 Shade() { byte g = (byte)Random.Range(118, 178); return new Color32(g, g, (byte)(g + 3), 255); }

        /// <summary>Celle des tirs laisse voir au travers ; celle-ci doit cacher pour de vrai, comme aux bots.</summary>
        static Material s_thick;

        Vector3 _middle;
        float _age, _next;
        ParticleSystem _puffs;
        AudioSource _hiss;

        public static SmokeCloud Open(ThrownGrenade can, Vector3 at)
        {
            var c = can.gameObject.AddComponent<SmokeCloud>();
            c._middle = at + Vector3.up * GrenadeRules.CloudHeight;
            var lib = FxLibrary.Load();
            c._puffs = Puffs.Emitter("Nuage", null, lib ? lib.Smoke : null, Application.isMobilePlatform ? 40 : 90, true);
            if (!s_thick && lib) (s_thick = new Material(lib.Smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial) { name = "Fumée épaisse" }).SetColor("_BaseColor", new Color(0.9f, 0.9f, 0.89f, 1f));
            if (s_thick) c._puffs.GetComponent<ParticleSystemRenderer>().sharedMaterial = s_thick;
            c._hiss = can.gameObject.AddComponent<AudioSource>();
            c._hiss.clip = Hiss();
            c._hiss.loop = true;
            c._hiss.spatialBlend = 1f;
            c._hiss.minDistance = 1.5f;
            c._hiss.maxDistance = 35f;
            c._hiss.dopplerLevel = 0f;
            c._hiss.Play();
            return c;
        }

        void OnEnable() => s_all.Add(this);
        void OnDisable() => s_all.Remove(this);
        void OnDestroy() { if (_puffs) Destroy(_puffs.gameObject); }

        void Update()
        {
            _age += Time.deltaTime;
            float burns = GrenadeRules.CloudLasts - 3f;
            _hiss.volume = Mathf.Clamp01((burns - _age) * 0.7f) * 0.5f * Sfx.MasterVolume;
            if (_age >= GrenadeRules.CloudLasts + GrenadeRules.CloudFades) { Destroy(gameObject); return; }
            if (_age >= burns || _age < _next) return;
            // Dense au départ, puis entretenu.
            bool phone = Application.isMobilePlatform;
            _next = _age + (_age < GrenadeRules.CloudGrows ? 0.07f : 0.2f) * (phone ? 2f : 1f);
            var way = Random.insideUnitSphere;
            way.y = Mathf.Abs(way.y) * 0.65f - 0.18f;
            float life = Random.Range(5f, 7f);
            // La bouffée va vers sa place et s'y arrête presque : jamais de l'autre côté d'un mur.
            float far = GrenadeRules.CloudAt(_age + 1.5f);
            var from = _middle + Vector3.down * 0.6f;
            if (Ballistics.Scenery(from, way.normalized, way.magnitude * far + 0.6f, out var wall)) far = Mathf.Max(0f, wall.distance - 0.6f) / Mathf.Max(0.01f, way.magnitude);
            var goal = way * far;
            Puffs.Puff(_puffs, from + goal * 0.35f, goal * (0.65f / life) + Vector3.up * 0.06f, Random.Range(3.8f, 5.4f) * (phone ? 1.25f : 1f), life, Shade());
            if (_age < burns - 2f) Puffs.Puff(_puffs, transform.position + Vector3.up * 0.1f, Vector3.up * 1.2f + Random.insideUnitSphere * 0.5f, 1.3f, 1.4f, Shade());
        }

        /// <summary>Trop de fumée entre ces deux points pour s'y voir.</summary>
        public static bool Hides(Vector3 from, Vector3 to)
        {
            float thick = 0f;
            foreach (var c in s_all) thick += GrenadeRules.Through(from, to, c._middle, GrenadeRules.CloudAt(c._age));
            return thick > GrenadeRules.Hides;
        }

        static AudioClip s_hiss;

        static AudioClip Hiss()
        {
            if (s_hiss) return s_hiss;
            const int rate = 22050, n = rate * 2;
            var data = new float[n];
            var rng = new CityRandom(41);
            float low = 0f;
            for (int i = 0; i < n; i++)
            {
                float noise = rng.Range(-1f, 1f);
                low += (noise - low) * 0.18f;
                data[i] = (noise - low) * 0.32f * (0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 4.5f * i / rate));
            }
            s_hiss = AudioClip.Create("Fumigène", n, 1, rate, false);
            s_hiss.SetData(data, 0);
            return s_hiss;
        }
    }
}
