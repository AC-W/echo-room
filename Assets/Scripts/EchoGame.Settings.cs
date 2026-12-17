using UnityEngine;

// The settings page (3 on the title menu): voice sensitivity, how often your voice pulses, and whether the monster and the cat are in the game.
// Choices are saved between runs. Self-test runs always have the monster and the cat.
public partial class EchoGame
{
    const float DefaultMicSensitivity = 11f, MinMicSensitivity = 0.25f, MaxMicSensitivity = 16f;
    const float DefaultVoicePulseInterval = 1f, MinVoicePulseInterval = 0.2f, MaxVoicePulseInterval = 3f, VoicePulseStep = 0.1f;
    const int SettingsRows = 4;

    static bool SelfTestRun => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-selftest") >= 0;

    static float SavedMicSensitivity
    {
        get => Mathf.Clamp(PlayerPrefs.GetFloat("micSensitivity", DefaultMicSensitivity), MinMicSensitivity, MaxMicSensitivity);
        set { PlayerPrefs.SetFloat("micSensitivity", Mathf.Clamp(value, MinMicSensitivity, MaxMicSensitivity)); PlayerPrefs.Save(); }
    }

    static float SavedVoicePulseInterval
    {
        get => Mathf.Clamp(PlayerPrefs.GetFloat("voicePulseInterval", DefaultVoicePulseInterval), MinVoicePulseInterval, MaxVoicePulseInterval);
        set { PlayerPrefs.SetFloat("voicePulseInterval", Mathf.Clamp(Mathf.Round(value / VoicePulseStep) * VoicePulseStep, MinVoicePulseInterval, MaxVoicePulseInterval)); PlayerPrefs.Save(); }
    }

    static bool MonsterEnabled
    {
        get => SelfTestRun || PlayerPrefs.GetInt("monsterEnabled", 1) == 1;
        set { PlayerPrefs.SetInt("monsterEnabled", value ? 1 : 0); PlayerPrefs.Save(); }
    }

    static bool CatEnabled
    {
        get => SelfTestRun || PlayerPrefs.GetInt("catEnabled", 1) == 1;
        set { PlayerPrefs.SetInt("catEnabled", value ? 1 : 0); PlayerPrefs.Save(); }
    }

    bool inSettings;
    int settingsRow;
    float settingsMicShown;

    void OpenSettings()
    {
        inSettings = true;
        settingsRow = 0;
        micSensitivity = SavedMicSensitivity;
        voicePulseInterval = SavedVoicePulseInterval;
        if (!micOk) StartMic();   // so the meter can show your voice while you tune it
    }

    /// While the settings page is open: ↑↓ pick a row, ←→ (or Enter) change it, Esc / Backspace / Tab go back.
    void UpdateSettings()
    {
        if (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Tab)) { inSettings = false; return; }
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) settingsRow = (settingsRow + SettingsRows - 1) % SettingsRows;
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) settingsRow = (settingsRow + 1) % SettingsRows;
        bool left = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.Minus);
        bool right = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.Equals);
        bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
        switch (settingsRow)
        {
            case 0:
                if (left) SavedMicSensitivity = SavedMicSensitivity / 1.25f;
                if (right) SavedMicSensitivity = SavedMicSensitivity * 1.25f;
                micSensitivity = SavedMicSensitivity;
                break;
            case 1:
                if (left) SavedVoicePulseInterval = SavedVoicePulseInterval - VoicePulseStep;
                if (right) SavedVoicePulseInterval = SavedVoicePulseInterval + VoicePulseStep;
                voicePulseInterval = SavedVoicePulseInterval;
                break;
            case 2:
                if (left || right || enter) MonsterEnabled = !MonsterEnabled;
                break;
            case 3:
                if (left || right || enter) CatEnabled = !CatEnabled;
                break;
        }

        // Live meter: how loud your voice counts at this sensitivity (100% = full volume)
        float level = micOk ? ReadMicLevel() : 0f;
        float target = Mathf.Clamp01(level * micSensitivity / FullVolumeRms);
        settingsMicShown = target > settingsMicShown ? target : Mathf.MoveTowards(settingsMicShown, target, Time.deltaTime * 0.8f);
    }

    void OnGUISettings()
    {
        var old = GUI.color;
        var title = new GUIStyle(textStyle) { fontSize = 48 };
        title.normal.textColor = Gray(0.75f, 0.88f, 1f, 0.9f);
        GUI.Label(new Rect(0, Screen.height * 0.18f, Screen.width, 80), "S E T T I N G S", title);

        var item = new GUIStyle(textStyle) { fontSize = 28 };
        string[] rows =
        {
            $"Voice sensitivity    ‹  x{micSensitivity:0.0}  ›",
            $"Voice pulse every    ‹  {voicePulseInterval:0.0} s  ›",
            $"Monster    ‹  {(MonsterEnabled ? "on" : "off")}  ›",
            $"Cat    ‹  {(CatEnabled ? "on" : "off")}  ›",
        };
        float y0 = Screen.height * 0.36f;
        for (int i = 0; i < rows.Length; i++)
        {
            bool sel = i == settingsRow;
            item.normal.textColor = sel ? Gray(1f, 0.95f, 0.8f, 1f) : Gray(0.7f, 0.85f, 1f, 0.6f);
            GUI.Label(new Rect(0, y0 + i * 60, Screen.width, 50), (sel ? "›  " : "") + rows[i] + (sel ? "  ‹" : ""), item);
            if (i == 0) { DrawSettingsMeter(y0 + 50); y0 += 50; }   // the meter sits under the sensitivity row
        }

        var hint = new GUIStyle(textStyle) { fontSize = 18 };
        hint.normal.textColor = Gray(1f, 1f, 1f, 0.4f);
        GUI.Label(new Rect(0, Screen.height * 0.78f, Screen.width, 40),
            "↑ ↓ choose   •   ← → change   •   Esc / Backspace back   •   saved automatically", hint);
        GUI.color = old;
    }

    void DrawSettingsMeter(float y)
    {
        float bw = 360, bh = 8, bx = (Screen.width - bw) / 2;
        var old = GUI.color;
        GUI.color = Gray(1, 1, 1, 0.12f);
        GUI.DrawTexture(new Rect(bx, y, bw, bh), Texture2D.whiteTexture);
        GUI.color = Gray(0.55f, 0.85f, 1f, 0.75f);
        GUI.DrawTexture(new Rect(bx, y, bw * settingsMicShown, bh), Texture2D.whiteTexture);
        GUI.color = old;
        var small = new GUIStyle(promptStyle) { fontSize = 14 };
        small.normal.textColor = Gray(1f, 1f, 1f, 0.4f);
        GUI.Label(new Rect(0, y + 10, Screen.width, 20),
            micOk ? $"talk to test   •   your voice {settingsMicShown * 100f:0}%" : "no microphone found", small);
    }
}
