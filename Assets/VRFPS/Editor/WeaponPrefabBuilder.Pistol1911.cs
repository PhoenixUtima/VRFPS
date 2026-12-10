using System.Collections.Generic;
using UnityEngine;
using static VRFPS.EditorTools.Profile;

namespace VRFPS.EditorTools
{
    public static partial class WeaponPrefabBuilder
    {
        // ---------- Pistolet : détails 1911 Hi-Capa ----------

        /// <summary>
        /// Détails de carcasse façon 1911 Hi-Capa (référence : docs/reference-pistolet.md) : plaquettes texturées vissées,
        /// talon de chargeur rallongé, pontet carré, détente plate ajourée, arrêtoir de culasse à gauche, chien squelette
        /// armé, sûreté de poignée « queue de castor », sûreté de pouce ambidextre, dos de poignée strié.
        /// Tout reste sous la glissière (y ≤ 0,0395 dans x ±0,013), sauf le chien (dans la course de la glissière, voulu).
        /// </summary>
        static void PistolFrame1911(MeshKit k, MeshKit mag, Dims d)
        {
            // Plaquettes de poignée : même contour que les anciens panneaux, quadrillage en pointes de diamant, une vis ronde.
            var panel = Fillet(3, P(0.014f, 0.016f, 0.004f), P(-0.009f, -0.058f, 0.004f), P(-0.041f, -0.058f, 0.004f),
                P(-0.021f, 0.004f, 0.006f), P(-0.019f, 0.016f, 0.004f));
            var screw = new Vector2(-0.013f, -0.021f);
            k.Extrude(Rub, panel, 0.0148f, 0.0157f, 0.0003f);
            k.Extrude(Rub, panel, -0.0157f, -0.0148f, 0.0003f);
            var diamond = Quaternion.Euler(45f, 0f, 0f);
            const float step = 0.0042f, margin = 0.0026f;
            int row = 0;
            for (float y = -0.056f; y <= 0.014f; y += step, row++)
            {
                float shift = (row & 1) == 0 ? 0f : step / 2f;
                for (float z = -0.040f + shift; z <= 0.013f; z += step)
                {
                    var c = new Vector2(z, y);
                    if (Vector2.Distance(c, screw) < 0.0048f) continue;
                    if (!InPolygon1911(panel, c + new Vector2(margin, 0f)) || !InPolygon1911(panel, c - new Vector2(margin, 0f))
                        || !InPolygon1911(panel, c + new Vector2(0f, margin)) || !InPolygon1911(panel, c - new Vector2(0f, margin)))
                        continue;
                    for (int sx = -1; sx <= 1; sx += 2)
                        k.Box(Rub, new Vector3(sx * 0.0159f, y, z), new Vector3(0.0006f, 0.0021f, 0.0021f), 0f, diamond);
                }
            }
            for (int sx = -1; sx <= 1; sx += 2)
            {
                // Vis de plaquette : tête ronde bombée (chanfrein), fente sombre inclinée comme la poignée.
                k.Cylinder(Steel, new Vector3(sx * 0.0162f, screw.y, screw.x), AlongX, 0.0032f, -0.0005f, 0.0005f, 0.0004f, 20);
                k.Box(Rub, new Vector3(sx * 0.01675f, screw.y, screw.x), new Vector3(0.0003f, 0.0046f, 0.0007f), 0f, Quaternion.Euler(18f, 0f, 0f));
            }

            // Dos de poignée strié : nervures en travers sur la face arrière (droite de (−0,0524 ; −0,070) à (−0,029 ; 0)).
            {
                var a = new Vector2(-0.0524f, -0.070f);
                var dir = (new Vector2(-0.029f, 0.000f) - a).normalized;       // (z, y), ≈ 18,5° de la verticale
                var outward = new Vector2(-dir.y, dir.x);                      // vers l'arrière (−z)
                var tilt = Quaternion.Euler(Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg, 0f, 0f);
                for (float y = -0.060f; y <= -0.008f; y += 0.0035f)
                {
                    float s = (y - a.y) / dir.y;
                    var p = a + dir * s + outward * 0.0002f;
                    k.Box(Poly, new Vector3(0f, p.y, p.x), new Vector3(0.018f, 0.0014f, 0.0012f), 0.0003f, tilt);
                }
            }

            // Talon de chargeur rallongé (aluminium noir) : dépasse sous la poignée et un peu devant/derrière ;
            // point le plus bas y = −0,0785 (main de soutien à −0,081). Rainure sombre sur chaque flanc du talon.
            mag.Extrude(Met, Fillet(3, P(-0.0555f, -0.0700f, 0.001f), P(-0.0585f, -0.0745f, 0.002f), P(-0.0560f, -0.0785f, 0.002f),
                P(-0.0010f, -0.0785f, 0.002f), P(0.0010f, -0.0740f, 0.002f), P(-0.0030f, -0.0700f, 0.001f)), -0.016f, 0.016f, 0.0012f, Worn);
            for (int sx = -1; sx <= 1; sx += 2)
                mag.Box(Rub, new Vector3(sx * 0.0161f, -0.0722f, -0.0290f), new Vector3(0.0004f, 0.0008f, 0.050f), 0f);

            // Pontet carré (venu de la poignée polymère) : fond plat, avant vertical plat, stries sombres sur l'avant.
            k.Extrude(Poly, Band(new[] { V(0.021f, 0.010f), V(0.028f, 0.002f), V(0.0625f, 0.002f), V(0.0652f, 0.0031f), V(0.066f, 0.0055f),
                V(0.066f, 0.032f) }, 0.0045f), -0.0055f, 0.0055f, 0.0015f);
            for (int i = 0; i < 6; i++)
                k.Box(Rub, new Vector3(0f, 0.009f + i * 0.0028f, 0.0684f), new Vector3(0.0075f, 0.0006f, 0.0004f), 0f);

            // Détente plate ajourée : lame métal à flancs plats, deux trous figurés de chaque côté. Sa face avant garde le
            // tracé de l'ancienne détente : le calage de l'index (GripFit) en dépend au dixième de millimètre.
            k.Extrude(Met, Band(new[] { V(0.036f, 0.030f), V(0.037f, 0.022f), V(0.035f, 0.015f), V(0.031f, 0.010f) }, 0.004f),
                -0.003f, 0.003f, 0.0006f, Worn);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int i = 0; i < 2; i++)
                    k.Cylinder(Rub, new Vector3(sx * 0.003f, 0.0255f - i * 0.0055f, 0.0361f), AlongX, 0.0012f, -0.0002f, 0.0002f, 0f, 12);

