namespace VRFPS.Core
{
    /// <summary>Numéro de la caméra qui filme le joueur : 07 au départ, un autre à chaque mort, jamais deux fois de suite le même.</summary>
    public static class CameraTag
    {
        public const int First = 7, Most = 24;
        public static int Now { get; private set; } = First;
        public static string Text => $"CAM {Now:00}";

        public static void Reset() => Now = First;

        /// <param name="dice">0 à 1.</param>
        public static void Next(float dice)
        {
            int n = 1 + System.Math.Min(Most - 2, (int)(dice * (Most - 1)));
            Now = n >= Now ? n + 1 : n;
        }
    }
}
