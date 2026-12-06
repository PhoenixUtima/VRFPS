using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace VRFPS.Range
{
    /// <summary>Score du stand, tenu par l'hôte, affiché chez tous.</summary>
    public class Scoreboard : NetworkBehaviour
    {
        public TMP_Text Label;
        public readonly NetworkVariable<int> Score = new NetworkVariable<int>();
        public readonly NetworkVariable<int> Hits = new NetworkVariable<int>();

        public static Scoreboard Instance { get; private set; }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            Score.OnValueChanged += Redraw;
            Hits.OnValueChanged += Redraw;
            Redraw(0, 0);
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
            Score.OnValueChanged -= Redraw;
            Hits.OnValueChanged -= Redraw;
        }

        void Redraw(int _, int __)
        {
            if (Label) Label.text = $"SCORE  {Score.Value}\n<size=60%>touches  {Hits.Value}</size>";
        }

        public void AddHit(int points)
        {
            if (!IsServer) return;
            Score.Value += points;
            Hits.Value += 1;
        }

        public void ResetScore()
        {
            if (!IsServer) return;
            Score.Value = 0;
            Hits.Value = 0;
        }
    }
}
