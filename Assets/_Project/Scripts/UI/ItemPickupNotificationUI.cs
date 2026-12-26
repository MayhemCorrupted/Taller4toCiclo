using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

/// <summary>
/// Muestra una notificación gótica breve con ícono y nombre del ítem al recogerlo,
/// reutilizando el marco de consumible y la fuente existentes de Gameplay UI.
/// Se suscribe automáticamente a InventoryManager.OnItemAdded.
/// </summary>
public class ItemPickupNotificationUI : MonoBehaviour
{
    private struct PickupEntry
    {
        public ItemData Item;
        public int Amount;
    }

    [Header("Referencias UI")]
    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private RectTransform _panelRect;
    [SerializeField] private Image _frameImage;
    [SerializeField] private Image _itemIconImage;
    [SerializeField] private TMP_Text _headerText;
    [SerializeField] private TMP_Text _itemNameText;

    [Header("Texto de Encabezado")]
    [SerializeField] private string _defaultHeaderLabel = "OBJETO OBTENIDO";
    [Tooltip("Opcional: si se asigna una LocalizedString, sobrescribe el texto por defecto según el idioma.")]
    [SerializeField] private LocalizedString _headerLocalizedString;

    [Header("Tiempos y Animación (LeanTween)")]
    [Min(0.05f)][SerializeField] private float _fadeInDuration = 0.25f;
    [Min(0.5f)][SerializeField] private float _displayDuration = 2.6f;
    [Min(0.05f)][SerializeField] private float _fadeOutDuration = 0.35f;
    [SerializeField] private float _slideOffsetY = 24f;
    [SerializeField] private bool _mergeSameItemsInQueue = true;

    [Header("Estilo Visual (Paleta Rojo y Gris del Menú)")]
    [SerializeField] private Color _backgroundColor = new(0.11f, 0.11f, 0.11f, 0.92f);
    [SerializeField] private Color _borderColor = new(0.576f, 0.022f, 0f, 0.90f);
    [SerializeField] private Color _headerColor = new(0.674f, 0.674f, 0.674f, 1f);
    [SerializeField] private Color _nameColor = new(1f, 1f, 1f, 1f);

    private readonly Queue<PickupEntry> _queue = new();
    private InventoryManager _inventoryManager;
    private bool _isShowing;
    private Vector2 _baseAnchoredPos;
    private bool _hasCapturedBasePos;
    private int _fadeTweenId = -1;
    private int _moveTweenId = -1;
    private int _delayTweenId = -1;
    private int _iconTweenId = -1;
    private PickupEntry _currentEntry;

    private void Awake()
    {
        ResolveReferences();
        CaptureBasePosition();
        HideImmediate();
    }

    private void OnEnable()
    {
        SubscribeToInventory();
        BindHeaderText();
    }

    private void Start()
    {
        SubscribeToInventory();
    }

    private void SubscribeToInventory()
    {
        ResolveInventoryManager();
        if (_inventoryManager != null)
        {
            _inventoryManager.OnItemAdded -= HandleItemAdded;
            _inventoryManager.OnItemAdded += HandleItemAdded;
        }
    }

    private void OnDisable()
    {
        if (_inventoryManager != null)
            _inventoryManager.OnItemAdded -= HandleItemAdded;

        UnbindAllTexts();
        CancelActiveTweens();
        _isShowing = false;
        HideImmediate();
    }

    private void OnDestroy()
    {
        UnbindAllTexts();
        CancelActiveTweens();
    }

    private void ResolveReferences()
    {
        if (_panelRect == null)
            _panelRect = GetComponent<RectTransform>();

        if (_canvasGroup == null)
            _canvasGroup = GetComponent<CanvasGroup>();
    }

    private void ResolveInventoryManager()
    {
        if (_inventoryManager == null)
            _inventoryManager = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
    }

    private void CaptureBasePosition()
    {
        if (_hasCapturedBasePos || _panelRect == null) return;
        _baseAnchoredPos = _panelRect.anchoredPosition;
        _hasCapturedBasePos = true;
    }

    private void BindHeaderText()
    {
        if (_headerText == null) return;

        _headerText.text = _defaultHeaderLabel;
        if (_headerLocalizedString != null && !_headerLocalizedString.IsEmpty)
        {
            LanguageManager lang = LanguageManager.Instance ?? LanguageManager.EnsureInstance();
            if (lang != null)
            {
                lang.BindText(_headerText, _headerLocalizedString);
            }
        }
    }

