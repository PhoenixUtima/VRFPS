using System;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Fx
{
    /// <summary>
    /// Éclair de bouche d'une arme : étoile (particule additive vue de face), cône de pétales (quads croisés,
    /// vus de côté) et lumière ponctuelle sans ombres. Piloté par FxManager (pool par arme).
    /// </summary>
    public class MuzzleFlashFx : MonoBehaviour
    {
        public WeaponId Weapon;
        public ParticleSystem Star;
        public Renderer Cone;
        public Light Light;
        public float LightIntensity = 2f;

        [NonSerialized] public float Born;
        [NonSerialized] public Transform Follow;
        [NonSerialized] public bool Following;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock _mpb;
        Color _coneColor = Color.white;

        public float Age(float now) => now - Born;

        /// <summary>Relance l'éclair : taille et rotation un peu aléatoires, lumière pleine.</summary>
        public void Play(float now)
        {
            Born = now;
            if (Star)
            {
                Star.Clear(false);
                Star.Play(false);
            }
            if (Cone)
            {
                Cone.enabled = true;
                var t = Cone.transform;
                t.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
                float len = UnityEngine.Random.Range(0.75f, 1.2f), wid = UnityEngine.Random.Range(0.85f, 1.15f);
                t.localScale = new Vector3(wid, wid, len);
                if (Cone.sharedMaterial) _coneColor = Cone.sharedMaterial.GetColor(BaseColorId);
                SetConeAlpha(1f);
            }
            if (Light)
            {
                Light.enabled = true;
                Light.intensity = LightIntensity;
            }
        }

        /// <summary>Met à jour lumière et pétales. Renvoie false quand l'éclair est fini.</summary>
        public bool Tick(float now)
        {
            float age = Age(now);
            if (Light)
            {
                float k = FxRules.LightFactor(age);
                Light.enabled = k > 0f;
                Light.intensity = LightIntensity * k;
            }
            if (Cone && Cone.enabled)
            {
                // Pétales : pleins ~1 image, puis s'éteignent en ~40 ms.
                float a = Mathf.Clamp01(1f - age / 0.04f);
                if (a <= 0f) Cone.enabled = false;
                else SetConeAlpha(a);
            }
            return age < FxRules.FlashSeconds;
        }

        public void StopNow()
        {
            if (Light) Light.enabled = false;
            if (Cone) Cone.enabled = false;
            if (Star) Star.Clear(false);
        }

        void SetConeAlpha(float a)
        {
            _mpb ??= new MaterialPropertyBlock();
            var c = _coneColor;
            c.a *= a;
            _mpb.SetColor(BaseColorId, c);
            Cone.SetPropertyBlock(_mpb);
        }
    }
}
