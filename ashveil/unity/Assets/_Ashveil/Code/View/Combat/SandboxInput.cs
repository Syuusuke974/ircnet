using System;
using System.Collections.Generic;
using Ashveil.Logic;
using UnityEngine;
#if ASHVEIL_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace Ashveil.View.Combat
{
    /// <summary>Boutons tactiles, dans l'ordre du prototype.</summary>
    public enum PadButton { Attack, Dodge, Skill1, Skill2, Skill3, Skill4, Eveil, Execute }

    /// <summary>
    /// Disposition des commandes tactiles en paysage, en unités de « vh » (1 % de la hauteur d'écran).
    /// Coordonnées GUI : origine en haut à gauche, en pixels. Le HUD dessine, SandboxInput teste.
    /// </summary>
    public static class TouchLayout
    {
        public const int ButtonCount = 8;
        public static float U => Screen.height / 100f;

        /// <summary>Centre et rayon d'un bouton. Attaque en bas à droite, le reste en arc autour.</summary>
        public static (Vector2 center, float radius) Button(PadButton b)
        {
            float u = U, w = Screen.width, h = Screen.height;
            var atk = new Vector2(w - 19 * u, h - 17 * u);
            Vector2 Around(float deg, float dist) => atk + new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), -Mathf.Sin(deg * Mathf.Deg2Rad)) * dist * u;
            switch (b)
            {
                case PadButton.Attack: return (atk, 11 * u);
                case PadButton.Dodge: return (Around(200, 25), 7.5f * u);
                case PadButton.Skill1: return (Around(160, 25), 6.5f * u);
                case PadButton.Skill2: return (Around(128, 25), 6.5f * u);
                case PadButton.Skill3: return (Around(96, 25), 6.5f * u);
                case PadButton.Skill4: return (Around(64, 25), 6.5f * u);
                case PadButton.Eveil: return (new Vector2(w - 10 * u, h - 60 * u), 7 * u);
                default: return (new Vector2(w - 50 * u, h - 44 * u), 9 * u);
            }
        }

        /// <summary>Moitié gauche de l'écran sous le bandeau du haut : joystick flottant.</summary>
        public static bool InJoystickZone(Vector2 gui) => gui.x < Screen.width * .46f && gui.y > Screen.height * .18f;

        public static float JoystickRadius => 9 * U;
    }

    /// <summary>
    /// Transforme clavier, manette et écran tactile en <see cref="InputCommand"/> pour la Logic.
    /// La Logic ne voit jamais l'écran : seulement direction quantifiée, boutons tenus et cible touchée.
    ///
    /// Clavier (touches physiques avec l'Input System, donc ZQSD en AZERTY) : WASD ou flèches pour bouger,
    /// J attaque, K ou Maj esquive, U I O compétences, L maintenu pour le Couperet, Espace Éveil,
    /// E exécution, Échap ou P pause, R recommencer.
    /// Manette : stick gauche, A attaque, B esquive, X Fente, Y exécution, LB Tourbillon, RB Lanceur,
    /// RT maintenu Couperet, LT Éveil, Start pause.
    /// </summary>
    public sealed class SandboxInput
    {
        struct Pointer { public int Id; public Vector2 Screen; }

        readonly List<Pointer> _pointers = new List<Pointer>();
        readonly Dictionary<int, int> _owner = new Dictionary<int, int>();   // pointeur → bouton (-1 joystick, -2 tap)
        readonly HashSet<int> _seen = new HashSet<int>();
        readonly List<int> _ended = new List<int>();
        int _joyPointer = int.MinValue;
        ushort _tapTarget;

        /// <summary>Joystick affiché par le HUD (coordonnées GUI).</summary>
        public bool JoyActive => _joyPointer != int.MinValue;
        public Vector2 JoyOrigin { get; private set; }
        public Vector2 JoyKnob { get; private set; }
        public Vector2 JoyVector { get; private set; }

        /// <summary>Boutons tactiles tenus, pour l'affichage.</summary>
        public readonly bool[] TouchHeld = new bool[TouchLayout.ButtonCount];

        /// <summary>Faut-il dessiner les commandes tactiles ? Vrai sur mobile ou dès qu'un doigt a touché l'écran.</summary>
        public bool ShowTouchControls { get; private set; } = Application.isMobilePlatform;

        public bool PausePressed { get; private set; }
        public bool RestartPressed { get; private set; }

        /// <summary>Lit les périphériques. À appeler une fois par image, avant <see cref="Command"/>.</summary>
        /// <param name="gameplay">Faux quand un menu est affiché : les doigts ne pilotent pas le héros.</param>
        /// <param name="pick">Monstre sous un point de l'écran (pixels, origine en bas à gauche), ou 0.</param>
        /// <param name="executeAvailable">Le bouton Exécution n'est actif que quand une cible est brisée.</param>
        public void Poll(bool gameplay, Func<Vector2, ushort> pick, bool executeAvailable)
        {
            PausePressed = RestartPressed = false;
            _tapTarget = 0;
            _pointers.Clear();
            ReadPointers(_pointers);
            ReadMenuKeys();

            // Doigts levés.
            _ended.Clear();
            foreach (var id in _seen)
            {
                bool still = false;
                foreach (var p in _pointers) if (p.Id == id) { still = true; break; }
                if (!still) _ended.Add(id);
            }
            foreach (var id in _ended)
            {
                _seen.Remove(id);
                _owner.Remove(id);
                if (id == _joyPointer) { _joyPointer = int.MinValue; JoyVector = Vector2.zero; }
            }

            for (int i = 0; i < TouchHeld.Length; i++) TouchHeld[i] = false;
            foreach (var p in _pointers)
            {
                var gui = new Vector2(p.Screen.x, Screen.height - p.Screen.y);
                if (_seen.Add(p.Id))
                {
                    if (p.Id >= 0) ShowTouchControls = true;
                    _owner[p.Id] = gameplay ? Classify(gui, executeAvailable) : -2;
                    if (_owner[p.Id] == -1) { _joyPointer = p.Id; JoyOrigin = gui; }
                    else if (_owner[p.Id] == -2 && gameplay && pick != null) _tapTarget = pick(p.Screen);
                }
                int o = _owner[p.Id];
                if (o >= 0) TouchHeld[o] = true;
                else if (o == -1 && p.Id == _joyPointer)
                {
                    var d = gui - JoyOrigin;
                    float l = d.magnitude, m = TouchLayout.JoystickRadius;
                    if (l > m) d *= m / l;
                    JoyKnob = JoyOrigin + d;
                    float k = l < .9f * TouchLayout.U ? 0 : Mathf.Min(1, l / m);
                    // Écran : y vers le bas. Monde : +Z vers le haut de l'écran.
                    JoyVector = l > 0 ? new Vector2(d.x, -d.y) / Mathf.Min(l, m) * k : Vector2.zero;
                }
            }
        }

        int Classify(Vector2 gui, bool executeAvailable)
        {
            if (ShowTouchControls)
                for (int b = 0; b < TouchLayout.ButtonCount; b++)
                {
                    if (b == (int)PadButton.Execute && !executeAvailable) continue;
                    var (c, r) = TouchLayout.Button((PadButton)b);
                    if ((gui - c).sqrMagnitude <= r * r * 1.15f) return b;
                }
            if (ShowTouchControls && TouchLayout.InJoystickZone(gui)) return -1;
            return -2;
        }

        /// <summary>Commande de ce tick : direction quantifiée sur [-127, 127] et boutons tenus.</summary>
        public InputCommand Command(uint tick)
        {
            var move = JoyVector;
            var held = InputButtons.None;
            ReadDevices(ref move, ref held);
            for (int b = 0; b < TouchHeld.Length; b++) if (TouchHeld[b]) held |= Map((PadButton)b);
            if (move.sqrMagnitude > 1) move.Normalize();
            return new InputCommand
            {
                Tick = tick,
                MoveX = (sbyte)Mathf.RoundToInt(move.x * 127),
                MoveZ = (sbyte)Mathf.RoundToInt(move.y * 127),
                Held = held,
                TargetId = _tapTarget,
            };
        }

        static InputButtons Map(PadButton b) => b switch
        {
            PadButton.Attack => InputButtons.Attack,
            PadButton.Dodge => InputButtons.Dodge,
            PadButton.Skill1 => InputButtons.Skill1,
            PadButton.Skill2 => InputButtons.Skill2,
            PadButton.Skill3 => InputButtons.Skill3,
            PadButton.Skill4 => InputButtons.Skill4,
            PadButton.Eveil => InputButtons.Eveil,
            _ => InputButtons.Execute,
        };

#if ASHVEIL_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        // ------------------------------------------------------------------ Input System (paquet)

        void ReadPointers(List<Pointer> into)
        {
            var ts = Touchscreen.current;
            if (ts != null)
                foreach (var t in ts.touches)
                    if (t.press.isPressed) into.Add(new Pointer { Id = t.touchId.ReadValue(), Screen = t.position.ReadValue() });
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.isPressed && into.Count == 0)
                into.Add(new Pointer { Id = -1, Screen = mouse.position.ReadValue() });
        }

        void ReadMenuKeys()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                PausePressed |= kb[Key.Escape].wasPressedThisFrame || kb[Key.P].wasPressedThisFrame;
                RestartPressed |= kb[Key.R].wasPressedThisFrame;
            }
            var gp = Gamepad.current;
            if (gp != null) PausePressed |= gp.startButton.wasPressedThisFrame;
        }

        static void ReadDevices(ref Vector2 move, ref InputButtons held)
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                float x = 0, z = 0;
                if (kb[Key.W].isPressed || kb[Key.UpArrow].isPressed) z += 1;
                if (kb[Key.S].isPressed || kb[Key.DownArrow].isPressed) z -= 1;
                if (kb[Key.D].isPressed || kb[Key.RightArrow].isPressed) x += 1;
                if (kb[Key.A].isPressed || kb[Key.LeftArrow].isPressed) x -= 1;
                if (x != 0 || z != 0) move = new Vector2(x, z).normalized;
                if (kb[Key.J].isPressed) held |= InputButtons.Attack;
                if (kb[Key.K].isPressed || kb[Key.LeftShift].isPressed || kb[Key.RightShift].isPressed) held |= InputButtons.Dodge;
                if (kb[Key.U].isPressed) held |= InputButtons.Skill1;
                if (kb[Key.I].isPressed) held |= InputButtons.Skill2;
                if (kb[Key.O].isPressed) held |= InputButtons.Skill3;
                if (kb[Key.L].isPressed) held |= InputButtons.Skill4;
                if (kb[Key.Space].isPressed) held |= InputButtons.Eveil;
                if (kb[Key.E].isPressed) held |= InputButtons.Execute;
            }
            var gp = Gamepad.current;
            if (gp != null)
            {
                var s = gp.leftStick.ReadValue();
                if (s.sqrMagnitude > .04f) move = s;
                if (gp.buttonSouth.isPressed) held |= InputButtons.Attack;
                if (gp.buttonEast.isPressed) held |= InputButtons.Dodge;
                if (gp.buttonWest.isPressed) held |= InputButtons.Skill1;
                if (gp.leftShoulder.isPressed) held |= InputButtons.Skill2;
                if (gp.rightShoulder.isPressed) held |= InputButtons.Skill3;
                if (gp.rightTrigger.isPressed) held |= InputButtons.Skill4;
                if (gp.leftTrigger.isPressed) held |= InputButtons.Eveil;
                if (gp.buttonNorth.isPressed) held |= InputButtons.Execute;
            }
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        // ------------------------------------------------------------------ ancien Input Manager

        void ReadPointers(List<Pointer> into)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled)
                    into.Add(new Pointer { Id = t.fingerId, Screen = t.position });
            }
            if (Input.touchCount == 0 && Input.GetMouseButton(0))
                into.Add(new Pointer { Id = -1, Screen = Input.mousePosition });
        }

        void ReadMenuKeys()
        {
            PausePressed |= Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);
            RestartPressed |= Input.GetKeyDown(KeyCode.R);
        }

        static void ReadDevices(ref Vector2 move, ref InputButtons held)
        {
            // L'ancien gestionnaire lit les caractères : WASD ou flèches (en AZERTY, préférer les flèches).
            float x = 0, z = 0;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) z += 1;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) z -= 1;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1;
            if (x != 0 || z != 0) move = new Vector2(x, z).normalized;
            if (Input.GetKey(KeyCode.J)) held |= InputButtons.Attack;
            if (Input.GetKey(KeyCode.K) || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) held |= InputButtons.Dodge;
            if (Input.GetKey(KeyCode.U)) held |= InputButtons.Skill1;
            if (Input.GetKey(KeyCode.I)) held |= InputButtons.Skill2;
            if (Input.GetKey(KeyCode.O)) held |= InputButtons.Skill3;
            if (Input.GetKey(KeyCode.L)) held |= InputButtons.Skill4;
            if (Input.GetKey(KeyCode.Space)) held |= InputButtons.Eveil;
            if (Input.GetKey(KeyCode.E)) held |= InputButtons.Execute;
        }
#else
        // Aucun système d'entrée actif : seules les commandes injectées (tests, bot) pilotent le héros.
        void ReadPointers(List<Pointer> into) { }
        void ReadMenuKeys() { }
        static void ReadDevices(ref Vector2 move, ref InputButtons held) { }
#endif
    }
}
