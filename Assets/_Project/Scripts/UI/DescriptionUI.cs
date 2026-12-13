using UnityEngine;
using TMPro;
public class DescriptionUI : MonoBehaviour
{
    private SlotsUI _slotsUI;
    [SerializeField] private TextMeshProUGUI _itemNameText;
    [SerializeField] private TextMeshProUGUI _itemDescriptionText;
    [SerializeField] private TextMeshProUGUI _itemEffectText;
    private ItemData _currentItemInfo = null;
    private void Awake()
    {
        _slotsUI = FindAnyObjectByType<SlotsUI>();
        if (_slotsUI != null)
            _slotsUI.OnItemSelected += ShowItemInfo;
        ShowItemInfo(null);
    }
    private void OnDestroy()
    {
        if (_slotsUI != null)
            _slotsUI.OnItemSelected -= ShowItemInfo;
        ClearTextBindings();
    }
    private void ClearTextBindings()
    {
        if (LanguageManager.Instance == null) return;
        LanguageManager.Instance.UnbindText(_itemNameText);
        LanguageManager.Instance.UnbindText(_itemDescriptionText);
        LanguageManager.Instance.UnbindText(_itemEffectText);
    }
    private void ShowItemInfo(ItemData item)
    {
        ClearTextBindings();

        _currentItemInfo = item;

        if (_currentItemInfo != null)
        {
            LanguageManager lang = LanguageManager.Instance ?? LanguageManager.EnsureInstance();
            if (lang != null)
            {
                lang.BindText(_itemNameText, _currentItemInfo.ItemName);
                lang.BindText(_itemDescriptionText, _currentItemInfo.ItemDescription);
                lang.BindText(_itemEffectText, _currentItemInfo.ItemEffect);
            }
            else
            {
                if (_itemNameText != null) _itemNameText.text = _currentItemInfo.name;
                if (_itemDescriptionText != null) _itemDescriptionText.text = "-";
                if (_itemEffectText != null) _itemEffectText.text = "-";
            }
        }
        else
        {
            if (_itemNameText != null) _itemNameText.text = "-";
            if (_itemDescriptionText != null) _itemDescriptionText.text = "-";
            if (_itemEffectText != null) _itemEffectText.text = "-";
        }
    }
}
