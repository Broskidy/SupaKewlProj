using UnityEngine;
using UnityEngine.SceneManagement;

// Plays the battle music when the battle scene loads. It sets itself up,
// so there is nothing to add to the scene. The track is
// Assets/Resources/Music/offbeat_theme and is timed to 150 BPM with its
// first beat 0.2 seconds in, to line up with the attack chart.
public static class OffbeatMusic
{
    public const string BattleScene = "offbeat3.1";
    public const string ClipPath = "Music/offbeat_theme";
    public const float Volume = 0.8f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != BattleScene)
            return;

        AudioClip clip = Resources.Load<AudioClip>(ClipPath);

        if (clip == null)
        {
            Debug.LogWarning("Battle music not found: " + ClipPath);
            return;
        }

        // Lives in the battle scene, so it stops when the scene unloads.
        GameObject holder = new GameObject("BattleMusic");
        AudioSource source = holder.AddComponent<AudioSource>();

        source.clip = clip;
        source.volume = Volume;
        source.loop = false;
        source.spatialBlend = 0f;
        source.playOnAwake = false;
        source.Play();
    }
}
