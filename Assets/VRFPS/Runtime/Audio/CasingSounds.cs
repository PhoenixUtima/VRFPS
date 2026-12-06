using UnityEngine;
using VRFPS.Fx;

namespace VRFPS.Audio
{
    /// <summary>Tintement des douilles physiques (événement levé par les particules) : remplace la simulation du lecteur.</summary>
    public static class CasingSounds
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            Sfx.AutoCasings = false;
            Casing.CasingBounced -= Sfx.PlayCasing;
            Casing.CasingBounced += Sfx.PlayCasing;
        }
    }
}
