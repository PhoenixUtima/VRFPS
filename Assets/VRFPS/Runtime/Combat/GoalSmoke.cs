using UnityEngine;
using VRFPS.Fx;

namespace VRFPS.Combat
{
    /// <summary>
    /// Colonne de fumigène au-dessus d'un but (drapeau, base, zone, prochain cercle) : elle se voit par-dessus les toits, sans rien écrire sur l'image
    /// (choix 10B du joueur). Fine au pied : elle ne cache personne et n'aide personne à se cacher.
    /// </summary>
    public sealed class GoalSmoke
    {
        /// <summary>Hauteur atteinte (m), et temps pour y monter (s).</summary>
        public const float Height = 48f, Seconds = 14f;
        static readonly Vector3 Wind = new Vector3(0.55f, 0f, 0.28f);

        readonly ParticleSystem _puffs;
        static Material s_thick;
        Vector3 _from;
        float _next;
        bool _on;

        /// <summary>Allumée en ce moment, et où.</summary>
        public bool On => _on;
        public Vector3 At { get; private set; }
        public Color Color { get; private set; }

        public GoalSmoke(Transform parent)
        {
            var lib = FxLibrary.Load();
            _puffs = Puffs.Emitter("Fumée d'un but", parent, lib ? lib.Smoke : null, Application.isMobilePlatform ? 34 : 76, true);
            if (!s_thick && lib) (s_thick = new Material(lib.Smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial) { name = "Fumigène de but" }).SetColor("_BaseColor", Color.white);
            if (s_thick) _puffs.GetComponent<ParticleSystemRenderer>().sharedMaterial = s_thick;
        }

        /// <summary>À chaque image : où est le but. Éteinte, la fumée déjà en l'air finit de monter.</summary>
        public void Show(bool on, Vector3 at, Color color)
        {
            bool fresh = on && (!_on || (at - At).sqrMagnitude > 400f);
            _on = on;
            if (!on) return;
            if (fresh || (at - At).sqrMagnitude > 0.01f) _from = Roof(at);
            At = at;
            Color = color;
            if (fresh) for (float up = 0f; up < 1f; up += Step) Puff(up); // le but vient d'apparaître : colonne déjà montée
            if (Time.time < _next) return;
            _next = Time.time + Seconds * Step;
            Puff(0f);
        }

        /// <summary>Assez haut pour ne cacher personne au pied ; but dans une maison : du toit.</summary>
        static Vector3 Roof(Vector3 at)
        {
            if (Physics.Raycast(at + Vector3.up * 60f, Vector3.down, out var hit, 59f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.point.y > at.y + 1f) at.y = hit.point.y - 1.5f;
            return at + Vector3.up * 3.2f;
        }

        static float Step => Application.isMobilePlatform ? 1f / 30f : 1f / 68f;

        void Puff(float up)
        {
            float shade = Random.Range(0.8f, 1.1f), life = Seconds * (1f - up);
            if (life < 1f) return;
            var rise = new Vector3(0f, Height / Seconds, 0f) + Wind + Random.insideUnitSphere * 0.16f;
            var from = _from + rise * (up * Seconds) + Random.insideUnitSphere * 0.5f;
            Puffs.Puff(_puffs, from, rise, 13f * Mathf.Lerp(1f, 1.15f, up) * Random.Range(0.85f, 1.15f), life, Color.Lerp(Color / Mathf.Max(0.2f, Color.maxColorComponent), Color.white, 0.15f) * shade);
        }
    }
}
