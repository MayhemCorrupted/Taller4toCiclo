using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class StatsUI : MonoBehaviour, IPanel, IGothicRowHighlightProvider
{
    [Header("Configuración de Panel")]
    [Tooltip("Si está activo, bloquea el movimiento y ataques del jugador mientras este panel está abierto.")]
    [SerializeField] private bool _restrictPlayerActions = true;
    [Tooltip("Si está activo, oculta el HUD de combate y controles táctiles mientras este panel está abierto.")]
    [SerializeField] private bool _hideHUDWhenOpen = true;

    [Header("Referencias UI")]
    [SerializeField] private GameObject _statsContainer;
    [SerializeField] private TextMeshProUGUI _availablePointsText;
    [SerializeField] private GameObject _renderPreviewCamera;

    [Header("Orden: 0=Vida, 1=Fuerza, 2=Stamina, 3=Agilidad")]
    [SerializeField] private TextMeshProUGUI[] _statsText;
    [SerializeField] private Button[] _increaseStatButton;
    [SerializeField] private Button[] _decreaseStatButton;
    [SerializeField] private Button _confirmButton;
    [SerializeField] private Button _closeButton;

    public GameState PanelState => GameState.Stadistics;
    public bool IsOpen => _statsContainer != null && _statsContainer.activeSelf;
    public bool RestrictPlayerActions => _restrictPlayerActions;
    public bool HideHUDWhenOpen => _hideHUDWhenOpen;

    private static int _pendingStatPoints = 0;
    private PlayerStats _stats;
    private PlayerHealth _health;
    private int _initialAvailablePoints = 0;
    private int _lastOpenFrame = -1;
    private bool _wasNotifiedOpen = false;
    private int _heldHorizontalDir = 0;
    private float _nextHorizontalAdjustTime = 0f;
    private const float HorizontalInitialDelay = 0.42f;
    private const float HorizontalRepeatRate = 0.20f;

    private readonly int[] _baseStats = new int[4];
    private readonly int[] _tempStats = new int[4];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        _pendingStatPoints = 0;
    }

    public static void AddStatPoints(int points)
    {
        if (points == 0) return;
        _pendingStatPoints = Mathf.Max(0, _pendingStatPoints + points);

        StatsUI activeInstance = FindAnyObjectByType<StatsUI>(FindObjectsInactive.Include);
        if (activeInstance != null && activeInstance.IsOpen)
        {
            activeInstance.UpdateUI();
        }
    }

    public static void ResetPendingStatPoints()
    {
        _pendingStatPoints = 0;
    }

    private void Awake()
    {
        _stats = FindAnyObjectByType<PlayerStats>();
        _health = FindAnyObjectByType<PlayerHealth>();

        for (int i = 0; i < 4; i++)
        {
            int index = i;

            if (_increaseStatButton.Length > i && _increaseStatButton[index] != null)
                _increaseStatButton[index].onClick.AddListener(() => IncreaseStat(index));

            if (_decreaseStatButton.Length > i && _decreaseStatButton[index] != null)
                _decreaseStatButton[index].onClick.AddListener(() => DecreaseStat(index));
        }

        if (_statsContainer != null)
        {
            if (_statsContainer == gameObject)
            {
                Debug.LogError($"[StatsUI] '_statsContainer' no debe apuntar al mismo GameObject que contiene StatsUI ({gameObject.name}), ya que desactivará el script.");
            }
            else
            {
                _statsContainer.SetActive(false);
            }
        }

        if (_renderPreviewCamera != null) _renderPreviewCamera.SetActive(false);

        if (_confirmButton != null)
            _confirmButton.onClick.AddListener(ConfirmStats);

        if (_closeButton != null && _closeButton != _confirmButton)
            _closeButton.onClick.AddListener(CancelAndClose);

        ConfigureExplicitNavigation();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;

        if (UIManager.Instance != null)
            UIManager.Instance.RegisterPanel(this);

        if (GothicMenuSelectionFeedback.Instance != null)
            GothicMenuSelectionFeedback.Instance.RegisterRowProvider(this);
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;

        if (GothicMenuSelectionFeedback.Instance != null)
            GothicMenuSelectionFeedback.Instance.UnregisterRowProvider(this);

        if (_wasNotifiedOpen && UIManager.Instance != null)
        {
            _wasNotifiedOpen = false;
            UIManager.Instance.NotifyPanelClosed(this);
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _increaseStatButton.Length; i++)
        {
            if (_increaseStatButton[i] != null)
                _increaseStatButton[i].onClick.RemoveAllListeners();
        }

        for (int i = 0; i < _decreaseStatButton.Length; i++)
        {
            if (_decreaseStatButton[i] != null)
                _decreaseStatButton[i].onClick.RemoveAllListeners();
        }

        if (_confirmButton != null)
            _confirmButton.onClick.RemoveListener(ConfirmStats);

        if (_closeButton != null && _closeButton != _confirmButton)
            _closeButton.onClick.RemoveListener(CancelAndClose);

        if (UIManager.Instance != null)
            UIManager.Instance.UnregisterPanel(this);
    }

    private void Update()
    {
        if (!IsOpen || EventSystem.current == null)
        {
            _heldHorizontalDir = 0;
            return;
        }

        GameObject selected = EventSystem.current.currentSelectedGameObject;
        if (selected == null || !selected.activeInHierarchy)
        {
            _heldHorizontalDir = 0;
            return;
        }

        int rowIndex = GetRowIndexForObject(selected);
        if (rowIndex < 0)
        {
            _heldHorizontalDir = 0;
            return;
        }

        int stepDir = ReadHorizontalStepWithRepeat();
        if (stepDir > 0)
            IncreaseStat(rowIndex);
        else if (stepDir < 0)
            DecreaseStat(rowIndex);
    }

    private int ReadHorizontalStepWithRepeat()
    {
        int rawDir = 0;

        if (Gamepad.current != null)
        {
            Gamepad gp = Gamepad.current;
            Vector2 dpadVal = MenuStickFilterProcessor.FilterControlValue(gp.dpad.ReadValue(), gp.dpad);
            Vector2 stickVal = MenuStickFilterProcessor.FilterControlValue(gp.leftStick.ReadValue(), gp.leftStick);
            float gx = Mathf.Abs(dpadVal.x) >= Mathf.Abs(stickVal.x) ? dpadVal.x : stickVal.x;

            if (gx >= 0.45f) rawDir = 1;
            else if (gx <= -0.45f) rawDir = -1;
        }

        if (rawDir == 0 && Keyboard.current != null)
        {
            Keyboard kb = Keyboard.current;
            bool right = kb.dKey.isPressed || kb.rightArrowKey.isPressed;
            bool left = kb.aKey.isPressed || kb.leftArrowKey.isPressed;
            if (right && !left) rawDir = 1;
            else if (left && !right) rawDir = -1;
        }

        if (rawDir == 0)
        {
            _heldHorizontalDir = 0;
            return 0;
        }

        float now = Time.unscaledTime;
        if (rawDir != _heldHorizontalDir)
        {
            _heldHorizontalDir = rawDir;
            _nextHorizontalAdjustTime = now + HorizontalInitialDelay;
            return rawDir;
        }

        if (now >= _nextHorizontalAdjustTime)
        {
            _nextHorizontalAdjustTime = now + HorizontalRepeatRate;
            return rawDir;
        }

        return 0;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (UIManager.Instance != null && UIManager.Instance.CurrentState == GameState.MainMenu)
        {
            _pendingStatPoints = 0;
            _initialAvailablePoints = 0;
        }
    }

    public void GrantStatPoints(int points)
    {
        AddStatPoints(points);
    }

    public void OpenWithPoints(int points)
    {
        AddStatPoints(points);
        OpenPanel();
    }

    public void OpenPanel()
    {
        _lastOpenFrame = Time.frameCount;
        _heldHorizontalDir = 0;

        if (_stats == null) _stats = FindAnyObjectByType<PlayerStats>();
        if (_health == null) _health = FindAnyObjectByType<PlayerHealth>();

        GothicMenuSelectionFeedback.ResetUINavigationState();

        if (GothicMenuSelectionFeedback.Instance != null)
            GothicMenuSelectionFeedback.Instance.RegisterRowProvider(this);

        if (_statsContainer != null) _statsContainer.SetActive(true);
        if (_renderPreviewCamera != null) _renderPreviewCamera.SetActive(true);

        _initialAvailablePoints = _pendingStatPoints;
        LoadCurrentStats();
        UpdateUI();
        SelectInitialControl();

        _wasNotifiedOpen = true;
        if (UIManager.Instance != null)
        {
            UIManager.Instance.NotifyPanelOpened(this);
        }
    }

    public void ClosePanel()
    {
        _heldHorizontalDir = 0;
        GothicMenuSelectionFeedback.ResetUINavigationState();

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        if (_statsContainer != null && _statsContainer != gameObject)
            _statsContainer.SetActive(false);

        if (_renderPreviewCamera != null)
            _renderPreviewCamera.SetActive(false);

        if (_wasNotifiedOpen)
        {
            _wasNotifiedOpen = false;
            if (UIManager.Instance != null)
            {
                UIManager.Instance.NotifyPanelClosed(this);
            }
        }
    }

    public void TogglePanel()
    {
        if (_lastOpenFrame == Time.frameCount) return;

        if (UIManager.Instance != null)
        {
            UIManager.Instance.TogglePanel(PanelState);
            return;
        }

        if (IsOpen) ClosePanel();
        else OpenPanel();
    }

    public void CancelAndClose()
    {
        _pendingStatPoints = _initialAvailablePoints;
        Array.Copy(_baseStats, _tempStats, 4);
        ClosePanel();
    }

    private void SelectInitialControl()
    {
        if (EventSystem.current == null) return;

        for (int i = 0; i < 4; i++)
        {
            if (_increaseStatButton.Length > i && _increaseStatButton[i] != null && _increaseStatButton[i].interactable)
            {
                EventSystem.current.SetSelectedGameObject(null);
                EventSystem.current.SetSelectedGameObject(_increaseStatButton[i].gameObject);
                return;
            }
            if (_decreaseStatButton.Length > i && _decreaseStatButton[i] != null && _decreaseStatButton[i].interactable)
            {
                EventSystem.current.SetSelectedGameObject(null);
                EventSystem.current.SetSelectedGameObject(_decreaseStatButton[i].gameObject);
                return;
            }
        }

        if (_confirmButton != null && _confirmButton.interactable)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(_confirmButton.gameObject);
        }
        else if (_closeButton != null && _closeButton.interactable)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(_closeButton.gameObject);
        }
    }

    private void EnsureValidRowSelection(int rowIndex)
    {
        if (EventSystem.current == null) return;

        GameObject current = EventSystem.current.currentSelectedGameObject;
        if (current != null && current.TryGetComponent<Selectable>(out var sel) && sel.IsInteractable())
            return;

        if (_increaseStatButton.Length > rowIndex && _increaseStatButton[rowIndex] != null && _increaseStatButton[rowIndex].interactable)
        {
            EventSystem.current.SetSelectedGameObject(_increaseStatButton[rowIndex].gameObject);
            return;
        }

        if (_decreaseStatButton.Length > rowIndex && _decreaseStatButton[rowIndex] != null && _decreaseStatButton[rowIndex].interactable)
        {
            EventSystem.current.SetSelectedGameObject(_decreaseStatButton[rowIndex].gameObject);
            return;
        }

        SelectInitialControl();
    }

    private void LoadCurrentStats()
    {
        if (_stats == null) return;
        _baseStats[0] = _stats._lifeLevel;
        _baseStats[1] = _stats._strengthLevel;
        _baseStats[2] = _stats._staminaLevel;
        _baseStats[3] = _stats._agilityLevel;

        Array.Copy(_baseStats, _tempStats, 4);
    }

    private void IncreaseStat(int index)
    {
        if (_pendingStatPoints > 0 && _tempStats[index] < 10)
        {
            _tempStats[index]++;
            _pendingStatPoints--;
            UpdateUI();
            EnsureValidRowSelection(index);
            GothicMenuSelectionFeedback.TriggerEmberPulse();
        }
    }

    private void DecreaseStat(int index)
    {
        if (_tempStats[index] > _baseStats[index])
        {
            _tempStats[index]--;
            _pendingStatPoints++;
            UpdateUI();
            EnsureValidRowSelection(index);
            GothicMenuSelectionFeedback.TriggerEmberPulse();
        }
    }

    private void ConfirmStats()
    {
        if (!IsOpen) return;

        if (_stats != null)
        {
            _stats._lifeLevel = _tempStats[0];
            _stats._strengthLevel = _tempStats[1];
            _stats._staminaLevel = _tempStats[2];
            _stats._agilityLevel = _tempStats[3];
            _stats.RecalculateStats();
        }

        if (_health != null)
        {
            _health.SetHealth();
            _health.ResetHealth();
        }

        _initialAvailablePoints = _pendingStatPoints;
        LoadCurrentStats();

        if (SaveManager.Instance != null && SaveManager.Instance.HasActiveSession)
            _ = SaveManager.Instance.AutoSaveRunAsync();

        ClosePanel();
    }

    private void UpdateUI()
    {
        if (_availablePointsText != null)
            _availablePointsText.text = $"{_pendingStatPoints}";

        for (int i = 0; i < 4; i++)
        {
            if (_statsText != null && _statsText.Length > i && _statsText[i] != null)
                _statsText[i].text = _tempStats[i].ToString();

            bool canIncrease = _pendingStatPoints > 0 && _tempStats[i] < 10;
            bool canDecrease = _tempStats[i] > _baseStats[i];

            if (_increaseStatButton != null && _increaseStatButton.Length > i && _increaseStatButton[i] != null)
            {
                // Mantener interactable = true como ancla navegable de la fila para no saltar filas con mando
                _increaseStatButton[i].interactable = true;
                SetButtonVisualAvailability(_increaseStatButton[i], canIncrease);
            }

            if (_decreaseStatButton != null && _decreaseStatButton.Length > i && _decreaseStatButton[i] != null)
            {
                _decreaseStatButton[i].interactable = true;
                SetButtonVisualAvailability(_decreaseStatButton[i], canDecrease);
            }
        }

        bool canConfirm = _pendingStatPoints == 0;
        if (_confirmButton != null)
            _confirmButton.interactable = canConfirm;

        ConfigureExplicitNavigation();

        if (EventSystem.current != null &&
            _confirmButton != null &&
            !canConfirm &&
            EventSystem.current.currentSelectedGameObject == _confirmButton.gameObject)
        {
            if (_closeButton != null && _closeButton.gameObject.activeInHierarchy && _closeButton.interactable)
                EventSystem.current.SetSelectedGameObject(_closeButton.gameObject);
            else
                SelectInitialControl();
        }
    }

    private void ConfigureExplicitNavigation()
    {
        Button row0 = GetRowAnchorButton(0);
        Button row1 = GetRowAnchorButton(1);
        Button row2 = GetRowAnchorButton(2);
        Button row3 = GetRowAnchorButton(3);

        Selectable bottomPrimary = (_confirmButton != null && _confirmButton.gameObject.activeInHierarchy && _confirmButton.interactable)
            ? _confirmButton
            : (_closeButton != null && _closeButton.gameObject.activeInHierarchy && _closeButton.interactable ? _closeButton : null);

        SetRowNavigation(0, up: null, down: row1 != null ? row1 : bottomPrimary);
        SetRowNavigation(1, up: row0, down: row2 != null ? row2 : bottomPrimary);
        SetRowNavigation(2, up: row1, down: row3 != null ? row3 : bottomPrimary);
        SetRowNavigation(3, up: row2, down: bottomPrimary);

        bool confirmValid = _confirmButton != null && _confirmButton.gameObject.activeInHierarchy && _confirmButton.interactable;
        bool closeValid = _closeButton != null && _closeButton != _confirmButton && _closeButton.gameObject.activeInHierarchy && _closeButton.interactable;

        if (_confirmButton != null)
        {
            Navigation nav = _confirmButton.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = row3 != null ? row3 : row0;
            nav.selectOnDown = null;
            nav.selectOnLeft = closeValid ? _closeButton : null;
            nav.selectOnRight = closeValid ? _closeButton : null;
            _confirmButton.navigation = nav;
        }

        if (_closeButton != null && _closeButton != _confirmButton)
        {
            Navigation nav = _closeButton.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = row3 != null ? row3 : row0;
            nav.selectOnDown = null;
            nav.selectOnLeft = confirmValid ? _confirmButton : null;
            nav.selectOnRight = confirmValid ? _confirmButton : null;
            _closeButton.navigation = nav;
        }
    }

    private Button GetRowAnchorButton(int rowIndex)
    {
        if (_increaseStatButton != null && _increaseStatButton.Length > rowIndex && _increaseStatButton[rowIndex] != null)
            return _increaseStatButton[rowIndex];
        if (_decreaseStatButton != null && _decreaseStatButton.Length > rowIndex && _decreaseStatButton[rowIndex] != null)
            return _decreaseStatButton[rowIndex];
        return null;
    }

    private void SetRowNavigation(int rowIndex, Selectable up, Selectable down)
    {
        if (_increaseStatButton != null && _increaseStatButton.Length > rowIndex && _increaseStatButton[rowIndex] != null)
        {
            Navigation nav = _increaseStatButton[rowIndex].navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = up;
            nav.selectOnDown = down;
            nav.selectOnLeft = null;
            nav.selectOnRight = null;
            _increaseStatButton[rowIndex].navigation = nav;
        }

        if (_decreaseStatButton != null && _decreaseStatButton.Length > rowIndex && _decreaseStatButton[rowIndex] != null)
        {
            Navigation nav = _decreaseStatButton[rowIndex].navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = up;
            nav.selectOnDown = down;
            nav.selectOnLeft = null;
            nav.selectOnRight = null;
            _decreaseStatButton[rowIndex].navigation = nav;
        }
    }

    private static void SetButtonVisualAvailability(Button btn, bool available)
    {
        if (btn == null) return;

        if (!btn.TryGetComponent<CanvasGroup>(out var cg))
            cg = btn.gameObject.AddComponent<CanvasGroup>();

        cg.alpha = available ? 1f : 0.32f;
    }

    public bool TryGetRowBoundsForSelectable(
        GameObject selectedObj,
        out RectTransform[] rowElements,
        out bool canDecrease,
        out bool canIncrease)
    {
        rowElements = null;
        canDecrease = false;
        canIncrease = false;

        if (!IsOpen || selectedObj == null)
            return false;

        int rowIndex = GetRowIndexForObject(selectedObj);
        if (rowIndex < 0)
            return false;

        canDecrease = _tempStats[rowIndex] > _baseStats[rowIndex];
        canIncrease = _pendingStatPoints > 0 && _tempStats[rowIndex] < 10;

        TextMeshProUGUI statTmp = (_statsText != null && _statsText.Length > rowIndex) ? _statsText[rowIndex] : null;
        Button incBtn = (_increaseStatButton != null && _increaseStatButton.Length > rowIndex) ? _increaseStatButton[rowIndex] : null;
        Button decBtn = (_decreaseStatButton != null && _decreaseStatButton.Length > rowIndex) ? _decreaseStatButton[rowIndex] : null;

        RectTransform rowParent = statTmp != null ? statTmp.transform.parent as RectTransform : null;

        rowElements = new[]
        {
            rowParent,
            statTmp != null ? statTmp.rectTransform : null,
            decBtn != null ? decBtn.GetComponent<RectTransform>() : null,
            incBtn != null ? incBtn.GetComponent<RectTransform>() : null
        };
        return true;
    }

    private int GetRowIndexForObject(GameObject obj)
    {
        if (obj == null) return -1;

        for (int i = 0; i < 4; i++)
        {
            if (_increaseStatButton != null && _increaseStatButton.Length > i &&
                _increaseStatButton[i] != null && obj == _increaseStatButton[i].gameObject)
            {
                return i;
            }

            if (_decreaseStatButton != null && _decreaseStatButton.Length > i &&
                _decreaseStatButton[i] != null && obj == _decreaseStatButton[i].gameObject)
            {
                return i;
            }
        }
        return -1;
    }
}
