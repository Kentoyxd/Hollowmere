using UnityEngine;

/// <summary>Plays sound effects, unit voices and adaptive music from audio files.</summary>
public partial class Hollowmere
{
    readonly AudioSource[] tracks = new AudioSource[3];
    float battleUntil, nextVoice;

    void Sfx(string n, float db = 0f)
    {
        if (n == "hit" || n == "rifle" || n == "boom" || n == "orb") battleUntil = Time.unscaledTime + 7f;
        if ((n == "select" || n == "order") && sel.Count > 0 && sel[0].isu && sel[0].team == 0 && Time.unscaledTime > nextVoice)
        {
            nextVoice = Time.unscaledTime + 0.6f;
            string t = sel[0].type;
            float pitch = t == "sorceress" || t == "priest" ? 1.55f : t == "footman" || t == "mortar" ? 0.8f : t == "gryphon" || t == "dragonhawk" ? 0.65f : 1f;
            Play(n == "select" ? "voxSelect" : "voxOrder", -5f, pitch);
        }
        Play(n, db, Rnd(.9f, 1.1f));
    }

    void Play(string n, float db, float pitch)
    {
        AudioClip clip; if (pool == null || !snd.TryGetValue(n, out clip)) return;
        float now = Time.unscaledTime * 1000f, last; int gap; if (!GAP.TryGetValue(n, out gap)) gap = 50;
        if (lastSnd.TryGetValue(n, out last) && now - last < gap) return; lastSnd[n] = now;
        var s = pool[poolI]; poolI = (poolI + 1) % pool.Length; s.clip = clip;
        s.volume = Mathf.Clamp01(Mathf.Pow(10f, db / 20f) * sfxVol * masterVol * (muteAll ? 0f : 1f)); s.pitch = pitch; s.Play();
    }

    // All audio comes from files. Replace any file with your own, keeping its name.
    void SynthAll()
    {
        foreach (var clip in Resources.LoadAll<AudioClip>("HollowmereSfx")) snd[clip.name] = clip;
        if (snd.Count == 0) Debug.LogWarning("[Hollowmere] No sounds found in Resources/HollowmereSfx.");
    }

    void StartMusic()
    {
        var names = new[] { "menu", "peace", "battle" };
        for (int k = 0; k < names.Length; k++)
        {
            var clip = Resources.Load<AudioClip>("HollowmereMusic/" + names[k]);
            if (clip == null) { Debug.LogWarning("[Hollowmere] Missing music: " + names[k]); continue; }
            var src = k == 0 ? music : gameObject.AddComponent<AudioSource>();
            src.clip = clip; src.loop = true; src.volume = 0f; src.Play(); tracks[k] = src;
        }
    }

    void UpdateMusic()
    {
        int want = inMenu ? 0 : Time.unscaledTime < battleUntil ? 2 : 1;
        float full = musicVol * masterVol * (muteAll ? 0f : 1f) * 0.6f;
        for (int k = 0; k < tracks.Length; k++)
            if (tracks[k] != null)
                tracks[k].volume = Mathf.MoveTowards(tracks[k].volume, k == want ? full : 0f, Time.unscaledDeltaTime * 0.4f);
    }
}