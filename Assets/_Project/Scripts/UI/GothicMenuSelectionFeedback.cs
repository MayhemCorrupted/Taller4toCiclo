using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Permite a paneles compuestos (como Estadísticas) indicar los RectTransforms de toda una fila
/// para que el marco modular abarque la fila completa.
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
/// Procesador del New Input System para UI.Navigate que filtra stick drift, ejes descalibrados
/// al iniciar Play y ejes HID bloqueados, sin usar lecturas manuales en Update().
/// </summary>
#if UNITY_EDITOR
[UnityEditor.InitializeOnLoad]
#endif
[UnityEngine.Scripting.Preserve]
public sealed class MenuStickFilterProcessor : InputProcessor<Vector2>
{
    private struct ControlBaseline
    {
        public bool initialized;
        public Vector2 restingOffset;
    }

    private static readonly Dictionary<long, ControlBaseline> s_Baselines = new();

#if UNITY_EDITOR
    static MenuStickFilterProcessor()
    {
        RegisterProcessor();
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlayStart()
    {
        s_Baselines.Clear();
        RegisterProcessor();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterProcessor()
    {
        InputSystem.RegisterProcessor<MenuStickFilterProcessor>("MenuStickFilter");
    }

    public float minDeadzone = 0.40f;
    public float maxDeadzone = 0.95f;

    public override Vector2 Process(Vector2 value, InputControl control)
    {
        return FilterControlValue(value, control, minDeadzone, maxDeadzone);
    }

    [UnityEngine.Scripting.Preserve]
    public static Vector2 FilterControlValue(Vector2 value, InputControl control, float minDz = 0.40f, float maxDz = 0.95f)
    {
        // La cruceta digital (DpadControl) nunca debe pasar por calibración de stick analógico
        if (control is UnityEngine.InputSystem.Controls.DpadControl)
            return value;

        if (control != null && control.device != null)
        {
            long key = ((long)control.device.deviceId << 32) | (uint)control.name.GetHashCode();

            if (!s_Baselines.TryGetValue(key, out ControlBaseline state) || !state.initialized)
            {
                state = new ControlBaseline
                {
                    initialized = true,
                    restingOffset = value.magnitude > 0.22f ? value : Vector2.zero
                };
                s_Baselines[key] = state;
            }
            else if (state.restingOffset != Vector2.zero && value.magnitude <= 0.18f)
            {
                state.restingOffset = Vector2.zero;
                s_Baselines[key] = state;
            }

            if (state.restingOffset != Vector2.zero && (value - state.restingOffset).magnitude < 0.34f)
            {
                return Vector2.zero;
            }
        }

        float mag = value.magnitude;
        if (mag < minDz)
            return Vector2.zero;

        Vector2 filtered;
        if (mag >= maxDz)
        {
            filtered = value.normalized;
        }
        else
        {
            float rescaled = (mag - minDz) / Mathf.Max(0.01f, maxDz - minDz);
            filtered = value.normalized * rescaled;
        }

        // Estabilización de eje dominante en sticks analógicos para evitar saltos diagonales involuntarios
        if (control is UnityEngine.InputSystem.Controls.StickControl)
        {
            float absX = Mathf.Abs(filtered.x);
            float absY = Mathf.Abs(filtered.y);
            if (absX > absY * 1.55f)
                filtered.y = 0f;
            else if (absY > absX * 1.55f)
                filtered.x = 0f;
        }

        return filtered;
    }
}

/// <summary>
/// Composite para UI.Navigate que aplica MenuStickFilter antes de reportar EvaluateMagnitude(),
/// evitando que un joystick con drift o offset residual bloquee la cruceta digital (D-Pad)
/// durante la desambiguación de acciones tipo Value.
/// </summary>
#if UNITY_EDITOR
[UnityEditor.InitializeOnLoad]
#endif
[UnityEngine.Scripting.Preserve]
public sealed class MenuStickComposite : InputBindingComposite<Vector2>
{
    [UnityEngine.Scripting.Preserve]
    [UnityEngine.InputSystem.Layouts.InputControl(layout = "Vector2")]
    public int stick;

    [UnityEngine.Scripting.Preserve]
    public float minDeadzone = 0.40f;
    [UnityEngine.Scripting.Preserve]
    public float maxDeadzone = 0.95f;

#if UNITY_EDITOR
    static MenuStickComposite()
    {
        RegisterComposite();
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAndRegisterComposite()
    {
        RegisterComposite();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterComposite()
    {
        InputSystem.RegisterBindingComposite<MenuStickComposite>("MenuStick");
    }

    public override Vector2 ReadValue(ref InputBindingCompositeContext context)
    {
        Vector2 raw = context.ReadValue<Vector2, UnityEngine.InputSystem.Utilities.Vector2MagnitudeComparer>(
            stick,
            out InputControl sourceControl);

        return MenuStickFilterProcessor.FilterControlValue(raw, sourceControl, minDeadzone, maxDeadzone);
    }

    public override float EvaluateMagnitude(ref InputBindingCompositeContext context)
    {
        float filteredMag = ReadValue(ref context).magnitude;
        if (filteredMag <= 0f)
            return 0f;

        // Mantener el stick analógico ligeramente por debajo de 1.0 en magnitud para que
        // la cruceta digital (1.0) y el teclado (1.0) nunca queden bloqueados si el usuario
        // presiona ambos o hay descalibración residual.
        return Mathf.Min(0.95f, filteredMag);
    }
}

/// <summary>
/// Rastrea el estado Selected nativo de cada Button o elemento interactuable (OnSelect / OnDeselect).
/// </summary>
[DisallowMultipleComponent]
public sealed class UIElementSelectedTracker : MonoBehaviour, ISelectHandler, IDeselectHandler
{
    public Selectable Element { get; private set; }
    public Button AsButton { get; private set; }
    public bool IsSelected { get; private set; }

    private GothicMenuSelectionFeedback _owner;

    public void Bind(GothicMenuSelectionFeedback owner, Selectable element)
    {
        _owner = owner;
        Element = element;
        AsButton = element as Button;

        bool currentlyFocused = EventSystem.current != null &&
                                EventSystem.current.currentSelectedGameObject == gameObject &&
                                gameObject.activeInHierarchy;
        IsSelected = currentlyFocused;
    }

    public void OnSelect(BaseEventData eventData)
    {
        IsSelected = true;
        if (_owner != null)
            _owner.NotifyElementSelected(Element);
    }

    public void OnDeselect(BaseEventData eventData)
    {
        IsSelected = false;
        if (_owner != null)
            _owner.NotifyElementDeselected(Element);
    }

    private void OnDisable()
    {
        if (IsSelected)
        {
            IsSelected = false;
            if (_owner != null)
                _owner.NotifyElementDeselected(Element);
        }
    }
}

/// <summary>
/// Sistema de feedback visual gótico por escena para navegación con mando y teclado.
/// Se coloca directamente en cada escena (sin DontDestroyOnLoad) y permite extraer todos los
/// botones e interactuables mediante ContextMenu.
/// </summary>
public class GothicMenuSelectionFeedback : MonoBehaviour
{
    public static GothicMenuSelectionFeedback Instance { get; private set; }

    [Header("Elementos de la Escena (Extraer con ContextMenu)")]
    [Tooltip("Array con todos los botones de la escena detectados mediante ContextMenu.")]
    [SerializeField] private Button[] _buttons = Array.Empty<Button>();

    [Tooltip("Otros apartados interactuables de la escena (InputFields, Sliders, Toggles, Dropdowns).")]
    [SerializeField] private Selectable[] _otherInteractables = Array.Empty<Selectable>();

    [Tooltip("Si está activo, completa en Awake cualquier botón o interactuable nuevo que falte en los arrays.")]
    [SerializeField] private bool _autoDetectMissingOnAwake = true;

    [Header("Tamaño Modular y Movimiento")]
    [SerializeField] private Vector2 _framePadding = new(28f, 12f);
    [SerializeField] private Vector2 _minFrameSize = new(96f, 34f);
    [SerializeField] private float _moveSpeed = 24f;
    [SerializeField] private float _pulseSpeed = 3.2f;
    [SerializeField] private float _sideArrowBreath = 4.0f;

    [Header("Colores Góticos")]
    [SerializeField] private Color _glowColor = new(0.82f, 0.58f, 0.22f, 0.25f);
    [SerializeField] private Color _glowFlashColor = new(0.98f, 0.78f, 0.38f, 0.42f);
    [SerializeField] private Color _shadowColor = new(0.05f, 0.04f, 0.03f, 0.42f);
    [SerializeField] private Color _borderColor = new(0.93f, 0.80f, 0.54f, 0.94f);
    [SerializeField] private Color _flashColor = new(1.0f, 0.94f, 0.76f, 1.0f);
    [SerializeField] private Color _selectedTextColor = new(0.99f, 0.93f, 0.78f, 1.0f);

    // Estado de selección actual basado en el estado Selected de los botones/interactuables
    private readonly List<UIElementSelectedTracker> _buttonTrackers = new();
    private readonly List<UIElementSelectedTracker> _interactableTrackers = new();
    private readonly HashSet<Selectable> _registeredElements = new();
    private readonly List<IGothicRowHighlightProvider> _rowProviders = new();
    private readonly Dictionary<TMP_Text, Color> _originalTextColors = new();
    private readonly Vector3[] _cornersBuffer = new Vector3[4];

    private Selectable _selectedElement;
    private Button _selectedButton;
    private Selectable _lastVisualElement;
    private Transform _lastPanelRoot;

    private bool _hasPosition;
    private Vector2 _currentCenter;
    private Vector2 _currentSize;
    private Vector2 _currentSubCenter;
    private Vector2 _currentSubSize;
    private float _flashTimer;
    private const float FlashDuration = 0.22f;

    // Elementos visuales del marco modular
    private Canvas _canvas;
    private RectTransform _frameRect;
    private Image _shadowImage;
    private Image _glowImage;
    private Image _topLine;
    private Image _bottomLine;
    private Image _topDiamond;
    private Image _bottomDiamond;
    private RectTransform _leftArrowRect;
    private RectTransform _rightArrowRect;
    private Image _leftArrowImage;
    private Image _rightArrowImage;
    private readonly Image[] _cornerImages = new Image[4];

    // Sub-marco para controles dentro de filas compuestas (Sliders / Estadísticas)
    private RectTransform _subFrameRect;
    private readonly Image[] _subFrameBorders = new Image[4];
    private TextMeshProUGUI _leftChevronText;
    private TextMeshProUGUI _rightChevronText;

    // Texturas y Sprites procedurales
    private Texture2D _bandTex;
    private Texture2D _lineTex;
    private Texture2D _arrowTex;
    private Texture2D _diamondTex;
    private Texture2D _cornerTex;

    private Sprite _bandSprite;
    private Sprite _lineSprite;
    private Sprite _arrowSprite;
    private Sprite _diamondSprite;
    private Sprite _cornerSprite;

    private static PlayerInputActions s_FallbackUIActions;
    private static bool s_QuittingHooked;

    // =========================================================================
    // EXTRACCIÓN POR CONTEXT MENU EN EL INSPECTOR
    // =========================================================================

    [ContextMenu("Extraer Botones de la Escena")]
    public void ExtractSceneButtons()
    {
        List<Button> foundButtons = new();
        List<Selectable> foundOthers = new();

        if (gameObject.scene.IsValid())
        {
            GameObject[] roots = gameObject.scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Selectable[] all = roots[r].GetComponentsInChildren<Selectable>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    Selectable sel = all[i];
                    if (sel == null || ShouldIgnoreSelectable(sel))
                        continue;

                    if (sel is Button btn)
                    {
                        if (!foundButtons.Contains(btn))
                            foundButtons.Add(btn);
                    }
                    else
                    {
                        if (!foundOthers.Contains(sel))
                            foundOthers.Add(sel);
                    }
                }
            }
        }

        _buttons = foundButtons.ToArray();
        _otherInteractables = foundOthers.ToArray();

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.EditorUtility.SetDirty(this);
            if (gameObject.scene.IsValid())
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            Debug.Log($"[GothicMenuSelectionFeedback] Extraídos {_buttons.Length} botones y {_otherInteractables.Length} interactuables en la escena '{gameObject.scene.name}'.", this);
        }
#endif
    }

    private static bool ShouldIgnoreSelectable(Selectable sel)
    {
        if (sel.navigation.mode == Navigation.Mode.None)
            return true;

        // Ignorar plantillas internas inactivas de TMP_Dropdown ("Template")
        Transform cur = sel.transform;
        while (cur != null)
        {
            if (cur.name == "Template")
                return true;
            cur = cur.parent;
        }

        return false;
    }

    // =========================================================================
    // CICLO DE VIDA (POR ESCENA, SIN DONTDESTROYONLOAD)
    // =========================================================================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        EnsureCleanSceneUIInputModules();

        if (_autoDetectMissingOnAwake || ((_buttons == null || _buttons.Length == 0) && (_otherInteractables == null || _otherInteractables.Length == 0)))
        {
            MergeMissingSceneElements();
        }

        RegisterTrackedElements();
        FindRowProvidersInScene();
        CreateSprites();
        CreateOverlayUI();
    }

