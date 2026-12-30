using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hidden entrance to the unfinished walkable scenes: the adventure button in the main menu becomes active after
/// enough clicks on the sign "Pre-Release Version". Stays active after a restart of the game.
/// </summary>
public class AdventureMode : MonoBehaviour
{
    [SerializeField] private Button adventureButton;
    [Tooltip("Hidden as soon as the button is active.")]
    [SerializeField] private GameObject comingSoonBanner;

    [SerializeField, Min(1)] private int clicksNeeded = 12;
    [Tooltip("Has to be in the scene list of the build.")]
    [SerializeField] private string firstScene = "DungeonEntrances";

    private int _clicks;

    private void Awake()
    {
        if (PlayerPrefs.GetInt(GameConstants.AdventureUnlockedKey, 0) == 1) Unlock();
    }

    /// <summary>Called by the sign "Pre-Release Version".</summary>
    public void CountClick()
    {
        if (SfxManager.Instance != null) SfxManager.Instance.PlayButtonClick();

        _clicks++;
        if (_clicks != clicksNeeded) return;

        PlayerPrefs.SetInt(GameConstants.AdventureUnlockedKey, 1);
        PlayerPrefs.Save();
        Unlock();
    }

    /// <summary>Called by the button in the adventure panel.</summary>
    public void StartAdventure() => SceneTransition.Load(firstScene);

    private void Unlock()
    {
        adventureButton.interactable = true;
        comingSoonBanner.SetActive(false);
    }
}
