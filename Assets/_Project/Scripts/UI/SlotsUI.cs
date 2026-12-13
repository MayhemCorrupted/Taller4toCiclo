using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class SlotsUI : MonoBehaviour
{
    public event Action<ItemData> OnItemSelected;
    public event Action<SelectedSlotType, SelectedSlotType, bool> OnSlotActionProcessed;
    private InventoryManager _inventoryManager;
    private PlayerInputs _playerInputs;
    [SerializeField] private Button[] _generalSlotButtons = new Button[6];
    [SerializeField] private Image[] _generalSlotIcons = new Image[6];
    [SerializeField] private TextMeshProUGUI[] _generalSlotCounts = new TextMeshProUGUI[6];
    [SerializeField] private Button[] _armorInvSlotButtons = new Button[3];
    [SerializeField] private Image[] _armorInvSlotIcons = new Image[3];
    [SerializeField] private Button _armorButton;
    [SerializeField] private Image _armorIcon;
    [SerializeField] private Button _consumableButton;
    [SerializeField] private Image _consumableIcon;
    [SerializeField] private TextMeshProUGUI _consumableCountText;

    [SerializeField] private Image _dragIcon;

    [Header("Button Colors (Backgrounds)")]
    [SerializeField] private Color _buttonSelectedColor = Color.green;
    [SerializeField] private Color _buttonDefaultColor = Color.white;

    [Header("Icon Colors (Sprites)")]
    [SerializeField] private Color _iconVisibleColor = new(1f, 1f, 1f, 1f);

    [SerializeField] private Color _iconHiddenColor = new(1f, 1f, 1f, 0f);  
    private SelectedSlotType _currentSelectionType = SelectedSlotType.None;
    private int _selectedGeneralIndex = -1;

    private bool _isDragging = false;
    private SelectedSlotType _dragSourceType;
    private int _dragSourceIndex;

    public bool HasActiveSelection => _currentSelectionType != SelectedSlotType.None;
    public bool IsDraggingSlot => _isDragging;

    public void ClearActiveSelection() => ClearSelection();
    private void Awake()
    {
        _inventoryManager = FindAnyObjectByType<InventoryManager>();
        _playerInputs = FindAnyObjectByType<PlayerInputs>();

        for (int i = 0; i < _generalSlotButtons.Length; i++)
            _generalSlotButtons[i].gameObject.AddComponent<SlotInteraction>().Initialize(this, SelectedSlotType.General, i);

        for (int i = 0; i < _armorInvSlotButtons.Length; i++)
            _armorInvSlotButtons[i].gameObject.AddComponent<SlotInteraction>().Initialize(this, SelectedSlotType.ArmorInventory, i);

        _armorButton.gameObject.AddComponent<SlotInteraction>().Initialize(this, SelectedSlotType.Armor);
        _consumableButton.gameObject.AddComponent<SlotInteraction>().Initialize(this, SelectedSlotType.Consumable);

        ConfigureExplicitSlotNavigation();

        if (_dragIcon != null)
        {
            _dragIcon.sprite = null;
            _dragIcon.color = _iconHiddenColor;
            _dragIcon.gameObject.SetActive(false);
            _dragIcon.raycastTarget = false;
        }

        ClearSelection();
    }
    private void OnEnable()
    {
        if (_inventoryManager != null)
        {
            _inventoryManager.OnInventoryUpdated += UpdateGeneralSlots;
            _inventoryManager.OnArmorEquipped += UpdateArmorSlot;
            _inventoryManager.OnConsumableEquipped += UpdateConsumableSlot;
            _inventoryManager.OnArmorInventoryUpdated += UpdateArmorInventorySlots;

            UpdateGeneralSlots(_inventoryManager.GeneralSlots);
            UpdateArmorInventorySlots(_inventoryManager.ArmorInventorySlots);
            UpdateArmorSlot(_inventoryManager.EquippedArmor);
            UpdateConsumableSlot(_inventoryManager.EquippedConsumable, _inventoryManager.ConsumableCount);
        }
    }
    private void OnDisable()
    {
        if (_isDragging)
            HandleEndDrag();

        ClearSelection();

        if (_inventoryManager != null)
        {
            _inventoryManager.OnInventoryUpdated -= UpdateGeneralSlots;
            _inventoryManager.OnArmorEquipped -= UpdateArmorSlot;
            _inventoryManager.OnConsumableEquipped -= UpdateConsumableSlot;
            _inventoryManager.OnArmorInventoryUpdated -= UpdateArmorInventorySlots;
        }
    }
    private void ConfigureExplicitSlotNavigation()
    {
        Button armorInv0 = _armorInvSlotButtons != null && _armorInvSlotButtons.Length > 0 ? _armorInvSlotButtons[0] : null;
        Button armorInv1 = _armorInvSlotButtons != null && _armorInvSlotButtons.Length > 1 ? _armorInvSlotButtons[1] : null;
        Button armorInv2 = _armorInvSlotButtons != null && _armorInvSlotButtons.Length > 2 ? _armorInvSlotButtons[2] : null;

        Button gen0 = _generalSlotButtons != null && _generalSlotButtons.Length > 0 ? _generalSlotButtons[0] : null;
        Button gen1 = _generalSlotButtons != null && _generalSlotButtons.Length > 1 ? _generalSlotButtons[1] : null;
        Button gen2 = _generalSlotButtons != null && _generalSlotButtons.Length > 2 ? _generalSlotButtons[2] : null;
        Button gen3 = _generalSlotButtons != null && _generalSlotButtons.Length > 3 ? _generalSlotButtons[3] : null;
        Button gen4 = _generalSlotButtons != null && _generalSlotButtons.Length > 4 ? _generalSlotButtons[4] : null;
        Button gen5 = _generalSlotButtons != null && _generalSlotButtons.Length > 5 ? _generalSlotButtons[5] : null;

        // Columna izquierda (Inventario de Armaduras: 0 arriba, 1 centro, 2 abajo)
        SetButtonNavigation(armorInv0, up: null, down: armorInv1, left: null, right: _armorButton);
        SetButtonNavigation(armorInv1, up: armorInv0, down: armorInv2, left: null, right: _armorButton);
        SetButtonNavigation(armorInv2, up: armorInv1, down: _consumableButton, left: null, right: _armorButton);

        // Equipamiento central (Armadura equipada arriba-centro, Consumible equipado abajo-centro)
        SetButtonNavigation(_armorButton, up: armorInv0, down: _consumableButton, left: armorInv1, right: gen0);
        SetButtonNavigation(_consumableButton, up: gen3, down: null, left: _armorButton, right: gen4);

        // Cuadrícula derecha 3x2 (Slots generales: fila superior 0..2, fila inferior 3..5)
        SetButtonNavigation(gen0, up: null, down: gen3, left: _armorButton, right: gen1);
        SetButtonNavigation(gen1, up: null, down: gen4, left: gen0, right: gen2);
        SetButtonNavigation(gen2, up: null, down: gen5, left: gen1, right: null);

        SetButtonNavigation(gen3, up: gen0, down: _consumableButton, left: _armorButton, right: gen4);
        SetButtonNavigation(gen4, up: gen1, down: _consumableButton, left: gen3, right: gen5);
        SetButtonNavigation(gen5, up: gen2, down: _consumableButton, left: gen4, right: null);
    }

    private static void SetButtonNavigation(Button target, Selectable up, Selectable down, Selectable left, Selectable right)
    {
        if (target == null)
            return;

        Navigation nav = target.navigation;
        nav.mode = Navigation.Mode.Explicit;
        nav.selectOnUp = up;
        nav.selectOnDown = down;
        nav.selectOnLeft = left;
        nav.selectOnRight = right;
        target.navigation = nav;
    }

    public void HandlePointerEnter(SelectedSlotType type, int index, bool isPointer = false)
    {
        if (_isDragging) return;
        if (isPointer)
        {
            if (_playerInputs == null)
                _playerInputs = FindAnyObjectByType<PlayerInputs>();
            if (_playerInputs != null && _playerInputs.IsGamepadMode)
                return;
        }

        ItemData item = GetItemData(type, index);
        if (item != null)
        {
            OnItemSelected?.Invoke(item);
        }
        else if (!isPointer && _currentSelectionType == SelectedSlotType.None)
        {
            OnItemSelected?.Invoke(null);
        }
    }

    public void HandlePointerExit(bool isPointer = false)
    {
        if (_isDragging) return;
        if (isPointer)
        {
            if (_playerInputs == null)
                _playerInputs = FindAnyObjectByType<PlayerInputs>();
            if (_playerInputs != null && _playerInputs.IsGamepadMode)
                return;
        }

        if (_currentSelectionType != SelectedSlotType.None)
            OnItemSelected?.Invoke(GetItemData(_currentSelectionType, _selectedGeneralIndex));
        else
            OnItemSelected?.Invoke(null);
    }
    public void HandleBeginDrag(int index, SelectedSlotType type, PointerEventData eventData)
    {
        ItemData item = GetItemData(type, index);
        if (item == null) return;

        _isDragging = true;
        _dragSourceType = type;
        _dragSourceIndex = index;

        if (_dragIcon != null)
        {
            _dragIcon.sprite = item.Icon;
            _dragIcon.color = _iconVisibleColor;
            _dragIcon.gameObject.SetActive(true);
            _dragIcon.transform.position = eventData.position;
        }

        SetIconVisibility(type, index, false);
        ClearSelection();
        OnItemSelected?.Invoke(null);
    }
    public void HandleDrag(PointerEventData eventData)
    {
        if (_isDragging && _dragIcon != null)
        {
            _dragIcon.transform.position = eventData.position;
        }
    }
    public void HandleEndDrag()
    {
        if (!_isDragging) return;
        _isDragging = false;

        if (_dragIcon != null)
        {
            _dragIcon.sprite = null;
            _dragIcon.color = _iconHiddenColor;
            _dragIcon.gameObject.SetActive(false);
        }

        SetIconVisibility(_dragSourceType, _dragSourceIndex, true);
    }
    public void HandleDrop(SelectedSlotType targetType, int targetIndex)
    {
        if (!_isDragging) return;
        ProcessAction(_dragSourceType, _dragSourceIndex, targetType, targetIndex, true);
    }
    public void HandleSlotClick(SelectedSlotType type, int index)
    {
        if (_isDragging) return;

        if (_currentSelectionType == SelectedSlotType.None)
        {
            if (GetItemData(type, index) != null)
                SetSelection(type, index);
        }
        else
        {
            ProcessAction(_currentSelectionType, _selectedGeneralIndex, type, index, false);
            ClearSelection();
        }
    }
    private void ProcessAction(SelectedSlotType source, int sourceIdx, SelectedSlotType target, int targetIdx, bool isDrag)
    {
        if (_inventoryManager == null) return;
        if (source == target && sourceIdx == targetIdx) return;

        ItemData sourceItem = GetItemData(source, sourceIdx);
        ItemData targetItem = GetItemData(target, targetIdx);
        bool actionExecuted = false;

        if (source == SelectedSlotType.General && target == SelectedSlotType.General)
        {
            if (sourceItem != null || targetItem != null)
            {
                _inventoryManager.SwapGeneralSlots(sourceIdx, targetIdx);
                actionExecuted = true;
            }
        }
        else if (source == SelectedSlotType.General && target == SelectedSlotType.Consumable)
        {
            if (sourceItem is ConsumableItem)
            {
                _inventoryManager.EquipConsumableFromSlot(sourceIdx);
                actionExecuted = true;
            }
        }
        else if (source == SelectedSlotType.Consumable && target == SelectedSlotType.General)
        {
            if (targetItem == null && sourceItem != null)
            {
                _inventoryManager.UnequipConsumable(targetIdx);
                actionExecuted = true;
            }
            else if (targetItem is ConsumableItem)
            {
                _inventoryManager.EquipConsumableFromSlot(targetIdx);
                actionExecuted = true;
            }
        }
        else if (source == SelectedSlotType.ArmorInventory && target == SelectedSlotType.ArmorInventory)
        {
            if (sourceItem != null || targetItem != null)
            {
                _inventoryManager.SwapArmorInventorySlots(sourceIdx, targetIdx);
                actionExecuted = true;
            }
        }
        else if (source == SelectedSlotType.ArmorInventory && target == SelectedSlotType.Armor)
        {
            if (sourceItem is ArmorItem)
            {
                _inventoryManager.EquipArmorFromSlot(sourceIdx);
                actionExecuted = true;
            }
        }
        else if (source == SelectedSlotType.Armor && target == SelectedSlotType.ArmorInventory)
        {
            if (targetItem == null && sourceItem != null)
            {
                _inventoryManager.UnequipArmor(targetIdx);
                actionExecuted = true;
            }
            else if (targetItem is ArmorItem)
            {
                _inventoryManager.EquipArmorFromSlot(targetIdx);
                actionExecuted = true;
            }
        }

        if (actionExecuted)
            OnSlotActionProcessed?.Invoke(source, target, isDrag);
    }

    public RectTransform GetRecommendedTutorialTargetRect(out bool isDestinationStep)
    {
        isDestinationStep = false;
        if (_inventoryManager == null)
            _inventoryManager = FindAnyObjectByType<InventoryManager>();
        if (_inventoryManager == null)
            return null;

        bool hasPendingSource = _isDragging || _currentSelectionType != SelectedSlotType.None;
        if (hasPendingSource)
        {
            isDestinationStep = true;
            SelectedSlotType srcType = _isDragging ? _dragSourceType : _currentSelectionType;
            int srcIdx = _isDragging ? _dragSourceIndex : _selectedGeneralIndex;
            ItemData srcItem = GetItemData(srcType, srcIdx);

            if (srcType == SelectedSlotType.ArmorInventory)
            {
                if (_armorButton != null)
                    return _armorButton.GetComponent<RectTransform>();
            }
            else if (srcType == SelectedSlotType.General)
            {
                if (srcItem is ConsumableItem && _consumableButton != null)
                    return _consumableButton.GetComponent<RectTransform>();

                for (int i = 0; i < _generalSlotButtons.Length; i++)
                {
                    if (i != srcIdx && _generalSlotButtons[i] != null)
                        return _generalSlotButtons[i].GetComponent<RectTransform>();
                }
            }
            else if (srcType == SelectedSlotType.Armor)
            {
                for (int i = 0; i < _armorInvSlotButtons.Length; i++)
                {
                    if (_armorInvSlotButtons[i] != null && GetItemData(SelectedSlotType.ArmorInventory, i) == null)
                        return _armorInvSlotButtons[i].GetComponent<RectTransform>();
                }
                if (_armorInvSlotButtons.Length > 0 && _armorInvSlotButtons[0] != null)
                    return _armorInvSlotButtons[0].GetComponent<RectTransform>();
            }
            else if (srcType == SelectedSlotType.Consumable)
            {
                for (int i = 0; i < _generalSlotButtons.Length; i++)
                {
                    if (_generalSlotButtons[i] != null && GetItemData(SelectedSlotType.General, i) == null)
                        return _generalSlotButtons[i].GetComponent<RectTransform>();
                }
                if (_generalSlotButtons.Length > 0 && _generalSlotButtons[0] != null)
                    return _generalSlotButtons[0].GetComponent<RectTransform>();
            }
        }

        for (int i = 0; i < _armorInvSlotButtons.Length; i++)
        {
            if (_armorInvSlotButtons[i] != null && GetItemData(SelectedSlotType.ArmorInventory, i) != null)
                return _armorInvSlotButtons[i].GetComponent<RectTransform>();
        }

        for (int i = 0; i < _generalSlotButtons.Length; i++)
        {
            if (_generalSlotButtons[i] != null && GetItemData(SelectedSlotType.General, i) != null)
                return _generalSlotButtons[i].GetComponent<RectTransform>();
        }

        if (_armorButton != null && GetItemData(SelectedSlotType.Armor, -1) != null)
            return _armorButton.GetComponent<RectTransform>();

        if (_consumableButton != null && GetItemData(SelectedSlotType.Consumable, -1) != null)
            return _consumableButton.GetComponent<RectTransform>();

        if (_generalSlotButtons.Length > 0 && _generalSlotButtons[0] != null)
            return _generalSlotButtons[0].GetComponent<RectTransform>();

        return null;
    }

    public bool HasAnyInventoryItem()
    {
        if (_inventoryManager == null)
            _inventoryManager = FindAnyObjectByType<InventoryManager>();
        if (_inventoryManager == null)
            return false;

        if (_inventoryManager.EquippedArmor != null || _inventoryManager.EquippedConsumable != null)
            return true;

        var armorSlots = _inventoryManager.ArmorInventorySlots;
        if (armorSlots != null)
        {
            for (int i = 0; i < armorSlots.Length; i++)
            {
                if (armorSlots[i].Item != null) return true;
            }
        }

        var generalSlots = _inventoryManager.GeneralSlots;
        if (generalSlots != null)
        {
            for (int i = 0; i < generalSlots.Length; i++)
            {
                if (generalSlots[i].Item != null) return true;
            }
        }

        return false;
    }
    private ItemData GetItemData(SelectedSlotType type, int index)
    {
        if (type == SelectedSlotType.General) return _inventoryManager.GeneralSlots[index].Item;
        if (type == SelectedSlotType.ArmorInventory) return _inventoryManager.ArmorInventorySlots[index].Item;
        if (type == SelectedSlotType.Armor) return _inventoryManager.EquippedArmor;
        if (type == SelectedSlotType.Consumable) return _inventoryManager.EquippedConsumable;
        return null;
    }
    private void SetIconVisibility(SelectedSlotType type, int index, bool isVisible)
    {
        if (!isVisible)
        {
            if (type == SelectedSlotType.General) { _generalSlotIcons[index].sprite = null; _generalSlotIcons[index].color = _iconHiddenColor; }
            else if (type == SelectedSlotType.ArmorInventory) { _armorInvSlotIcons[index].sprite = null; _armorInvSlotIcons[index].color = _iconHiddenColor; }
            else if (type == SelectedSlotType.Armor) { _armorIcon.sprite = null; _armorIcon.color = _iconHiddenColor; }
            else if (type == SelectedSlotType.Consumable) { _consumableIcon.sprite = null; _consumableIcon.color = _iconHiddenColor; }
            return;
        }

        ItemData item = GetItemData(type, index);

        if (item != null)
        {
            if (type == SelectedSlotType.General) { _generalSlotIcons[index].sprite = item.Icon; _generalSlotIcons[index].color = _iconVisibleColor; }
            else if (type == SelectedSlotType.ArmorInventory) { _armorInvSlotIcons[index].sprite = item.Icon; _armorInvSlotIcons[index].color = _iconVisibleColor; }
            else if (type == SelectedSlotType.Armor) { _armorIcon.sprite = item.Icon; _armorIcon.color = _iconVisibleColor; }
            else if (type == SelectedSlotType.Consumable) { _consumableIcon.sprite = item.Icon; _consumableIcon.color = _iconVisibleColor; }
        }
        else
        {
            if (type == SelectedSlotType.General) { _generalSlotIcons[index].sprite = null; _generalSlotIcons[index].color = _iconHiddenColor; }
            else if (type == SelectedSlotType.ArmorInventory) { _armorInvSlotIcons[index].sprite = null; _armorInvSlotIcons[index].color = _iconHiddenColor; }
            else if (type == SelectedSlotType.Armor) { _armorIcon.sprite = null; _armorIcon.color = _iconHiddenColor; }
            else if (type == SelectedSlotType.Consumable) { _consumableIcon.sprite = null; _consumableIcon.color = _iconHiddenColor; }
        }
    }
    private void ClearSelection()
    {
        if (_currentSelectionType == SelectedSlotType.General && _selectedGeneralIndex >= 0)
        {
            _generalSlotButtons[_selectedGeneralIndex].image.color = _buttonDefaultColor;
        }
        else if (_currentSelectionType == SelectedSlotType.ArmorInventory && _selectedGeneralIndex >= 0)
        {
            _armorInvSlotButtons[_selectedGeneralIndex].image.color = _buttonDefaultColor;
        }
        else if (_currentSelectionType == SelectedSlotType.Armor)
        {
            _armorButton.image.color = _buttonDefaultColor;
        }
        else if (_currentSelectionType == SelectedSlotType.Consumable)
        {
            _consumableButton.image.color = _buttonDefaultColor;
        }

        _currentSelectionType = SelectedSlotType.None;
        _selectedGeneralIndex = -1;
        OnItemSelected?.Invoke(null);
    }
    private void SetSelection(SelectedSlotType type, int index)
    {
        ClearSelection();
        _currentSelectionType = type;
        _selectedGeneralIndex = index;

        if (type == SelectedSlotType.General) _generalSlotButtons[index].image.color = _buttonSelectedColor;
        else if (type == SelectedSlotType.ArmorInventory) _armorInvSlotButtons[index].image.color = _buttonSelectedColor;
        else if (type == SelectedSlotType.Armor) _armorButton.image.color = _buttonSelectedColor;
        else if (type == SelectedSlotType.Consumable) _consumableButton.image.color = _buttonSelectedColor;

        OnItemSelected?.Invoke(GetItemData(type, index));
    }
    private void UpdateGeneralSlots(InventorySlot[] slots)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].IsEmpty)
            {
                _generalSlotIcons[i].sprite = null;
                _generalSlotIcons[i].color = _iconHiddenColor;
                _generalSlotCounts[i].text = "";
            }
            else
            {
                _generalSlotIcons[i].sprite = slots[i].Item.Icon;
                _generalSlotIcons[i].color = _iconVisibleColor;
                _generalSlotCounts[i].text = slots[i].Quantity > 1 ? slots[i].Quantity.ToString() : "";
            }
        }
        ClearSelection();
    }
    private void UpdateArmorInventorySlots(InventorySlot[] slots)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].IsEmpty)
            {
                _armorInvSlotIcons[i].sprite = null;
                _armorInvSlotIcons[i].color = _iconHiddenColor;
            }
            else
            {
                _armorInvSlotIcons[i].sprite = slots[i].Item.Icon;
                _armorInvSlotIcons[i].color = _iconVisibleColor;
            }
        }
        ClearSelection();
    }
    private void UpdateArmorSlot(ArmorItem armor)
    {
        if (armor != null)
        {
            _armorIcon.sprite = armor.Icon;
            _armorIcon.color = _iconVisibleColor;
        }
        else
        {
            _armorIcon.sprite = null;
            _armorIcon.color = _iconHiddenColor;
        }
        ClearSelection();
    }
    private void UpdateConsumableSlot(ConsumableItem consumable, int count)
    {
        if (consumable != null && count > 0)
        {
            _consumableIcon.sprite = consumable.Icon;
            _consumableIcon.color = _iconVisibleColor;
            _consumableCountText.text = count.ToString();
        }
        else
        {
            _consumableIcon.sprite = null;
            _consumableIcon.color = _iconHiddenColor;
            _consumableCountText.text = "";
        }
        ClearSelection();
    }
}