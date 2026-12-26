using UnityEngine;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Shop
{
    /// <summary>Points de ce joueur, comptés chez lui à la fin de chaque manche, ou quand il part en cours de route.</summary>
    public sealed class MatchEarnings : MonoBehaviour
    {
        /// <summary>Gagnés à la dernière manche ; montrés avec le résultat.</summary>
        public static int Last { get; private set; }

        bool _playing;
        float _since;
        int _kills, _waves;
        MatchMode _mode;

        public static void Attach(PlayerAvatar avatar) => avatar.gameObject.AddComponent<MatchEarnings>();

        void Update()
        {
            var d = MatchDirector.Current;
            if (!d || !d.IsSpawned) return;
            var s = d.State;
            byte side = 0;
            bool known = false;
            for (int i = 0; i < d.Fighters.Count; i++)
            {
                if (d.Fighters[i].Id != PlayerAvatar.Local.NetworkObjectId) continue;
                known = true;
                side = d.Fighters[i].Side;
                if (_playing) _kills = Mathf.Max(_kills, d.Fighters[i].Kills);
            }
            bool play = s.Mode != MatchMode.Free && s.Phase == GamePhase.Play;
            if (play && !_playing && known)
            {
                _playing = true;
                _since = Time.time;
                _kills = _waves = 0;
                _mode = s.Mode;
                Last = 0;
            }
            if (!_playing) return;
            if (play) { if (s.Mode == MatchMode.Survival) _waves = Mathf.Max(0, s.Wave - 1); return; }
            bool won = known && s.Phase == GamePhase.Over && s.Winner == side;
            if (won && _mode == MatchMode.Survival) _waves++;
            Settle(won);
        }

        void Settle(bool won)
        {
            _playing = false;
            int points = ShopRules.Earned(_kills, _waves, won, Time.time - _since);
            Last = points;
            if (points > 0 && Desktop.DesktopMode.Launch.MeasureSeconds <= 0) ProgressFile.Do(p => { p.Earn(points); return true; });
        }

        void OnDestroy()
        {
            if (_playing) Settle(false);
        }
    }
}
