using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Permite a paneles de estadísticas u opciones exponer los elementos que componen una fila completa
/// para que el resaltado gótico abarque desde el icono/nombre del atributo hasta sus controles.
/// </summary>
public interface IGothicRowHighlightProvider
{
    bool TryGetRowBoundsForSelectable(
        GameObject selectedObj,
        out RectTransform[] rowElements,
        out bool canDecrease,
        out bool canIncrease);
}

/// <summary>
/// Feedback visual de selección estilo Dark Souls / Gótico para navegación con mando y teclado
/// en Menú Principal, Opciones (Audio/Gráficos/Pausa) y paneles de Estadísticas.
/// </summary>
public class GothicMenuSelectionFeedback : MonoBehaviour
{
    public static GothicMenuSelectionFeedback Instance { get; private set; }

    [Header("Paleta Gótica / Dark Souls")]
    [SerializeField] private Color _emberBandColor = new(0.82f, 0.58f, 0.22f, 0.25f);
    [SerializeField] private Color _obsidianShadowColor = new(0.05f, 0.04f, 0.03f, 0.42f);
    [SerializeField] private Color _filigreeGoldColor = new(0.93f, 0.80f, 0.54f, 0.94f);
    [SerializeField] private Color _flareGoldColor = new(1.0f, 0.94f, 0.76f, 1.0f);
    [SerializeField] private Color _selectedTextColor = new(0.99f, 0.93f, 0.78f, 1.0f);

    [Header("Animación")]
    [SerializeField] private float _moveSmoothSpeed = 24f;
    [SerializeField] private float _breathingSpeed = 3.2f;
    [SerializeField] private float _finialBreathPixels = 4.0f;

    private Canvas _overlayCanvas;
    private CanvasGroup _rootCanvasGroup;

    // Resaltado principal (fila completa o botón)
    private RectTransform _primaryRoot;
    private Image _shadowBackplate;
    private Image _emberGlowBand;
    private Image _topFiligreeLine;
    private Image _bottomFiligreeLine;
    private Image _topCenterDiamond;
    private Image _bottomCenterDiamond;
    private RectTransform _leftFinialRect;
    private RectTransform _rightFinialRect;
    private Image _leftFinialImage;
    private Image _rightFinialImage;
    private readonly Image[] _cornerBrackets = new Image[4];

    // Sub-marco secundario para el control puntual dentro de una fila (ej. flecha +/-, slider, dropdown, toggle)
    private RectTransform _subControlRoot;
    private readonly Image[] _subControlBorders = new Image[4];
    private TextMeshProUGUI _leftAdjustChevron;
    private TextMeshProUGUI _rightAdjustChevron;

    // Sprites procedurales cacheados
    private Texture2D _emberBandTex;
    private Texture2D _taperedLineTex;
    private Texture2D _gothicFinialTex;
    private Texture2D _diamondCrestTex;
    private Texture2D _cornerBracketTex;

    private Sprite _emberBandSprite;
    private Sprite _taperedLineSprite;
    private Sprite _gothicFinialSprite;
    private Sprite _diamondCrestSprite;
    private Sprite _cornerBracketSprite;

    // Estado de seguimiento e iluminación de texto
    private GameObject _lastSelectedObject;
    private Transform _lastPanelRoot;
    private bool _hasValidPosition;
    private Vector2 _currentPrimaryCenter;
    private Vector2 _currentPrimarySize;
    private Vector2 _currentSubCenter;
    private Vector2 _currentSubSize;
    private float _emberFlareTimer;
    private const float EmberFlareDuration = 0.22f;

    private readonly Vector3[] _worldCornersBuffer = new Vector3[4];
    private readonly Dictionary<TMP_Text, Color> _tintedTextsOriginalColors = new();
    private readonly List<IGothicRowHighlightProvider> _rowProviders = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        if (Instance != null) return;

