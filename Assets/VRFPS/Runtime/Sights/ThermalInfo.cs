using UnityEngine;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Sights
{
    /// <summary>Petit écran de la lunette thermique du joueur local : mesure et réécrit cinq fois par seconde, seulement quand on vise dedans.</summary>
    public sealed class ThermalInfo
    {
        const float Every = 0.2f;
        readonly Color32[] _px = new Color32[ScopeScreen.Size * ScopeScreen.Size];
        (int, int?, float) _shown = (-1, null, 0f);
        float _next;

        public Texture2D Texture { get; private set; }
        /// <summary>Dernière distance mesurée (m) ; null : rien à portée, ou de la fumée devant.</summary>
        public int? Meters { get; private set; }

        /// <param name="front">Avant du tube (m) : le télémètre part de là.</param>
        public void Tick(Transform lens, float front, float zoom)
        {
            if (Texture && Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + Every;
            Meters = ScopeScreen.Meters(Measure(lens.position + lens.forward * front, lens.forward));
            var now = (Mathf.RoundToInt(CompassRules.Heading(lens.forward)) % 360, Meters, zoom);
            if (Texture && now.Equals(_shown)) return;
            _shown = now;
            if (!Texture)
                Texture = new Texture2D(ScopeScreen.Size, ScopeScreen.Size, TextureFormat.RGBA32, false, true) { name = "Ecran thermique", wrapMode = TextureWrapMode.Clamp };
            ScopeScreen.Paint(_px, now.Item1, now.Item2, zoom);
            Texture.SetPixels32(_px);
            Texture.Apply(false);
        }

        static float? Measure(Vector3 from, Vector3 way)
        {
            float far = ScopeScreen.FarthestRange + 1f;
            bool any = Ballistics.Scenery(from, way, far, out var hit);
            if (any) far = hit.distance;
            var me = PlayerAvatar.Local ? PlayerAvatar.Local.gameObject : null;
            for (int i = 0; i < Ballistics.Combatants.Count; i++)
            {
                var c = Ballistics.Combatants[i];
                if (!c.Alive || (c is Component k && k.gameObject == me)) continue;
                if (BodyHit.Ray(from, way, c.Eyes, c.FeetY, far, out float d, out _, c.Aside, c.Lying)) { far = d; any = true; }
            }
            return any && !SmokeCloud.Hides(from, from + way * far) ? far : (float?)null;
        }

        public void Drop()
        {
            if (Texture) Object.Destroy(Texture);
            Texture = null;
        }
    }
}
