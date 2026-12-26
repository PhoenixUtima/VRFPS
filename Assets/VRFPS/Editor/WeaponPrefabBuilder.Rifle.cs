using System.Collections.Generic;
using UnityEngine;
using static VRFPS.EditorTools.Profile;

namespace VRFPS.EditorTools
{
    public static partial class WeaponPrefabBuilder
    {
        // ---------- Fusil d'assaut ----------

        /// <summary>De combien le chargeur s'enfonce dans son puits, au-dessus de l'entrée (m).</summary>
        const float RifleMagDepth = 0.035f;

        /// <summary>
        /// Carabine moderne aux proportions d'une vraie M4 (docs/da/recherche-realisme.md) : 84 cm crosse sortie, canon de 37 cm, boîtier
        /// de 20 cm, axe de crosse dans l'axe du canon ; garde-main flottant à fentes, rail continu, crosse évidée réglable. Dessin à nous.
        /// </summary>
        static void Rifle(MeshKit k, MeshKit ir, MeshKit handle, Dims d, float guardEnd = 0.405f)
        {
            float by = d.BoreY;
            const float rear = -0.080f, front = 0.127f;

            // Carcasse supérieure : fenêtre d'éjection, déflecteur, assistance de fermeture inclinée.
            RifleUpper(k, rear, front);
            Rail(k, Met, Worn, d.RailY, d.RailZ0 - 0.012f, front - 0.001f, 0.0945f);
            k.Extrude(Met, Fillet(3, P(-0.014f, 0.066f, 0.002f), P(0.001f, 0.066f, 0.002f), P(-0.005f, 0.091f, 0.004f), P(-0.014f, 0.091f, 0.002f)),
                0.0110f, 0.0170f, 0.0014f, Worn);
            k.At(new Vector3(0.0125f, 0.080f, -0.024f), Quaternion.Euler(0f, 14f, 0f), () =>
            {
                k.Cylinder(Met, Vector3.zero, default, 0.0062f, -0.030f, 0.006f, 0.0012f, 18);
                k.Lathe(Steel, Vector3.zero, default, new[] { V(-0.0375f, 0f), V(-0.0375f, 0.0042f), V(-0.0365f, 0.0052f), V(-0.0305f, 0.0052f), V(-0.0300f, 0f) }, 20, 35f);
            });
            // Renflement du boîtier sous le rail, joint avec la carcasse inférieure.
            for (int sx = -1; sx <= 1; sx += 2)
            {
                k.Box(Met, new Vector3(sx * 0.0118f, 0.0905f, 0.094f), new Vector3(0.0016f, 0.0045f, 0.064f), 0.0007f, default, Worn);
                k.Box(Rub, new Vector3(sx * 0.01155f, 0.0613f, 0.023f), new Vector3(0.0004f, 0.0006f, 0.196f), 0f);
            }

            // Levier d'armement en T (mobile), ailettes striées, loquet à gauche.
            handle.Box(Met, new Vector3(0f, 0.0915f, -0.0865f), new Vector3(0.040f, 0.0062f, 0.0095f), 0.0016f, default, Worn);
            handle.Box(Met, new Vector3(0f, 0.0905f, -0.043f), new Vector3(0.008f, 0.005f, 0.080f), 0.0010f, default, Worn);
            handle.Box(Steel, new Vector3(-0.0185f, 0.0915f, -0.0840f), new Vector3(0.009f, 0.0072f, 0.0125f), 0.0012f, Quaternion.Euler(0f, -8f, 0f));
            for (int i = 0; i < 4; i++)
                handle.Box(Rub, new Vector3(0.0130f + i * 0.0018f, 0.0915f, -0.0914f), new Vector3(0.0007f, 0.0048f, 0.0006f), 0f);

            // Carcasse inférieure : plate vers la poignée, puits de chargeur plus large et évasé.
            k.Extrude(Met, Fillet(3, P(rear, 0.0615f), P(rear, 0.050f, 0.005f), P(-0.050f, 0.036f, 0.008f), P(-0.020f, 0.034f, 0.004f), P(0.054f, 0.034f),
                P(0.112f, 0.034f), P(0.121f, 0.046f, 0.004f), P(front, 0.0515f, 0.003f), P(front, 0.0615f)), -0.0110f, 0.0110f, 0.0018f, Worn);
            k.Extrude(Met, Fillet(3, P(0.0495f, 0.052f, 0.004f), P(0.0495f, 0.009f, 0.002f), P(0.1175f, 0.004f, 0.002f), P(0.1205f, 0.030f, 0.010f), P(0.1165f, 0.052f, 0.004f)),
                -0.0132f, 0.0132f, 0.0016f, Worn);
            k.Extrude(Met, Fillet(3, P(0.0480f, 0.0125f, 0.002f), P(0.0480f, 0.0060f, 0.002f), P(0.1190f, 0.0010f, 0.002f), P(0.1195f, 0.0080f, 0.002f)),
                -0.0146f, 0.0146f, 0.0016f, Worn);
            for (int sx = -1; sx <= 1; sx += 2) // panneau en creux du puits, stries de l'avant
                k.Box(Rub, new Vector3(sx * 0.01325f, 0.030f, 0.0835f), new Vector3(0.0003f, 0.0008f, 0.052f), 0f);
            for (int i = 0; i < 5; i++)
                k.Box(Met, new Vector3(0f, 0.016f + i * 0.0045f, 0.1197f), new Vector3(0.018f, 0.0018f, 0.0022f), 0.0005f, default, Worn);
            // Axes de démontage, axes de détente et de chien.
            foreach (var (z, y, a) in new[] { (-0.066f, 0.0540f, 0.0034f), (0.1165f, 0.0565f, 0.0034f), (-0.004f, 0.0455f, 0.0020f), (0.0180f, 0.0425f, 0.0020f) })
                k.Cylinder(Steel, new Vector3(-0.0117f, y, z), AlongX, a, 0f, 0.0234f, 0.0005f, 12);
            // Sélecteur des deux côtés, son moyeu et ses repères.
            for (int sx = -1; sx <= 1; sx += 2)
            {
                k.Cylinder(Steel, new Vector3(sx * 0.0120f - 0.0011f, 0.0490f, -0.030f), AlongX, 0.0058f, 0f, 0.0022f, 0.0005f, 14);
                k.Box(Steel, new Vector3(sx * 0.0137f, 0.0505f, -0.0225f), new Vector3(0.0022f, 0.0046f, 0.0170f), 0.0009f, Quaternion.Euler(-12f, 0f, 0f), Worn);
                for (int i = 0; i < 3; i++)
                    k.Box(Rub, new Vector3(sx * 0.01115f, 0.0490f + Mathf.Sin(i * 1.2f) * 0.0095f, -0.030f + Mathf.Cos(i * 1.2f) * 0.0125f), new Vector3(0.0004f, 0.0011f, 0.0026f), 0f);
            }
            // Arrêtoir de culasse (gauche), bouton de chargeur et sa barrière (droite).
            k.Box(Steel, new Vector3(-0.0127f, 0.0560f, 0.0450f), new Vector3(0.0030f, 0.0105f, 0.0105f), 0.0010f, default, Worn);
            k.Box(Steel, new Vector3(-0.0124f, 0.0450f, 0.0440f), new Vector3(0.0024f, 0.0130f, 0.0050f), 0.0008f);
            k.Cylinder(Steel, new Vector3(0.0105f, 0.0440f, 0.0425f), AlongX, 0.0046f, 0f, 0.0040f, 0.0007f, 14);
            k.Box(Met, new Vector3(0.0118f, 0.0440f, 0.0350f), new Vector3(0.0032f, 0.0150f, 0.0022f), 0.0008f, default, Worn);
            k.Box(Met, new Vector3(0.0118f, 0.0372f, 0.0410f), new Vector3(0.0032f, 0.0020f, 0.0130f), 0.0008f, default, Worn);

            Grip(k, 0.0145f);
            k.Extrude(Met, Band(new[] { V(0.017f, 0.030f), V(0.020f, 0.012f), V(0.026f, 0.0065f), V(0.044f, 0.0060f), V(0.0500f, 0.0110f), V(0.0515f, 0.024f) }, 0.0036f),
                -0.0058f, 0.0058f, 0.0012f, Worn);
            Trigger(k, RifleTrigger);

            // Garde-main flottant, rail continu dessus, collier de serrage et ses vis.
            SlottedGuard(k, 0.0685f, front + 0.0015f, guardEnd);
            Rail(k, Met, Worn, d.RailY, front + 0.003f, guardEnd - 0.002f, 0.0945f);
            for (int i = 0; i < 2; i++)
                k.Cylinder(Steel, new Vector3(-0.0190f, 0.0440f, front + 0.010f + i * 0.014f), AlongX, 0.0026f, 0f, 0.0380f, 0.0005f, 12);

            // Canon : épais sous le garde-main, tube de gaz, gorge, bouche filetée, cache-flamme à fentes.
            float mz = d.MuzzleZ, gas = guardEnd - 0.075f; // emprunt de gaz, sous le garde-main
            int round = guardEnd > 0.5f ? 20 : 24; // canon long : quelques facettes de moins, pour rester sous 15 000 triangles
            k.Lathe(Steel, new Vector3(0f, by, 0f), default, new[] { V(front - 0.002f, 0f), V(front - 0.002f, 0.0125f), V(0.160f, 0.0125f), V(0.164f, 0.0092f), V(gas, 0.0092f),
                V(gas, 0.0135f), V(gas + 0.022f, 0.0135f), V(gas + 0.022f, 0.0088f), V(guardEnd + 0.027f, 0.0088f), V(guardEnd + 0.030f, 0.0076f), V(mz - 0.071f, 0.0076f), V(mz - 0.068f, 0.0092f), V(mz - 0.041f, 0.0092f), V(mz - 0.039f, 0.0070f), V(mz - 0.034f, 0.0070f), V(mz - 0.034f, 0f) }, round);
            k.Cylinder(Steel, new Vector3(0f, by + 0.0150f, 0f), default, 0.0024f, front, gas + 0.010f, 0.0004f, 8);
            k.Lathe(Steel, new Vector3(0f, by, 0f), default, new[] { V(mz - 0.0400f, 0f), V(mz - 0.0400f, 0.0092f), V(mz - 0.0385f, 0.0108f), V(mz - 0.0020f, 0.0108f), V(mz, 0.0096f), V(mz, 0.0058f), V(mz - 0.026f, 0.0058f), V(mz - 0.026f, 0f) }, 28, 40f);
            for (int i = 0; i < 6; i++) // fentes du cache-flamme : rien dessous, pour ne pas soulever la poussière
            {
                if (i == 3) continue;
                var turn = Quaternion.Euler(0f, 0f, i * 60f);
                k.Box(Rub, new Vector3(0f, by, mz - 0.0150f) + turn * new Vector3(0f, 0.0107f, 0f), new Vector3(0.0034f, 0.0006f, 0.0185f), 0f, turn);
            }

            Stock(k, by - 0.001f, rear);

            // Mire rabattable : œilleton à l'arrière du rail, guidon au bout du garde-main.
            RearAperture(ir, d.RailZ0 - 0.002f, d.RailY);
            FrontPost(ir, guardEnd - 0.016f, d.RailY - 0.002f, d.RailY + 0.010f);
        }

