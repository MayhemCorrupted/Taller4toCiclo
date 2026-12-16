using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public interface IPanel
{
    GameState PanelState { get; }
    bool IsOpen { get; }
    bool RestrictPlayerActions { get; }
    bool HideHUDWhenOpen { get; }
    void OpenPanel();
    void ClosePanel();
}

public enum GameState
{
    Gameplay,
    Dialogue,
    Inventory,
    PauseMenu,
    Stadistics,
    GameOver,
    MainMenu,
    Account,
    Ranking,
    Credits
}

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    public event Action<GameState> OnGameStateChanged;
    public event Action<IPanel> OnPanelOpened;
    public event Action<IPanel> OnPanelClosed;
    public event Action<bool> OnGameplayRestrictionChanged;

    public GameState CurrentState { get; private set; } = GameState.Gameplay;
    public IPanel ActivePanel { get; private set; }
    public bool IsGameplayRestricted { get; private set; }
    public bool ShouldHideHUD { get; private set; }
    public bool IsDialogueChoiceActive => _isDialogueChoiceActive;

    [Header("Configuración de Cambio de Pantalla")]
    [Tooltip("Tiempo mínimo en segundos entre pulsaciones para abrir/cerrar pantallas.")]
    [SerializeField] private float _panelToggleCooldown = 0.1f;

    [Header("Sprites / Texturas del Cursor")]
    [Tooltip("Textura del cursor durante el combate/exploración (importar como Texture Type: Cursor).")]
    [SerializeField] private Texture2D _gameplayCursorTexture;
    [Tooltip("Punto activo de clic del cursor de gameplay (ej: centro de la mira).")]
    [SerializeField] private Vector2 _gameplayCursorHotspot = new(16f, 16f);

    [Tooltip("Textura del cursor cuando el jugador está en rango para interactuar con un objeto o NPC.")]
    [SerializeField] private Texture2D _interactCursorTexture;
    [Tooltip("Punto activo del cursor de interacción.")]
    [SerializeField] private Vector2 _interactCursorHotspot = new(16f, 16f);

    [Tooltip("Textura del cursor al abrir paneles como Estadísticas, Inventario, Pausa, Game Over u Opciones de Diálogo.")]
    [SerializeField] private Texture2D _uiCursorTexture;
    [Tooltip("Punto activo de clic del cursor de menú (ej: punta de la flecha en 0,0).")]
    [SerializeField] private Vector2 _uiCursorHotspot = Vector2.zero;

    [Header("Retícula Direccional de Gamepad")]
    [Tooltip("Radio máximo en píxeles de referencia (1080p) alrededor del jugador en pantalla para la retícula con mando.")]
    [SerializeField] private float _gamepadReticleMaxScreenRadius = 195f;
    [SerializeField] private Vector2 _gamepadReticleSize = new(36f, 36f);
    [SerializeField] private float _gamepadReticleActiveAlpha = 0.95f;
    [SerializeField] private float _gamepadReticleIdleAlpha = 0.45f;

    private readonly Dictionary<GameState, IPanel> _panelsByState = new();
    private readonly List<IPanel> _registeredPanels = new();
    private PlayerInputs _playerInputs;
    private PlayerCombat _playerCombat;
    private SlotsUI _slotsUI;
    private Camera _cachedCamera;

    private Canvas _reticleCanvas;
    private RectTransform _reticleRect;
    private Image _reticleImage;
    private Sprite _gameplayReticleSprite;
    private Sprite _interactReticleSprite;
    private Sprite _fallbackReticleSprite;
    private Texture2D _fallbackReticleTexture;

    private float _lastToggleTime = -1f;
    private bool _isInteractableAvailable = false;
    private bool _isDialogueChoiceActive = false;
    private bool _standaloneMenuUsingGamepad = false;
    private string _lastDeviceMode;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        GothicMenuSelectionFeedback.EnsureCleanSceneUIInputModules();
        BuildGamepadReticleOverlay();
        RebindPlayerInputs();
        DiscoverScenePanels();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        BindPlayerInputs();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        UnbindPlayerInputs();
    }

    private void OnDestroy()
    {
        if (_fallbackReticleTexture != null)
            Destroy(_fallbackReticleTexture);
    }

    private void Start()
    {
        DiscoverScenePanels();

        if (ActivePanel == null)
        {
            if (_panelsByState.ContainsKey(GameState.MainMenu))
                ApplyStateAndRestrictions(GameState.MainMenu, restrictInputs: true, hideHud: true);
            else
                SetGameState(CurrentState);
        }
    }

    private void Update()
    {
        if (_playerInputs != null)
        {
            if (_playerInputs.CurrentDeviceMode != _lastDeviceMode)
            {
                _lastDeviceMode = _playerInputs.CurrentDeviceMode;
                UpdateCursorState();
            }
        }
        else
        {
            TrackStandaloneMenuDevice();
        }

        EnsureGamepadMenuSelection();
    }

    private void LateUpdate()
    {
        UpdateGamepadReticleOverlay();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CleanupDestroyedPanels();
        ActivePanel = null;
        _isInteractableAvailable = false;
        _isDialogueChoiceActive = false;
        _playerCombat = null;
        _slotsUI = null;
        _cachedCamera = Camera.main;

        GothicMenuSelectionFeedback.EnsureCleanSceneUIInputModules();
        RebindPlayerInputs();
        DiscoverScenePanels();

        if (_panelsByState.ContainsKey(GameState.MainMenu))
        {
            ApplyStateAndRestrictions(GameState.MainMenu, restrictInputs: true, hideHud: true);
        }
        else
        {
            SetGameState(GameState.Gameplay, forceCloseModalPanel: true);
        }
    }

    private void RebindPlayerInputs()
    {
        UnbindPlayerInputs();
        _playerInputs = FindAnyObjectByType<PlayerInputs>();
        _playerCombat = FindAnyObjectByType<PlayerCombat>();
        _slotsUI = FindAnyObjectByType<SlotsUI>(FindObjectsInactive.Include);
        BindPlayerInputs();
    }

    private void BindPlayerInputs()
    {
        if (_playerInputs == null) _playerInputs = FindAnyObjectByType<PlayerInputs>();
        if (_playerInputs == null) return;

        _playerInputs.OnOpenInventory -= HandleInventoryToggle;
        _playerInputs.OnPause -= HandlePauseToggle;
        _playerInputs.OnCancelUI -= HandleCancelUI;

        _playerInputs.OnOpenInventory += HandleInventoryToggle;
        _playerInputs.OnPause += HandlePauseToggle;
        _playerInputs.OnCancelUI += HandleCancelUI;
    }

    private void UnbindPlayerInputs()
    {
        if (_playerInputs == null) return;

        _playerInputs.OnOpenInventory -= HandleInventoryToggle;
        _playerInputs.OnPause -= HandlePauseToggle;
        _playerInputs.OnCancelUI -= HandleCancelUI;
    }

    private void CleanupDestroyedPanels()
    {
        for (int i = _registeredPanels.Count - 1; i >= 0; i--)
        {
            if (_registeredPanels[i] == null || (_registeredPanels[i] is UnityEngine.Object obj && obj == null))
            {
                _registeredPanels.RemoveAt(i);
            }
        }

        List<GameState> staleKeys = new();
        foreach (var kvp in _panelsByState)
        {
            if (kvp.Value == null || (kvp.Value is UnityEngine.Object obj && obj == null))
            {
                staleKeys.Add(kvp.Key);
            }
        }

        for (int i = 0; i < staleKeys.Count; i++)
        {
            _panelsByState.Remove(staleKeys[i]);
        }
    }

    /// <summary>
    /// Registra automáticamente todos los componentes IPanel presentes en la escena (activos o inactivos).
    /// </summary>
    public void DiscoverScenePanels()
    {
        CleanupDestroyedPanels();

        MonoBehaviour[] allBehaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allBehaviours.Length; i++)
        {
            if (allBehaviours[i] is IPanel panel)
            {
                if (_panelsByState.TryGetValue(panel.PanelState, out IPanel existing) &&
                    existing != null &&
                    !(existing is UnityEngine.Object existingObj && existingObj == null) &&
                    existing.IsOpen &&
                    existing != panel)
                {
                    if (!_registeredPanels.Contains(panel))
                        _registeredPanels.Add(panel);
                    continue;
                }

                RegisterPanel(panel);
            }
        }
    }

    public void RegisterPanel(IPanel panel)
    {
        if (panel == null) return;

        if (!_registeredPanels.Contains(panel))
        {
            _registeredPanels.Add(panel);
        }

        _panelsByState[panel.PanelState] = panel;
    }

    public void UnregisterPanel(IPanel panel)
    {
        if (panel == null) return;

        _registeredPanels.Remove(panel);
        if (_panelsByState.TryGetValue(panel.PanelState, out IPanel existing) && existing == panel)
        {
            _panelsByState.Remove(panel.PanelState);
        }

        if (ActivePanel == panel)
        {
            ActivePanel = null;
        }
    }

    /// <summary>
    /// Abre un panel por su GameState cerrando automáticamente cualquier otro panel abierto.
    /// </summary>
    public void OpenPanel(GameState state, bool ignoreCooldown = false)
    {
        if (!_panelsByState.TryGetValue(state, out IPanel targetPanel) ||
            targetPanel == null ||
            (targetPanel is UnityEngine.Object targetObj && targetObj == null))
        {
            DiscoverScenePanels();
            if (!_panelsByState.TryGetValue(state, out targetPanel) || targetPanel == null)
            {
                Debug.LogWarning($"[UIManager] No hay ningún panel suscrito para el estado: {state}");
                return;
            }
        }

        if (!ignoreCooldown && !CanTogglePanel()) return;

        CloseOtherPanels(except: targetPanel);
        ActivePanel = targetPanel;

        if (!targetPanel.IsOpen)
        {
            targetPanel.OpenPanel();
        }

        ApplyStateAndRestrictions(targetPanel.PanelState, targetPanel.RestrictPlayerActions, targetPanel.HideHUDWhenOpen);
        OnPanelOpened?.Invoke(targetPanel);
    }

    /// <summary>
    /// Cierra el panel asociado al GameState indicado y vuelve a Gameplay si era el panel activo.
    /// </summary>
    public void ClosePanel(GameState state, bool ignoreCooldown = false)
    {
        if (!_panelsByState.TryGetValue(state, out IPanel targetPanel) || targetPanel == null) return;
        if (!ignoreCooldown && !CanTogglePanel()) return;

        if (targetPanel.IsOpen)
        {
            targetPanel.ClosePanel();
        }

        NotifyPanelClosed(targetPanel);
    }

    public void TogglePanel(GameState state)
    {
        if (CurrentState == state)
        {
            ClosePanel(state);
        }
        else if (CurrentState == GameState.Gameplay || (ActivePanel != null && !ActivePanel.RestrictPlayerActions))
        {
            OpenPanel(state);
        }
    }

    public void NotifyPanelOpened(IPanel panel)
    {
        if (panel == null) return;
        RegisterPanel(panel);
        _lastToggleTime = Time.unscaledTime;

        if (ActivePanel == panel && CurrentState == panel.PanelState)
        {
            ApplyStateAndRestrictions(panel.PanelState, panel.RestrictPlayerActions, panel.HideHUDWhenOpen);
            return;
        }

        CloseOtherPanels(except: panel);
        ActivePanel = panel;

        ApplyStateAndRestrictions(panel.PanelState, panel.RestrictPlayerActions, panel.HideHUDWhenOpen);
        OnPanelOpened?.Invoke(panel);
    }

    public void NotifyPanelClosed(IPanel panel)
    {
        if (panel == null) return;

        OnPanelClosed?.Invoke(panel);

        if (ActivePanel == panel)
        {
            ActivePanel = null;
            if (CurrentState == panel.PanelState)
            {
                GameState fallbackState = _panelsByState.ContainsKey(GameState.MainMenu)
                    ? GameState.MainMenu
                    : GameState.Gameplay;

                bool restrict = fallbackState != GameState.Gameplay;
                ApplyStateAndRestrictions(fallbackState, restrictInputs: restrict, hideHud: restrict);
            }
        }
    }

    private void CloseOtherPanels(IPanel except)
    {
        for (int i = 0; i < _registeredPanels.Count; i++)
        {
            IPanel other = _registeredPanels[i];
            if (other != null && !(other is UnityEngine.Object obj && obj == null) && other != except && other.IsOpen)
            {
                other.ClosePanel();
            }
        }
    }

    public void SetGameState(GameState newState, bool forceCloseModalPanel = false)
    {
        if (_panelsByState.TryGetValue(newState, out IPanel mappedPanel) && mappedPanel != null)
        {
            OpenPanel(newState, ignoreCooldown: true);
            return;
        }

        if (!forceCloseModalPanel &&
            newState == GameState.Gameplay &&
            ActivePanel != null &&
            ActivePanel.IsOpen &&
            ActivePanel.RestrictPlayerActions)
        {
            return;
        }

        CloseOtherPanels(except: null);
        ActivePanel = null;

        bool restrictInputs = newState != GameState.Gameplay;
        bool hideHud = newState != GameState.Gameplay;
        ApplyStateAndRestrictions(newState, restrictInputs, hideHud);
    }

    private void ApplyStateAndRestrictions(GameState newState, bool restrictInputs, bool hideHud)
    {
        CurrentState = newState;
        IsGameplayRestricted = restrictInputs;
        ShouldHideHUD = hideHud;

        GothicMenuSelectionFeedback.ResetUINavigationState();

        if (newState != GameState.Dialogue)
        {
            _isDialogueChoiceActive = false;
        }

        if (_playerInputs == null) _playerInputs = FindAnyObjectByType<PlayerInputs>();
        if (_playerInputs != null)
        {
            bool allowDialogueInteract = (newState == GameState.Dialogue);
            _playerInputs.SetGameplayRestricted(restrictInputs, allowDialogueInteract);
        }

        if (newState == GameState.Gameplay && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        UpdateCursorState();
        OnGameplayRestrictionChanged?.Invoke(IsGameplayRestricted);
        OnGameStateChanged?.Invoke(CurrentState);

        if (newState != GameState.Gameplay)
        {
            EnsureGamepadMenuSelection(forceReselectIfInvalid: true);
        }
    }

    public void OpenGameOver()
    {
        if (CurrentState == GameState.GameOver) return;
        OpenPanel(GameState.GameOver, ignoreCooldown: true);
    }

    public void SetInteractableCursor(bool canInteract)
    {
        if (_isInteractableAvailable == canInteract) return;

        _isInteractableAvailable = canInteract;
        if (CurrentState == GameState.Gameplay)
        {
            UpdateCursorState();
        }
    }

    public void SetDialogueOptionsVisible(bool isVisible)
    {
        if (_isDialogueChoiceActive == isVisible) return;

        _isDialogueChoiceActive = isVisible;
        if (CurrentState == GameState.Dialogue)
        {
            UpdateCursorState();
        }
    }

    public void UpdateCursorState()
    {
        bool isTouchDevice = _playerInputs != null && _playerInputs.IsMobileMode;
        bool isGamepad = IsUsingGamepad();

        if (isTouchDevice || isGamepad)
        {
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            return;
        }

        if (CurrentState == GameState.Dialogue)
        {
            if (_isDialogueChoiceActive)
            {
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.SetCursor(_uiCursorTexture, _uiCursorHotspot, CursorMode.Auto);
            }
            else
            {
                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            }
            return;
        }

        bool isMenuOpen = (CurrentState != GameState.Gameplay);
        Cursor.visible = true;
        Cursor.lockState = isMenuOpen ? CursorLockMode.None : CursorLockMode.Confined;

        if (isMenuOpen)
        {
            Cursor.SetCursor(_uiCursorTexture, _uiCursorHotspot, CursorMode.Auto);
        }
        else if (_isInteractableAvailable && _interactCursorTexture != null)
        {
            Cursor.SetCursor(_interactCursorTexture, _interactCursorHotspot, CursorMode.Auto);
        }
        else
        {
            Cursor.SetCursor(_gameplayCursorTexture, _gameplayCursorHotspot, CursorMode.Auto);
        }
    }

    private bool IsUsingGamepad()
    {
        if (_playerInputs != null)
            return _playerInputs.IsGamepadMode;

        return _standaloneMenuUsingGamepad;
    }

    private void TrackStandaloneMenuDevice()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        _standaloneMenuUsingGamepad = false;
        return;
#else
        bool usedPointerOrKeyboard =
            (Mouse.current != null && (Mouse.current.delta.ReadValue().sqrMagnitude > 1.5f ||
                                       Mouse.current.leftButton.wasPressedThisFrame ||
                                       Mouse.current.rightButton.wasPressedThisFrame)) ||
            (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame);

        bool usedGamepad = false;
        if (Gamepad.current != null)
        {
            Gamepad gp = Gamepad.current;
            Vector2 filteredStick = MenuStickFilterProcessor.FilterControlValue(gp.leftStick.ReadValue(), gp.leftStick);
            Vector2 dpadVal = gp.dpad.ReadValue();

            usedGamepad = filteredStick.sqrMagnitude > 0.01f ||
                          dpadVal.sqrMagnitude > 0.01f ||
                          gp.buttonSouth.wasPressedThisFrame ||
                          gp.buttonEast.wasPressedThisFrame ||
                          gp.buttonWest.wasPressedThisFrame ||
                          gp.buttonNorth.wasPressedThisFrame ||
                          gp.startButton.wasPressedThisFrame ||
                          gp.selectButton.wasPressedThisFrame ||
                          gp.leftShoulder.wasPressedThisFrame ||
                          gp.rightShoulder.wasPressedThisFrame;
        }

        if (usedPointerOrKeyboard && _standaloneMenuUsingGamepad)
        {
            _standaloneMenuUsingGamepad = false;
            UpdateCursorState();
        }
        else if (usedGamepad && !_standaloneMenuUsingGamepad)
        {
            _standaloneMenuUsingGamepad = true;
            UpdateCursorState();
        }

        bool cancelPressed = (_standaloneMenuUsingGamepad && Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame) ||
                             (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame);

        if (cancelPressed)
        {
            HandleStandaloneMenuCancel();
        }
#endif
    }

    private void HandleStandaloneMenuCancel()
    {
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
        {
            if (EventSystem.current.currentSelectedGameObject.TryGetComponent<TMP_InputField>(out var inputField) &&
                inputField.isFocused)
            {
                return;
            }
        }

        if (CurrentState == GameState.Ranking)
        {
            if (_panelsByState.TryGetValue(GameState.Ranking, out IPanel rankPanel) && rankPanel is RankingUI rankingUI)
                rankingUI.CloseRanking();
            else
                ClosePanel(GameState.Ranking);
            return;
        }

        if (CurrentState == GameState.Credits)
        {
            if (_panelsByState.TryGetValue(GameState.Credits, out IPanel creditsPanel) && creditsPanel is CreditsUI creditsUI)
                creditsUI.CloseCredits();
            else
                ClosePanel(GameState.Credits);
            return;
        }

        if (CurrentState == GameState.Account)
        {
            return;
        }

        MainMenuSaveUI saveUI = FindAnyObjectByType<MainMenuSaveUI>();
        if (saveUI != null && saveUI.TryStepBackFromSubPanel())
            return;

        if (_panelsByState.TryGetValue(GameState.MainMenu, out IPanel panel) && panel is MainMenuPanelUI mainMenu)
        {
            mainMenu.CloseOptionsToMainMenu();
        }
    }

    private void EnsureGamepadMenuSelection(bool forceReselectIfInvalid = false)
    {
        if (EventSystem.current == null) return;
        if (_playerInputs != null && _playerInputs.IsMobileMode) return;

        bool isInteractiveUIState = CurrentState != GameState.Gameplay &&
                                    (CurrentState != GameState.Dialogue || _isDialogueChoiceActive);

        if (!isInteractiveUIState && _playerInputs != null)
            return;

        if (!isInteractiveUIState && _playerInputs == null && !IsUsingGamepad() && !forceReselectIfInvalid)
            return;

        GameObject current = EventSystem.current.currentSelectedGameObject;
        if (current != null && current.activeInHierarchy)
        {
            if (current.TryGetComponent<Selectable>(out var sel) &&
                sel.IsInteractable() &&
                IsSelectableInsideActiveScope(sel))
            {
                return;
            }
        }

        Selectable candidate = FindFirstActiveSelectableInCurrentUI();
        if (candidate != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(candidate.gameObject);
        }
    }

    private bool IsSelectableInsideActiveScope(Selectable sel)
    {
        if (sel == null) return false;

        Transform t = sel.transform;
        Transform cur = t;
        while (cur != null)
        {
            if (cur.name == "Dropdown List")
                return true;
            cur = cur.parent;
        }

        if (ActivePanel is PauseMenuUI pauseMenu && pauseMenu.IsMenuOpen)
        {
            Transform scope = pauseMenu.GetActiveSectionTransform();
            if (scope != null)
                return t.IsChildOf(scope);
        }

        if (ActivePanel is MonoBehaviour activePanelBehaviour && activePanelBehaviour != null)
        {
            if (activePanelBehaviour.GetComponentsInChildren<Selectable>(false).Length > 0)
                return t.IsChildOf(activePanelBehaviour.transform);
        }

        return true;
    }

    private Selectable FindFirstActiveSelectableInCurrentUI()
    {
        if (ActivePanel is PauseMenuUI pauseMenu && pauseMenu.IsMenuOpen)
        {
            Transform scope = pauseMenu.GetActiveSectionTransform();
            if (scope != null)
            {
                Selectable inSection = FindFirstInteractableSelectable(scope.GetComponentsInChildren<Selectable>(false));
                if (inSection != null)
                    return inSection;
            }
        }

        if (ActivePanel is MonoBehaviour activePanelBehaviour && activePanelBehaviour != null)
        {
            Selectable inPanel = FindFirstInteractableSelectable(activePanelBehaviour.GetComponentsInChildren<Selectable>(false));
            if (inPanel != null)
                return inPanel;
        }

        Selectable[] allSelectables = FindObjectsByType<Selectable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        return FindFirstInteractableSelectable(allSelectables);
    }

    private static Selectable FindFirstInteractableSelectable(Selectable[] selectables)
    {
        if (selectables == null) return null;

        for (int i = 0; i < selectables.Length; i++)
        {
            Selectable s = selectables[i];
            if (s != null && s.gameObject.activeInHierarchy && s.IsInteractable() && s.navigation.mode != Navigation.Mode.None)
            {
                return s;
            }
        }

        return null;
    }

    private void BuildGamepadReticleOverlay()
    {
        GameObject canvasObj = new("GamepadAimReticleCanvas");
        canvasObj.transform.SetParent(transform, false);

        _reticleCanvas = canvasObj.AddComponent<Canvas>();
        _reticleCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _reticleCanvas.sortingOrder = 500;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

        GameObject reticleObj = new("GamepadReticle");
        reticleObj.transform.SetParent(canvasObj.transform, false);

        _reticleRect = reticleObj.AddComponent<RectTransform>();
        _reticleRect.anchorMin = Vector2.zero;
        _reticleRect.anchorMax = Vector2.zero;
        _reticleRect.pivot = new Vector2(0.5f, 0.5f);
        _reticleRect.sizeDelta = _gamepadReticleSize;

        _reticleImage = reticleObj.AddComponent<Image>();
        _reticleImage.raycastTarget = false;
        _reticleImage.preserveAspect = true;

        reticleObj.SetActive(false);
    }

    private Sprite GetReticleSprite()
    {
        if (_isInteractableAvailable && _interactCursorTexture != null)
        {
            if (_interactReticleSprite == null)
            {
                Vector2 pivot = new(
                    Mathf.Clamp01(_interactCursorHotspot.x / Mathf.Max(1f, _interactCursorTexture.width)),
                    1f - Mathf.Clamp01(_interactCursorHotspot.y / Mathf.Max(1f, _interactCursorTexture.height))
                );
                _interactReticleSprite = Sprite.Create(
                    _interactCursorTexture,
                    new Rect(0f, 0f, _interactCursorTexture.width, _interactCursorTexture.height),
                    pivot
                );
            }
            return _interactReticleSprite;
        }

        if (_gameplayCursorTexture != null)
        {
            if (_gameplayReticleSprite == null)
            {
                Vector2 pivot = new(
                    Mathf.Clamp01(_gameplayCursorHotspot.x / Mathf.Max(1f, _gameplayCursorTexture.width)),
                    1f - Mathf.Clamp01(_gameplayCursorHotspot.y / Mathf.Max(1f, _gameplayCursorTexture.height))
                );
                _gameplayReticleSprite = Sprite.Create(
                    _gameplayCursorTexture,
                    new Rect(0f, 0f, _gameplayCursorTexture.width, _gameplayCursorTexture.height),
                    pivot
                );
            }
            return _gameplayReticleSprite;
        }

        if (_fallbackReticleSprite == null)
        {
            _fallbackReticleTexture = BuildFallbackReticleTexture(48);
            _fallbackReticleSprite = Sprite.Create(
                _fallbackReticleTexture,
                new Rect(0f, 0f, 48f, 48f),
                new Vector2(0.5f, 0.5f)
            );
        }

        return _fallbackReticleSprite;
    }

    private static Texture2D BuildFallbackReticleTexture(int size)
    {
        Texture2D tex = new(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        float center = (size - 1) * 0.5f;
        float outerR = size * 0.42f;
        float innerR = size * 0.32f;

        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = Mathf.Sqrt((dx * dx) + (dy * dy));

                bool onRing = dist >= innerR && dist <= outerR;
                bool onCross = (Mathf.Abs(dx) <= 1.2f && dist >= innerR * 0.45f && dist <= outerR + 2f) ||
                               (Mathf.Abs(dy) <= 1.2f && dist >= innerR * 0.45f && dist <= outerR + 2f);
                bool onCenterDot = dist <= 2.2f;

                if (onRing || onCross || onCenterDot)
                    pixels[(y * size) + x] = new Color32(255, 245, 215, 240);
                else
                    pixels[(y * size) + x] = new Color32(0, 0, 0, 0);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    private void UpdateGamepadReticleOverlay()
    {
        if (_reticleRect == null || _reticleImage == null)
            return;

        if (_playerInputs == null)
            _playerInputs = FindAnyObjectByType<PlayerInputs>();
        if (_playerCombat == null && _playerInputs != null)
            _playerCombat = _playerInputs.GetComponent<PlayerCombat>();

        bool shouldShow = _playerInputs != null &&
                          _playerCombat != null &&
                          _playerInputs.IsGamepadMode &&
                          _playerInputs.AreGameplayInputsEnabled &&
                          CurrentState == GameState.Gameplay &&
                          (_playerCombat.LockOnTarget == null || _playerCombat.IsGamepadAimStickActive);

        if (!shouldShow)
        {
            if (_reticleRect.gameObject.activeSelf)
                _reticleRect.gameObject.SetActive(false);
            return;
        }

        if (_cachedCamera == null || !_cachedCamera.isActiveAndEnabled)
            _cachedCamera = Camera.main;

        if (_cachedCamera == null)
        {
            if (_reticleRect.gameObject.activeSelf)
                _reticleRect.gameObject.SetActive(false);
            return;
        }

        Vector3 anchorScreen = _cachedCamera.WorldToScreenPoint(_playerCombat.GamepadReticleAnchorWorldPos);
        Vector3 targetScreen = _cachedCamera.WorldToScreenPoint(_playerCombat.GamepadReticleWorldPos);

        if (anchorScreen.z <= 0f || targetScreen.z <= 0f)
        {
            if (_reticleRect.gameObject.activeSelf)
                _reticleRect.gameObject.SetActive(false);
            return;
        }

        Vector2 anchorPos2D = new(anchorScreen.x, anchorScreen.y);
        Vector2 offset2D = new Vector2(targetScreen.x, targetScreen.y) - anchorPos2D;

        float resolutionScale = Mathf.Max(0.5f, Screen.height / 1080f);
        float maxPixelRadius = Mathf.Max(48f, _gamepadReticleMaxScreenRadius * resolutionScale);
        offset2D = Vector2.ClampMagnitude(offset2D, maxPixelRadius);

        Vector2 finalScreenPos = anchorPos2D + offset2D;
        finalScreenPos.x = Mathf.Clamp(finalScreenPos.x, 24f, Screen.width - 24f);
        finalScreenPos.y = Mathf.Clamp(finalScreenPos.y, 24f, Screen.height - 24f);

        if (!_reticleRect.gameObject.activeSelf)
            _reticleRect.gameObject.SetActive(true);

        _reticleRect.sizeDelta = _gamepadReticleSize * resolutionScale;
        _reticleRect.anchoredPosition = finalScreenPos;
        _reticleImage.sprite = GetReticleSprite();

        float targetAlpha = _playerCombat.IsGamepadAimStickActive ? _gamepadReticleActiveAlpha : _gamepadReticleIdleAlpha;
        Color c = _reticleImage.color;
        c.a = Mathf.Lerp(c.a, targetAlpha, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
        _reticleImage.color = c;
    }

    private bool CanTogglePanel()
    {
        if (Time.unscaledTime - _lastToggleTime < _panelToggleCooldown)
            return false;

        _lastToggleTime = Time.unscaledTime;
        return true;
    }

    private void HandleInventoryToggle()
    {
        if (CurrentState == GameState.Gameplay || CurrentState == GameState.Inventory)
        {
            TogglePanel(GameState.Inventory);
        }
    }

    private void HandlePauseToggle()
    {
        if (CurrentState == GameState.Gameplay)
        {
            TogglePanel(GameState.PauseMenu);
        }
        else if (CurrentState == GameState.PauseMenu)
        {
            if (!StepBackPauseMenuIfInSubSection())
                TogglePanel(GameState.PauseMenu);
        }
        else if (CurrentState == GameState.Inventory)
        {
            ClosePanel(GameState.Inventory);
        }
        else if (CurrentState == GameState.Stadistics)
        {
            CancelAndCloseStatsPanel();
        }
        else if (CurrentState == GameState.Credits)
        {
            if (_panelsByState.TryGetValue(GameState.Credits, out IPanel creditsPanel) && creditsPanel is CreditsUI creditsUI)
                creditsUI.CloseCredits();
            else
                ClosePanel(GameState.Credits);
        }
    }

    private void HandleCancelUI()
    {
        if (CurrentState == GameState.Inventory)
        {
            if (_slotsUI == null)
                _slotsUI = FindAnyObjectByType<SlotsUI>(FindObjectsInactive.Include);

            if (_slotsUI != null && _slotsUI.HasActiveSelection)
            {
                _slotsUI.ClearActiveSelection();
                return;
            }

            ClosePanel(GameState.Inventory);
        }
        else if (CurrentState == GameState.PauseMenu)
        {
            if (!StepBackPauseMenuIfInSubSection())
                ClosePanel(GameState.PauseMenu);
        }
        else if (CurrentState == GameState.Stadistics)
        {
            CancelAndCloseStatsPanel();
        }
        else if (CurrentState == GameState.Credits)
        {
            if (_panelsByState.TryGetValue(GameState.Credits, out IPanel creditsPanel) && creditsPanel is CreditsUI creditsUI)
                creditsUI.CloseCredits();
            else
                ClosePanel(GameState.Credits);
        }
    }

    private bool StepBackPauseMenuIfInSubSection()
    {
        if (!_panelsByState.TryGetValue(GameState.PauseMenu, out IPanel panel) || panel is not PauseMenuUI pauseMenu)
            return false;

        if (pauseMenu.CurrentSection == SectionOpened.Configurations)
        {
            if (!CanTogglePanel()) return true;
            pauseMenu.ReturnToOptions();
            return true;
        }

        if (pauseMenu.CurrentSection == SectionOpened.Options || pauseMenu.CurrentSection == SectionOpened.Exit)
        {
            if (!CanTogglePanel()) return true;
            pauseMenu.ReturnToMain();
            return true;
        }

        return false;
    }

    private void CancelAndCloseStatsPanel()
    {
        if (!CanTogglePanel()) return;

        if (_panelsByState.TryGetValue(GameState.Stadistics, out IPanel panel) && panel is StatsUI statsUI)
        {
            statsUI.CancelAndClose();
        }
        else
        {
            ClosePanel(GameState.Stadistics, ignoreCooldown: true);
        }
    }
}
