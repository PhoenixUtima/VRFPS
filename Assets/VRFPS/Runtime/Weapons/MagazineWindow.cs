using UnityEngine;

namespace VRFPS.Weapons
{
    /// <summary>Bande transparente sur les flancs d'un chargeur : montre le nombre juste de balles. Un seul maillage, le dessin est dans la matière.</summary>
    public sealed class MagazineWindow : MonoBehaviour
    {
        static readonly int Rounds = Shader.PropertyToID("_Rounds");
        static MaterialPropertyBlock s_block;
        int _shown = -1;

        public int Shown => _shown;

        public void Show(int rounds)
        {
            if (rounds == _shown) return;
            _shown = rounds;
            s_block ??= new MaterialPropertyBlock();
            s_block.Clear();
            s_block.SetFloat(Rounds, rounds);
            GetComponent<Renderer>().SetPropertyBlock(s_block);
        }
    }
}