    private void UnbindAllTexts()
    {
        if (LanguageManager.Instance == null) return;
        LanguageManager.Instance.UnbindText(_itemNameText);
        LanguageManager.Instance.UnbindText(_headerText);
    }

    private void HandleItemAdded(ItemData item, int amount)
    {
        if (item == null || amount <= 0) return;
        ShowPickup(item, amount);
    }

    public void ShowPickup(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0) return;

        if (_mergeSameItemsInQueue && _queue.Count > 0)
        {
            int count = _queue.Count;
            bool merged = false;
            for (int i = 0; i < count; i++)
            {
                PickupEntry existing = _queue.Dequeue();
                if (!merged && existing.Item == item)
                {
                    existing.Amount += amount;
                    merged = true;
                }
                _queue.Enqueue(existing);
            }

            if (merged) return;
        }

        _queue.Enqueue(new PickupEntry { Item = item, Amount = amount });

        if (!_isShowing)
            ShowNextInQueue();
    }

    private void ShowNextInQueue()
    {
        if (_queue.Count == 0)
        {
            _isShowing = false;
            HideImmediate();
            return;
        }

        _isShowing = true;
        _currentEntry = _queue.Dequeue();
        ApplyEntryVisuals(_currentEntry);
        PlayShowAnimation();
    }

    private void ApplyEntryVisuals(PickupEntry entry)
    {
        if (_itemIconImage != null)
        {
            bool hasIcon = entry.Item != null && entry.Item.Icon != null;
            _itemIconImage.sprite = hasIcon ? entry.Item.Icon : null;
            _itemIconImage.enabled = hasIcon;
        }

        if (_itemNameText != null && entry.Item != null)
        {
            if (LanguageManager.Instance != null)
                LanguageManager.Instance.UnbindText(_itemNameText);

            _itemNameText.text = FormatItemLabel(entry.Item.name, entry.Amount);

            if (entry.Item.ItemName != null && !entry.Item.ItemName.IsEmpty)
            {
                LanguageManager lang = LanguageManager.Instance ?? LanguageManager.EnsureInstance();
                if (lang != null)
                {
                    int amountSnapshot = entry.Amount;
                    lang.BindText(_itemNameText, entry.Item.ItemName, localized =>
                    {
                        if (_itemNameText != null)
                            _itemNameText.text = FormatItemLabel(localized, amountSnapshot);
                    });
                }
            }
        }
    }

    private static string FormatItemLabel(string itemName, int amount)
    {
        return amount > 1 ? $"{itemName}  x{amount}" : itemName;
    }

    private void PlayShowAnimation()
    {
        CancelActiveTweens();
        CaptureBasePosition();

        if (_canvasGroup == null || _panelRect == null) return;

        _canvasGroup.alpha = 0f;
        _canvasGroup.blocksRaycasts = false;
        _canvasGroup.interactable = false;

        Vector2 startPos = _baseAnchoredPos + new Vector2(0f, -_slideOffsetY);
        _panelRect.anchoredPosition = startPos;

        _fadeTweenId = LeanTween.value(gameObject, 0f, 1f, _fadeInDuration)
            .setIgnoreTimeScale(true)
            .setEase(LeanTweenType.easeOutCubic)
            .setOnUpdate(a => { if (_canvasGroup != null) _canvasGroup.alpha = a; })
            .id;

        _moveTweenId = LeanTween.value(gameObject, startPos.y, _baseAnchoredPos.y, _fadeInDuration)
            .setIgnoreTimeScale(true)
            .setEase(LeanTweenType.easeOutCubic)
            .setOnUpdate(y => { if (_panelRect != null) _panelRect.anchoredPosition = new Vector2(_baseAnchoredPos.x, y); })
            .id;

        if (_itemIconImage != null && _itemIconImage.enabled)
        {
            _itemIconImage.rectTransform.localScale = Vector3.one * 0.8f;
            _iconTweenId = LeanTween.scale(_itemIconImage.rectTransform, Vector3.one, _fadeInDuration + 0.1f)
                .setIgnoreTimeScale(true)
                .setEase(LeanTweenType.easeOutBack)
                .id;
        }

        _delayTweenId = LeanTween.delayedCall(gameObject, _fadeInDuration + _displayDuration, PlayHideAnimation)
            .setIgnoreTimeScale(true)
            .id;
    }

    private void PlayHideAnimation()
    {
        if (_canvasGroup == null || _panelRect == null)
        {
            ShowNextInQueue();
            return;
        }

        float startAlpha = _canvasGroup.alpha;
        Vector2 startPos = _panelRect.anchoredPosition;
        float endY = _baseAnchoredPos.y - (_slideOffsetY * 0.65f);

        _fadeTweenId = LeanTween.value(gameObject, startAlpha, 0f, _fadeOutDuration)
            .setIgnoreTimeScale(true)
            .setEase(LeanTweenType.easeInCubic)
            .setOnUpdate(a => { if (_canvasGroup != null) _canvasGroup.alpha = a; })
            .setOnComplete(() =>
            {
                if (LanguageManager.Instance != null)
                    LanguageManager.Instance.UnbindText(_itemNameText);
                ShowNextInQueue();
            })
            .id;

        _moveTweenId = LeanTween.value(gameObject, startPos.y, endY, _fadeOutDuration)
            .setIgnoreTimeScale(true)
            .setEase(LeanTweenType.easeInCubic)
            .setOnUpdate(y => { if (_panelRect != null) _panelRect.anchoredPosition = new Vector2(_baseAnchoredPos.x, y); })
            .id;
    }

    private void HideImmediate()
    {
        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;
        }

        if (_hasCapturedBasePos && _panelRect != null)
            _panelRect.anchoredPosition = _baseAnchoredPos;
    }

    private void CancelActiveTweens()
    {
        if (_fadeTweenId != -1) { LeanTween.cancel(_fadeTweenId); _fadeTweenId = -1; }
        if (_moveTweenId != -1) { LeanTween.cancel(_moveTweenId); _moveTweenId = -1; }
        if (_delayTweenId != -1) { LeanTween.cancel(_delayTweenId); _delayTweenId = -1; }
        if (_iconTweenId != -1) { LeanTween.cancel(_iconTweenId); _iconTweenId = -1; }
    }

    /// <summary>
    /// Asegura que exista UNA sola notificación en Gameplay UI reutilizando el marco del consumible
    /// y la fuente TMP ya presentes en el HUD (sin depender de AssetDatabase ni Resources).
    /// </summary>
    public static ItemPickupNotificationUI EnsureAttached(Transform hudParent, Image existingConsumableIcon = null)
    {
        if (hudParent == null) return null;

        ItemPickupNotificationUI existing = hudParent.root.GetComponentInChildren<ItemPickupNotificationUI>(true);
        if (existing != null) return existing;

        existing = FindAnyObjectByType<ItemPickupNotificationUI>(FindObjectsInactive.Include);
        if (existing != null) return existing;

        Sprite frameSprite = null;
        if (existingConsumableIcon != null && existingConsumableIcon.transform.parent != null)
        {
            Image parentImg = existingConsumableIcon.transform.parent.GetComponent<Image>();
            if (parentImg == null && existingConsumableIcon.transform.parent.parent != null)
                parentImg = existingConsumableIcon.transform.parent.parent.GetComponent<Image>();
            if (parentImg != null)
                frameSprite = parentImg.sprite;
        }

        TMP_FontAsset fontAsset = null;
        TMP_Text existingTmp = hudParent.root.GetComponentInChildren<TMP_Text>(true);
        if (existingTmp != null)
            fontAsset = existingTmp.font;

        return BuildNotificationHierarchy(hudParent, frameSprite, fontAsset, null);
    }

    public static ItemPickupNotificationUI BuildNotificationHierarchy(Transform parent, Sprite frameSprite, TMP_FontAsset fontAsset, Sprite backgroundSprite = null)
    {
        GameObject rootGo = new("ItemPickupNotification", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(ItemPickupNotificationUI));
        rootGo.layer = 5; // UI
        rootGo.transform.SetParent(parent, false);

        RectTransform rootRect = rootGo.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0f);
        rootRect.anchorMax = new Vector2(0.5f, 0f);
        rootRect.pivot = new Vector2(0.5f, 0f);
        rootRect.anchoredPosition = new Vector2(0f, 70f);
        rootRect.sizeDelta = new Vector2(460f, 108f);

        CanvasGroup cg = rootGo.GetComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.interactable = false;
        cg.blocksRaycasts = false;

        ItemPickupNotificationUI notification = rootGo.GetComponent<ItemPickupNotificationUI>();

        Image bgImg = rootGo.GetComponent<Image>();
        bgImg.sprite = backgroundSprite;
        bgImg.color = notification._backgroundColor;
        bgImg.raycastTarget = false;

        CreateAccentLine(rootGo.transform, "TopAccent", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1f), 2f, notification._borderColor);
        CreateAccentLine(rootGo.transform, "BottomAccent", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), 2f, notification._borderColor);

        // Marco ornamental del ícono (mismo sprite que FastItemBG del HUD)
        GameObject frameGo = new("IconFrame", typeof(RectTransform), typeof(Image));
        frameGo.layer = 5;
        frameGo.transform.SetParent(rootGo.transform, false);
        RectTransform frameRect = frameGo.GetComponent<RectTransform>();
        frameRect.anchorMin = new Vector2(0f, 0.5f);
        frameRect.anchorMax = new Vector2(0f, 0.5f);
        frameRect.pivot = new Vector2(0f, 0.5f);
        frameRect.anchoredPosition = new Vector2(14f, 0f);
        frameRect.sizeDelta = new Vector2(82f, 82f);

        Image frameImg = frameGo.GetComponent<Image>();
        frameImg.sprite = frameSprite;
        frameImg.preserveAspect = true;
        frameImg.color = frameSprite != null ? new Color(0.75f, 0.75f, 0.75f, 1f) : notification._borderColor;
        frameImg.raycastTarget = false;

        // Ícono del ítem
        GameObject iconGo = new("ItemIcon", typeof(RectTransform), typeof(Image));
        iconGo.layer = 5;
        iconGo.transform.SetParent(frameGo.transform, false);
        RectTransform iconRect = iconGo.GetComponent<RectTransform>();
        iconRect.anchorMin = Vector2.zero;
        iconRect.anchorMax = Vector2.one;
        iconRect.offsetMin = new Vector2(11f, 11f);
        iconRect.offsetMax = new Vector2(-11f, -11f);

        Image iconImg = iconGo.GetComponent<Image>();
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        iconImg.enabled = false;

        // Etiqueta superior ("OBJETO OBTENIDO")
        GameObject headerGo = new("HeaderText", typeof(RectTransform), typeof(TextMeshProUGUI));
        headerGo.layer = 5;
        headerGo.transform.SetParent(rootGo.transform, false);
        RectTransform headerRect = headerGo.GetComponent<RectTransform>();
        headerRect.anchorMin = new Vector2(0f, 0.5f);
        headerRect.anchorMax = new Vector2(1f, 1f);
        headerRect.offsetMin = new Vector2(110f, 4f);
        headerRect.offsetMax = new Vector2(-18f, -14f);

        TextMeshProUGUI headerTmp = headerGo.GetComponent<TextMeshProUGUI>();
        if (fontAsset != null) headerTmp.font = fontAsset;
        headerTmp.text = notification._defaultHeaderLabel;
        headerTmp.fontSize = 15f;
        headerTmp.characterSpacing = 4f;
        headerTmp.color = notification._headerColor;
        headerTmp.alignment = TextAlignmentOptions.BottomLeft;
        headerTmp.raycastTarget = false;
        headerTmp.textWrappingMode = TextWrappingModes.NoWrap;

        // Nombre del ítem (+ cantidad si > 1)
        GameObject nameGo = new("ItemNameText", typeof(RectTransform), typeof(TextMeshProUGUI));
        nameGo.layer = 5;
        nameGo.transform.SetParent(rootGo.transform, false);
        RectTransform nameRect = nameGo.GetComponent<RectTransform>();
        nameRect.anchorMin = new Vector2(0f, 0f);
        nameRect.anchorMax = new Vector2(1f, 0.55f);
        nameRect.offsetMin = new Vector2(110f, 14f);
        nameRect.offsetMax = new Vector2(-18f, 2f);

        TextMeshProUGUI nameTmp = nameGo.GetComponent<TextMeshProUGUI>();
        if (fontAsset != null) nameTmp.font = fontAsset;
        nameTmp.text = string.Empty;
        nameTmp.fontSize = 24f;
        nameTmp.enableAutoSizing = true;
        nameTmp.fontSizeMin = 15f;
        nameTmp.fontSizeMax = 24f;
        nameTmp.color = notification._nameColor;
        nameTmp.alignment = TextAlignmentOptions.TopLeft;
        nameTmp.raycastTarget = false;
        nameTmp.overflowMode = TextOverflowModes.Ellipsis;

        notification._canvasGroup = cg;
        notification._panelRect = rootRect;
        notification._frameImage = frameImg;
        notification._itemIconImage = iconImg;
        notification._headerText = headerTmp;
        notification._itemNameText = nameTmp;
        notification.CaptureBasePosition();

        return notification;
    }

    private static void CreateAccentLine(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, float height, Color color)
    {
        GameObject lineGo = new(name, typeof(RectTransform), typeof(Image));
        lineGo.layer = 5;
        lineGo.transform.SetParent(parent, false);

        RectTransform rect = lineGo.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = new Vector2(-8f, height);

        Image img = lineGo.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
    }
}
