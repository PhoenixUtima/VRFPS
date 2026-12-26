using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Mise en joue en deux temps, pour qui n'a pas de vraies mains (écran, bots) : la crosse vient dans le creux de l'épaule, puis la tête se
    /// penche et avance jusqu'à poser la joue dessus, l'œil derrière le viseur. L'arme reste droite. En relâchant, l'ordre inverse.
    /// </summary>
    public static class CheekWeld
    {
        /// <summary>L'arme est à l'épaule à cette part du geste ; la tête part à celle-là.</summary>
        const float GunDone = 0.7f, HeadStarts = 0.35f;
        /// <summary>Tête penchée sur la crosse (degrés) : ce que voit le joueur.</summary>
        public const float Roll = 5f;

        /// <summary>Arme, de la hanche (0) à l'épaule (1).</summary>
        public static float Gun(float aim) => Mathf.SmoothStep(0f, 1f, aim / GunDone);

        /// <summary>Tête, droite (0) à la joue posée (1).</summary>
        public static float Head(float aim) => Mathf.SmoothStep(0f, 1f, (aim - HeadStarts) / (1f - HeadStarts));

        /// <summary>
        /// Chemin de l'œil jusqu'au viseur (m, repère du corps) : vers l'épaule qui tire, plus bas, en avant. Pistolet, bras tendus : la tête
        /// baisse à peine.
        /// </summary>
        public static Vector3 Eye(bool longGun, bool rightHand, float lying = 0f)
        {
            var at = longGun ? new Vector3(rightHand ? 0.07f : -0.07f, -0.05f, 0.03f) : new Vector3(0f, -0.015f, 0.02f);
            at.y *= 1f - 0.6f * lying; // couché, le sol est tout près
            return at;
        }
    }
}