        GameObject host = new("GothicMenuSelectionFeedback");
        host.AddComponent<GothicMenuSelectionFeedback>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        GenerateGothicSprites();
        BuildOverlayHierarchy();
        RefreshRowProviders();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        RestoreAllTintedTexts();
    }

    private void OnDestroy()
    {
        RestoreAllTintedTexts();

        if (_emberBandTex != null) Destroy(_emberBandTex);
        if (_taperedLineTex != null) Destroy(_taperedLineTex);
        if (_gothicFinialTex != null) Destroy(_gothicFinialTex);
        if (_diamondCrestTex != null) Destroy(_diamondCrestTex);
        if (_cornerBracketTex != null) Destroy(_cornerBracketTex);

        if (Instance == this)
            Instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RestoreAllTintedTexts();
        _lastSelectedObject = null;
        _lastPanelRoot = null;
        _hasValidPosition = false;
        RefreshRowProviders();
        SetOverlayVisible(false);
    }

    public void RegisterRowProvider(IGothicRowHighlightProvider provider)
    {
        if (provider != null && !_rowProviders.Contains(provider))
            _rowProviders.Add(provider);
    }

    public void UnregisterRowProvider(IGothicRowHighlightProvider provider)
    {
        if (provider != null)
            _rowProviders.Remove(provider);
    }

    /// <summary>
    /// Dispara un destello dorado breve al confirmar una opción o modificar una estadística.
    /// </summary>
    public static void TriggerEmberPulse()
    {
        if (Instance != null)
            Instance._emberFlareTimer = EmberFlareDuration;
    }

    private void RefreshRowProviders()
    {
        _rowProviders.Clear();
        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IGothicRowHighlightProvider provider)
                _rowProviders.Add(provider);
        }
    }

    private void Update()
    {
        if (_emberFlareTimer > 0f)
            _emberFlareTimer = Mathf.Max(0f, _emberFlareTimer - Time.unscaledDeltaTime);

        DetectConfirmOrAdjustPulseInput();
    }

    private void LateUpdate()
    {
        UpdateSelectionVisuals();
    }

    private void DetectConfirmOrAdjustPulseInput()
    {
        if (_lastSelectedObject == null || !_lastSelectedObject.activeInHierarchy)
            return;

        bool submitPressed =
            (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame) ||
            (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame));

        if (submitPressed)
        {
            _emberFlareTimer = EmberFlareDuration;
            return;
        }

        if (_lastSelectedObject.TryGetComponent<Slider>(out _))
        {
            bool horizontalAdjust =
                (Gamepad.current != null && (Gamepad.current.dpad.left.wasPressedThisFrame ||
                                             Gamepad.current.dpad.right.wasPressedThisFrame)) ||
                (Keyboard.current != null && (Keyboard.current.aKey.wasPressedThisFrame ||
                                              Keyboard.current.dKey.wasPressedThisFrame ||
                                              Keyboard.current.leftArrowKey.wasPressedThisFrame ||
                                              Keyboard.current.rightArrowKey.wasPressedThisFrame));
            if (horizontalAdjust)
                _emberFlareTimer = EmberFlareDuration * 0.75f;
        }
    }

    private void UpdateSelectionVisuals()
    {
        if (!ShouldShowFeedback(out GameObject selectedObj, out Selectable selectable))
        {
            if (_lastSelectedObject != null)
            {
                RestoreAllTintedTexts();
                _lastSelectedObject = null;
            }
            _hasValidPosition = false;
            SetOverlayVisible(false);
            return;
        }

        // Ignorar slots de la cuadrícula de inventario para no duplicar el resaltado propio de SlotsUI
        if (selectedObj.TryGetComponent<SlotInteraction>(out _))
        {
            RestoreAllTintedTexts();
            _lastSelectedObject = null;
            _hasValidPosition = false;
            SetOverlayVisible(false);
            return;
        }

        RectTransform controlRect = selectedObj.GetComponent<RectTransform>();
        if (controlRect == null || !TryGetScreenBounds(controlRect, out Vector2 controlCenter, out Vector2 controlSize))
        {
            SetOverlayVisible(false);
            return;
        }

        bool hasCompositeRow = TryResolveRowBounds(
            selectedObj,
            controlRect,
            controlCenter,
            controlSize,
            out Vector2 rowCenter,
            out Vector2 rowSize,
            out Transform textScopeRoot,
            out bool showAdjustChevrons,
            out bool canDecrease,
            out bool canIncrease);

        Vector2 targetPrimaryCenter = hasCompositeRow ? rowCenter : controlCenter;
        Vector2 targetPrimarySize = hasCompositeRow ? rowSize : controlSize;

        Transform currentPanelRoot = controlRect.root;
        bool selectionChanged = selectedObj != _lastSelectedObject;
        bool panelChanged = currentPanelRoot != _lastPanelRoot;

        if (selectionChanged)
        {
            _lastSelectedObject = selectedObj;
            _lastPanelRoot = currentPanelRoot;
            UpdateIlluminatedTexts(textScopeRoot != null ? textScopeRoot : selectedObj.transform);
            _emberFlareTimer = Mathf.Max(_emberFlareTimer, EmberFlareDuration * 0.45f);
        }

        float scale = Mathf.Max(0.55f, Screen.height / 1080f);
        Vector2 paddedPrimarySize = targetPrimarySize + new Vector2(28f * scale, 12f * scale);
        paddedPrimarySize.x = Mathf.Max(paddedPrimarySize.x, 96f * scale);
        paddedPrimarySize.y = Mathf.Max(paddedPrimarySize.y, 34f * scale);

        Vector2 paddedSubSize = controlSize + new Vector2(10f * scale, 8f * scale);

        if (!_hasValidPosition || panelChanged || Vector2.Distance(_currentPrimaryCenter, targetPrimaryCenter) > Screen.height * 0.45f)
        {
            _currentPrimaryCenter = targetPrimaryCenter;
            _currentPrimarySize = paddedPrimarySize;
            _currentSubCenter = controlCenter;
            _currentSubSize = paddedSubSize;
            _hasValidPosition = true;
        }
        else
        {
            float t = 1f - Mathf.Exp(-_moveSmoothSpeed * Time.unscaledDeltaTime);
            _currentPrimaryCenter = Vector2.Lerp(_currentPrimaryCenter, targetPrimaryCenter, t);
            _currentPrimarySize = Vector2.Lerp(_currentPrimarySize, paddedPrimarySize, t);
            _currentSubCenter = Vector2.Lerp(_currentSubCenter, controlCenter, t);
            _currentSubSize = Vector2.Lerp(_currentSubSize, paddedSubSize, t);
        }

        SetOverlayVisible(true);
        ApplyGothicLayoutAndAnimation(
            scale,
            hasCompositeRow,
            showAdjustChevrons,
            canDecrease,
            canIncrease,
            selectable != null && selectable.IsInteractable());
    }

    private bool ShouldShowFeedback(out GameObject selectedObj, out Selectable selectable)
    {
        selectedObj = null;
        selectable = null;

        if (EventSystem.current == null)
            return false;

        if (UIManager.Instance != null)
        {
            GameState state = UIManager.Instance.CurrentState;
            if (state == GameState.Gameplay)
                return false;

            if (state == GameState.Dialogue && !UIManager.Instance.IsDialogueChoiceActive)
                return false;
        }

        selectedObj = EventSystem.current.currentSelectedGameObject;
        if (selectedObj == null || !selectedObj.activeInHierarchy)
            return false;

        if (!selectedObj.TryGetComponent(out selectable))
            return false;

        return true;
    }

    private bool TryResolveRowBounds(
        GameObject selectedObj,
        RectTransform controlRect,
        Vector2 controlCenter,
        Vector2 controlSize,
        out Vector2 rowCenter,
        out Vector2 rowSize,
        out Transform textScopeRoot,
        out bool showAdjustChevrons,
        out bool canDecrease,
        out bool canIncrease)
    {
        rowCenter = controlCenter;
        rowSize = controlSize;
        textScopeRoot = selectedObj.transform;
        showAdjustChevrons = false;
        canDecrease = false;
        canIncrease = false;

        // 1. Proveedores explícitos de filas de estadísticas (IntroOnboardingUI / StatsUI)
        for (int i = 0; i < _rowProviders.Count; i++)
        {
            IGothicRowHighlightProvider provider = _rowProviders[i];
            if (provider == null || (provider is Object unityObj && unityObj == null))
                continue;

            if (provider.TryGetRowBoundsForSelectable(selectedObj, out RectTransform[] elements, out canDecrease, out canIncrease) &&
                elements != null && elements.Length > 0)
            {
                if (TryGetCombinedScreenBounds(elements, out rowCenter, out rowSize))
                {
                    textScopeRoot = elements[0] != null ? elements[0].transform : selectedObj.transform;
                    showAdjustChevrons = true;
                    return true;
                }
            }
        }

        // 2. Filas de opciones (Sliders de Audio, Dropdowns y Toggles de Gráficos)
        bool isSlider = selectedObj.TryGetComponent<Slider>(out var slider);
        bool isDropdown = selectedObj.TryGetComponent<TMP_Dropdown>(out _);
        bool isToggle = !isDropdown && selectedObj.TryGetComponent<Toggle>(out _);

        // Si el Toggle es un ítem dentro de una lista desplegable abierta ("Dropdown List"), resaltar solo ese ítem
        if (isToggle && IsInsideDropdownPopupList(selectedObj.transform))
        {
            return false;
        }

        if (isSlider || isDropdown || isToggle)
        {
            if (isSlider && slider != null)
            {
                showAdjustChevrons = true;
                canDecrease = slider.value > slider.minValue + 0.001f;
                canIncrease = slider.value < slider.maxValue - 0.001f;
            }

            RectTransform parentRow = controlRect.parent as RectTransform;
            if (parentRow != null && IsLikelyOptionRowContainer(parentRow, controlSize))
            {
                if (TryGetCombinedChildrenScreenBounds(parentRow, out rowCenter, out rowSize))
                {
                    textScopeRoot = parentRow;
                    return Vector2.Distance(rowSize, controlSize) > 28f;
                }
            }
        }

        return false;
    }

    private static bool IsInsideDropdownPopupList(Transform t)
    {
        Transform cur = t;
        int depth = 0;
        while (cur != null && depth < 6)
        {
            if (cur.name == "Dropdown List")
                return true;
            cur = cur.parent;
            depth++;
        }
        return false;
    }

    private bool IsLikelyOptionRowContainer(RectTransform parentRow, Vector2 controlSize)
    {
        // Una fila horizontal contiene la etiqueta de la opción + su control (1 a 4 controles/hijos), no todo el panel
        Selectable[] childSelectables = parentRow.GetComponentsInChildren<Selectable>(false);
        if (childSelectables.Length > 3)
            return false;

        if (!TryGetCombinedChildrenScreenBounds(parentRow, out _, out Vector2 parentBoundsSize))
            return false;

        return parentBoundsSize.y <= Mathf.Max(controlSize.y * 2.6f, Screen.height * 0.14f) &&
               parentBoundsSize.x >= controlSize.x * 1.15f;
    }

    private void ApplyGothicLayoutAndAnimation(
        float scale,
        bool showSubControlFrame,
        bool showChevrons,
        bool canDecrease,
        bool canIncrease,
        bool isInteractable)
    {
        float breathWave = Mathf.Sin(Time.unscaledTime * _breathingSpeed);
        float breath01 = (breathWave + 1f) * 0.5f;
        float flareT = _emberFlareTimer > 0f ? Mathf.Clamp01(_emberFlareTimer / EmberFlareDuration) : 0f;
        float pulseExpand = flareT * (6f * scale);

        Vector2 finalSize = _currentPrimarySize + new Vector2(pulseExpand * 2f, pulseExpand * 0.7f);
        _primaryRoot.anchoredPosition = _currentPrimaryCenter;
        _primaryRoot.sizeDelta = finalSize;

        Color goldColor = Color.Lerp(_filigreeGoldColor, _flareGoldColor, flareT);
        if (!isInteractable)
            goldColor.a *= 0.55f;

        Color bandColor = Color.Lerp(_emberBandColor, new Color(0.98f, 0.78f, 0.38f, 0.42f), flareT);
        bandColor.a *= Mathf.Lerp(0.86f, 1.08f, breath01);
        _emberGlowBand.color = bandColor;

        Color shadowColor = _obsidianShadowColor;
        shadowColor.a *= Mathf.Lerp(0.9f, 1.0f, breath01);
        _shadowBackplate.color = shadowColor;

        float hairlineHeight = Mathf.Max(1.6f, 2.2f * scale);
        _topFiligreeLine.rectTransform.sizeDelta = new Vector2(0f, hairlineHeight);
        _bottomFiligreeLine.rectTransform.sizeDelta = new Vector2(0f, hairlineHeight);
        _topFiligreeLine.color = goldColor;
        _bottomFiligreeLine.color = goldColor;

        float diamondSize = Mathf.Lerp(9f, 11.5f, flareT) * scale;
        _topCenterDiamond.rectTransform.sizeDelta = new Vector2(diamondSize, diamondSize);
        _bottomCenterDiamond.rectTransform.sizeDelta = new Vector2(diamondSize, diamondSize);
        _topCenterDiamond.color = goldColor;
        _bottomCenterDiamond.color = goldColor;

        // Remates laterales en punta de lanza gótica (respiración suave hacia adentro/afuera)
        float finialSize = Mathf.Clamp(finalSize.y * 0.62f, 20f * scale, 34f * scale);
        float breathOffset = (breathWave * _finialBreathPixels * scale) + (flareT * 4f * scale);
        float lateralPad = (8f * scale) + breathOffset;

        _leftFinialRect.sizeDelta = new Vector2(finialSize, finialSize);
        _rightFinialRect.sizeDelta = new Vector2(finialSize, finialSize);
        _leftFinialRect.anchoredPosition = new Vector2(-lateralPad, 0f);
        _rightFinialRect.anchoredPosition = new Vector2(lateralPad, 0f);
        _leftFinialImage.color = goldColor;
        _rightFinialImage.color = goldColor;

        float cornerSize = Mathf.Clamp(finalSize.y * 0.34f, 10f * scale, 18f * scale);
        Color cornerColor = goldColor;
        cornerColor.a *= 0.85f;
        for (int i = 0; i < 4; i++)
        {
            _cornerBrackets[i].rectTransform.sizeDelta = new Vector2(cornerSize, cornerSize);
            _cornerBrackets[i].color = cornerColor;
        }

        // Sub-marco del control puntual (cuando se resalta una fila completa de estadística u opción)
        bool displaySub = showSubControlFrame || showChevrons;
        if (_subControlRoot.gameObject.activeSelf != displaySub)
            _subControlRoot.gameObject.SetActive(displaySub);

        if (displaySub)
        {
            _subControlRoot.anchoredPosition = _currentSubCenter;
            _subControlRoot.sizeDelta = _currentSubSize + new Vector2(pulseExpand, pulseExpand * 0.5f);

            float subBorderThickness = Mathf.Max(1.4f, 1.8f * scale);
            Color subColor = Color.Lerp(goldColor, _flareGoldColor, 0.35f);
            subColor.a = showSubControlFrame ? 0.85f : 0f;

            for (int i = 0; i < 4; i++)
            {
                _subControlBorders[i].color = subColor;
                RectTransform brt = _subControlBorders[i].rectTransform;
                brt.sizeDelta = (i < 2) ? new Vector2(0f, subBorderThickness) : new Vector2(subBorderThickness, 0f);
            }

            if (_leftAdjustChevron.gameObject.activeSelf != showChevrons)
                _leftAdjustChevron.gameObject.SetActive(showChevrons);
            if (_rightAdjustChevron.gameObject.activeSelf != showChevrons)
                _rightAdjustChevron.gameObject.SetActive(showChevrons);

            if (showChevrons)
            {
                float chevSlide = Mathf.Abs(breathWave) * (3.5f * scale);
                float fontSize = Mathf.Clamp(16f * scale, 12f, 24f);

                _leftAdjustChevron.fontSize = fontSize;
                _rightAdjustChevron.fontSize = fontSize;

                _leftAdjustChevron.rectTransform.anchoredPosition = new Vector2(-(12f * scale) - chevSlide, 0f);
                _rightAdjustChevron.rectTransform.anchoredPosition = new Vector2((12f * scale) + chevSlide, 0f);

                Color leftCol = goldColor;
                leftCol.a = canDecrease ? 0.95f : 0.22f;
                _leftAdjustChevron.color = leftCol;

                Color rightCol = goldColor;
                rightCol.a = canIncrease ? 0.95f : 0.22f;
                _rightAdjustChevron.color = rightCol;
            }
        }
    }

    private void UpdateIlluminatedTexts(Transform scopeRoot)
    {
        RestoreAllTintedTexts();
        if (scopeRoot == null) return;

        // No alterar el texto interno de un InputField editable
        if (scopeRoot.TryGetComponent<TMP_InputField>(out _))
            return;

        TMP_Text[] texts = scopeRoot.GetComponentsInChildren<TMP_Text>(false);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text t = texts[i];
            if (t == null || t.GetComponentInParent<TMP_InputField>() != null)
                continue;

            Color orig = t.color;
            // Solo iluminar textos neutros/grisáceos/blancos para respetar colores semánticos (ej. errores en rojo)
            float maxChannelDiff = Mathf.Max(Mathf.Abs(orig.r - orig.g), Mathf.Max(Mathf.Abs(orig.g - orig.b), Mathf.Abs(orig.r - orig.b)));
            if (maxChannelDiff <= 0.22f && orig.a > 0.2f)
            {
                _tintedTextsOriginalColors[t] = orig;
                Color illuminated = _selectedTextColor;
                illuminated.a = Mathf.Max(orig.a, 0.95f);
                t.color = illuminated;
            }
        }
    }

    private void RestoreAllTintedTexts()
    {
        if (_tintedTextsOriginalColors.Count == 0) return;

        foreach (var kvp in _tintedTextsOriginalColors)
        {
            if (kvp.Key != null)
                kvp.Key.color = kvp.Value;
        }
        _tintedTextsOriginalColors.Clear();
    }

    private bool TryGetCombinedChildrenScreenBounds(RectTransform root, out Vector2 center, out Vector2 size)
    {
        Graphic[] graphics = root.GetComponentsInChildren<Graphic>(false);
        if (graphics == null || graphics.Length == 0)
            return TryGetScreenBounds(root, out center, out size);

        RectTransform[] rects = new RectTransform[graphics.Length];
        for (int i = 0; i < graphics.Length; i++)
            rects[i] = graphics[i].rectTransform;

        return TryGetCombinedScreenBounds(rects, out center, out size);
    }

    private bool TryGetCombinedScreenBounds(RectTransform[] elements, out Vector2 center, out Vector2 size)
    {
        center = Vector2.zero;
        size = Vector2.zero;

        bool hasAny = false;
        Vector2 min = new(float.MaxValue, float.MaxValue);
        Vector2 max = new(float.MinValue, float.MinValue);

        for (int i = 0; i < elements.Length; i++)
        {
            RectTransform rt = elements[i];
            if (rt == null || !rt.gameObject.activeInHierarchy)
                continue;

            if (TryGetScreenMinMax(rt, out Vector2 rtMin, out Vector2 rtMax))
            {
                min = Vector2.Min(min, rtMin);
                max = Vector2.Max(max, rtMax);
                hasAny = true;
            }
        }

        if (!hasAny) return false;

        size = max - min;
        if (size.x < 4f || size.y < 4f) return false;

        center = (min + max) * 0.5f;
        return true;
    }

    private bool TryGetScreenBounds(RectTransform target, out Vector2 center, out Vector2 size)
    {
        center = Vector2.zero;
        size = Vector2.zero;

        if (!TryGetScreenMinMax(target, out Vector2 min, out Vector2 max))
            return false;

        size = max - min;
        if (size.x < 4f || size.y < 4f)
            return false;

        center = (min + max) * 0.5f;
        return true;
    }

    private bool TryGetScreenMinMax(RectTransform target, out Vector2 min, out Vector2 max)
    {
        min = new Vector2(float.MaxValue, float.MaxValue);
        max = new Vector2(float.MinValue, float.MinValue);

        Canvas parentCanvas = target.GetComponentInParent<Canvas>();
        Camera uiCam = null;
        if (parentCanvas != null)
        {
            Canvas root = parentCanvas.rootCanvas;
            if (root.renderMode != RenderMode.ScreenSpaceOverlay)
                uiCam = root.worldCamera;
        }

        target.GetWorldCorners(_worldCornersBuffer);
        for (int i = 0; i < 4; i++)
        {
            Vector2 pt = RectTransformUtility.WorldToScreenPoint(uiCam, _worldCornersBuffer[i]);
            min = Vector2.Min(min, pt);
            max = Vector2.Max(max, pt);
        }

        return (max.x - min.x) >= 2f && (max.y - min.y) >= 2f;
    }

    private void SetOverlayVisible(bool visible)
    {
        if (_primaryRoot != null && _primaryRoot.gameObject.activeSelf != visible)
            _primaryRoot.gameObject.SetActive(visible);

        if (!visible && _subControlRoot != null && _subControlRoot.gameObject.activeSelf)
            _subControlRoot.gameObject.SetActive(false);
    }

    // =========================================================================
    // CONSTRUCCIÓN DE LA JERARQUÍA UI Y TEXTURAS PROCEDURALES GÓTICAS
    // =========================================================================

    private void BuildOverlayHierarchy()
    {
        GameObject canvasObj = new("GothicSelectionOverlayCanvas");
        canvasObj.transform.SetParent(transform, false);

        _overlayCanvas = canvasObj.AddComponent<Canvas>();
        _overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Superior a TMP_Dropdown popup list (sortingOrder = 30000) para verse también sobre listas desplegables
        _overlayCanvas.sortingOrder = 30100;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

        _rootCanvasGroup = canvasObj.AddComponent<CanvasGroup>();
        _rootCanvasGroup.interactable = false;
        _rootCanvasGroup.blocksRaycasts = false;

        // Contenedor primario
        GameObject primaryObj = new("GothicPrimaryHighlight");
        primaryObj.transform.SetParent(canvasObj.transform, false);
        _primaryRoot = primaryObj.AddComponent<RectTransform>();
        _primaryRoot.anchorMin = Vector2.zero;
        _primaryRoot.anchorMax = Vector2.zero;
        _primaryRoot.pivot = new Vector2(0.5f, 0.5f);

        // Sombra abisal difuminada + banda de brasa dorada estilo Dark Souls
        _shadowBackplate = CreateStretchedChildImage("ObsidianVignette", _primaryRoot, _emberBandSprite, _obsidianShadowColor);
        _emberGlowBand = CreateStretchedChildImage("EmberGlowBand", _primaryRoot, _emberBandSprite, _emberBandColor);

        // Líneas de filigrana superior e inferior afiladas en los extremos
        _topFiligreeLine = CreateEdgeLine("TopFiligreeHairline", _primaryRoot, isTop: true);
        _bottomFiligreeLine = CreateEdgeLine("BottomFiligreeHairline", _primaryRoot, isTop: false);

        // Nodos centrales en diamante de 4 puntas (eco del divisor de ROTBOUND)
        _topCenterDiamond = CreateCenterDiamond("TopDiamondNode", _primaryRoot, anchorY: 1f);
        _bottomCenterDiamond = CreateCenterDiamond("BottomDiamondNode", _primaryRoot, anchorY: 0f);

        // Remates laterales en punta de lanza gótica (izquierda y derecha)
        _leftFinialImage = CreateLateralFinial("LeftGothicFinial", _primaryRoot, isLeft: true, out _leftFinialRect);
        _rightFinialImage = CreateLateralFinial("RightGothicFinial", _primaryRoot, isLeft: false, out _rightFinialRect);

        // Esquinas de filigrana gótica
        CreateCornerBrackets(_primaryRoot);

        // Sub-marco secundario para controles dentro de filas (flechas +/-, sliders, dropdowns)
        BuildSubControlFrame(canvasObj.transform);

        SetOverlayVisible(false);
    }

    private static Image CreateStretchedChildImage(string name, RectTransform parent, Sprite sprite, Color color)
    {
        GameObject go = new(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = go.AddComponent<Image>();
        img.raycastTarget = false;
        img.sprite = sprite;
        img.color = color;
        return img;
    }

    private Image CreateEdgeLine(string name, RectTransform parent, bool isTop)
    {
        GameObject go = new(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        float y = isTop ? 1f : 0f;
        rt.anchorMin = new Vector2(0f, y);
        rt.anchorMax = new Vector2(1f, y);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, 2f);

        Image img = go.AddComponent<Image>();
        img.raycastTarget = false;
        img.sprite = _taperedLineSprite;
        img.color = _filigreeGoldColor;
        return img;
    }

    private Image CreateCenterDiamond(string name, RectTransform parent, float anchorY)
    {
        GameObject go = new(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, anchorY);
        rt.anchorMax = new Vector2(0.5f, anchorY);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(10f, 10f);

        Image img = go.AddComponent<Image>();
        img.raycastTarget = false;
        img.sprite = _diamondCrestSprite;
        img.color = _filigreeGoldColor;
        return img;
    }

    private Image CreateLateralFinial(string name, RectTransform parent, bool isLeft, out RectTransform rect)
    {
        GameObject go = new(name);
        go.transform.SetParent(parent, false);
        rect = go.AddComponent<RectTransform>();
        float x = isLeft ? 0f : 1f;
        rect.anchorMin = new Vector2(x, 0.5f);
        rect.anchorMax = new Vector2(x, 0.5f);
        rect.pivot = new Vector2(isLeft ? 1f : 0f, 0.5f);
        rect.localScale = new Vector3(isLeft ? 1f : -1f, 1f, 1f);
        rect.sizeDelta = new Vector2(26f, 26f);

        Image img = go.AddComponent<Image>();
        img.raycastTarget = false;
        img.sprite = _gothicFinialSprite;
        img.preserveAspect = true;
        img.color = _filigreeGoldColor;
        return img;
    }

    private void CreateCornerBrackets(RectTransform parent)
    {
        // 0=TopLeft, 1=TopRight, 2=BottomLeft, 3=BottomRight
        Vector2[] anchors =
        {
            new(0f, 1f),
            new(1f, 1f),
            new(0f, 0f),
            new(1f, 0f)
        };
        Vector3[] scales =
        {
            new(1f, 1f, 1f),
            new(-1f, 1f, 1f),
            new(1f, -1f, 1f),
            new(-1f, -1f, 1f)
        };

        for (int i = 0; i < 4; i++)
        {
            GameObject go = new($"GothicCorner_{i}");
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchors[i];
            rt.anchorMax = anchors[i];
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = Vector2.zero;
            rt.localScale = scales[i];
            rt.sizeDelta = new Vector2(14f, 14f);

            Image img = go.AddComponent<Image>();
            img.raycastTarget = false;
            img.sprite = _cornerBracketSprite;
            img.color = _filigreeGoldColor;
            _cornerBrackets[i] = img;
        }
    }

    private void BuildSubControlFrame(Transform canvasParent)
    {
        GameObject subObj = new("GothicSubControlFocus");
        subObj.transform.SetParent(canvasParent, false);
        _subControlRoot = subObj.AddComponent<RectTransform>();
        _subControlRoot.anchorMin = Vector2.zero;
        _subControlRoot.anchorMax = Vector2.zero;
        _subControlRoot.pivot = new Vector2(0.5f, 0.5f);

        string[] names = { "Top", "Bottom", "Left", "Right" };
        for (int i = 0; i < 4; i++)
        {
            GameObject b = new(names[i]);
            b.transform.SetParent(_subControlRoot, false);
            RectTransform rt = b.AddComponent<RectTransform>();
            Image img = b.AddComponent<Image>();
            img.raycastTarget = false;
            img.sprite = (i < 2) ? _taperedLineSprite : null;
            img.color = _filigreeGoldColor;
            _subControlBorders[i] = img;

            switch (i)
            {
                case 0:
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(1f, 1f);
                    rt.pivot = new Vector2(0.5f, 1f);
                    break;
                case 1:
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(1f, 0f);
                    rt.pivot = new Vector2(0.5f, 0f);
                    break;
                case 2:
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0f, 0.5f);
                    break;
                case 3:
                    rt.anchorMin = new Vector2(1f, 0f);
                    rt.anchorMax = new Vector2(1f, 1f);
                    rt.pivot = new Vector2(1f, 0.5f);
                    break;
            }
        }

        _leftAdjustChevron = CreateAdjustChevron("LeftChevron", _subControlRoot, isLeft: true);
        _rightAdjustChevron = CreateAdjustChevron("RightChevron", _subControlRoot, isLeft: false);
        subObj.SetActive(false);
    }

    private TextMeshProUGUI CreateAdjustChevron(string name, RectTransform parent, bool isLeft)
    {
        GameObject go = new(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        float x = isLeft ? 0f : 1f;
        rt.anchorMin = new Vector2(x, 0.5f);
        rt.anchorMax = new Vector2(x, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(24f, 24f);

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.raycastTarget = false;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.text = isLeft ? "◄" : "►";
        tmp.fontSize = 16f;
        tmp.color = _filigreeGoldColor;
        return tmp;
    }

    private void GenerateGothicSprites()
    {
        _emberBandTex = BuildFeatheredBandTexture(128, 64);
        _emberBandSprite = Sprite.Create(_emberBandTex, new Rect(0, 0, 128, 64), new Vector2(0.5f, 0.5f));

        _taperedLineTex = BuildTaperedFiligreeLineTexture(128, 8);
        _taperedLineSprite = Sprite.Create(_taperedLineTex, new Rect(0, 0, 128, 8), new Vector2(0.5f, 0.5f));

        _gothicFinialTex = BuildGothicSpearFinialTexture(64);
        _gothicFinialSprite = Sprite.Create(_gothicFinialTex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));

        _diamondCrestTex = BuildFourPointStarTexture(32);
        _diamondCrestSprite = Sprite.Create(_diamondCrestTex, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f));

        _cornerBracketTex = BuildGothicCornerTexture(32);
        _cornerBracketSprite = Sprite.Create(_cornerBracketTex, new Rect(0, 0, 32, 32), new Vector2(0f, 1f));
    }

    private static Texture2D BuildFeatheredBandTexture(int width, int height)
    {
        Texture2D tex = CreateCleanTexture(width, height);
        Color[] pixels = new Color[width * height];

        for (int y = 0; y < height; y++)
        {
            float ny = Mathf.Abs(((y + 0.5f) / height) * 2f - 1f);
            float vy = Mathf.SmoothStep(1f, 0f, ny);

            for (int x = 0; x < width; x++)
            {
                float nx = Mathf.Abs(((x + 0.5f) / width) * 2f - 1f);
                float vx = Mathf.SmoothStep(1f, 0f, Mathf.Pow(nx, 1.35f));
                float alpha = vx * vy;
                pixels[(y * width) + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static Texture2D BuildTaperedFiligreeLineTexture(int width, int height)
    {
        Texture2D tex = CreateCleanTexture(width, height);
        Color[] pixels = new Color[width * height];
        float centerY = (height - 1) * 0.5f;

        for (int y = 0; y < height; y++)
        {
            float dy = Mathf.Abs(y - centerY) / Mathf.Max(1f, centerY);
            float coreY = Mathf.Clamp01(1f - (dy * 1.45f));

            for (int x = 0; x < width; x++)
            {
                float nx = Mathf.Abs(((x + 0.5f) / width) * 2f - 1f);
                float taperX = Mathf.SmoothStep(1f, 0f, nx);
                pixels[(y * width) + x] = new Color(1f, 1f, 1f, coreY * taperX);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    /// <summary>
    /// Construye un ornamento gótico en punta de lanza / cruz estrellada con ojo romboidal hueco,
    /// inspirado directamente en los remates de MenuRotbound.png y StatsBG.png.
    /// La punta principal apunta hacia la derecha (+X, hacia la opción seleccionada).
    /// </summary>
    private static Texture2D BuildGothicSpearFinialTexture(int size)
    {
        Texture2D tex = CreateCleanTexture(size, size);
        Color[] pixels = new Color[size * size];

        float cx = size * 0.42f;
        float cy = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - cx) / (size * 0.5f);
                float dy = Mathf.Abs(y - cy) / (size * 0.5f);

                float alpha = 0f;

                // Lanza horizontal asimétrica (punta larga hacia +X, cola fina hacia -X)
                float spearHalfLen = dx >= 0f ? 1.05f : 0.68f;
                float normX = Mathf.Abs(dx) / spearHalfLen;
                if (normX <= 1f)
                {
                    float spearHalfThick = Mathf.Lerp(0.20f, 0.0f, Mathf.Pow(normX, 0.68f));
                    float edge = spearHalfThick - dy;
                    if (edge > -0.04f)
                        alpha = Mathf.Max(alpha, Mathf.Clamp01((edge + 0.04f) / 0.06f));
                }

                // Espinas verticales góticas cruzadas (cruz de 4 puntas cóncavas)
                float vertNormY = dy / 0.72f;
                if (vertNormY <= 1f)
                {
                    float vertHalfThick = Mathf.Lerp(0.14f, 0.0f, Mathf.Pow(vertNormY, 0.62f));
                    float edgeV = vertHalfThick - Mathf.Abs(dx);
                    if (edgeV > -0.04f)
                        alpha = Mathf.Max(alpha, Mathf.Clamp01((edgeV + 0.04f) / 0.06f));
                }

                // Rombo exterior de filigrana fina alrededor del núcleo
                float diamondDist = (Mathf.Abs(dx) * 1.15f) + (dy * 1.35f);
                float ringDelta = Mathf.Abs(diamondDist - 0.34f);
                if (ringDelta < 0.055f)
                {
                    alpha = Mathf.Max(alpha, Mathf.Clamp01(1f - (ringDelta / 0.055f)) * 0.9f);
                }

                // Ojo hueco interior para darle aspecto de herrería gótica calada
                if (diamondDist < 0.16f)
                {
                    float cutout = Mathf.Clamp01((0.16f - diamondDist) / 0.05f);
                    alpha *= (1f - cutout * 0.85f);
                }

                pixels[(y * size) + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static Texture2D BuildFourPointStarTexture(int size)
    {
        Texture2D tex = CreateCleanTexture(size, size);
        Color[] pixels = new Color[size * size];
        float c = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - c) / c;
                float dy = Mathf.Abs(y - c) / c;

                // Estrella cóncava de 4 puntas: |x|^0.55 + |y|^0.55 <= 1
                float starMetric = Mathf.Pow(dx, 0.55f) + Mathf.Pow(dy, 0.55f);
                float alpha = Mathf.Clamp01((1.02f - starMetric) / 0.16f);
                pixels[(y * size) + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static Texture2D BuildGothicCornerTexture(int size)
    {
        Texture2D tex = CreateCleanTexture(size, size);
        Color[] pixels = new Color[size * size];

        // Esquina superior-izquierda en coordenadas de textura (y = size-1 es arriba, x = 0 es izquierda)
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float fromLeft = x / (float)(size - 1);
                float fromTop = (size - 1 - y) / (float)(size - 1);

                float stroke = 2.1f / size;
                float alpha = 0f;

                // Brazo horizontal superior afilado hacia la derecha
                if (fromTop <= stroke * 1.4f)
                {
                    float taper = Mathf.SmoothStep(1f, 0f, fromLeft);
                    float thick = Mathf.Clamp01(1f - (fromTop / (stroke * 1.4f)));
                    alpha = Mathf.Max(alpha, taper * thick);
                }

                // Brazo vertical izquierdo afilado hacia abajo
                if (fromLeft <= stroke * 1.4f)
                {
                    float taper = Mathf.SmoothStep(1f, 0f, fromTop);
                    float thick = Mathf.Clamp01(1f - (fromLeft / (stroke * 1.4f)));
                    alpha = Mathf.Max(alpha, taper * thick);
                }

                // Pequeña espina diagonal interior en el vértice
                if (fromLeft < 0.24f && fromTop < 0.24f && Mathf.Abs(fromLeft - fromTop) < stroke)
                {
                    float diagFade = 1f - ((fromLeft + fromTop) / 0.48f);
                    alpha = Mathf.Max(alpha, Mathf.Clamp01(diagFade) * 0.75f);
                }

                pixels[(y * size) + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateCleanTexture(int width, int height)
    {
        return new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
    }
}
