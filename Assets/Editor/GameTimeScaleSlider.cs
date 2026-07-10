using UnityEditor;
using UnityEngine;

// ═══════════════════════════════════════════════════════════
//  Game Time Scale Slider — Unity Editor Extension
//
//  A compact EditorWindow for controlling Time.timeScale at
//  runtime.  Auto-opens when entering Play Mode.  Drag the
//  tab next to the Game view or any toolbar for quick access.
//
//  Menu: Tools ▸ Game Time Scale Slider
// ═══════════════════════════════════════════════════════════

[InitializeOnLoad]
public class GameTimeScaleSlider : EditorWindow
{
    // ── Constants ──────────────────────────────────

    private const string PREF_VALUE    = "GTS_Val";
    private const string PREF_OVERRIDE = "GTS_Override";

    private const float DEFAULT = 1f;
    private const float MIN_VAL = 0f;
    private const float MAX_VAL = 10f;

    private static readonly float[]  PRESETS = { 0f, 0.25f, 0.5f, 1f, 2f, 5f, 10f };
    private static readonly string[] PLABELS = { "0x", "¼x", "½x", "1x", "2x", "5x", "10x" };

    // ── State ──────────────────────────────────────

    private static float _sliderValue   = DEFAULT;
    private static bool  _forceOverride;
    private static float _prevValueForApply;

    // ── Lifecycle ──────────────────────────────────

    static GameTimeScaleSlider()
    {
        // Only register events here — EditorPrefs cannot be called
        // from a ScriptableObject static constructor (Unity 6).
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private void OnEnable()
    {
        LoadPrefs();
        _prevValueForApply = _sliderValue;
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        switch (state)
        {
            case PlayModeStateChange.EnteredPlayMode:
                LoadPrefs();
                // Always apply the saved time scale on play.
                Time.timeScale = _sliderValue;
                ShowWindow();
                break;

            case PlayModeStateChange.ExitingPlayMode:
                Time.timeScale = DEFAULT;
                break;
        }
    }

    // ── Menu ───────────────────────────────────────

    [MenuItem("Tools/Game Time Scale Slider")]
    public static void ShowWindow()
    {
        var w = GetWindow<GameTimeScaleSlider>("Time Scale");
        w.minSize = new Vector2(260, 0);
        w.Show();
    }

    // ── GUI ────────────────────────────────────────

    private void OnGUI()
    {
        bool isPlaying = EditorApplication.isPlaying;

        // ── Header ─────────────────────────────────
        string status = isPlaying
            ? "<color=#33E64D>PLAYING</color>"
            : "<color=#B0B0B0>EDIT</color>";
        var headerStyle = new GUIStyle(EditorStyles.boldLabel) { richText = true };
        EditorGUILayout.LabelField($"Time Scale — {status}", headerStyle);

        if (_forceOverride && isPlaying)
        {
            var warn = new GUIStyle(EditorStyles.miniLabel)
            {
                normal = { textColor = new Color(1f, 0.6f, 0.1f) }
            };
            EditorGUILayout.LabelField("Lock Active — game-code changes ignored", warn);
        }

        EditorGUILayout.Space(4f);

        float prev = _sliderValue;

        // Slider and presets are always interactive so the user can
        // pre-configure the speed before entering Play Mode.
        {
            // ── Slider ─────────────────────────────
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("Speed");

            _sliderValue = EditorGUILayout.Slider(_sliderValue, MIN_VAL, MAX_VAL);

            // Snap to 1.0 near center
            if (Mathf.Abs(_sliderValue - DEFAULT) < 0.05f &&
                Mathf.Abs(prev - DEFAULT) > 0.05f)
                _sliderValue = DEFAULT;

            EditorGUILayout.LabelField(FormatSpeed(_sliderValue), GUILayout.Width(32));
            EditorGUILayout.EndHorizontal();

            // ── Presets ─────────────────────────────
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            for (int i = 0; i < PRESETS.Length; i++)
            {
                bool on = Mathf.Approximately(_sliderValue, PRESETS[i]);
                var sty = on ? EditorStyles.miniButtonMid : EditorStyles.miniButton;
                if (GUILayout.Button(PLABELS[i], sty))
                    _sliderValue = PRESETS[i];
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(2f);

            // ── Lock toggle ────────────────────────
            _forceOverride = EditorGUILayout.ToggleLeft(
                "Lock (force override — ignore game-code changes)",
                _forceOverride);
        }

        // ── Apply + persist ────────────────────────
        if (GUI.changed)
        {
            if (isPlaying)
            {
                if (_forceOverride || !Mathf.Approximately(_sliderValue, _prevValueForApply))
                    Time.timeScale = _sliderValue;
            }
            SavePrefs();
        }

        _prevValueForApply = _sliderValue;
    }

    // ── Persistence ────────────────────────────────

    private static void LoadPrefs()
    {
        _sliderValue   = EditorPrefs.GetFloat(PREF_VALUE, DEFAULT);
        _forceOverride = EditorPrefs.GetBool(PREF_OVERRIDE, false);
        if (_sliderValue < MIN_VAL || _sliderValue > MAX_VAL)
            _sliderValue = DEFAULT;
    }

    private static void SavePrefs()
    {
        EditorPrefs.SetFloat(PREF_VALUE, _sliderValue);
        EditorPrefs.SetBool(PREF_OVERRIDE, _forceOverride);
    }

    // ── Helpers ────────────────────────────────────

    private static string FormatSpeed(float v)
    {
        if (Mathf.Approximately(v, 0f))    return "0x";
        if (Mathf.Approximately(v, 0.25f)) return "¼x";
        if (Mathf.Approximately(v, 0.5f))  return "½x";
        if (Mathf.Approximately(v, 1f))    return "1x";
        return $"{v:F1}x";
    }
}
