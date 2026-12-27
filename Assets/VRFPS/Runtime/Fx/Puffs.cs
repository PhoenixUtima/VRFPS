using UnityEngine;

namespace VRFPS.Fx
{
    /// <summary>Grosses bouffées de feu et de fumée émises par code : ciel, explosions, fumigènes.</summary>
    public static class Puffs
    {
        public static readonly Color32 Soot = new Color32(38, 36, 34, 235), Flame = new Color32(255, 150, 60, 255), Hot = new Color32(255, 220, 150, 255);

        /// <param name="fades">Fumée : elle grossit et s'efface. Sinon une flamme : elle rétrécit.</param>
        public static ParticleSystem Emitter(string name, Transform parent, ParticleSystem look, int most, bool fades)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startSpeed = 0f;
            main.maxParticles = most;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, fades ? AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1f) : AnimationCurve.EaseInOut(0f, 1f, 1f, 0.25f));
            var tint = ps.colorOverLifetime;
            tint.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.75f, 0.5f), new GradientAlphaKey(0f, 1f) });
            tint.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (look) r.sharedMaterial = look.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            r.maxParticleSize = 3f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        static Material s_thick;

        /// <summary>Matière des grandes colonnes (buts, épave) : bien plus épaisse que la fumée des tirs, vue de loin.</summary>
        public static Material Thick
        {
            get
            {
                var lib = FxLibrary.Load();
                if (!s_thick && lib) (s_thick = new Material(lib.Smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial) { name = "Fumée épaisse" }).SetColor("_BaseColor", Color.white);
                return s_thick;
            }
        }

        public static void Puff(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life, Color32 color) =>
            ps.Emit(new ParticleSystem.EmitParams { position = at, velocity = velocity, startSize = size, startLifetime = life, rotation = Random.Range(0f, 360f), startColor = color }, 1);
    }
}
