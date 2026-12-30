using System;
using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The only way to change the scene: covers the screen, loads, reveals the new scene. Also fades the music.
/// <br/>Creates itself at the start of the game from the prefab Resources/SceneTransition and survives loading, so
/// scenes need no set-up. The look is up to the <see cref="TransitionEffect"/> in that prefab.
/// </summary>
public class SceneTransition : MonoBehaviour
{
    private const string PrefabPath = "SceneTransition"; // in a Resources folder

    [SerializeField] private TransitionEffect effect;
    [Tooltip("Blocks all clicks during the transition.")]
    [SerializeField] private CanvasGroup inputBlocker;
    [SerializeField, Min(0f)] private float duration = 0.5f;
    [Tooltip("The screen stays covered this long after loading, hides the hiccup of the first frames.")]
    [SerializeField, Min(0f)] private float revealDelay = 0.2f;

    private static SceneTransition s_instance;

    private bool _isLoading;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        var prefab = Resources.Load<SceneTransition>(PrefabPath);
        if (prefab == null)
        {
            Debug.LogError($"SceneTransition: the prefab Resources/{PrefabPath} is missing.");
            return;
        }

        s_instance = Instantiate(prefab);
        s_instance.name = prefab.name;
        DontDestroyOnLoad(s_instance.gameObject);
    }

    /// <summary>Changes to the scene with this index in the scene list of the build.</summary>
    /// <returns>False if nothing happens: already loading, or the scene is not in the list.</returns>
    public static bool Load(int buildIndex) =>
        TryStart(Application.CanStreamedLevelBeLoaded(buildIndex), buildIndex.ToString(),
            () => SceneManager.LoadSceneAsync(buildIndex));

    /// <summary>Changes to the scene with this name.</summary>
    /// <returns>False if nothing happens: already loading, or the scene is not in the list.</returns>
    public static bool Load(string sceneName) =>
        TryStart(Application.CanStreamedLevelBeLoaded(sceneName), sceneName,
            () => SceneManager.LoadSceneAsync(sceneName));

    private static bool TryStart(bool canBeLoaded, string scene, Func<AsyncOperation> load)
    {
        if (s_instance == null || s_instance._isLoading) return false;

        if (!canBeLoaded)
        {
            Debug.LogError($"SceneTransition: scene '{scene}' is not in the scene list (File > Build Profiles).");
            return false;
        }

        s_instance.StopAllCoroutines(); // the previous scene may still be fading in
        s_instance.StartCoroutine(s_instance.LoadRoutine(load));
        return true;
    }

    private void Awake()
    {
        effect.CoverInstantly();
        inputBlocker.blocksRaycasts = true;
    }

    private void Start() => StartCoroutine(RevealRoutine());

    private IEnumerator LoadRoutine(Func<AsyncOperation> load)
    {
        _isLoading = true;
        inputBlocker.blocksRaycasts = true;
        MusicManager.Instance?.FadeToSilence(duration);

        // SetUpdate(true): has to work while the game is paused, too.
        yield return effect.Cover(duration).SetUpdate(true).WaitForCompletion();
        yield return load();

        _isLoading = false;
        yield return RevealRoutine();
    }

    private IEnumerator RevealRoutine()
    {
        MusicManager.Instance?.PlayForCurrentScene(duration);

        yield return new WaitForSecondsRealtime(revealDelay);
        yield return effect.Reveal(duration).SetUpdate(true).WaitForCompletion();
        inputBlocker.blocksRaycasts = false;
    }
}
