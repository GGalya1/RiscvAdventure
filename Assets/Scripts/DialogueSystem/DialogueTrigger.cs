using UnityEngine;

/// <summary>
/// Starts a dialogue when the player walks into the trigger. The player can't move until it is over.
/// <br/>Starts again when the player leaves the area and comes back.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class DialogueTrigger : MonoBehaviour
{
    [SerializeField] private DialogueGraph dialogue;
    [Tooltip("The one in the prefab 'Canvas - Dialogue' of this scene.")]
    [SerializeField] private DialogueManager dialogueManager;

    private PlayerMovement _player; // only set while talking

    private void OnTriggerEnter(Collider other)
    {
        if (_player != null || !other.TryGetComponent<PlayerMovement>(out var player)) return;

        if (dialogueManager == null)
        {
            Debug.LogError("DialogueTrigger: assign the DialogueManager of the scene in the inspector.", this);
            return;
        }

        if (!dialogueManager.StartDialogue(dialogue)) return;

        _player = player;
        _player.ControlsEnabled = false;
        dialogueManager.OnDialogueEnd += ReleasePlayer;
    }

    private void OnDestroy()
    {
        if (dialogueManager != null) dialogueManager.OnDialogueEnd -= ReleasePlayer;
    }

    private void ReleasePlayer()
    {
        dialogueManager.OnDialogueEnd -= ReleasePlayer;
        _player.ControlsEnabled = true;
        _player = null;
    }
}
