using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Range;
using VRFPS.Weapons;

namespace VRFPS.UI
{
    /// <summary>
    /// Visière « Tony Stark » (propriétaire) : panneaux sur une sphère de 1,2 m qui suit la tête avec un lissage
    /// de 0,08 s, à ±25° de côté et −15° en hauteur, jamais dans les 15° centraux. S'efface quand le HUD du viseur apparaît.
    /// </summary>
    [DefaultExecutionOrder(310)]
    public class HelmetHud : NetworkBehaviour
    {
        public const float Radius = 0.7f;
        public const float Smoothing = 0.08f;
        public const float SideAzimuth = 20f;
        public const float Elevation = -12f;
        public const float LineHeight = 0.02f;

        public static readonly IReadOnlyList<(float az, float el)> Layout = new[]
        {
            (-SideAzimuth, Elevation),  // arme, munitions, mode
            (SideAzimuth, Elevation),   // optique, score, réseau
        };

        public static Vector3 Direction(float azimuthDeg, float elevationDeg) =>
            Quaternion.Euler(-elevationDeg, azimuthDeg, 0f) * Vector3.forward;

        PlayerLoadout _loadout;
        PlayerAvatar _avatar;
        ReticleHud _reticle;
        Transform _root;
        TextMeshPro _left, _right;
        float _nextPlayerCount;
        int _players = 1;

        public float Opacity { get; private set; }

        void Awake()
        {
            _loadout = GetComponent<PlayerLoadout>();
            _avatar = GetComponent<PlayerAvatar>();
            _reticle = GetComponent<ReticleHud>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            _root = new GameObject("HelmetHud").transform;
            _left = Panel("Left", Layout[0], TextAlignmentOptions.Right);
            _right = Panel("Right", Layout[1], TextAlignmentOptions.Left);
        }

        public override void OnNetworkDespawn()
        {
            if (_root) Destroy(_root.gameObject);
        }

        TextMeshPro Panel(string name, (float az, float el) at, TextAlignmentOptions align)
        {
            var dir = Direction(at.az, at.el);
            var t = new GameObject(name).AddComponent<TextMeshPro>();
            t.transform.SetParent(_root, false);
            t.transform.localPosition = dir * Radius;
            t.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up);
            t.rectTransform.sizeDelta = new Vector2(0.4f, LineHeight * 4f);
            t.fontSize = LineHeight * 10f;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = new Color(0.35f, 0.85f, 1f, 1f);
            return t;
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner || !_root) return;
            var head = _avatar.Head;
            float k = 1f - Mathf.Exp(-Time.deltaTime / Smoothing);
            _root.position = head.position;
            _root.rotation = Quaternion.Slerp(_root.rotation, head.rotation, k);

            Opacity = 1f - (_reticle ? _reticle.Opacity : 0f);
            _root.gameObject.SetActive(Opacity > 0f);
            if (Opacity <= 0f) return;

            var inv = _loadout.Inventory;
            string left = "Mains vides";
            string optic = "";
            if (inv.InHand is ItemId item)
            {
                var s = inv.Get(item);
                left = $"{WeaponCatalog.Get(s.Model).DisplayName}\n<size=140%>{HudText.Ammo(s.Ammo)}</size>\n{HudText.Mode(s.Mode)}";
                optic = HudText.Optic(s.Optic) + "\n";
            }
            var board = Scoreboard.Instance;
            string score = board ? $"SCORE {board.Score.Value}  ·  {board.Hits.Value} touches\n" : "";
            Set(_left, left);
            Set(_right, optic + score + Network());
        }

        string Network()
        {
            var nm = NetworkManager;
            if (Time.time >= _nextPlayerCount)
            {
                _nextPlayerCount = Time.time + 1f;
                _players = nm.IsServer ? nm.ConnectedClientsIds.Count : FindObjectsByType<PlayerAvatar>(FindObjectsSortMode.None).Length;
            }
            return $"<size=80%>{(nm.IsHost ? "HÔTE" : nm.IsServer ? "SERVEUR" : "CLIENT")} · {_players} joueur{(_players > 1 ? "s" : "")}</size>";
        }

        void Set(TextMeshPro t, string text)
        {
            if (t.text != text) t.text = text;
            var c = t.color;
            c.a = Opacity;
            t.color = c;
        }
    }
}
