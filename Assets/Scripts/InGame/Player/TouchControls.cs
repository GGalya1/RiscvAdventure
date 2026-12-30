using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using Application = UnityEngine.Device.Application; // also right in the simulator view of the editor

/// <summary>
/// Gives the player a <see cref="TouchStick"/> on phones and tablets. On a PC it does nothing at all.
/// <br/>Sits on the player, so every scene with a player has it automatically.
/// </summary>
[RequireComponent(typeof(PlayerMovement))]
public class TouchControls : MonoBehaviour
{
    [SerializeField] private TouchStick stickPrefab;

    private PlayerMovement _movement;
    private TouchStick _stick;

    private void Start()
    {
        if (!Application.isMobilePlatform)
        {
            enabled = false;
            return;
        }

        _movement = GetComponent<PlayerMovement>();
        _stick = Instantiate(stickPrefab);

        // Without it nobody tells the stick about touches. Scenes with buttons have one already.
        if (EventSystem.current == null)
        {
            _ = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
    }

    // During dialogues the stick would only be in the way.
    private void Update() => _stick.SetVisible(_movement.ControlsEnabled);
}
