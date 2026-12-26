using System;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Pose crosse calée sur une arme (calculée à la génération du prefab : doigts fermés jusqu'au contact de la
    /// poignée). Décalage de la main dans son repère (main droite ; x opposé pour la gauche), angles des doigts.
    /// </summary>
    [Serializable]
    public class CrosseFit
    {
        public Vector3 Offset;
        /// <summary>Majeur, annulaire, auriculaire × (MCP, PIP, DIP).</summary>
        public float[] Wrap = new float[9];
        /// <summary>Écartement, base, MCP, IP.</summary>
        public float[] Thumb = new float[4];
        /// <summary>Index en sécurité, à plat sur le flanc de la carcasse, et son écart vers le pouce.</summary>
        public float[] IndexSafe = new float[3];
        public float IndexSafeSpread;
        /// <summary>Index posé sur la queue de détente (et son écart, pour passer dans le pontet), puis détente pressée.</summary>
        public float[] IndexRest = new float[3];
        public float IndexRestSpread;
        public float[] IndexPulled = new float[3];
        /// <summary>Pouce posé sur le sélecteur de tir, un cran après l'autre (quatre angles chacun) ; vide : il ne l'atteint pas.</summary>
        public float[] ThumbModes = new float[0];
        /// <summary>Glissement de la main le long de la poignée pour que le pouce y arrive, un par cran (repère de l'arme, main droite).</summary>
        public Vector3[] ThumbSlide = new Vector3[0];
        public const float MostSlide = 0.028f;

        public static Vector3 SlideFor(CrosseFit fit, HandSide side, float at)
        {
            int n = fit?.ThumbSlide == null ? 0 : fit.ThumbSlide.Length;
            if (n == 0) return Vector3.zero;
            at = Mathf.Clamp(at, 0f, n - 1);
            var v = Vector3.Lerp(fit.ThumbSlide[(int)at], fit.ThumbSlide[Mathf.Min((int)at + 1, n - 1)], at - (int)at);
            return side == HandSide.Right ? v : new Vector3(-v.x, v.y, v.z);
        }

        public bool IsValid => Wrap != null && Wrap.Length == 9 && Thumb != null && Thumb.Length == 4
            && IndexSafe != null && IndexSafe.Length == 3 && IndexRest != null && IndexRest.Length == 3
            && IndexPulled != null && IndexPulled.Length == 3;

        public static Vector3 OffsetFor(CrosseFit fit, HandSide side)
        {
            if (fit == null || !fit.IsValid) return Vector3.zero;
            return side == HandSide.Right ? fit.Offset : new Vector3(-fit.Offset.x, fit.Offset.y, fit.Offset.z);
        }
    }

    /// <summary>
    /// Angles des jointures pour chaque pose (voir <see cref="HandJoint"/>). Les fonctions écrivent dans un tableau
    /// fourni par l'appelant (aucune allocation par image).
    /// </summary>
    public static class HandPoses
    {
        /// <summary>Inclinaison de la poignée de l'arme (haut vers l'avant), en degrés : la main « crosse » la suit.</summary>
        public const float CrosseTiltDeg = 18f;
        /// <summary>Rayon du trou du poing fermé (m) : sert à poser la main sur un garde-main plus épais.</summary>
        public const float FistRadius = 0.018f;

        // Doigts (index, majeur, annulaire, auriculaire) × (MCP, PIP, DIP).
        // Repos : légère flexion en cascade, l'auriculaire plus fléchi que l'index (main naturelle).
        static readonly float[] FingerRest = { 6f, 9f, 5f, 9f, 13f, 7f, 12f, 17f, 9f, 15f, 21f, 11f };
        // Poing fermé autour de la manette (gâchette latérale à fond).
        static readonly float[] FingerFist = { 62f, 88f, 52f, 74f, 94f, 55f, 78f, 95f, 55f, 82f, 95f, 55f };

        // Pouce libre : levé (0) → baissé sur le joystick/les boutons (1). Écartement, CMC, MCP, IP.
        static readonly float[] ThumbUp = { 18f, 0f, 4f, 6f };
        static readonly float[] ThumbDown = { 12f, 28f, 26f, 22f };

        // Crosse : majeur, annulaire, auriculaire enroulés ; index sur la queue de détente (libre → pressé),
        // ou tendu le long du pontet, en sécurité, tant que la gâchette de la manette n'est pas touchée.
        static readonly float[] CrosseWrap = { 80f, 96f, 50f, 84f, 96f, 50f, 88f, 96f, 52f };
        static readonly float[] CrosseIndexSafe = { 6f, 4f, 2f };
        const float CrosseIndexSafeSpread = 20f;
        static readonly float[] CrosseIndexRest = { 40f, 45f, 22f };
        static readonly float[] CrosseIndexPulled = { 50f, 72f, 42f };
        static readonly float[] CrosseThumb = { 38f, 14f, -18f, 4f };

        // Support : enroulée sur le garde-main (plus épais que la poignée), pouce allongé le long du canon.
        static readonly float[] SupportWrap = { 58f, 72f, 40f, 62f, 74f, 40f, 66f, 76f, 42f };
        static readonly float[] SupportIndexRest = { 50f, 62f, 36f };
        static readonly float[] SupportIndexPulled = { 58f, 76f, 46f };
        static readonly float[] SupportThumb = { 14f, -10f, 4f, 6f };

        public static void Solve(HandPoseMode mode, HandFlex flex, float[] angles, CrosseFit fit = null)
        {
            switch (mode)
            {
                case HandPoseMode.Crosse: Crosse(flex.Index, flex.Touch, angles, fit); break;
                case HandPoseMode.Support: Support(flex.Index, angles); break;
                default: Free(flex, angles); break;
            }
        }

        /// <summary>Main libre : suit la gâchette latérale (3 derniers doigts), la gâchette (index) et le pouce.</summary>
        public static void Free(HandFlex flex, float[] angles)
        {
            float g = Mathf.Clamp01(flex.Grip), t = Mathf.Clamp01(flex.Index), th = Mathf.Clamp01(flex.Thumb);
            for (int finger = 0; finger < HandJoint.FingerCount; finger++)
            {
                float f = finger == 0 ? t : g;
                for (int j = 0; j < 3; j++)
                {
                    int k = finger * 3 + j;
                    // La MCP part un peu avant les phalanges : enroulement plus naturel.
                    float e = j == 0 ? Mathf.Sqrt(f) * 0.35f + f * 0.65f : f;
                    angles[HandJoint.Finger(finger, j)] = Mathf.Lerp(FingerRest[k], FingerFist[k], e);
                }
            }
            for (int j = 0; j < 4; j++) angles[j] = Mathf.Lerp(ThumbUp[j], ThumbDown[j], th);
            angles[HandJoint.IndexSpread] = 0f;
        }

        /// <summary>
        /// Pose crosse : doigts enroulés sur la poignée. Index tendu le long du pontet (sécurité) tant que la gâchette
        /// de la manette n'est pas touchée ; sinon sur la détente, qui se plie avec la gâchette. Appuyer vaut contact.
        /// </summary>
        public static void Crosse(float trigger, float touch, float[] angles, CrosseFit fit = null)
        {
            bool own = fit != null && fit.IsValid;
            var safe = own ? fit.IndexSafe : CrosseIndexSafe;
            var onRest = own ? fit.IndexRest : CrosseIndexRest;
            var pulled = own ? fit.IndexPulled : CrosseIndexPulled;
            var wrap = own ? fit.Wrap : CrosseWrap;
            var thumb = own ? fit.Thumb : CrosseThumb;
            float safeSpread = own ? fit.IndexSafeSpread : CrosseIndexSafeSpread;
            float restSpread = own ? fit.IndexRestSpread : 0f;

            trigger = Mathf.Clamp01(trigger);
            // Le contact seul décide (FromController met déjà « appui ⇒ contact ») : la flexion lissée de l'index
            // ne revient jamais exactement à 0 et garderait le doigt sur la détente plusieurs secondes.
            float onTrigger = Mathf.Clamp01(touch);
            for (int j = 0; j < 3; j++)
            {
                float rest = Mathf.Lerp(safe[j], onRest[j], onTrigger);
                angles[HandJoint.Finger(0, j)] = Mathf.Lerp(rest, pulled[j], trigger);
            }
            angles[HandJoint.IndexSpread] = Mathf.Lerp(safeSpread, restSpread, onTrigger);
            for (int finger = 1; finger < HandJoint.FingerCount; finger++)
                for (int j = 0; j < 3; j++)
                    angles[HandJoint.Finger(finger, j)] = wrap[(finger - 1) * 3 + j];
            for (int j = 0; j < 4; j++) angles[j] = thumb[j];
        }

        /// <summary>Le pouce rejoint le sélecteur de tir (<paramref name="hold"/>, 0 à 1) et le suit d'un cran à l'autre.</summary>
        public static void ThumbOnSelector(float[] angles, CrosseFit fit, float at, float hold)
        {
            int n = fit?.ThumbModes == null ? 0 : fit.ThumbModes.Length / 4;
            if (n == 0) return;
            at = Mathf.Clamp(at, 0f, n - 1);
            int i = Mathf.Min((int)at, n - 1), next = Mathf.Min(i + 1, n - 1);
            for (int j = 0; j < 4; j++)
                angles[j] = Mathf.Lerp(angles[j], Mathf.Lerp(fit.ThumbModes[i * 4 + j], fit.ThumbModes[next * 4 + j], at - i), hold);
        }

        /// <summary>Pose de soutien : main enroulée sur le garde-main ; l'index se serre un peu avec la gâchette.</summary>
        public static void Support(float trigger, float[] angles)
        {
            trigger = Mathf.Clamp01(trigger);
            for (int j = 0; j < 3; j++)
                angles[HandJoint.Finger(0, j)] = Mathf.Lerp(SupportIndexRest[j], SupportIndexPulled[j], trigger);
            for (int finger = 1; finger < HandJoint.FingerCount; finger++)
                for (int j = 0; j < 3; j++)
                    angles[HandJoint.Finger(finger, j)] = SupportWrap[(finger - 1) * 3 + j];
            for (int j = 0; j < 4; j++) angles[j] = SupportThumb[j];
            angles[HandJoint.IndexSpread] = 0f;
        }

        public static void Blend(float[] from, float[] to, float t, float[] result)
        {
            for (int i = 0; i < result.Length; i++) result[i] = Mathf.LerpUnclamped(from[i], to[i], t);
        }
    }
}