    private void OnDisable()
    {
        RestoreOriginalTexts();
        SetFrameVisible(false);
    }

    private void OnDestroy()
    {
        RestoreOriginalTexts();

        if (_bandTex != null) Destroy(_bandTex);
        if (_lineTex != null) Destroy(_lineTex);
        if (_arrowTex != null) Destroy(_arrowTex);
        if (_diamondTex != null) Destroy(_diamondTex);
        if (_cornerTex != null) Destroy(_cornerTex);

        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (_flashTimer > 0f)
            _flashTimer = Mathf.Max(0f, _flashTimer - Time.unscaledDeltaTime);

        SyncSelectedStateFromTrackers();
        DetectConfirmPulse();
    }

    private void LateUpdate()
    {
        UpdateFeedbackVisuals();
    }

    // =========================================================================
    // REGISTRO Y DETECCIÓN DEL ESTADO SELECTED EN BOTONES E INTERACTUABLES
    // =========================================================================

    private void MergeMissingSceneElements()
    {
        List<Button> buttonList = _buttons != null ? new List<Button>(_buttons) : new List<Button>();
        List<Selectable> otherList = _otherInteractables != null ? new List<Selectable>(_otherInteractables) : new List<Selectable>();

        buttonList.RemoveAll(b => b == null);
        otherList.RemoveAll(s => s == null);

        if (gameObject.scene.IsValid())
        {
            GameObject[] roots = gameObject.scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Selectable[] all = roots[r].GetComponentsInChildren<Selectable>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    Selectable sel = all[i];
                    if (sel == null || ShouldIgnoreSelectable(sel))
                        continue;

                    if (sel is Button btn)
                    {
                        if (!buttonList.Contains(btn))
                            buttonList.Add(btn);
                    }
                    else
                    {
                        if (!otherList.Contains(sel))
                            otherList.Add(sel);
                    }
                }
            }
        }

        _buttons = buttonList.ToArray();
        _otherInteractables = otherList.ToArray();
    }

    public void RegisterTrackedElements()
    {
        _buttonTrackers.Clear();
        _interactableTrackers.Clear();
        _registeredElements.Clear();

        if (_buttons != null)
        {
            for (int i = 0; i < _buttons.Length; i++)
            {
                Button btn = _buttons[i];
                if (btn == null || ShouldIgnoreSelectable(btn))
                    continue;

                UIElementSelectedTracker tracker = AttachTracker(btn);
                _buttonTrackers.Add(tracker);
                _registeredElements.Add(btn);

                if (tracker.IsSelected)
                {
                    _selectedButton = btn;
                    _selectedElement = btn;
                }
            }
        }

        if (_otherInteractables != null)
        {
            for (int i = 0; i < _otherInteractables.Length; i++)
            {
                Selectable sel = _otherInteractables[i];
                if (sel == null || ShouldIgnoreSelectable(sel))
                    continue;

                UIElementSelectedTracker tracker = AttachTracker(sel);
                _interactableTrackers.Add(tracker);
                _registeredElements.Add(sel);

                if (tracker.IsSelected)
                {
                    _selectedButton = null;
                    _selectedElement = sel;
                }
            }
        }
    }

    private UIElementSelectedTracker AttachTracker(Selectable element)
    {
        if (!element.TryGetComponent<UIElementSelectedTracker>(out var tracker))
            tracker = element.gameObject.AddComponent<UIElementSelectedTracker>();

        tracker.Bind(this, element);
        return tracker;
    }

    internal void NotifyElementSelected(Selectable element)
    {
        if (element == null || ShouldIgnoreSelectable(element))
            return;

        _selectedElement = element;
        _selectedButton = element as Button;
    }

    internal void NotifyElementDeselected(Selectable element)
    {
        if (_selectedElement == element)
        {
            _selectedElement = null;
            _selectedButton = null;
        }
    }

    /// <summary>
    /// Verifica el estado Selected de los botones del array (y de los demás interactuables registrados,
    /// incluyendo ítems dinámicos si se despliega un TMP_Dropdown en ejecución).
    /// </summary>
    private void SyncSelectedStateFromTrackers()
    {
        if (EventSystem.current == null)
        {
            _selectedButton = null;
            _selectedElement = null;
            return;
        }

        // 1. Si ya tenemos un botón con estado Selected válido y activo, mantenerlo
        if (_selectedButton != null &&
            _selectedButton.gameObject.activeInHierarchy &&
            EventSystem.current.currentSelectedGameObject == _selectedButton.gameObject)
        {
            _selectedElement = _selectedButton;
            return;
        }

        // 2. Revisar el array de botones para encontrar cuál está en estado Selected
        for (int i = 0; i < _buttonTrackers.Count; i++)
        {
            UIElementSelectedTracker tracker = _buttonTrackers[i];
            if (tracker != null &&
                tracker.AsButton != null &&
                tracker.AsButton.gameObject.activeInHierarchy &&
                (tracker.IsSelected || EventSystem.current.currentSelectedGameObject == tracker.gameObject))
            {
                _selectedButton = tracker.AsButton;
                _selectedElement = _selectedButton;
                return;
            }
        }

        // 3. Revisar otros apartados interactuables (InputFields, Sliders, Toggles, Dropdowns)
        for (int i = 0; i < _interactableTrackers.Count; i++)
        {
            UIElementSelectedTracker tracker = _interactableTrackers[i];
            if (tracker != null &&
                tracker.Element != null &&
                tracker.Element.gameObject.activeInHierarchy &&
                (tracker.IsSelected || EventSystem.current.currentSelectedGameObject == tracker.gameObject))
            {
                _selectedButton = null;
                _selectedElement = tracker.Element;
                return;
            }
        }

        // 4. Soporte para ítems creados dinámicamente al abrir un TMP_Dropdown o botones instanciados en runtime
        GameObject currentObj = EventSystem.current.currentSelectedGameObject;
        if (currentObj != null &&
            currentObj.activeInHierarchy &&
            currentObj.TryGetComponent<Selectable>(out var dynamicSelectable) &&
            !ShouldIgnoreSelectable(dynamicSelectable))
        {
            if (!_registeredElements.Contains(dynamicSelectable))
            {
                UIElementSelectedTracker tracker = AttachTracker(dynamicSelectable);
                _registeredElements.Add(dynamicSelectable);
                if (dynamicSelectable is Button dynBtn)
                    _buttonTrackers.Add(tracker);
                else
                    _interactableTrackers.Add(tracker);
            }

            _selectedButton = dynamicSelectable as Button;
            _selectedElement = dynamicSelectable;
            return;
        }

        _selectedButton = null;
        _selectedElement = null;
    }

    // =========================================================================
    // CÁLCULO DE ANCHURA Y ALTURA MODULAR + ACTUALIZACIÓN VISUAL
    // =========================================================================

    private void UpdateFeedbackVisuals()
    {
        if (!CanShowFeedback())
        {
            ClearVisualState();
            return;
        }

        RectTransform targetRect = _selectedElement.GetComponent<RectTransform>();
        if (targetRect == null || !TryGetElementScreenRect(targetRect, out Vector2 elementCenter, out Vector2 elementSize))
        {
            SetFrameVisible(false);
            return;
        }

        bool isCompositeRow = TryGetRowScreenRect(
            _selectedElement.gameObject,
            targetRect,
            elementCenter,
            elementSize,
            out Vector2 rowCenter,
            out Vector2 rowSize,
            out Transform textRoot,
            out bool showArrows,
            out bool canDecrease,
            out bool canIncrease);

        Vector2 targetCenter = isCompositeRow ? rowCenter : elementCenter;
        Vector2 targetBaseSize = isCompositeRow ? rowSize : elementSize;

        Transform panelRoot = targetRect.root;
        bool elementChanged = _selectedElement != _lastVisualElement;
        bool panelChanged = panelRoot != _lastPanelRoot;

        if (elementChanged)
        {
            _lastVisualElement = _selectedElement;
            _lastPanelRoot = panelRoot;
            HighlightTexts(textRoot != null ? textRoot : _selectedElement.transform);
            _flashTimer = Mathf.Max(_flashTimer, FlashDuration * 0.45f);
        }

        // Anchura y altura modular adaptada al tamaño de cada botón, casilla, InputField o fila
        float screenScale = Mathf.Max(0.55f, Screen.height / 1080f);
        bool isSquareElement = !isCompositeRow && Mathf.Abs(targetBaseSize.x - targetBaseSize.y) <= 22f;
        Vector2 appliedPadding = isSquareElement ? new Vector2(12f, 12f) : _framePadding;

        Vector2 modularSize = targetBaseSize + (appliedPadding * screenScale);
        if (!isSquareElement)
        {
            modularSize.x = Mathf.Max(modularSize.x, _minFrameSize.x * screenScale);
            modularSize.y = Mathf.Max(modularSize.y, _minFrameSize.y * screenScale);
        }

        Vector2 modularSubSize = elementSize + (new Vector2(10f, 8f) * screenScale);

        if (!_hasPosition || panelChanged || Vector2.Distance(_currentCenter, targetCenter) > Screen.height * 0.45f)
        {
            _currentCenter = targetCenter;
            _currentSize = modularSize;
            _currentSubCenter = elementCenter;
            _currentSubSize = modularSubSize;
            _hasPosition = true;
        }
        else
        {
            float t = 1f - Mathf.Exp(-_moveSpeed * Time.unscaledDeltaTime);
            _currentCenter = Vector2.Lerp(_currentCenter, targetCenter, t);
            _currentSize = Vector2.Lerp(_currentSize, modularSize, t);
            _currentSubCenter = Vector2.Lerp(_currentSubCenter, elementCenter, t);
            _currentSubSize = Vector2.Lerp(_currentSubSize, modularSubSize, t);
        }

        if (_frameRect == null)
        {
            if (_bandSprite == null)
                CreateSprites();

            CreateOverlayUI();

            if (_frameRect == null)
                return;
        }

        SetFrameVisible(true);
        AnimateModularFrame(
            screenScale,
            isCompositeRow,
            showArrows,
            canDecrease,
            canIncrease,
            _selectedElement.IsInteractable());
    }

    private bool CanShowFeedback()
    {
        if (EventSystem.current == null || _selectedElement == null || !_selectedElement.gameObject.activeInHierarchy)
            return false;

        if (UIManager.Instance != null)
        {
            GameState state = UIManager.Instance.CurrentState;
            if (state == GameState.Gameplay)
                return false;

            if (state == GameState.Dialogue && !UIManager.Instance.IsDialogueChoiceActive)
                return false;
        }

        return true;
    }

    private void ClearVisualState()
    {
        if (_lastVisualElement != null)
        {
            RestoreOriginalTexts();
            _lastVisualElement = null;
        }

        _hasPosition = false;
        SetFrameVisible(false);
    }

    private bool TryGetRowScreenRect(
        GameObject selectedObj,
        RectTransform elementRect,
        Vector2 elementCenter,
        Vector2 elementSize,
        out Vector2 rowCenter,
        out Vector2 rowSize,
        out Transform textRoot,
        out bool showArrows,
        out bool canDecrease,
        out bool canIncrease)
    {
        rowCenter = elementCenter;
        rowSize = elementSize;
        textRoot = selectedObj.transform;
        showArrows = false;
        canDecrease = false;
        canIncrease = false;

        // 1. Filas de estadísticas (StatsUI / IntroOnboardingUI)
        for (int i = 0; i < _rowProviders.Count; i++)
        {
            IGothicRowHighlightProvider provider = _rowProviders[i];
            if (provider == null || (provider is UnityEngine.Object unityObj && unityObj == null))
                continue;

            if (provider.TryGetRowBoundsForSelectable(selectedObj, out RectTransform[] rowRects, out canDecrease, out canIncrease) &&
                rowRects != null && rowRects.Length > 0 &&
                TryGetCombinedScreenRect(rowRects, out rowCenter, out rowSize))
            {
                textRoot = rowRects[0] != null ? rowRects[0].transform : selectedObj.transform;
                showArrows = true;
                return true;
            }
        }

        // 2. Filas de opciones (Sliders, Dropdowns, Toggles)
        bool isSlider = selectedObj.TryGetComponent<Slider>(out var slider);
        bool isDropdown = selectedObj.TryGetComponent<TMP_Dropdown>(out _);
        bool isToggle = !isDropdown && selectedObj.TryGetComponent<Toggle>(out _);

        if (isToggle && IsDropdownItem(selectedObj.transform))
            return false;

        if (isSlider || isDropdown || isToggle)
        {
            if (isSlider && slider != null)
            {
                showArrows = true;
                canDecrease = slider.value > slider.minValue + 0.001f;
                canIncrease = slider.value < slider.maxValue - 0.001f;
            }

            RectTransform parentRow = elementRect.parent as RectTransform;
            if (parentRow != null && IsOptionRow(parentRow, elementSize) &&
                TryGetChildrenScreenRect(parentRow, out rowCenter, out rowSize))
            {
                textRoot = parentRow;
                return Vector2.Distance(rowSize, elementSize) > 28f;
            }
        }

        return false;
    }

    private static bool IsDropdownItem(Transform t)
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

    private bool IsOptionRow(RectTransform parentRow, Vector2 controlSize)
    {
        Selectable[] rowControls = parentRow.GetComponentsInChildren<Selectable>(false);
        if (rowControls.Length > 3)
            return false;

        if (!TryGetChildrenScreenRect(parentRow, out _, out Vector2 parentSize))
            return false;

        return parentSize.y <= Mathf.Max(controlSize.y * 2.6f, Screen.height * 0.14f) &&
               parentSize.x >= controlSize.x * 1.15f;
    }

    private void AnimateModularFrame(
        float scale,
        bool showSubFrame,
        bool showChevrons,
        bool canDecrease,
        bool canIncrease,
        bool isInteractable)
    {
        float wave = Mathf.Sin(Time.unscaledTime * _pulseSpeed);
        float wave01 = (wave + 1f) * 0.5f;
        float flashT = _flashTimer > 0f ? Mathf.Clamp01(_flashTimer / FlashDuration) : 0f;
        float flashExpand = flashT * (6f * scale);

        Vector2 finalSize = _currentSize + new Vector2(flashExpand * 2f, flashExpand * 0.7f);
        _frameRect.anchoredPosition = _currentCenter;
        _frameRect.sizeDelta = finalSize;

        Color borderCol = Color.Lerp(_borderColor, _flashColor, flashT);
        if (!isInteractable)
            borderCol.a *= 0.55f;

        Color glowCol = Color.Lerp(_glowColor, _glowFlashColor, flashT);
        glowCol.a *= Mathf.Lerp(0.86f, 1.08f, wave01);
        _glowImage.color = glowCol;

        Color shadowCol = _shadowColor;
        shadowCol.a *= Mathf.Lerp(0.9f, 1.0f, wave01);
        _shadowImage.color = shadowCol;

        float lineThickness = Mathf.Max(1.6f, 2.2f * scale);
        _topLine.rectTransform.sizeDelta = new Vector2(0f, lineThickness);
        _bottomLine.rectTransform.sizeDelta = new Vector2(0f, lineThickness);
        _topLine.color = borderCol;
        _bottomLine.color = borderCol;

        float diamondSize = Mathf.Lerp(9f, 11.5f, flashT) * scale;
        _topDiamond.rectTransform.sizeDelta = new Vector2(diamondSize, diamondSize);
        _bottomDiamond.rectTransform.sizeDelta = new Vector2(diamondSize, diamondSize);
        _topDiamond.color = borderCol;
        _bottomDiamond.color = borderCol;

        float arrowSize = Mathf.Clamp(finalSize.y * 0.62f, 20f * scale, 34f * scale);
        float arrowOffset = (8f * scale) + (wave * _sideArrowBreath * scale) + (flashT * 4f * scale);

        _leftArrowRect.sizeDelta = new Vector2(arrowSize, arrowSize);
        _rightArrowRect.sizeDelta = new Vector2(arrowSize, arrowSize);
        _leftArrowRect.anchoredPosition = new Vector2(-arrowOffset, 0f);
        _rightArrowRect.anchoredPosition = new Vector2(arrowOffset, 0f);
        _leftArrowImage.color = borderCol;
        _rightArrowImage.color = borderCol;

        float cornerSize = Mathf.Clamp(finalSize.y * 0.34f, 10f * scale, 18f * scale);
        Color cornerCol = borderCol;
        cornerCol.a *= 0.85f;
        for (int i = 0; i < 4; i++)
        {
            _cornerImages[i].rectTransform.sizeDelta = new Vector2(cornerSize, cornerSize);
            _cornerImages[i].color = cornerCol;
        }

        bool displaySub = showSubFrame || showChevrons;
        if (_subFrameRect.gameObject.activeSelf != displaySub)
            _subFrameRect.gameObject.SetActive(displaySub);

        if (displaySub)
        {
            _subFrameRect.anchoredPosition = _currentSubCenter;
            _subFrameRect.sizeDelta = _currentSubSize + new Vector2(flashExpand, flashExpand * 0.5f);

            float subThickness = Mathf.Max(1.4f, 1.8f * scale);
            Color subCol = Color.Lerp(borderCol, _flashColor, 0.35f);
            subCol.a = showSubFrame ? 0.85f : 0f;

            for (int i = 0; i < 4; i++)
            {
                _subFrameBorders[i].color = subCol;
                RectTransform brt = _subFrameBorders[i].rectTransform;
                brt.sizeDelta = (i < 2) ? new Vector2(0f, subThickness) : new Vector2(subThickness, 0f);
            }

            if (_leftChevronText.gameObject.activeSelf != showChevrons)
                _leftChevronText.gameObject.SetActive(showChevrons);
            if (_rightChevronText.gameObject.activeSelf != showChevrons)
                _rightChevronText.gameObject.SetActive(showChevrons);

            if (showChevrons)
            {
                float slide = Mathf.Abs(wave) * (3.5f * scale);
                float fontSize = Mathf.Clamp(16f * scale, 12f, 24f);

                _leftChevronText.fontSize = fontSize;
                _rightChevronText.fontSize = fontSize;
                _leftChevronText.rectTransform.anchoredPosition = new Vector2(-(12f * scale) - slide, 0f);
                _rightChevronText.rectTransform.anchoredPosition = new Vector2((12f * scale) + slide, 0f);

                Color leftCol = borderCol;
                leftCol.a = canDecrease ? 0.95f : 0.22f;
                _leftChevronText.color = leftCol;

                Color rightCol = borderCol;
                rightCol.a = canIncrease ? 0.95f : 0.22f;
                _rightChevronText.color = rightCol;
            }
        }
    }

    private void DetectConfirmPulse()
    {
        if (_selectedElement == null || !_selectedElement.gameObject.activeInHierarchy)
            return;

        bool submitPressed =
            (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame) ||
            (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame));

        if (submitPressed)
        {
            _flashTimer = FlashDuration;
            return;
        }

        if (_selectedElement is Slider)
        {
            bool horizontalAdjust =
                (Gamepad.current != null && (Gamepad.current.dpad.left.wasPressedThisFrame ||
                                             Gamepad.current.dpad.right.wasPressedThisFrame)) ||
                (Keyboard.current != null && (Keyboard.current.aKey.wasPressedThisFrame ||
                                              Keyboard.current.dKey.wasPressedThisFrame ||
                                              Keyboard.current.leftArrowKey.wasPressedThisFrame ||
                                              Keyboard.current.rightArrowKey.wasPressedThisFrame));
            if (horizontalAdjust)
                _flashTimer = FlashDuration * 0.75f;
        }
    }

    private void HighlightTexts(Transform root)
    {
        RestoreOriginalTexts();
        if (root == null || root.TryGetComponent<TMP_InputField>(out _))
            return;

        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(false);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text t = texts[i];
            if (t == null || t.GetComponentInParent<TMP_InputField>() != null)
                continue;

            Color orig = t.color;
            float diff = Mathf.Max(Mathf.Abs(orig.r - orig.g), Mathf.Max(Mathf.Abs(orig.g - orig.b), Mathf.Abs(orig.r - orig.b)));
            if (diff <= 0.22f && orig.a > 0.2f)
            {
                _originalTextColors[t] = orig;
                Color activeCol = _selectedTextColor;
                activeCol.a = Mathf.Max(orig.a, 0.95f);
                t.color = activeCol;
            }
        }
    }

    private void RestoreOriginalTexts()
    {
        if (_originalTextColors.Count == 0)
            return;

        foreach (var pair in _originalTextColors)
        {
            if (pair.Key != null)
                pair.Key.color = pair.Value;
        }
        _originalTextColors.Clear();
    }

    // =========================================================================
    // UTILIDADES DE EVENT SYSTEM, INPUT MODULE Y BOUNDS
    // =========================================================================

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

    public static void TriggerEmberPulse()
    {
        if (Instance != null)
            Instance._flashTimer = FlashDuration;
    }

    private void FindRowProvidersInScene()
    {
        _rowProviders.Clear();
        MonoBehaviour[] scripts = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < scripts.Length; i++)
        {
            if (scripts[i] is IGothicRowHighlightProvider provider)
                _rowProviders.Add(provider);
        }
    }

    public static void EnsureCleanSceneUIInputModules()
    {
        InputSystemUIInputModule[] modules = FindObjectsByType<InputSystemUIInputModule>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        for (int i = 0; i < modules.Length; i++)
        {
            InputSystemUIInputModule module = modules[i];
            if (module == null)
                continue;

            module.moveRepeatDelay = 0.45f;
            module.moveRepeatRate = 0.20f;
            module.deselectOnBackgroundClick = false;

            bool usesProjectAsset = module.actionsAsset != null &&
                                    module.actionsAsset.name == "PlayerInputActions" &&
                                    module.move != null;
            if (usesProjectAsset)
            {
                EnsureUIModuleActionsEnabled(module);
                continue;
            }

            if (s_FallbackUIActions == null)
            {
                s_FallbackUIActions = new PlayerInputActions();
                if (!s_QuittingHooked)
                {
                    s_QuittingHooked = true;
                    Application.quitting += CleanupFallbackUIActions;
                }
            }

            if (module.move != null && module.move.action != null && module.move.action.enabled)
                module.move.action.Disable();

            module.actionsAsset = s_FallbackUIActions.asset;
            module.point = InputActionReference.Create(s_FallbackUIActions.UI.Point);
            module.move = InputActionReference.Create(s_FallbackUIActions.UI.Navigate);
            module.submit = InputActionReference.Create(s_FallbackUIActions.UI.Submit);
            module.cancel = InputActionReference.Create(s_FallbackUIActions.UI.Cancel);
            module.leftClick = InputActionReference.Create(s_FallbackUIActions.UI.Click);
            module.middleClick = InputActionReference.Create(s_FallbackUIActions.UI.MiddleClick);
            module.rightClick = InputActionReference.Create(s_FallbackUIActions.UI.RightClick);
            module.scrollWheel = InputActionReference.Create(s_FallbackUIActions.UI.ScrollWheel);
            module.trackedDevicePosition = null;
            module.trackedDeviceOrientation = null;
        }
    }

    public static void ResetUINavigationState()
    {
        if (EventSystem.current == null)
            return;

        if (EventSystem.current.currentInputModule is InputSystemUIInputModule module)
        {
            module.moveRepeatDelay = 0.45f;
            module.moveRepeatRate = 0.20f;
            module.deselectOnBackgroundClick = false;
            InputAction moveAction = module.move != null ? module.move.action : null;
            if (moveAction != null)
            {
                if (moveAction.enabled)
                    moveAction.Disable();
                moveAction.Enable();
            }
        }
    }

    private static void EnsureUIModuleActionsEnabled(InputSystemUIInputModule module)
    {
        if (module == null || !module.isActiveAndEnabled)
            return;

        TryEnableReference(module.point);
        TryEnableReference(module.leftClick);
        TryEnableReference(module.rightClick);
        TryEnableReference(module.middleClick);
        TryEnableReference(module.move);
        TryEnableReference(module.submit);
        TryEnableReference(module.cancel);
        TryEnableReference(module.scrollWheel);
    }

    private static void TryEnableReference(InputActionReference actionRef)
    {
        InputAction action = actionRef != null ? actionRef.action : null;
        if (action != null && !action.enabled)
            action.Enable();
    }

    private static void CleanupFallbackUIActions()
    {
        if (s_FallbackUIActions != null)
        {
            s_FallbackUIActions.Disable();
            s_FallbackUIActions.Dispose();
            s_FallbackUIActions = null;
        }
    }

    private bool TryGetChildrenScreenRect(RectTransform root, out Vector2 center, out Vector2 size)
    {
        Graphic[] graphics = root.GetComponentsInChildren<Graphic>(false);
        if (graphics == null || graphics.Length == 0)
            return TryGetElementScreenRect(root, out center, out size);

        RectTransform[] rects = new RectTransform[graphics.Length];
        for (int i = 0; i < graphics.Length; i++)
            rects[i] = graphics[i].rectTransform;

        return TryGetCombinedScreenRect(rects, out center, out size);
    }

    private bool TryGetCombinedScreenRect(RectTransform[] rects, out Vector2 center, out Vector2 size)
    {
        center = Vector2.zero;
        size = Vector2.zero;

        bool found = false;
        Vector2 min = new(float.MaxValue, float.MaxValue);
        Vector2 max = new(float.MinValue, float.MinValue);

        for (int i = 0; i < rects.Length; i++)
        {
            RectTransform rt = rects[i];
            if (rt == null || !rt.gameObject.activeInHierarchy)
                continue;

            if (TryGetScreenMinMax(rt, out Vector2 rtMin, out Vector2 rtMax))
            {
                min = Vector2.Min(min, rtMin);
                max = Vector2.Max(max, rtMax);
                found = true;
            }
        }

        if (!found)
            return false;

        size = max - min;
        if (size.x < 4f || size.y < 4f)
            return false;

        center = (min + max) * 0.5f;
        return true;
    }

    private bool TryGetElementScreenRect(RectTransform target, out Vector2 center, out Vector2 size)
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

        target.GetWorldCorners(_cornersBuffer);
        for (int i = 0; i < 4; i++)
        {
            Vector2 pt = RectTransformUtility.WorldToScreenPoint(uiCam, _cornersBuffer[i]);
            min = Vector2.Min(min, pt);
            max = Vector2.Max(max, pt);
        }

        return (max.x - min.x) >= 2f && (max.y - min.y) >= 2f;
    }

    private void SetFrameVisible(bool visible)
    {
        if (_frameRect != null && _frameRect.gameObject.activeSelf != visible)
            _frameRect.gameObject.SetActive(visible);

        if (!visible && _subFrameRect != null && _subFrameRect.gameObject.activeSelf)
            _subFrameRect.gameObject.SetActive(false);
    }

    // =========================================================================
    // CREACIÓN DEL MARCO MODULAR Y TEXTURAS GÓTICAS
    // =========================================================================

    private void CreateOverlayUI()
    {
        GameObject canvasObj = new("SelectionFeedbackCanvas");
        canvasObj.transform.SetParent(transform, false);

        _canvas = canvasObj.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 30100;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

        CanvasGroup group = canvasObj.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        GameObject frameObj = new("ModularSelectionFrame");
        frameObj.transform.SetParent(canvasObj.transform, false);
        _frameRect = frameObj.AddComponent<RectTransform>();
        _frameRect.anchorMin = Vector2.zero;
        _frameRect.anchorMax = Vector2.zero;
        _frameRect.pivot = new Vector2(0.5f, 0.5f);

        _shadowImage = CreateStretchedImage("Shadow", _frameRect, _bandSprite, _shadowColor);
        _glowImage = CreateStretchedImage("Glow", _frameRect, _bandSprite, _glowColor);

        _topLine = CreateHorizontalLine("TopLine", _frameRect, isTop: true);
        _bottomLine = CreateHorizontalLine("BottomLine", _frameRect, isTop: false);

        _topDiamond = CreateCenterDiamond("TopDiamond", _frameRect, anchorY: 1f);
        _bottomDiamond = CreateCenterDiamond("BottomDiamond", _frameRect, anchorY: 0f);

        _leftArrowImage = CreateSideArrow("LeftArrow", _frameRect, isLeft: true, out _leftArrowRect);
        _rightArrowImage = CreateSideArrow("RightArrow", _frameRect, isLeft: false, out _rightArrowRect);

        CreateCorners(_frameRect);
        CreateSubFrame(canvasObj.transform);

        SetFrameVisible(false);
    }

    private static Image CreateStretchedImage(string name, RectTransform parent, Sprite sprite, Color color)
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

    private Image CreateHorizontalLine(string name, RectTransform parent, bool isTop)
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
        img.sprite = _lineSprite;
        img.color = _borderColor;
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
        img.sprite = _diamondSprite;
        img.color = _borderColor;
        return img;
    }

    private Image CreateSideArrow(string name, RectTransform parent, bool isLeft, out RectTransform rect)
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
        img.sprite = _arrowSprite;
        img.preserveAspect = true;
        img.color = _borderColor;
        return img;
    }

    private void CreateCorners(RectTransform parent)
    {
        Vector2[] anchors = { new(0f, 1f), new(1f, 1f), new(0f, 0f), new(1f, 0f) };
        Vector3[] scales = { new(1f, 1f, 1f), new(-1f, 1f, 1f), new(1f, -1f, 1f), new(-1f, -1f, 1f) };

        for (int i = 0; i < 4; i++)
        {
            GameObject go = new($"Corner_{i}");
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
            img.sprite = _cornerSprite;
            img.color = _borderColor;
            _cornerImages[i] = img;
        }
    }

    private void CreateSubFrame(Transform canvasParent)
    {
        GameObject subObj = new("SubControlFrame");
        subObj.transform.SetParent(canvasParent, false);
        _subFrameRect = subObj.AddComponent<RectTransform>();
        _subFrameRect.anchorMin = Vector2.zero;
        _subFrameRect.anchorMax = Vector2.zero;
        _subFrameRect.pivot = new Vector2(0.5f, 0.5f);

        string[] names = { "Top", "Bottom", "Left", "Right" };
        for (int i = 0; i < 4; i++)
        {
            GameObject b = new(names[i]);
            b.transform.SetParent(_subFrameRect, false);
            RectTransform rt = b.AddComponent<RectTransform>();
            Image img = b.AddComponent<Image>();
            img.raycastTarget = false;
            img.sprite = (i < 2) ? _lineSprite : null;
            img.color = _borderColor;
            _subFrameBorders[i] = img;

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

        _leftChevronText = CreateChevronText("LeftChevron", _subFrameRect, isLeft: true);
        _rightChevronText = CreateChevronText("RightChevron", _subFrameRect, isLeft: false);
        subObj.SetActive(false);
    }

    private TextMeshProUGUI CreateChevronText(string name, RectTransform parent, bool isLeft)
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
        tmp.color = _borderColor;
        return tmp;
    }

    private void CreateSprites()
    {
        _bandTex = CreateBandTexture(128, 64);
        _bandSprite = Sprite.Create(_bandTex, new Rect(0, 0, 128, 64), new Vector2(0.5f, 0.5f));

        _lineTex = CreateLineTexture(128, 8);
        _lineSprite = Sprite.Create(_lineTex, new Rect(0, 0, 128, 8), new Vector2(0.5f, 0.5f));

        _arrowTex = CreateSpearArrowTexture(64);
        _arrowSprite = Sprite.Create(_arrowTex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));

        _diamondTex = CreateDiamondTexture(32);
        _diamondSprite = Sprite.Create(_diamondTex, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f));

        _cornerTex = CreateCornerTexture(32);
        _cornerSprite = Sprite.Create(_cornerTex, new Rect(0, 0, 32, 32), new Vector2(0f, 1f));
    }

    private static Texture2D CreateBandTexture(int width, int height)
    {
        Texture2D tex = NewTexture(width, height);
        Color[] pixels = new Color[width * height];

        for (int y = 0; y < height; y++)
        {
            float ny = Mathf.Abs(((y + 0.5f) / height) * 2f - 1f);
            float vy = Mathf.SmoothStep(1f, 0f, ny);

            for (int x = 0; x < width; x++)
            {
                float nx = Mathf.Abs(((x + 0.5f) / width) * 2f - 1f);
                float vx = Mathf.SmoothStep(1f, 0f, Mathf.Pow(nx, 1.35f));
                pixels[(y * width) + x] = new Color(1f, 1f, 1f, vx * vy);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateLineTexture(int width, int height)
    {
        Texture2D tex = NewTexture(width, height);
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

    private static Texture2D CreateSpearArrowTexture(int size)
    {
        Texture2D tex = NewTexture(size, size);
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

                float halfLen = dx >= 0f ? 1.05f : 0.68f;
                float normX = Mathf.Abs(dx) / halfLen;
                if (normX <= 1f)
                {
                    float halfThick = Mathf.Lerp(0.20f, 0f, Mathf.Pow(normX, 0.68f));
                    float edge = halfThick - dy;
                    if (edge > -0.04f)
                        alpha = Mathf.Max(alpha, Mathf.Clamp01((edge + 0.04f) / 0.06f));
                }

                float normY = dy / 0.72f;
                if (normY <= 1f)
                {
                    float vThick = Mathf.Lerp(0.14f, 0f, Mathf.Pow(normY, 0.62f));
                    float edgeV = vThick - Mathf.Abs(dx);
                    if (edgeV > -0.04f)
                        alpha = Mathf.Max(alpha, Mathf.Clamp01((edgeV + 0.04f) / 0.06f));
                }

                float diamondDist = (Mathf.Abs(dx) * 1.15f) + (dy * 1.35f);
                float ringDelta = Mathf.Abs(diamondDist - 0.34f);
                if (ringDelta < 0.055f)
                    alpha = Mathf.Max(alpha, Mathf.Clamp01(1f - (ringDelta / 0.055f)) * 0.9f);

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

    private static Texture2D CreateDiamondTexture(int size)
    {
        Texture2D tex = NewTexture(size, size);
        Color[] pixels = new Color[size * size];
        float c = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - c) / c;
                float dy = Mathf.Abs(y - c) / c;
                float star = Mathf.Pow(dx, 0.55f) + Mathf.Pow(dy, 0.55f);
                pixels[(y * size) + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((1.02f - star) / 0.16f));
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateCornerTexture(int size)
    {
        Texture2D tex = NewTexture(size, size);
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float fromLeft = x / (float)(size - 1);
                float fromTop = (size - 1 - y) / (float)(size - 1);
                float stroke = 2.1f / size;
                float alpha = 0f;

                if (fromTop <= stroke * 1.4f)
                {
                    float taper = Mathf.SmoothStep(1f, 0f, fromLeft);
                    float thick = Mathf.Clamp01(1f - (fromTop / (stroke * 1.4f)));
                    alpha = Mathf.Max(alpha, taper * thick);
                }

                if (fromLeft <= stroke * 1.4f)
                {
                    float taper = Mathf.SmoothStep(1f, 0f, fromTop);
                    float thick = Mathf.Clamp01(1f - (fromLeft / (stroke * 1.4f)));
                    alpha = Mathf.Max(alpha, taper * thick);
                }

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

    private static Texture2D NewTexture(int width, int height)
    {
        return new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
    }
}