using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class CreditsMemberCard : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
{
    private CreditsUI _owner;
    private int _slotKey;
    private bool _isSelected;
    private bool _isHovered;

    public Selectable SelectableTarget { get; private set; }
    public bool IsFocused => _isSelected || _isHovered;

    public void Bind(CreditsUI owner, int slotKey, Selectable selectable)
    {
        _owner = owner;
        _slotKey = slotKey;
        SelectableTarget = selectable;
        _isSelected = EventSystem.current != null &&
                      EventSystem.current.currentSelectedGameObject == gameObject &&
                      gameObject.activeInHierarchy;
        _isHovered = false;
    }

    public void ResetFocusState()
    {
        _isSelected = false;
        _isHovered = false;
    }

    public void OnSelect(BaseEventData eventData)
    {
        _isSelected = true;
        NotifyOwner();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        _isSelected = false;
        NotifyOwner();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _isHovered = true;
        NotifyOwner();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _isHovered = false;
        NotifyOwner();
    }

    private void OnDisable()
    {
        _isSelected = false;
        _isHovered = false;
    }

    private void NotifyOwner()
    {
        if (_owner != null)
            _owner.HandleMemberFocusChanged(_slotKey, IsFocused);
    }
}
