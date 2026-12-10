using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class StatsUI : MonoBehaviour, IPanel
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

        if (_closeButton != null)
            _closeButton.onClick.AddListener(CancelAndClose);
    }
    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;

        if (UIManager.Instance != null)
            UIManager.Instance.RegisterPanel(this);
    }
    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;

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

        if (_closeButton != null)
            _closeButton.onClick.RemoveListener(CancelAndClose);

        if (UIManager.Instance != null)
            UIManager.Instance.UnregisterPanel(this);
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
    /// <summary>
    /// Método adicional para invocar desde un UnityEvent otorgando puntos y abriendo el panel a la vez.
    /// </summary>
    public void OpenWithPoints(int points)
    {
        AddStatPoints(points);
        OpenPanel();
    }
    /// <summary>
    /// Método principal para conectar al UnityEvent que abre las estadísticas.
    /// </summary>
    public void OpenPanel()
    {
        _lastOpenFrame = Time.frameCount;

        if (_stats == null) _stats = FindAnyObjectByType<PlayerStats>();
        if (_health == null) _health = FindAnyObjectByType<PlayerHealth>();

        if (_statsContainer != null) _statsContainer.SetActive(true);
        if (_renderPreviewCamera != null) _renderPreviewCamera.SetActive(true);

        _initialAvailablePoints = _pendingStatPoints;
        LoadCurrentStats();
        UpdateUI();

        _wasNotifiedOpen = true;
        if (UIManager.Instance != null)
        {
            UIManager.Instance.NotifyPanelOpened(this);
        }
    }
    public void ClosePanel()
    {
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
        }
    }
    private void DecreaseStat(int index)
    {
        if (_tempStats[index] > _baseStats[index])
        {
            _tempStats[index]--;
            _pendingStatPoints++;
            UpdateUI();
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
            if (_statsText.Length > i && _statsText[i] != null)
                _statsText[i].text = _tempStats[i].ToString();

            if (_increaseStatButton.Length > i && _increaseStatButton[i] != null)
                _increaseStatButton[i].interactable = (_pendingStatPoints > 0 && _tempStats[i] < 10);

            if (_decreaseStatButton.Length > i && _decreaseStatButton[i] != null)
                _decreaseStatButton[i].interactable = (_tempStats[i] > _baseStats[i]);
        }

        if (_confirmButton != null)
            _confirmButton.interactable = (_pendingStatPoints == 0);
    }
}