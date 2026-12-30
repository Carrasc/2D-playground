using UnityEngine;
using UnityEngine.EventSystems;

/// Base of the menu screens: fades in and out, holds the focus, and ignores input for a moment
/// after opening so a button the player was still mashing in the fight does not choose anything.
[RequireComponent(typeof(CanvasGroup))]
public abstract class UIScreen : MonoBehaviour
{
    [SerializeField] private MenuEntry first;
    [SerializeField] private float fadeIn = 0.15f, fadeOut = 0.12f, delay = 0f, inputDelay = 0.12f;

    protected GameUI ui;
    private CanvasGroup group;
    private MenuEntry last;
    private float time;

    public bool IsOpen { get; private set; }
    public bool AcceptsInput => IsOpen && time >= delay + inputDelay;

    public void Init(GameUI owner)
    {
        ui = owner; group = GetComponent<CanvasGroup>();
        group.alpha = 0f; group.interactable = group.blocksRaycasts = false;
        OnInit();
        gameObject.SetActive(false);
    }

    protected virtual void OnInit() { }
    protected virtual void OnOpen() { }

    public void Open()
    {
        IsOpen = true; time = 0f; last = null;
        gameObject.SetActive(true);
        OnOpen();
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        group.interactable = group.blocksRaycasts = false;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    protected virtual void Update()
    {
        time += PixelCanvas.DeltaTime;
        if (!IsOpen)
        {
            group.alpha = Mathf.MoveTowards(group.alpha, 0f, PixelCanvas.DeltaTime / fadeOut);
            if (group.alpha <= 0f) gameObject.SetActive(false);
            return;
        }
        if (time > delay) group.alpha = Mathf.MoveTowards(group.alpha, 1f, PixelCanvas.DeltaTime / fadeIn);
        if (!AcceptsInput || EventSystem.current == null) return;
        if (!group.interactable) group.interactable = group.blocksRaycasts = true;

        // Never lose the focus, for example after a click on the background
        GameObject selected = EventSystem.current.currentSelectedGameObject;
        MenuEntry item = selected != null ? selected.GetComponent<MenuEntry>() : null;
        if (item != null && item.transform.IsChildOf(transform)) last = item;
        else
        {
            // The usual first item can be hidden, like the middle card when only one upgrade is left
            MenuEntry next = last != null && last.IsActive() ? last : first.IsActive() ? first : GetComponentInChildren<MenuEntry>();
            if (next != null) EventSystem.current.SetSelectedGameObject(next.gameObject);
        }
    }

    protected void Lock() { group.interactable = group.blocksRaycasts = false; time = float.MinValue; }
}
