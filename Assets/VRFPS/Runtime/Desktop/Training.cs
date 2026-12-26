using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Range;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Entraînement au stand, au clavier ou au doigt : une ligne sous la boussole dit le geste, avec les touches choisies. Entrée, ou un appui sur
    /// la ligne, passe ; tenue, tout s'arrête. L'ordre des gestes : <see cref="Lesson"/>.
    /// </summary>
    public sealed class Training : MonoBehaviour
    {
        const string DoneKey = "VRFPS.Entrainement";
        const float StopHold = 1f;

        /// <summary>Déjà ouvert une fois sur cet appareil : l'accueil ne le met plus en avant.</summary>
        public static bool Known => PlayerPrefs.GetInt(DoneKey, 0) == 1;
        public static Training Current { get; private set; }

        public Lesson Lesson { get; } = new Lesson();
        /// <summary>Zone de la ligne à l'écran (points, depuis le haut), donnée par l'affichage.</summary>
        public Rect Zone;

        DesktopPlayer _player;
        Vector3 _at, _shown;
        Vector2 _look;
        bool _placed, _said;
        float _nextMark, _pressed = -1f;
        LessonStep _lineStep;
        bool _lineDone;
        string _line, _count;

        public static Training Begin()
        {
            if (Current) return Current;
            PlayerPrefs.SetInt(DoneKey, 1);
            PlayerPrefs.Save();
            return Current = new GameObject("Entraînement").AddComponent<Training>();
        }

        void OnDestroy() { if (Current == this) Current = null; }

        void Update()
        {
            if (!_player) _player = FindAnyObjectByType<DesktopPlayer>();
            if (!_player || !_player.Ready || UI.LoadingScreen.Covering || FlatMenu.IsOpen) { _placed = false; return; }
            var eye = _player.Eye;
            var at = _player.transform.position;
            var look = new Vector2(eye.rotation.eulerAngles.y, eye.rotation.eulerAngles.x);
            var s = _player.Sight();
            if (_placed)
            {
                s.Walked = Vector3.ProjectOnPlane(at - _at, Vector3.up).magnitude;
                s.Turned = Mathf.Abs(Mathf.DeltaAngle(_look.x, look.x)) + Mathf.Abs(Mathf.DeltaAngle(_look.y, look.y));
            }
            (_placed, _at, _look) = (true, at, look);
            foreach (var p in _player.MarkedPlaces) s.Marked |= p != _shown;
            Lesson.Update(s, Time.deltaTime);
            if (Lesson.Done && !_said) Sfx.Play2D(SoundId.MenuHover);
            _said = Lesson.Done;
            if (Lesson.Shown == LessonStep.Take && !Lesson.Done) ShowRack(at);
            Listen();
            if (Lesson.Over) Destroy(gameObject);
        }

        /// <summary>« ICI » sur le râtelier le plus proche, tant qu'il faut y aller.</summary>
        void ShowRack(Vector3 at)
        {
            if (Time.time < _nextMark) return;
            _nextMark = Time.time + 3f;
            WeaponRack near = null;
            foreach (var r in WeaponRack.All)
                if (r && r.Slots.Length > 0 && (!near || (r.transform.position - at).sqrMagnitude < (near.transform.position - at).sqrMagnitude)) near = r;
            if (near) _player.PointOut(_shown = near.Slots[(int)WeaponId.Rifle].position);
        }

        void Listen()
        {
            bool down = Keyboard.current != null && (Keyboard.current.enterKey.isPressed || Keyboard.current.numpadEnterKey.isPressed);
            if (TouchControls.Wanted && Touchscreen.current != null)
                foreach (var t in Touchscreen.current.touches)
                {
                    if (!t.press.isPressed) continue;
                    var p = t.startPosition.ReadValue();
                    down |= Zone.Contains(new Vector2(p.x, Screen.height - p.y));
                }
            if (down)
            {
                if (_pressed < 0f) _pressed = Time.unscaledTime;
                else if (Time.unscaledTime - _pressed > StopHold) Lesson.Stop();
            }
            else if (_pressed >= 0f) { _pressed = -1f; Lesson.Skip(); }
        }

        /// <summary>La consigne, et ce qui reste, plus petit.</summary>
        public (string line, string count) Words()
        {
            if (_line == null || _lineStep != Lesson.Shown || _lineDone != Lesson.Done)
            {
                (_lineStep, _lineDone) = (Lesson.Shown, Lesson.Done);
                _line = Lesson.Done ? "C'est bon" : TouchControls.Wanted ? Touch(Lesson.Shown) : Keys(Lesson.Shown);
                string pass = TouchControls.Wanted ? "touche ici : passer   ·   appui long : arrêter" : "Entrée : passer   ·   tenue : arrêter";
                _count = Lesson.Step == LessonStep.End ? "" : $"{(int)Lesson.Step + 1} / {Lesson.Count}   ·   {pass}";
            }
            return (_line, _count);
        }

        public static string Keys(LessonStep step)
        {
            string K(GameKey k) => KeyMap.NameOf(k);
            switch (step)
            {
                case LessonStep.Look: return $"{K(GameKey.Forward)} {K(GameKey.Left)} {K(GameKey.Back)} {K(GameKey.Right)} : marcher   ·   la souris : regarder";
                case LessonStep.Run: return K(GameKey.Run) + ", tenue en marchant : courir";
                case LessonStep.Crouch: return K(GameKey.Crouch) + " : s'accroupir";
                case LessonStep.Prone: return K(GameKey.Crouch) + ", tenue : s'allonger";
                case LessonStep.Stand: return K(GameKey.Crouch) + " : se relever";
                case LessonStep.Lean: return $"{K(GameKey.LeanLeft)} et {K(GameKey.LeanRight)}, tenues : se pencher";
                case LessonStep.Take: return $"{K(GameKey.Slot1)}, {K(GameKey.Slot2)} ou {K(GameKey.Slot3)} : sortir une arme   ·   ou {K(GameKey.Interact)} devant le râtelier";
                case LessonStep.Shoot: return $"{K(GameKey.Aim)}, tenu : viser   ·   {K(GameKey.Fire)} : tirer, {Lesson.Shots} fois";
                case LessonStep.Reload: return K(GameKey.Reload) + " : recharger, puis fais les gestes à la souris";
                case LessonStep.Strike: return K(GameKey.Strike) + " : donner un coup de crosse";
                case LessonStep.Mark: return K(GameKey.Mark) + " : signaler à ton équipe le lieu que tu regardes";
                default: return "Tu sais tout. Échap : le menu, pour rentrer";
            }
        }

        public static string Touch(LessonStep step)
        {
            string B(TouchButton b) => TouchControls.NameOf(b);
            switch (step)
            {
                case LessonStep.Look: return "Pouce gauche : marcher   ·   glisse à droite : regarder";
                case LessonStep.Run: return "Pousse le manche à fond : courir";
                case LessonStep.Crouch: return B(TouchButton.Crouch) + " : s'accroupir";
                case LessonStep.Prone: return B(TouchButton.Crouch) + ", appui long : s'allonger";
                case LessonStep.Stand: return B(TouchButton.Crouch) + " : se relever";
                case LessonStep.Lean: return $"{B(TouchButton.LeanLeft)} ou {B(TouchButton.LeanRight)} : se pencher, encore : se redresser";
                case LessonStep.Take: return $"{B(TouchButton.BackRight)} : sortir une arme   ·   ou {B(TouchButton.Take)} au râtelier";
                case LessonStep.Shoot: return $"{B(TouchButton.Aim)} : viser   ·   {B(TouchButton.Fire)} : tirer, {Lesson.Shots} fois";
                case LessonStep.Reload: return B(TouchButton.Reload) + " : recharger, puis fais les gestes au doigt";
                case LessonStep.Strike: return B(TouchButton.Strike) + " : donner un coup de crosse";
                case LessonStep.Mark: return B(TouchButton.Mark) + " : signaler le lieu que tu regardes";
                default: return $"Tu sais tout. {B(TouchButton.Menu)} : pour rentrer";
            }
        }
    }
}
