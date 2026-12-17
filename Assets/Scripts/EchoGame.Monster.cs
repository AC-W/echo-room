using System.Collections.Generic;
using UnityEngine;

// The monster's side of the game: spawning it, and what happens when it catches you (or you get out).
public partial class EchoGame
{
    public const float SoundRange = RangeAtFullVolume;
    Monster monster;
    public Transform PlayerBody => body != null ? body.transform : null;
    public Vector3 PlayerHead => head.position;
    public bool PlayerCaught => caughtUntil > 0f;
    void SpawnMonster(Vector3 pos, float yawDeg)
    {
        var go = new GameObject("Monster");
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0, yawDeg, 0);
        var cc = go.AddComponent<CharacterController>();
        cc.radius = 0.28f;
        cc.height = 1.7f;                       // shorter than it looks: it stoops under door frames
        cc.center = new Vector3(0, 0.85f, 0);
        cc.stepOffset = 0.3f;
        cc.minMoveDistance = 0f;
        monster = go.AddComponent<Monster>();
        // Dark, and only shows up when a sound reaches it from close by (never by its own sounds)
        var mat = Tinted(Gray(0.55f, 0.2f, 0.18f));
        mat.SetFloat("_EchoStealth", 1f);
        mat.SetFloat("_EchoReach", 0.6f);
        monster.Init(this, mat);
    }

    // ------------------------------------------------------------------ caught

    float caughtUntil;
    public int timesCaught;

    public void Caught()
    {
        if (Time.time < caughtUntil) return;
        timesCaught++;
        caughtUntil = Time.time + 3.5f;
        if (held != null) Release(Vector3.zero);
        PlaySfx(monster.ScreamClip, head.position + head.forward * 0.5f, 1f, 0f);
        MakeSound(Feet, 1f, 1.4f, 3f, true, false);   // everything flares up for one last look
        shakeUntil = Time.time + 1.2f;
    }

    /// True while you're caught (controls are off). Afterwards you wake up back at the start.
    bool UpdateCaught()
    {
        if (caughtUntil == 0f) return false;
        if (Time.time < caughtUntil)
        {
            head.localPosition = new Vector3(0, 1.6f, 0) + Random.insideUnitSphere * (Time.time < shakeUntil ? 0.05f : 0f);
            return true;
        }
        caughtUntil = 0f;
        Teleport(new Vector3(-5.5f, 0.05f, -5.3f), 0f, 0f);
        monster.ResetToCorner();
        stamina = 1f;
        return false;
    }

    // ------------------------------------------------------------------ escape (the win)

    float OutsideX = 9.4f;         // past the way out's outer face (set when the building is built)
    float escapedAt;
    public bool Escaped => escapedAt > 0f;

    /// True once you've made it out through the front door. R plays again.
    bool UpdateEscape()
    {
        if (Mode != "house") return false;   // the meadow has no way out (and needs none)
        if (!Escaped)
        {
            if (body.transform.position.x < OutsideX || PlayerCaught) return false;
            escapedAt = Time.time;
            if (monster != null) monster.enabled = false;   // it stays inside
            if (held != null) Release(Vector3.zero);
            Debug.Log($"[Game] escaped after {Time.time - startTime:0} s (caught {timesCaught}x)");
            return true;
        }
        if (Input.GetKeyDown(KeyCode.R)) PlayAgain();
        return true;
    }

    /// Switch worlds (or back to the title menu with null) by rebuilding the scene.
    void GoTo(string mode)
    {
        Mode = mode;
        Microphone.End(null);
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    void OnGUIMenu()
    {
        var old = GUI.color;
        var title = new GUIStyle(textStyle) { fontSize = 64 };
        title.normal.textColor = Gray(0.75f, 0.88f, 1f, 0.9f);
        GUI.Label(new Rect(0, Screen.height * 0.25f, Screen.width, 100), "E  C  H  O", title);
        var item = new GUIStyle(textStyle) { fontSize = 28 };
        item.normal.textColor = Gray(0.7f, 0.85f, 1f, 0.95f);
        GUI.Label(new Rect(0, Screen.height * 0.45f, Screen.width, 50), "1    The House   —   something in the dark hunts by sound", item);
        item.normal.textColor = Gray(1f, 0.9f, 0.72f, 0.95f);
        GUI.Label(new Rect(0, Screen.height * 0.45f + 60, Screen.width, 50), "2    The Meadow   —   a quiet walk under the stars", item);
        item.normal.textColor = Gray(0.8f, 0.8f, 0.8f, 0.85f);
        GUI.Label(new Rect(0, Screen.height * 0.45f + 120, Screen.width, 50), "3    Settings   —   voice sensitivity, monster, cat", item);
        GUI.Label(new Rect(0, Screen.height * 0.45f + 180, Screen.width, 50), "4    Co-op   —   play together over the network", item);
        var hint = new GUIStyle(textStyle) { fontSize = 18 };
        hint.normal.textColor = Gray(1f, 1f, 1f, 0.4f);
        GUI.Label(new Rect(0, Screen.height * 0.8f, Screen.width, 40), "press 1, 2, 3 or 4   •   Tab comes back here   •   Esc quits", hint);
        GUI.color = old;
    }

    void PlayAgain()
    {
        restarts++;
        Microphone.End(null);
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    void OnGUIEscape()
    {
        if (!Escaped) return;
        float t = Time.time - escapedAt;
        var old = GUI.color;
        GUI.color = Gray(0.85f, 0.9f, 1f, Mathf.Clamp01(t / 2f));
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;
        textStyle.normal.textColor = Gray(0.05f, 0.08f, 0.12f, Mathf.Clamp01((t - 1f) / 1f));
        GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, Screen.height * 0.4f),
            $"You got out.\n\n{(int)(escapedAt - startTime) / 60}:{(int)(escapedAt - startTime) % 60:00}   ·   caught {timesCaught}x\n\nR to play again   ·   Esc to quit", textStyle);
    }

    void OnGUICaught()
    {
        if (caughtUntil == 0f) return;
        float t = 3.5f - (caughtUntil - Time.time);
        var old = GUI.color;
        GUI.color = Gray(0.5f, 0f, 0f, Mathf.Clamp01(t / 1.5f) * 0.85f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;
        textStyle.normal.textColor = Gray(1f, 0.85f, 0.85f, Mathf.Clamp01((t - 0.4f) / 0.6f));
        GUI.Label(new Rect(0, Screen.height * 0.42f, Screen.width, 80), "It found you.", textStyle);
    }
}
