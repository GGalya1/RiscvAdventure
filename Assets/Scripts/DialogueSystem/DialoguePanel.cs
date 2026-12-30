using DG.Tweening;
using UnityEngine;

/// <summary>
/// Shows the dialogue window while a dialogue is running. For scenes without the level UI, there
/// <see cref="BeginnOfLevelAnimationManager"/> does this.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class DialoguePanel : MonoBehaviour
{
    [SerializeField] private DialogueManager dialogueManager;
    [SerializeField, Min(0f)] private float fadeTime = 0.3f;

    private CanvasGroup _group;

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        SetClickable(false);

        dialogueManager.OnDialogueBegin += Show;
        dialogueManager.OnDialogueEnd += Hide;
    }

    private void OnDestroy()
    {
        _group.DOKill();
        if (dialogueManager == null) return;
        dialogueManager.OnDialogueBegin -= Show;
        dialogueManager.OnDialogueEnd -= Hide;
    }

    private void Show() => Fade(true);

    private void Hide() => Fade(false);

    private void Fade(bool visible)
    {
        SetClickable(visible);
        _group.DOKill();
        _group.DOFade(visible ? 1f : 0f, fadeTime).SetUpdate(true);
    }

    private void SetClickable(bool clickable)
    {
        _group.interactable = clickable;
        _group.blocksRaycasts = clickable;
    }
}
