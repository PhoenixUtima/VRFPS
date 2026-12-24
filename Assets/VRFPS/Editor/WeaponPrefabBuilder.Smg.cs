using System.Collections.Generic;
using UnityEngine;
using static VRFPS.EditorTools.Profile;

namespace VRFPS.EditorTools
{
    public static partial class WeaponPrefabBuilder
    {
        // ---------- Pistolet-mitrailleur ----------

        /// <summary>
        /// Mitraillette compacte de 9 mm : boîtier de tôle carré, chargeur dans la poignée, bouton d'armement à gauche, garde-main court en
        /// polymère, crosse à deux tiges dépliée. Dessin à nous. Carcasse supérieure, culasse et fenêtre du fusil d'assaut.
        /// </summary>
        static void Smg(MeshKit k, MeshKit ir, MeshKit knob, Dims d)
        {
            float by = d.BoreY;
            RifleUpper(k);
            Rail(k, Met, Worn, d.RailY, d.RailZ0 - 0.012f, d.RailZ1 + 0.012f, 0.0945f);
            // Nervures embouties des flancs, bouchon arrière.
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(Met, new Vector3(sx * 0.0119f, 0.0655f, 0.105f), new Vector3(0.0022f, 0.0045f, 0.070f), 0.0009f, default, Worn);
            k.Box(Met, new Vector3(0f, 0.0765f, -0.104f), new Vector3(0.027f, 0.039f, 0.012f), 0.002f, default, Worn);
            // Carcasse inférieure, axes, sélecteur à gauche.
            k.Extrude(Met, Fillet(3, P(-0.100f, 0.0615f), P(-0.100f, 0.044f, 0.008f), P(-0.040f, 0.034f, 0.004f), P(0.056f, 0.034f, 0.002f),
                P(0.128f, 0.044f, 0.008f), P(0.146f, 0.052f, 0.004f), P(0.146f, 0.0615f)), -0.0125f, 0.0125f, 0.0018f, Worn);
            foreach (float z in new[] { -0.080f, 0.070f })
                k.Cylinder(Steel, new Vector3(-0.0133f, 0.052f, z), AlongX, 0.0026f, 0f, 0.0266f, 0.0004f, 12);
            k.Cylinder(Met, new Vector3(-0.0143f, 0.050f, -0.030f), AlongX, 0.0055f, 0f, 0.0018f, 0.0004f, 16);
            k.Box(Met, new Vector3(-0.0147f, 0.050f, -0.024f), new Vector3(0.0015f, 0.0035f, 0.014f), 0.0005f, Quaternion.Euler(20f, 0f, 0f), Worn);

            Grip(k, 0.0145f);
            // Entrée du chargeur sous la poignée : collerette évasée.
            var rake = Quaternion.Euler(18f, 0f, 0f);
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(Met, new Vector3(sx * 0.0142f, -0.0745f, -0.0325f), new Vector3(0.0028f, 0.010f, 0.036f), 0.001f, rake, Worn);
            k.Extrude(Met, Band(new[] { V(0.018f, 0.024f), V(0.021f, 0.010f), V(0.046f, 0.008f), V(0.051f, 0.013f), V(0.052f, 0.034f) }, 0.004f),
                -0.0055f, 0.0055f, 0.0012f, Worn);
            Trigger(k, RifleTrigger);

            // Bouton d'armement (mobile) et sa rainure sombre dans le flanc gauche.
            k.Box(Rub, new Vector3(-0.0116f, 0.084f, 0.072f), new Vector3(0.0005f, 0.0055f, 0.084f), 0f);
            knob.Box(Steel, new Vector3(-0.0128f, 0.084f, 0.105f), new Vector3(0.003f, 0.009f, 0.018f), 0.0008f);
            knob.Cylinder(Steel, new Vector3(-0.0360f, 0.084f, 0.105f), AlongX, 0.0040f, 0f, 0.0235f, 0.0006f, 18);
            knob.Cylinder(Rub, new Vector3(-0.0375f, 0.084f, 0.105f), AlongX, 0.0068f, 0f, 0.0165f, 0.0016f, 24);

            // Garde-main court en polymère, stries, canon, écrou de canon.
            k.Extrude(Poly, Fillet(4, P(0.146f, 0.046f, 0.004f), P(0.236f, 0.043f, 0.004f), P(0.247f, 0.052f, 0.006f), P(0.247f, 0.092f, 0.004f), P(0.146f, 0.094f, 0.003f)),
                -0.0185f, 0.0185f, 0.0045f, -1, 45f);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int i = 0; i < 6; i++)
                    k.Box(Rub, new Vector3(sx * 0.0186f, 0.068f, 0.163f + i * 0.013f), new Vector3(0.0009f, 0.030f, 0.0045f), 0.0003f);
            k.Lathe(Steel, new Vector3(0f, by, 0f), default, new[]
            {
                V(0.240f, 0f), V(0.240f, 0.0135f), V(0.258f, 0.0135f), V(0.261f, 0.0095f), V(0.297f, 0.0095f), V(0.300f, 0.0080f), V(0.300f, 0.0046f), V(0.282f, 0.0046f), V(0.282f, 0f),
            }, 40, 35f);

            // Crosse dépliée : deux tiges, charnière, plaque de couche.
            for (int sx = -1; sx <= 1; sx += 2)
                k.Cylinder(Steel, new Vector3(sx * 0.0105f, 0.066f, 0f), Quaternion.Euler(0f, 0f, 0f), 0.0036f, -0.262f, -0.098f, 0.0006f, 16);
            k.Box(Met, new Vector3(0f, 0.066f, -0.112f), new Vector3(0.029f, 0.012f, 0.012f), 0.002f, default, Worn);
            k.Box(Met, new Vector3(0f, 0.066f, -0.200f), new Vector3(0.026f, 0.006f, 0.010f), 0.0015f, default, Worn);
            k.Extrude(Met, Fillet(3, P(-0.264f, 0.092f, 0.003f), P(-0.257f, 0.092f, 0.003f), P(-0.255f, -0.004f, 0.003f), P(-0.262f, -0.006f, 0.003f)), -0.0145f, 0.0145f, 0.0015f, Worn);
            k.Extrude(Rub, Fillet(3, P(-0.272f, 0.094f, 0.004f), P(-0.262f, 0.094f, 0.002f), P(-0.260f, -0.008f, 0.002f), P(-0.270f, -0.008f, 0.004f)), -0.0155f, 0.0155f, 0.0025f);

            RearAperture(ir, d.RailZ0 - 0.002f, d.RailY);
            FrontPost(ir, 0.236f, 0.090f, d.RailY + 0.010f);
        }
    }
}
