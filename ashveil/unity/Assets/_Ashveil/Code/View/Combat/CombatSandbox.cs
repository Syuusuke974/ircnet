using System.Collections.Generic;
using Ashveil.Core;
using Ashveil.Data;
using Ashveil.Logic.Sim;
using Ashveil.View.Combat.Procedural;
using UnityEngine;

namespace Ashveil.View.Combat
{
    /// <summary>
    /// Bac à sable du combat : la vertical slice du prototype web, jouable dans Unity.
    /// Racine de composition de la scène Sandbox_Combat : construit le contenu, la simulation, l'horloge
    /// à 60 Hz et les présentateurs. Une image = lire les entrées → simuler les ticks dus → distribuer
    /// les événements → afficher.
    ///
    /// Le contenu vient des ScriptableObjects assignés (ClassDef, EncounterDef) ; un champ vide garde
    /// la valeur du prototype. Menu « Ashveil → Vertical slice » pour créer la scène et les assets.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatSandbox : MonoBehaviour
    {
        [Header("Contenu (vide = valeurs du prototype)")]
        [SerializeField] ClassDef classDef;
        [SerializeField] EncounterDef encounter;

        [Header("Partie")]
        [Tooltip("Graine de la simulation. 0 = nouvelle graine à chaque partie.")]
        [SerializeField] int seed;
        [SerializeField] bool autoStart;
        [SerializeField] bool autoStartAtBoss;

        [Header("Rendu")]
        [SerializeField] Shader toonShader;
        [SerializeField] Shader fxShader;
        [SerializeField] Camera sceneCamera;

        public CombatWorld World { get; private set; }
        public EventBus Bus { get; private set; }
        public SliceContent Content { get; private set; }
        public SandboxInput Input { get; private set; }
        public Camera Camera => sceneCamera;
        public bool Started { get; private set; }
        public bool Paused { get; private set; }
        public string[] SkillNames { get; private set; }
        /// <summary>D'où vient le contenu, pour l'écran titre.</summary>
        public string ContentSource { get; private set; }

        FixedTicker _ticker;
        ToonKit _kit;
        WorldPresenter _presenter;
        FxPresenter _fx;
        SfxSynth _sfx;
        CombatHud _hud;
        float _lastVibrate;

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;

            if (sceneCamera == null) sceneCamera = Camera.main;
            if (sceneCamera == null) sceneCamera = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();

            BuildContent();
            Bus = new EventBus();
            Input = new SandboxInput();
            _kit = new ToonKit(toonShader, fxShader);
            if (!_kit.HasToon) Debug.LogWarning("Ashveil : shader « Ashveil/Toon » introuvable ou non supporté, repli sur un shader standard (sans contour).");

            _presenter = gameObject.AddComponent<WorldPresenter>();
            _presenter.Init(_kit, sceneCamera);
            _fx = gameObject.AddComponent<FxPresenter>();
            _fx.Init(_kit, sceneCamera);
            _presenter.Fx = _fx;
            _sfx = gameObject.AddComponent<SfxSynth>();
            _hud = gameObject.AddComponent<CombatHud>();
            _hud.SetSandbox(this);
            Bus.Subscribe<FxCue>(OnCue);

            // Le décor tourne derrière l'écran titre : un monde au repos, sans vague.
            NewWorld(false, run: false);
            if (autoStart) StartFight(autoStartAtBoss);
        }

        void BuildContent()
        {
            var warnings = new List<string>();
            if (classDef != null || encounter != null)
            {
                Content = ContentFromDefs.Build(classDef, encounter, warnings);
                ContentSource = $"Contenu : {(classDef != null ? classDef.name : "classe du prototype")} · {(encounter != null ? encounter.name : "rencontre du prototype")}";
            }
            else
            {
                Content = SliceContent.Default();
                ContentSource = "Contenu : valeurs du prototype (aucun ClassDef / EncounterDef assigné)";
            }
            foreach (var w in warnings) Debug.LogWarning("Ashveil : " + w);

            SkillNames = new[] { "Fente", "Tourbillon", "Lanceur", "Couperet" };
            if (classDef != null && classDef.skills != null)
                for (int i = 0; i < SkillNames.Length && i < classDef.skills.Length; i++)
                    if (classDef.skills[i] != null && !string.IsNullOrEmpty(classDef.skills[i].DisplayName))
                        SkillNames[i] = classDef.skills[i].DisplayName;
        }

        /// <summary>Nouvelle partie : depuis la première vague, ou directement contre le boss.</summary>
        public void StartFight(bool atBoss)
        {
            NewWorld(atBoss, run: true);
            Started = true;
            Paused = false;
        }

        void NewWorld(bool atBoss, bool run)
        {
            Bus.Clear();
            ulong s = seed != 0 ? (ulong)seed : (ulong)System.DateTime.Now.Ticks;
            World = new CombatWorld(Content, Bus, s);
            if (run) World.Start(atBoss);
            _ticker = new FixedTicker();
            _presenter.Bind(World, Bus);
            _fx.Bind(World, Bus, _presenter.HeroRig);
            _sfx.Bind(Bus);
            _hud.Bind(this, World, Bus);
        }

        public void TogglePause()
        {
            if (!Started || World == null || World.Over) return;
            Paused = !Paused;
        }

        void Update()
        {
            if (World == null) return;
            bool playing = Started && !Paused && World.Running && !World.Over;
            Input.Poll(playing, _presenter.PickEnemy, World.ExecTarget() != null);
            if (Input.PausePressed) TogglePause();
            if (Input.RestartPressed && Started) StartFight(false);
            if (Paused) return;

            World.SetInput(Input.Command((uint)(_ticker.CurrentTick + 1)));
            _ticker.Advance(Time.unscaledDeltaTime, World);
            Bus.Flush();
        }

        void OnApplicationPause(bool pause)
        {
            if (pause && Started && World != null && !World.Over) Paused = true;
        }

        void OnCue(in FxCue c)
        {
            if (c.Kind != CueKind.Vibrate) return;
#if UNITY_ANDROID || UNITY_IOS
            // Une vibration système dure ~400 ms : on n'en déclenche que pour les gros impacts.
            if (c.I >= 30 && Time.unscaledTime - _lastVibrate > .4f)
            {
                _lastVibrate = Time.unscaledTime;
                Handheld.Vibrate();
            }
#else
            _lastVibrate = Time.unscaledTime;
#endif
        }

        void OnDestroy()
        {
            if (Bus != null) Bus.Unsubscribe<FxCue>(OnCue);
        }
    }
}
