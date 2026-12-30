using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.OnScreen;

/// <summary>
/// Stick for the thumb. Pretends to be the left stick of a gamepad, so everything that listens to the action
/// 'Player/Move' works with it without knowing that it exists.
/// <br/>The stick jumps to the place where the finger touches the area and goes back to its corner afterwards,
/// so nobody has to look for it while playing.
/// <br/>Sits on the canvas of the prefab 'Canvas - TouchStick', which is created by <see cref="TouchControls"/>.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class TouchStick : OnScreenControl, IInitializePotentialDragHandler, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [InputControl(layout = "Vector2")]
    [SerializeField] private string stickPath = "<Gamepad>/leftStick";

    [Tooltip("The part that stays under the thumb. Anchored to the lower left corner of the screen.")]
    [SerializeField] private RectTransform background;
    [Tooltip("The part that moves. Child of the background.")]
    [SerializeField] private RectTransform handle;
    [Tooltip("How far the handle can be moved, in units of the canvas (1080 = height of the screen).")]
    [SerializeField, Min(1f)] private float range = 110f;

    private RectTransform _canvas;
    private CanvasGroup _group;
    private Vector2 _restPosition;
    private int? _finger; // the one that moves the stick, all others are ignored

    protected override string controlPathInternal
    {
        get => stickPath;
        set => stickPath = value;
    }

    private void Awake()
    {
        _canvas = (RectTransform)transform;
        _group = GetComponent<CanvasGroup>();
        _restPosition = background.anchoredPosition;
    }

    /// <summary>Hidden = also not touchable, and the player stops.</summary>
    public void SetVisible(bool visible)
    {
        if (_group.blocksRaycasts == visible) return;

        _group.alpha = visible ? 1f : 0f;
        _group.blocksRaycasts = visible;
        if (!visible) Release();
    }

    // Otherwise the stick would ignore the first few pixels of every movement.
    public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (_finger != null) return;
        _finger = eventData.pointerId;

        // Never partly outside of the screen.
        var halfSize = background.rect.size * 0.5f;
        background.anchoredPosition = Vector2.Max(ToCanvas(eventData), halfSize);
        Move(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (_finger == eventData.pointerId) Move(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (_finger == eventData.pointerId) Release();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) Release(); // a call comes in: nobody tells us that the finger is gone
    }

    private void Move(PointerEventData eventData)
    {
        var offset = Vector2.ClampMagnitude(ToCanvas(eventData) - background.anchoredPosition, range);
        handle.anchoredPosition = offset;
        SendValueToControl(offset / range);
    }

    private void Release()
    {
        if (_finger == null) return;
        _finger = null;

        background.anchoredPosition = _restPosition;
        handle.anchoredPosition = Vector2.zero;
        SendValueToControl(Vector2.zero);
    }

    /// <summary>Position of the finger in units of the canvas, (0, 0) = lower left corner of the screen.</summary>
    private Vector2 ToCanvas(PointerEventData eventData)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, eventData.position,
            eventData.pressEventCamera, out var point);
        return point - _canvas.rect.min;
    }
}
