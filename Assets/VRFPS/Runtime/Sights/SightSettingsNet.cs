using System;
using Unity.Netcode;
using VRFPS.Core;

namespace VRFPS.Sights
{
    /// <summary>Réglages des viseurs réglables d'un joueur (point rouge, holo), écrits par le propriétaire.</summary>
    public struct SightSettingsNet : INetworkSerializable, IEquatable<SightSettingsNet>
    {
        byte _redReticle, _redColor, _holoReticle, _holoColor;

        public static SightSettingsNet Default => From(new SightSettingsBook());

        public static SightSettingsNet From(SightSettingsBook book)
        {
            var red = book.Get(Optic.RedDot);
            var holo = book.Get(Optic.Holo);
            return new SightSettingsNet
            {
                _redReticle = (byte)red.Reticle, _redColor = (byte)red.Color,
                _holoReticle = (byte)holo.Reticle, _holoColor = (byte)holo.Color,
            };
        }

        /// <summary>Réglages de ce viseur ; défaut pour un viseur non réglable ou une valeur incohérente.</summary>
        public SightSettings Get(Optic optic)
        {
            if (!SightReticles.IsAdjustable(optic)) return SightReticles.Default(optic);
            var r = (Reticle)(optic == Optic.RedDot ? _redReticle : _holoReticle);
            var c = (ReticleColor)(optic == Optic.RedDot ? _redColor : _holoColor);
            if (!SightReticles.Contains(optic, r)) r = SightReticles.Default(optic).Reticle;
            if (c != ReticleColor.Red && c != ReticleColor.Green) c = ReticleColor.Red;
            return new SightSettings(r, c);
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref _redReticle);
            serializer.SerializeValue(ref _redColor);
            serializer.SerializeValue(ref _holoReticle);
            serializer.SerializeValue(ref _holoColor);
        }

        public bool Equals(SightSettingsNet o) =>
            _redReticle == o._redReticle && _redColor == o._redColor && _holoReticle == o._holoReticle && _holoColor == o._holoColor;
        public override bool Equals(object obj) => obj is SightSettingsNet o && Equals(o);
        public override int GetHashCode() => _redReticle | _redColor << 8 | _holoReticle << 16 | _holoColor << 24;
    }
}
