using UnityEngine;
using VRFPS.Core;
using VRFPS.UI;

namespace VRFPS.Desktop
{
    /// <summary>Menus à plat, écrans du décor, micro : ce que le clavier et le doigt demandent en dehors du combat.</summary>
    public partial class DesktopPlayer
    {
        /// <summary>Un menu est ouvert : plus un geste en cours, on ne bouge ni ne tire.</summary>
        public void Still()
        {
            Arms[0] = Arms[1] = null;
            Move = Vector2.zero;
            Fire = FireOther = Aim = Sprint = false;
            Throw = null;
            Care = null;
            Raising = Nailing = false;
            Peek = 0;
        }

        float _screenAt;
        PointerScreen _screenSeen;

        /// <summary>Écran du décor au milieu de l'image, qu'on peut ouvrir ; un objet à prendre passe avant.</summary>
        public PointerScreen AimedScreen
        {
            get
            {
                if (!Ready || Busy || Pointing || CanTake || CarriesObject(HandSide.Left) || CarriesObject(HandSide.Right)) return null;
                if (Time.time < _screenAt) return _screenSeen;
                _screenAt = Time.time + 0.2f;
                return _screenSeen = ScreenOn(new Ray(Eye.position, Eye.rotation * Vector3.forward));
            }
        }

        /// <summary>Doigt posé un instant sur l'image : l'écran du décor dessous s'ouvre.</summary>
        public void TouchScreen(Vector2 pixels)
        {
            if (!Ready || Pointing || !_camera) return;
            var s = ScreenOn(_camera.ScreenPointToRay(pixels));
            if (s) FlatMenu.Current.Use(s);
        }

        PointerScreen ScreenOn(Ray ray)
        {
            var s = FlatMenu.Seen(ray, out float far);
            if (!s) return null;
            // Le boîtier de l'écran lui-même ne le cache pas ; un mur devant, si.
            var wall = LookHit(new Pose(ray.origin, Quaternion.LookRotation(ray.direction)), far, QueryTriggerInteraction.Ignore, out _);
            return wall < far - 0.15f ? null : s;
        }

        /// <summary>Arme rangée là, ou null.</summary>
        public WeaponId? WeaponIn(WeaponLocation l) => Ready && _loadout.Inventory.At(l) is ItemId i ? _loadout.Inventory.Get(i).Model : (WeaponId?)null;

        public bool MicAlways => Ready && _holsters.Personal(SettingId.Voice) == (int)VoiceChoice.Always;

        /// <summary>Allume le micro, en appuyant pour parler.</summary>
        public void MicByPressing()
        {
            if (!Ready || _holsters.Personal(SettingId.Voice) == (int)VoiceChoice.Press) return;
            _holsters.SetPersonal(SettingId.Voice, (int)VoiceChoice.Press);
            Say("Micro allumé : tenir PARLER pour parler");
        }
    }
}
