using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// The menu of the walkable scenes: same look as in the levels, but without everything that belongs to a level
/// (<see cref="LevelManager"/> needs a dialogue, stars and a next level).
/// <br/>The player stands still while the menu is open.
/// </summary>
[RequireComponent(typeof(MenuAnimationManager))]
public class WorldMenu : MonoBehaviour
{
    [SerializeField] private PlayerMovement player;

    private MenuAnimationManager _animations;

    private void Awake() => _animations = GetComponent<MenuAnimationManager>();

    // The methods below are called by the buttons in the prefab.

    public void Open()
    {
        player.LockControls(this);
        _animations.ShowLevelPanel();
    }

    public void Close()
    {
        _animations.HideLevelPanel();
        player.UnlockControls(this);

        // Otherwise the last button stays selected and Enter or the gamepad would press it while walking around.
        EventSystem.current.SetSelectedGameObject(null);
    }

    /// <summary>The player stays locked: the menu is open until the screen is dark.</summary>
    public void LoadMainMenu() => SceneTransition.Load(GameConstants.MainMenuSceneIndex);
}
