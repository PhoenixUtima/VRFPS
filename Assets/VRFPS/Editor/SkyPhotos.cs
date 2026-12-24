using System;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.EditorTools
{
    /// <summary>Un ciel photographié par heure (Poly Haven, CC0), tourné pour que son soleil soit dans l'axe de la lumière du jeu. Mesures : tools/ciels.py.</summary>
    public static class SkyPhotos
    {
        public const string Dir = ProceduralTextures.Dir + "/Sky";

        /// <summary>Place du soleil dans l'image (0 à 1), exposition, plafond de luminosité, hauteur de la brume.</summary>
        static (float sun, float exposure, float max, float haze) Of(DayPreset p) => p switch
        {
            DayPreset.Dawn => (0.6130f, 0.3f, 34f, 0.10f),
            DayPreset.Noon => (0.5950f, 1.1f, 24f, 0.09f),
            DayPreset.Dusk => (0.6047f, 0.36f, 29f, 0.06f),
            DayPreset.MoonNight => (0.6013f, 0.10f, 40f, 0.10f),
            DayPreset.DarkNight => (0.7830f, 0.012f, 20f, 0.05f),
            _ => (0.6384f, 1.25f, 40f, 0.07f),
        };

        public static Material[] Build()
        {
            var all = new Material[Enum.GetValues(typeof(DayPreset)).Length];
            foreach (DayPreset p in Enum.GetValues(typeof(DayPreset)))
            {
                var (sun, exposure, max, haze) = Of(p);
                var m = Materials.WithShader("Sky" + p, "VRFPS/SkyPhoto");
                m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Sky{p}.hdr") ?? throw new Exception("Ciel absent : " + p));
                m.SetFloat("_Exposure", exposure);
                m.SetFloat("_Max", max);
                m.SetFloat("_Haze", haze);
                // Dans l'image, la direction d'angle a est en u = 0,5 - (a + rotation) / 360.
                var to = -(SunMath.Get(p).LightRotation * Vector3.forward);
                m.SetFloat("_Rotation", Mathf.Repeat((0.5f - sun) * 360f - Mathf.Atan2(to.z, to.x) * Mathf.Rad2Deg, 360f));
                EditorUtility.SetDirty(m);
                all[(int)p] = m;
            }
            return all;
        }
    }
}
