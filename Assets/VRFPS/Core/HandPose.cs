using System;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Flexion d'une main, de 0 (tendu) à 1 (fermé). Grip = majeur, annulaire et auriculaire.</summary>
    public struct HandFlex : IEquatable<HandFlex>
    {
        /// <summary>Touch : index posé sur la gâchette de la manette (0..1, capteur de contact ou appui).</summary>
        public float Thumb, Index, Grip, Touch;

        public HandFlex(float thumb, float index, float grip) : this(thumb, index, grip, index > 0f ? 1f : 0f) { }
        public HandFlex(float thumb, float index, float grip, float touch) { Thumb = thumb; Index = index; Grip = grip; Touch = touch; }

        public static HandFlex Open => new HandFlex(0f, 0f, 0f);

        public static HandFlex Smooth(HandFlex current, HandFlex target, float dt, float tau) => new HandFlex(
            HandPoseInput.Smooth(current.Thumb, target.Thumb, dt, tau),
            HandPoseInput.Smooth(current.Index, target.Index, dt, tau),
            HandPoseInput.Smooth(current.Grip, target.Grip, dt, tau),
            HandPoseInput.Smooth(current.Touch, target.Touch, dt, tau));

        public bool Equals(HandFlex o) => Thumb.Equals(o.Thumb) && Index.Equals(o.Index) && Grip.Equals(o.Grip) && Touch.Equals(o.Touch);
        public override bool Equals(object obj) => obj is HandFlex o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(Thumb, Index, Grip, Touch);
        public override string ToString() => $"(pouce {Thumb:0.00}, index {Index:0.00}, prise {Grip:0.00}, contact {Touch:0.00})";
    }

    /// <summary>Libre = suit les gâchettes ; Crosse = enroulée sur la poignée ; Support = enroulée sur le garde-main.</summary>
    public enum HandPoseMode : byte { Free, Crosse, Support }

    /// <summary>
    /// Ordre des angles d'une main (degrés, positif = fléchi vers la paume).
    /// Pouce : écartement, puis base (CMC), MCP, IP. Doigts (0 = index … 3 = auriculaire) : MCP, PIP, DIP.
    /// </summary>
    public static class HandJoint
    {
        public const int ThumbSpread = 0, ThumbCmc = 1, ThumbMcp = 2, ThumbIp = 3;
        public const int FingerCount = 4;
        /// <summary>Écart de l'index vers le pouce (degrés) : index posé à plat le long de la carcasse.</summary>
        public const int IndexSpread = 4 + FingerCount * 3;
        public const int Count = IndexSpread + 1;
        public static int Finger(int finger, int joint) => 4 + finger * 3 + joint;
    }

    /// <summary>Des manettes à la flexion : correspondance, lissage, quantification réseau, transition collée/libre.</summary>
    public static class HandPoseInput
    {
        /// <summary>Constante de temps du lissage des doigts (s).</summary>
        public const float SmoothTime = 0.05f;
        /// <summary>Zone morte de la gâchette : bruit d'une gâchette au repos, pas un appui.</summary>
        public const float TriggerDeadzone = 0.02f;
        /// <summary>Durée de la transition entre la main libre et la main collée à l'arme (s).</summary>
        public const float AttachSeconds = 0.08f;
        /// <summary>Capteur de contact présent mais pouce levé : il suit un peu la gâchette latérale.</summary>
        public const float ThumbLiftedFollow = 0.35f;

        /// <summary>
        /// Gâchette latérale → majeur, annulaire, auriculaire ; gâchette → index.
        /// Pouce baissé s'il touche le joystick ou un bouton ; sans capteur de contact, il suit la gâchette latérale.
        /// </summary>
        public static HandFlex FromController(float grip, float trigger, bool thumbTouched, bool hasThumbTouch, bool triggerTouched = false)
        {
            grip = Mathf.Clamp01(grip);
            trigger = Mathf.Clamp01(trigger);
            float thumb = !hasThumbTouch ? grip : thumbTouched ? 1f : grip * ThumbLiftedFollow;
            return new HandFlex(thumb, trigger, grip, triggerTouched || trigger > TriggerDeadzone ? 1f : 0f);
        }

        /// <summary>Lissage exponentiel, indépendant de la cadence d'images.</summary>
        public static float Smooth(float current, float target, float dt, float tau)
        {
            if (tau <= 0f) return target;
            if (dt <= 0f) return current;
            return current + (target - current) * (1f - Mathf.Exp(-dt / tau));
        }

        public static byte Quantize(float v) => (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);
        public static float Dequantize(byte b) => b / 255f;

        /// <summary>
        /// Envoi réseau utile : écart d'au moins 2 crans (ignore le bruit des gâchettes), ou arrivée exacte
        /// à une butée (main ouverte ou fermée) pour que la valeur finale soit toujours transmise.
        /// </summary>
        public static bool ShouldSend(byte last, byte now) =>
            last != now && (Mathf.Abs(last - now) >= 2 || now == 0 || now == 255);

        /// <summary>Avance le poids de la main collée (0 = libre, 1 = collée) vers sa cible, en AttachSeconds.</summary>
        public static float StepAttach(float weight, bool attached, float dt) =>
            Mathf.MoveTowards(weight, attached ? 1f : 0f, dt / AttachSeconds);

        /// <summary>Adoucissement (départ et arrivée sans à-coup).</summary>
        public static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
