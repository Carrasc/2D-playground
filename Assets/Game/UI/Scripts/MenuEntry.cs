using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Something in a menu that can be focused and activated by keyboard, gamepad or mouse.
/// There is one focus only: moving the mouse over an item focuses it too.
public class MenuEntry : Selectable, ISubmitHandler, IPointerClickHandler, IPointerMoveHandler
{
    public event Action<MenuEntry> Activated;
    public event Action<int> Adjusted;      // left or right pressed on an item that holds a value

    protected float focus;                  // 0 to 1, animated
    private bool focused;

    public override void OnSelect(BaseEventData e) { base.OnSelect(e); focused = true; }
    public override void OnDeselect(BaseEventData e) { base.OnDeselect(e); focused = false; }
    public void OnSubmit(BaseEventData e) { Activate(); }

    public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Activate(); }
    public void OnPointerMove(PointerEventData e)
    {
        if (!focused && IsInteractable() && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
    }

    public override void OnMove(AxisEventData e)
    {
        bool sideways = e.moveDir == MoveDirection.Left || e.moveDir == MoveDirection.Right;
        if (Adjusted != null && sideways && IsInteractable()) Adjusted(e.moveDir == MoveDirection.Left ? -1 : 1);
        else base.OnMove(e);
    }

    private void Activate() { if (IsActive() && IsInteractable()) Activated?.Invoke(this); }

    protected override void OnEnable() { base.OnEnable(); focused = false; focus = 0f; if (Application.isPlaying) Refresh(); }

    protected virtual void Update()
    {
        if (!Application.isPlaying) return;
        float target = focused ? 1f : 0f;
        if (focus == target) return;
        focus = Mathf.MoveTowards(focus, target, PixelCanvas.DeltaTime / 0.13f);
        Refresh();
    }

    protected virtual void Refresh() { }
}