            // Arrêtoir de culasse (côté gauche) : levier couché sous la glissière, tête ronde sur l'axe à l'avant,
            // pastille de pouce striée à l'arrière ; bout de l'axe visible côté droit.
            k.Extrude(Met, Fillet(3, P(0.0465f, 0.0310f, 0.0035f), P(0.0465f, 0.0385f, 0.0035f), P(0.0120f, 0.0395f, 0.001f),
                P(0.0010f, 0.0395f, 0.0015f), P(0.0010f, 0.0340f, 0.0015f), P(0.0140f, 0.0345f, 0.002f), P(0.0340f, 0.0310f, 0.003f)),
                -0.0140f, -0.0113f, 0.0005f, Worn);
            k.Extrude(Met, Fillet(3, P(-0.0010f, 0.0335f, 0.0015f), P(0.0100f, 0.0335f, 0.0015f), P(0.0100f, 0.0395f, 0.0015f),
                P(-0.0010f, 0.0395f, 0.0015f)), -0.0160f, -0.0125f, 0.0006f, Worn);
            for (int i = 0; i < 4; i++)
                k.Box(Met, new Vector3(-0.0161f, 0.0365f, 0.0005f + i * 0.0025f), new Vector3(0.0006f, 0.0050f, 0.0009f), 0.0002f, default, Worn);
            k.Cylinder(Steel, new Vector3(-0.0143f, 0.0345f, 0.0425f), AlongX, 0.0022f, -0.0007f, 0.0007f, 0.0005f, 20);
            k.Cylinder(Steel, new Vector3(0.0118f, 0.0345f, 0.0425f), AlongX, 0.0017f, -0.0004f, 0.0004f, 0.0002f, 16);

            // Chien squelette, armé (basculé vers l'arrière), 6 mm d'épaisseur ; trou figuré par un disque sombre de chaque côté.
            k.Extrude(Met, Fillet(3, P(-0.0455f, 0.0393f, 0.001f), P(-0.0470f, 0.0470f, 0.002f), P(-0.0535f, 0.0560f, 0.003f),
                P(-0.0600f, 0.0555f, 0.003f), P(-0.0600f, 0.0490f, 0.003f), P(-0.0540f, 0.0393f, 0.002f)), -0.003f, 0.003f, 0.0006f, Worn);
            for (int sx = -1; sx <= 1; sx += 2)
                k.Cylinder(Rub, new Vector3(sx * 0.003f, 0.0515f, -0.0555f), AlongX, 0.0021f, -0.0002f, 0.0002f, 0f, 16);

            // Sûreté de poignée « queue de castor » : langue qui prolonge la bosse arrière de la poignée sous l'arrière de
            // la glissière, dessus plat à y = 0,0395 (le chien s'y pose), dessous au-dessus de la main, pointe arrondie.
            k.Extrude(Met, Fillet(3, P(-0.0380f, 0.0395f), P(-0.0610f, 0.0395f, 0.002f), P(-0.0640f, 0.0372f, 0.0015f),
                P(-0.0570f, 0.0352f, 0.003f), P(-0.0470f, 0.0335f, 0.004f), P(-0.0360f, 0.0285f)), -0.012f, 0.012f, 0.0012f, Worn);

            // Sûreté de pouce ambidextre : plaque pivotant à l'arrière (axe en acier), plateau qui déborde vers l'extérieur.
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float x0 = sx > 0 ? 0.0118f : -0.0158f, x1 = sx > 0 ? 0.0158f : -0.0118f;
                k.Extrude(Met, Fillet(3, P(-0.0420f, 0.0320f, 0.003f), P(-0.0350f, 0.0320f, 0.002f), P(-0.0240f, 0.0355f, 0.0015f),
                    P(-0.0215f, 0.0395f, 0.001f), P(-0.0420f, 0.0395f, 0.003f)), x0, x1, 0.0004f, Worn);
                k.Box(Met, new Vector3(sx * 0.0168f, 0.0388f, -0.0265f), new Vector3(0.0056f, 0.0014f, 0.0100f), 0.0004f, default, Worn);
                k.Cylinder(Steel, new Vector3(sx * 0.0160f, 0.0355f, -0.0385f), AlongX, 0.0018f, -0.0004f, 0.0004f, 0.0002f, 16);
            }
        }

        /// <summary>Point dans un polygone (z, y) quelconque (règle pair-impair).</summary>
        static bool InPolygon1911(IList<Vector2> poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                var a = poly[i];
                var b = poly[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }
    }
}