        /// <summary>Crosse réglable, sortie : tube à crans, écrou, corps évidé en triangle, plaque de couche en caoutchouc.</summary>
        static void Stock(MeshKit k, float y, float rear)
        {
            k.Box(Met, new Vector3(0f, y - 0.006f, rear - 0.0015f), new Vector3(0.0290f, 0.0440f, 0.0035f), 0.0012f, default, Worn);
            k.Lathe(Met, new Vector3(0f, y, 0f), default, new[] { V(rear - 0.0110f, 0f), V(rear - 0.0110f, 0.0165f), V(rear - 0.0100f, 0.0174f), V(rear - 0.0035f, 0.0174f), V(rear - 0.0030f, 0f) }, 32, 30f, 8, 0.12f);
            k.Cylinder(Met, new Vector3(0f, y, 0f), default, 0.0146f, -0.268f, rear - 0.002f, 0.0015f, 24);
            k.Box(Met, new Vector3(0f, y - 0.0150f, -0.170f), new Vector3(0.0100f, 0.0060f, 0.150f), 0.0012f, default, Worn);
            for (int i = 0; i < 3; i++) k.Cylinder(Rub, new Vector3(0f, y - 0.0182f, -0.100f - i * 0.018f), Quaternion.Euler(90f, 0f, 0f), 0.0030f, -0.0004f, 0.0004f, 0f, 10);

            // Manchon qui coulisse sur le tube, joues rainurées.
            k.Extrude(Poly, Fillet(5, P(-0.166f, y - 0.019f, 0.005f), P(-0.160f, y + 0.012f, 0.006f), P(-0.170f, y + 0.0195f, 0.006f), P(-0.300f, y + 0.0215f, 0.004f), P(-0.300f, y - 0.022f, 0.004f)),
                -0.0190f, 0.0190f, 0.0085f, -1, 50f);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int i = 0; i < 2; i++)
                    k.Box(Rub, new Vector3(sx * 0.01902f, y + 0.006f - i * 0.011f, -0.232f), new Vector3(0.0004f, 0.0022f, 0.090f), 0f);
            // Jambe oblique et montant : le triangle entre les deux est vide.
            k.Extrude(Poly, Band(new[] { V(-0.178f, y - 0.020f), V(-0.205f, y - 0.034f), V(-0.285f, y - 0.091f) }, 0.0125f), -0.0120f, 0.0120f, 0.0035f, -1, 45f);
            k.Extrude(Poly, Fillet(4, P(-0.281f, y - 0.018f), P(-0.300f, y - 0.018f), P(-0.300f, y - 0.103f, 0.003f), P(-0.286f, y - 0.101f, 0.006f), P(-0.279f, y - 0.082f, 0.008f)), -0.0165f, 0.0165f, 0.0035f, -1, 45f);
            // Levier de réglage, passant de sangle.
            k.Extrude(Poly, Fillet(3, P(-0.186f, y - 0.021f, 0.002f), P(-0.226f, y - 0.021f, 0.002f), P(-0.224f, y - 0.029f, 0.003f), P(-0.192f, y - 0.031f, 0.004f)), -0.0062f, 0.0062f, 0.0012f);
            for (int sx = -1; sx <= 1; sx += 2)
                k.Tube(Steel, new Vector3(sx * 0.0178f - 0.0010f, y - 0.0105f, -0.283f), AlongX, 0.0062f, 0.0040f, 0f, 0.0020f, 0.0004f, 14);
            // Plaque de couche bombée et striée.
            k.Extrude(Rub, Fillet(5, P(-0.299f, y + 0.0225f, 0.002f), P(-0.309f, y + 0.0215f, 0.006f), P(-0.3135f, y - 0.040f, 0.06f), P(-0.310f, y - 0.104f, 0.006f), P(-0.299f, y - 0.105f, 0.002f)),
                -0.0195f, 0.0195f, 0.0040f, -1, 50f);
        }

