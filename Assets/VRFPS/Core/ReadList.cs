using System.Collections;
using System.Collections.Generic;

namespace VRFPS.Core
{
    /// <summary>
    /// Liste donnée en lecture seule. Contrairement à <see cref="IReadOnlyList{T}"/>, la parcourir avec foreach n'alloue
    /// rien : à utiliser pour tout ce qui est relu à chaque image.
    /// </summary>
    public readonly struct ReadList<T> : IReadOnlyList<T>
    {
        static readonly List<T> Empty = new List<T>();
        readonly List<T> _list;

        ReadList(List<T> list) => _list = list;
        public static implicit operator ReadList<T>(List<T> list) => new ReadList<T>(list);

        List<T> List => _list ?? Empty;
        public int Count => List.Count;
        public T this[int index] => List[index];
        public List<T>.Enumerator GetEnumerator() => List.GetEnumerator();
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => List.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => List.GetEnumerator();
    }

    /// <summary>Petits textes affichés à chaque image (compteurs), gardés au lieu d'être refabriqués.</summary>
    public static class CountText
    {
        static readonly string[] s_plain = new string[100], s_times = new string[100];

        public static string Plain(int n) => n < 0 || n >= s_plain.Length ? n.ToString() : s_plain[n] ??= n.ToString();

        /// <summary>« ×n ».</summary>
        public static string Times(int n) => n < 0 || n >= s_times.Length ? $"×{n}" : s_times[n] ??= $"×{n}";
    }

    /// <summary>Les deux mains, gauche puis droite.</summary>
    public static class BothHands
    {
        public static readonly HandSide[] Sides = { HandSide.Left, HandSide.Right };
    }
}
