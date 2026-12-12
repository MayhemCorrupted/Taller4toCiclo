using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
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
    Ranking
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

    private readonly Dictionary<GameState, IPanel> _panelsByState = new();
    private readonly List<IPanel> _registeredPanels = new();
    private PlayerInputs _playerInputs;
    private float _lastToggleTime = -1f;
    private bool _isInteractableAvailable = false;
    private bool _isDialogueChoiceActive = false;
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
        if (_playerInputs != null && _playerInputs.CurrentDeviceMode != _lastDeviceMode)
        {
            _lastDeviceMode = _playerInputs.CurrentDeviceMode;
            UpdateCursorState();
        }
    }
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CleanupDestroyedPanels();
        ActivePanel = null;
        _isInteractableAvailable = false;
        _isDialogueChoiceActive = false;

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
        BindPlayerInputs();
    }
    private void BindPlayerInputs()
    {
        if (_playerInputs == null) _playerInputs = FindAnyObjectByType<PlayerInputs>();
        if (_playerInputs == null) return;

        _playerInputs.OnOpenInventory -= HandleInventoryToggle;
        _playerInputs.OnPause -= HandlePauseToggle;

        _playerInputs.OnOpenInventory += HandleInventoryToggle;
        _playerInputs.OnPause += HandlePauseToggle;
    }
    private void UnbindPlayerInputs()
    {
        if (_playerInputs == null) return;

        _playerInputs.OnOpenInventory -= HandleInventoryToggle;
        _playerInputs.OnPause -= HandlePauseToggle;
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
    /// <summary>
    /// Llamado por los propios paneles cuando se abren directamente (ej: mediante un UnityEvent).
    /// Garantiza que los demás paneles se cierren y se apliquen sus restricciones de input.
    /// </summary>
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
    /// <summary>
    /// Llamado por los propios paneles cuando terminan de cerrarse (ej: botón Confirmar o Cerrar).
    /// </summary>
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
    /// <summary>
    /// Permite cambiar estados globales como Dialogue o Gameplay desde sistemas externos.
    /// Si un panel modal activo bloquea al jugador, ignora retornos tardíos a Gameplay salvo que se fuerce.
    /// </summary>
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

        UpdateCursorState();
        OnGameplayRestrictionChanged?.Invoke(IsGameplayRestricted);
        OnGameStateChanged?.Invoke(CurrentState);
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

        if (isTouchDevice)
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
        if (CurrentState == GameState.Gameplay || CurrentState == GameState.PauseMenu)
        {
            TogglePanel(GameState.PauseMenu);
        }
    }
}