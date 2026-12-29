using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Behavior;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SmartTanks
{
    /// <summary>
    /// Runs a match between two tanks. It must be in the scene: use the SmartTanks prefab (SmartTanks > Add Game
    /// Manager To Scene). Choose brains and tune game play in the Inspector. Brains swap live with keys 1 and 2.
    /// </summary>
    /// <summary>Shows a string field as a dropdown of the brains under Resources/Brains.</summary>
    public sealed class BrainPopupAttribute : PropertyAttribute { }

    public sealed class GameManager : MonoBehaviour
    {
        [Tooltip("Driver for the left tank: pick any brain, including Human (keyboard). Changes apply live.")]
        [BrainPopup] [SerializeField] private string player1Brain = "Human";
        [Tooltip("Driver for the right tank: pick any brain, including Human (keyboard). Changes apply live.")]
        [BrainPopup] [SerializeField] private string player2Brain = "Hunter";
        [Min(1)] [SerializeField] private int scoreToWin = 10;
        [Tooltip("How long the winner banner shows before the match restarts.")]
        [SerializeField] private float bannerSeconds = 3f;
        [Tooltip("Tank, shell and firing numbers. Applied when the scene starts.")]
        [SerializeField] private GameTuning tuning = new GameTuning();
        [Tooltip("Tint of the left and right tank and their HUD text.")]
        [SerializeField] private Color player1Color = new Color(0.45f, 0.80f, 1f);
        [SerializeField] private Color player2Color = new Color(1f, 0.55f, 0.40f);
        [SerializeField] private bool startMuted;
        [Header("Tournament")]
        [Tooltip("Knockout: two random brains play, the loser is replaced by a new random brain, until every brain has played. Player brain settings are ignored.")]
        [SerializeField] private bool tournamentMode;
        [Tooltip("How long the winner message shows between tournament games.")]
        [SerializeField] private float tournamentBannerSeconds = 5f;
        [Tooltip("Brains left out of the tournament (they need a human driver).")]
        [SerializeField] private string[] tournamentExclude = { "Human" };

        private Color SlotColor(int slot) => slot == 0 ? player1Color : player2Color;

        private readonly List<BehaviorGraph> _brains = new List<BehaviorGraph>();
        private readonly Tank[] _tanks = new Tank[2];
        private readonly string[] _applied = new string[2];
        private Camera _camera;
        private int _winner = -1;
        private float _bannerUntil;
        private GUIStyle _big, _mid, _small;
        private readonly List<BehaviorGraph> _pool = new List<BehaviorGraph>();
        private bool _champion;

        public IReadOnlyList<Tank> Tanks => _tanks;
        public IReadOnlyList<BehaviorGraph> AvailableBrains => _brains;
        public int Winner => _winner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void WarnIfMissing()
        {
            if (FindFirstObjectByType<GameManager>() == null)
                Debug.LogWarning("SmartTanks: no GameManager in the scene. Use SmartTanks > Add Game Manager To Scene.");
        }

        private void Awake()
        {
            GameTuning.Current = tuning ?? new GameTuning();
            Sfx.Muted = startMuted;
        }

        private void Start()
        {
            Physics2D.gravity = Vector2.zero;
            SetUpCamera();
            Arena.Build(transform);
            CollectBrains();

            for (int slot = 0; slot < 2; slot++)
            {
                _tanks[slot] = Tank.Create(slot, SlotColor(slot), Arena.SpawnPosition(slot), Arena.SpawnRotation(slot));
                _tanks[slot].transform.SetParent(transform, true);
            }
            _tanks[0].Enemy = _tanks[1];
            _tanks[1].Enemy = _tanks[0];
            if (tournamentMode && !StartTournament())
                tournamentMode = false;
            if (!tournamentMode)
            {
                SetBrain(0, Find(player1Brain));
                SetBrain(1, Find(player2Brain));
            }
            Tank.Scored += OnScored;
        }

        private void OnDestroy()
        {
            Tank.Scored -= OnScored;
            GameTuning.Current = new GameTuning();
        }

        /// <summary>Every behavior graph under any Resources/Brains folder, in the project or in an installed package, is a selectable brain.</summary>
        private void CollectBrains()
        {
            _brains.AddRange(BrainLibrary.LoadAll(warnOnDuplicates: true));
            if (_brains.Count == 0)
                Debug.LogError("No brain graphs found. Install a brain package (for example com.smarttanks.brains.standard) or put graphs in a Resources/Brains folder.");
        }

        private bool StartTournament()
        {
            _pool.Clear();
            _pool.AddRange(_brains.Where(b => Array.IndexOf(tournamentExclude, b.name) < 0));
            if (_pool.Count < 2)
            {
                Debug.LogError("SmartTanks tournament needs at least 2 brains; falling back to normal mode.");
                return false;
            }
            SetBrain(0, TakeRandomFromPool());
            SetBrain(1, TakeRandomFromPool());
            return true;
        }

        private BehaviorGraph TakeRandomFromPool()
        {
            int i = UnityEngine.Random.Range(0, _pool.Count);
            BehaviorGraph brain = _pool[i];
            _pool.RemoveAt(i);
            return brain;
        }

        private void AdvanceTournament()
        {
            if (_pool.Count == 0) { _champion = true; return; }
            int loser = 1 - _winner;
            SetBrain(loser, TakeRandomFromPool());
            ResetMatch();
        }

        private BehaviorGraph Find(string name) => _brains.FirstOrDefault(b => b.name == name) ?? (_brains.Count > 0 ? _brains[0] : null);

        private void SetUpCamera()
        {
            _camera = Camera.main;
            if (_camera == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                _camera = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            _camera.orthographic = true;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.04f, 0.05f, 0.08f);
            _camera.transform.position = new Vector3(0f, 0f, -10f);
            _camera.transform.rotation = Quaternion.identity;
        }

        private void Update()
        {
            if (_camera != null)
            {
                float aspect = Mathf.Max(0.1f, (float)Screen.width / Mathf.Max(1, Screen.height));
                _camera.orthographicSize = Mathf.Max(Arena.HalfHeight + 2f, (Arena.HalfWidth + 1f) / aspect);
            }

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (!tournamentMode && (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame)) CycleBrain(0);
                if (!tournamentMode && (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame)) CycleBrain(1);
                if (!tournamentMode && kb.rKey.wasPressedThisFrame) ResetMatch();
                if (kb.mKey.wasPressedThisFrame) Sfx.Muted = !Sfx.Muted;
            }

            // Inspector edits made during play take effect immediately.
            for (int slot = 0; !tournamentMode && slot < 2; slot++)
                if (_tanks[slot] != null && InspectorBrain(slot) != _applied[slot]) SetBrain(slot, Find(InspectorBrain(slot)));

            if (_winner >= 0 && !_champion && Time.time >= _bannerUntil)
            {
                if (tournamentMode) AdvanceTournament();
                else ResetMatch();
            }
        }

        private string InspectorBrain(int slot) => slot == 0 ? player1Brain : player2Brain;

        public void SetBrain(int slot, BehaviorGraph brain)
        {
            string brainName = brain != null ? brain.name : "";
            if (slot == 0) player1Brain = brainName; else player2Brain = brainName; // keep the Inspector in step
            _applied[slot] = brainName;
            _tanks[slot].SetBrain(brain);
        }

        public void CycleBrain(int slot)
        {
            if (_brains.Count == 0) return;
            int index = _brains.IndexOf(_tanks[slot].Brain);
            SetBrain(slot, _brains[(index + 1) % _brains.Count]);
        }

        private void OnScored(Tank scorer, Tank victim)
        {
            if (_winner >= 0 || scorer == null || scorer.Score < scoreToWin) return;
            _winner = scorer.Slot;
            _bannerUntil = Time.time + (tournamentMode ? tournamentBannerSeconds : bannerSeconds);
        }

        public void ResetMatch()
        {
            _winner = -1;
            Bullet.ClearAll();
            for (int i = 0; i < 2; i++)
            {
                _tanks[i].Score = 0;
                _tanks[i].ResetTo(Arena.SpawnPosition(i), Arena.SpawnRotation(i));
            }
        }

        private void OnGUI()
        {
            if (_tanks[0] == null) return;
            float s = Screen.height / 720f;
            _big ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _mid ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            _small ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            _big.fontSize = Mathf.RoundToInt(56 * s);
            _mid.fontSize = Mathf.RoundToInt(20 * s);
            _small.fontSize = Mathf.RoundToInt(15 * s);

            for (int i = 0; i < 2; i++)
            {
                Tank t = _tanks[i];
                float x = i == 0 ? 0.25f : 0.75f;
                var color = SlotColor(i);
                DrawLabel(new Rect(Screen.width * x - 200 * s, 6 * s, 400 * s, 70 * s), t.Score.ToString(), _big, color);
                string driver = t.Brain != null ? t.Brain.name : "-";
                if (tournamentMode)
                    DrawLabel(new Rect(Screen.width * x - 250 * s, 70 * s, 500 * s, 28 * s), driver, _mid, color);
                DrawLabel(new Rect(Screen.width * x - 250 * s, Screen.height - 62 * s, 500 * s, 28 * s),
                    "P" + (i + 1) + ": " + driver + "  [" + t.ActiveAction + "]", _mid, color);
            }
            DrawLabel(new Rect(0, Screen.height - 32 * s, Screen.width, 24 * s),
                "P1 WASD + F    P2 arrows + Right Shift    1 / 2 swap brain    R restart    M mute", _small, new Color(1, 1, 1, 0.6f));

            if (_winner >= 0)
            {
                string winnerName = _tanks[_winner].Brain != null ? _tanks[_winner].Brain.name : "-";
                string text = tournamentMode
                    ? (_champion ? winnerName + " is the CHAMPION!" : winnerName + " WINS")
                    : "PLAYER " + (_winner + 1) + " WINS";
                DrawLabel(new Rect(0, Screen.height * 0.42f, Screen.width, 90 * s), text, _big, SlotColor(_winner));
            }
        }

        private static void DrawLabel(Rect rect, string text, GUIStyle style, Color color)
        {
            style.normal.textColor = new Color(0, 0, 0, 0.7f);
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), text, style);
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }
    }
}
