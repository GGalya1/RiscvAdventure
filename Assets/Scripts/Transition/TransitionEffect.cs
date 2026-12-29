using DG.Tweening;
using UnityEngine;

/// <summary>
/// How the screen gets covered and revealed. <see cref="SceneTransition"/> decides when.
/// <br/>For a new look: derive from this class, put the component into the prefab Resources/SceneTransition and
/// assign it there. Nothing else in the project has to change.
/// </summary>
public abstract class TransitionEffect : MonoBehaviour
{
    /// <summary>Covers the screen without animation (first frame of the game).</summary>
    public abstract void CoverInstantly();

    /// <summary>Covers the screen completely. May be called while <see cref="Reveal"/> is still running.</summary>
    public abstract Tween Cover(float duration);

    /// <summary>Makes the scene visible again.</summary>
    public abstract Tween Reveal(float duration);
}