        /// <summary>
        /// Garde-main octogonal d'une pièce, percé de fentes allongées de 32 mm sur les flancs (on voit le canon à travers), fentes sombres
        /// sur les pans du bas. Axe (0, cy), de z0 à z1.
        /// </summary>
        static void SlottedGuard(MeshKit k, float cy, float z0, float z1, int sub = Met, int edge = Worn)
        {
            const float hw = 0.0210f, hh = 0.0280f, cut = 0.0115f, t = 0.0032f, slotH = 0.0085f, slot = 0.032f, pitch = 0.0405f;
            float len = z1 - z0, mid = (z0 + z1) / 2f, sideH = 2f * (hh - cut), diag = Mathf.Sqrt(2f) * cut + t * 0.8f;
            int n = Mathf.FloorToInt((len - 0.024f) / pitch);
            float first = z1 - 0.012f - (n - 0.5f) * pitch;
            for (int sy = -1; sy <= 1; sy += 2)
                k.Box(sub, new Vector3(0f, cy + sy * (hh - t / 2f), mid), new Vector3(2f * (hw - cut) + t * 0.8f, t, len), 0.0009f, default, edge);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    var nrm = new Vector2(sx, sy).normalized;
                    var face = new Vector2(sx * (hw - cut / 2f), sy * (hh - cut / 2f));
                    var c = face - nrm * (t / 2f);
                    var turn = Quaternion.Euler(0f, 0f, -45f * sx * sy);
                    k.Box(sub, new Vector3(c.x, cy + c.y, mid), new Vector3(diag, t, len), 0.0009f, turn, edge);
                    if (sy > 0) continue;
                    for (int i = 0; i < n; i++)
                        k.Box(Rub, new Vector3(face.x, cy + face.y, first + i * pitch), new Vector3(0.0070f, 0.0004f, slot), 0f, turn);
                }
                // Flanc : deux longerons, puis un pont entre chaque fente.
                float x = sx * (hw - t / 2f), bar = (sideH - slotH) / 2f;
                for (int sy = -1; sy <= 1; sy += 2)
                    k.Box(sub, new Vector3(x, cy + sy * (slotH + bar) / 2f, mid), new Vector3(t, bar, len), 0.0009f, default, edge);
                float from = z0;
                for (int i = 0; i <= n; i++)
                {
                    float to = i < n ? first + i * pitch - slot / 2f : z1;
                    k.Box(sub, new Vector3(x, cy, (from + to) / 2f), new Vector3(t, slotH, to - from), 0f);
                    if (i < n) from = first + i * pitch + slot / 2f;
                }
            }
        }
    }
}
