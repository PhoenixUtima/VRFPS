using UnityEngine;

namespace VRFPS.Audio
{
    /// <summary>Pas d'un autre joueur ou d'un bot, entendus d'où il marche. Les siens : <see cref="SfxPlayer"/>.</summary>
    public class FootstepSound : MonoBehaviour
    {
        readonly FootstepTracker _steps = new FootstepTracker();
        Transform _body;
        float _down;

        /// <param name="body">Ce qui avance : la tête d'un joueur, ou l'objet d'un bot.</param>
        /// <param name="down">Hauteur de <paramref name="body"/> au-dessus des pieds (m).</param>
        public static void Attach(GameObject owner, Transform body, float down = SfxPlayer.HeadToFloor)
        {
            var s = owner.AddComponent<FootstepSound>();
            s._body = body;
            s._down = down;
        }

        void Update()
        {
            if (_body && _steps.Feed(_body.position, Time.deltaTime)) SfxPlayer.Ensure()?.Footstep(_body.position + Vector3.down * _down);
        }
    }
}
