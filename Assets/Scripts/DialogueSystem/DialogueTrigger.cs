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
        _player.LockControls(this);
        dialogueManager.OnDialogueEnd += ReleasePlayer;
    }

    private void OnDestroy() => ReleasePlayer(); // removed in the middle of the dialogue

    private void ReleasePlayer()
    {
        if (dialogueManager != null) dialogueManager.OnDialogueEnd -= ReleasePlayer;
        if (_player != null) _player.UnlockControls(this);
        _player = null;
    }
}
