using DG.Tweening;
using UnityEngine;

/// <summary>The classic: the whole screen fades to one color and back.</summary>
public class FadeTransition : TransitionEffect
{
    [Tooltip("Group of the image that fills the screen. The color is set in the image.")]
    [SerializeField] private CanvasGroup overlay;

    public override void CoverInstantly()
    {
        overlay.DOKill();
        overlay.alpha = 1f;
    }

    public override Tween Cover(float duration) => Fade(1f, duration);

    public override Tween Reveal(float duration) => Fade(0f, duration);

    private Tween Fade(float alpha, float duration)
    {
        overlay.DOKill();
        return overlay.DOFade(alpha, duration);
    }
}
