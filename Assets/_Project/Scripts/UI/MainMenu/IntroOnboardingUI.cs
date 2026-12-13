using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class IntroOnboardingUI : MonoBehaviour, IGothicRowHighlightProvider
{
    [Header("Contenedor de Estadísticas Iniciales")]
    [SerializeField] private GameObject _statsContainer;
    [SerializeField] private TMP_Text _characterNameHeaderText;
    [SerializeField] private TMP_Text _availablePointsText;
    [SerializeField] private Button _confirmStatsButton;

    [Header("Configuración de Puntos")]
    [SerializeField] private int _startingAttributePoints = 4;
    [SerializeField] private int _minStatLevel = 1;
    [SerializeField] private int _maxStatLevel = 10;

    [Header("Controles de Vida")]
    [SerializeField] private TMP_Text _vidaLevelText;
    [SerializeField] private TMP_Text _vidaPreviewText;
    [SerializeField] private Button _vidaPlusButton;
    [SerializeField] private Button _vidaMinusButton;

    [Header("Controles de Stamina")]
    [SerializeField] private TMP_Text _staminaLevelText;
    [SerializeField] private TMP_Text _staminaPreviewText;
    [SerializeField] private Button _staminaPlusButton;
    [SerializeField] private Button _staminaMinusButton;

    [Header("Controles de Fuerza")]
    [SerializeField] private TMP_Text _fuerzaLevelText;
    [SerializeField] private TMP_Text _fuerzaPreviewText;
    [SerializeField] private Button _fuerzaPlusButton;
    [SerializeField] private Button _fuerzaMinusButton;

    [Header("Controles de Agilidad")]
    [SerializeField] private TMP_Text _agilidadLevelText;
    [SerializeField] private TMP_Text _agilidadPreviewText;
    [SerializeField] private Button _agilidadPlusButton;
    [SerializeField] private Button _agilidadMinusButton;

    [Header("Secuencia Posterior: Diálogo y Escena 1")]
    [SerializeField] private DialogueManager _dialogueManager;
    [SerializeField] private DialogueSequence _introDialogueSequence;
    [SerializeField] private string _stage1SceneName = "Stage1_Bosque";

    [Header("Tiempos de Desvanecimiento antes de Cargar Escena")]
    [Tooltip("Duración del fade out del diálogo al terminar la última línea.")]
    [SerializeField] private float _dialogueFadeOutDuration = 1.0f;
    [Tooltip("Breve pausa tras desvanecerse el diálogo antes de iniciar la carga de la escena.")]
    [SerializeField] private float _delayBeforeSceneLoad = 0.25f;

    private int _vidaLevel;
    private int _staminaLevel;
    private int _fuerzaLevel;
    private int _agilidadLevel;
    private int _remainingPoints;
    private bool _hasConfirmedStats;
    private bool _isLoadingNextScene;
    private int _heldHorizontalDir = 0;
    private float _nextHorizontalAdjustTime = 0f;
    private const float HorizontalInitialDelay = 0.42f;
    private const float HorizontalRepeatRate = 0.20f;

    private void Awake()
    {
        if (_dialogueManager == null)
            _dialogueManager = FindAnyObjectByType<DialogueManager>(FindObjectsInactive.Include);

        _vidaLevel = _minStatLevel;
        _staminaLevel = _minStatLevel;
        _fuerzaLevel = _minStatLevel;
        _agilidadLevel = _minStatLevel;
        _remainingPoints = _startingAttributePoints;

        ConfigureExplicitNavigation();
    }

    private void OnEnable()
    {
        if (GothicMenuSelectionFeedback.Instance != null)
            GothicMenuSelectionFeedback.Instance.RegisterRowProvider(this);

        if (_vidaPlusButton != null) _vidaPlusButton.onClick.AddListener(() => ModifyStatByIndex(0, +1));
        if (_vidaMinusButton != null) _vidaMinusButton.onClick.AddListener(() => ModifyStatByIndex(0, -1));

        if (_staminaPlusButton != null) _staminaPlusButton.onClick.AddListener(() => ModifyStatByIndex(1, +1));
        if (_staminaMinusButton != null) _staminaMinusButton.onClick.AddListener(() => ModifyStatByIndex(1, -1));

        if (_fuerzaPlusButton != null) _fuerzaPlusButton.onClick.AddListener(() => ModifyStatByIndex(2, +1));
        if (_fuerzaMinusButton != null) _fuerzaMinusButton.onClick.AddListener(() => ModifyStatByIndex(2, -1));

        if (_agilidadPlusButton != null) _agilidadPlusButton.onClick.AddListener(() => ModifyStatByIndex(3, +1));
        if (_agilidadMinusButton != null) _agilidadMinusButton.onClick.AddListener(() => ModifyStatByIndex(3, -1));

        if (_confirmStatsButton != null) _confirmStatsButton.onClick.AddListener(OnConfirmStatsClicked);
        if (_dialogueManager != null) _dialogueManager.OnDialogueEnded += HandleIntroDialogueFinished;
    }

    private void OnDisable()
    {
        if (GothicMenuSelectionFeedback.Instance != null)
            GothicMenuSelectionFeedback.Instance.UnregisterRowProvider(this);

        if (_vidaPlusButton != null) _vidaPlusButton.onClick.RemoveAllListeners();
        if (_vidaMinusButton != null) _vidaMinusButton.onClick.RemoveAllListeners();
        if (_staminaPlusButton != null) _staminaPlusButton.onClick.RemoveAllListeners();
        if (_staminaMinusButton != null) _staminaMinusButton.onClick.RemoveAllListeners();
        if (_fuerzaPlusButton != null) _fuerzaPlusButton.onClick.RemoveAllListeners();
        if (_fuerzaMinusButton != null) _fuerzaMinusButton.onClick.RemoveAllListeners();
        if (_agilidadPlusButton != null) _agilidadPlusButton.onClick.RemoveAllListeners();
        if (_agilidadMinusButton != null) _agilidadMinusButton.onClick.RemoveAllListeners();

        if (_confirmStatsButton != null) _confirmStatsButton.onClick.RemoveListener(OnConfirmStatsClicked);
        if (_dialogueManager != null) _dialogueManager.OnDialogueEnded -= HandleIntroDialogueFinished;
    }

    private void Start()
    {
        if (GothicMenuSelectionFeedback.Instance != null)
            GothicMenuSelectionFeedback.Instance.RegisterRowProvider(this);

        if (_statsContainer != null)
            _statsContainer.SetActive(true);

        if (_characterNameHeaderText != null && SaveManager.Instance != null && SaveManager.Instance.CurrentRun != null)
        {
            _characterNameHeaderText.text = SaveManager.Instance.CurrentRun.player.nickname;
        }

        RefreshUI();
        SelectInitialControl();
    }

    private void Update()
    {
        if (_hasConfirmedStats || _statsContainer == null || !_statsContainer.activeInHierarchy)
        {
            _heldHorizontalDir = 0;
            return;
        }

        if (EventSystem.current == null)
        {
            _heldHorizontalDir = 0;
            return;
        }

        GameObject selected = EventSystem.current.currentSelectedGameObject;
        if (selected == null || !selected.activeInHierarchy)
        {
            _heldHorizontalDir = 0;
            SelectInitialControl();
            return;
        }

        int rowIndex = GetRowIndexForObject(selected);
        if (rowIndex < 0)
        {
            _heldHorizontalDir = 0;
            return;
        }

        int horizontalDir = ReadHorizontalStepWithRepeat();
        if (horizontalDir != 0)
        {
            ModifyStatByIndex(rowIndex, horizontalDir);
        }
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

    private void SelectInitialControl()
    {
        if (EventSystem.current == null) return;

        for (int i = 0; i < 4; i++)
        {
            GetRowControls(i, out _, out _, out Button plusBtn, out Button minusBtn);
            if (plusBtn != null && plusBtn.interactable)
            {
                EventSystem.current.SetSelectedGameObject(plusBtn.gameObject);
                return;
            }
            if (minusBtn != null && minusBtn.interactable)
            {
                EventSystem.current.SetSelectedGameObject(minusBtn.gameObject);
                return;
            }
        }

        if (_confirmStatsButton != null && _confirmStatsButton.interactable)
            EventSystem.current.SetSelectedGameObject(_confirmStatsButton.gameObject);
    }

    private void ModifyStatByIndex(int rowIndex, int delta)
    {
        switch (rowIndex)
        {
            case 0: ModifyStat(0, ref _vidaLevel, delta); break;
            case 1: ModifyStat(1, ref _staminaLevel, delta); break;
            case 2: ModifyStat(2, ref _fuerzaLevel, delta); break;
            case 3: ModifyStat(3, ref _agilidadLevel, delta); break;
        }
    }

    private void ModifyStat(int rowIndex, ref int statField, int delta)
    {
        if (_hasConfirmedStats) return;

        if (delta > 0)
        {
            if (_remainingPoints <= 0 || statField >= _maxStatLevel) return;
            statField++;
            _remainingPoints--;
        }
        else if (delta < 0)
        {
            if (statField <= _minStatLevel) return;
            statField--;
            _remainingPoints++;
        }
        else
        {
            return;
        }

        RefreshUI();
        EnsureValidSelectionAfterModify(rowIndex);
        GothicMenuSelectionFeedback.TriggerEmberPulse();
    }

    private void EnsureValidSelectionAfterModify(int rowIndex)
    {
        if (EventSystem.current == null) return;

        GameObject current = EventSystem.current.currentSelectedGameObject;
        if (current != null && current.TryGetComponent<Selectable>(out var sel) && sel.IsInteractable())
            return;

        GetRowControls(rowIndex, out _, out _, out Button plusBtn, out Button minusBtn);
        if (plusBtn != null && plusBtn.interactable)
        {
            EventSystem.current.SetSelectedGameObject(plusBtn.gameObject);
            return;
        }

        if (minusBtn != null && minusBtn.interactable)
        {
            EventSystem.current.SetSelectedGameObject(minusBtn.gameObject);
            return;
        }

        if (_confirmStatsButton != null && _confirmStatsButton.interactable)
            EventSystem.current.SetSelectedGameObject(_confirmStatsButton.gameObject);
    }

    private void RefreshUI()
    {
        if (_availablePointsText != null)
            _availablePointsText.text = _remainingPoints.ToString();

        bool canAdd = _remainingPoints > 0;

        if (_vidaLevelText != null) _vidaLevelText.text = _vidaLevel.ToString();
        if (_vidaPreviewText != null) _vidaPreviewText.text = $"{80 + (12 * _vidaLevel)} HP";
        ApplyRowButtonState(_vidaPlusButton, canAdd && _vidaLevel < _maxStatLevel);
        ApplyRowButtonState(_vidaMinusButton, _vidaLevel > _minStatLevel);

        if (_staminaLevelText != null) _staminaLevelText.text = _staminaLevel.ToString();
        if (_staminaPreviewText != null) _staminaPreviewText.text = $"{60 + (8 * _staminaLevel)} ST";
        ApplyRowButtonState(_staminaPlusButton, canAdd && _staminaLevel < _maxStatLevel);
        ApplyRowButtonState(_staminaMinusButton, _staminaLevel > _minStatLevel);

        float strengthBonus = _fuerzaLevel <= 6
            ? _fuerzaLevel * 0.05f
            : (6 * 0.05f) + ((_fuerzaLevel - 6) * 0.03f);
        if (_fuerzaLevelText != null) _fuerzaLevelText.text = _fuerzaLevel.ToString();
        if (_fuerzaPreviewText != null) _fuerzaPreviewText.text = $"+{Mathf.RoundToInt(strengthBonus * 100f)}%";
        ApplyRowButtonState(_fuerzaPlusButton, canAdd && _fuerzaLevel < _maxStatLevel);
        ApplyRowButtonState(_fuerzaMinusButton, _fuerzaLevel > _minStatLevel);

        if (_agilidadLevelText != null) _agilidadLevelText.text = _agilidadLevel.ToString();
        if (_agilidadPreviewText != null) _agilidadPreviewText.text = $"+{_agilidadLevel * 3}% Vel.";
        ApplyRowButtonState(_agilidadPlusButton, canAdd && _agilidadLevel < _maxStatLevel);
        ApplyRowButtonState(_agilidadMinusButton, _agilidadLevel > _minStatLevel);

        ConfigureExplicitNavigation();
    }

    private static void ApplyRowButtonState(Button btn, bool available)
    {
        if (btn == null) return;
        btn.interactable = true;

        if (!btn.TryGetComponent<CanvasGroup>(out var cg))
            cg = btn.gameObject.AddComponent<CanvasGroup>();

        cg.alpha = available ? 1f : 0.32f;
    }

    private void ConfigureExplicitNavigation()
    {
        GetRowControls(0, out _, out _, out Button r0Plus, out Button r0Minus);
        GetRowControls(1, out _, out _, out Button r1Plus, out Button r1Minus);
        GetRowControls(2, out _, out _, out Button r2Plus, out Button r2Minus);
        GetRowControls(3, out _, out _, out Button r3Plus, out Button r3Minus);

        Button a0 = r0Plus != null ? r0Plus : r0Minus;
        Button a1 = r1Plus != null ? r1Plus : r1Minus;
        Button a2 = r2Plus != null ? r2Plus : r2Minus;
        Button a3 = r3Plus != null ? r3Plus : r3Minus;

        Selectable confirm = (_confirmStatsButton != null && _confirmStatsButton.interactable) ? _confirmStatsButton : null;

        SetRowPairNavigation(r0Plus, r0Minus, up: null, down: a1 != null ? a1 : confirm);
        SetRowPairNavigation(r1Plus, r1Minus, up: a0, down: a2 != null ? a2 : confirm);
        SetRowPairNavigation(r2Plus, r2Minus, up: a1, down: a3 != null ? a3 : confirm);
        SetRowPairNavigation(r3Plus, r3Minus, up: a2, down: confirm);

        if (_confirmStatsButton != null)
        {
            Navigation nav = _confirmStatsButton.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = a3 != null ? a3 : a0;
            nav.selectOnDown = null;
            nav.selectOnLeft = null;
            nav.selectOnRight = null;
            _confirmStatsButton.navigation = nav;
        }
    }

    private static void SetRowPairNavigation(Button plusBtn, Button minusBtn, Selectable up, Selectable down)
    {
        if (plusBtn != null)
        {
            Navigation nav = plusBtn.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = up;
            nav.selectOnDown = down;
            nav.selectOnLeft = null;
            nav.selectOnRight = null;
            plusBtn.navigation = nav;
        }

        if (minusBtn != null)
        {
            Navigation nav = minusBtn.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = up;
            nav.selectOnDown = down;
            nav.selectOnLeft = null;
            nav.selectOnRight = null;
            minusBtn.navigation = nav;
        }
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

        if (selectedObj == null || _statsContainer == null || !_statsContainer.activeInHierarchy)
            return false;

        int rowIndex = GetRowIndexForObject(selectedObj);
        if (rowIndex < 0)
            return false;

        GetRowControls(rowIndex, out TMP_Text levelText, out _, out Button plusBtn, out Button minusBtn);
        int currentVal = GetStatValue(rowIndex);

        canDecrease = currentVal > _minStatLevel;
        canIncrease = _remainingPoints > 0 && currentVal < _maxStatLevel;

        RectTransform rowContainer = levelText != null ? levelText.transform.parent as RectTransform : null;
        rowElements = new[]
        {
            rowContainer,
            levelText != null ? levelText.rectTransform : null,
            minusBtn != null ? minusBtn.GetComponent<RectTransform>() : null,
            plusBtn != null ? plusBtn.GetComponent<RectTransform>() : null
        };
        return true;
    }

    private int GetRowIndexForObject(GameObject obj)
    {
        if (obj == null) return -1;

        for (int i = 0; i < 4; i++)
        {
            GetRowControls(i, out TMP_Text levelText, out _, out Button plusBtn, out Button minusBtn);
            if ((plusBtn != null && obj == plusBtn.gameObject) ||
                (minusBtn != null && obj == minusBtn.gameObject) ||
                (levelText != null && obj == levelText.gameObject))
            {
                return i;
            }
        }
        return -1;
    }

    private int GetStatValue(int rowIndex)
    {
        return rowIndex switch
        {
            0 => _vidaLevel,
            1 => _staminaLevel,
            2 => _fuerzaLevel,
            3 => _agilidadLevel,
            _ => _minStatLevel
        };
    }

    private void GetRowControls(int rowIndex, out TMP_Text levelText, out TMP_Text previewText, out Button plusBtn, out Button minusBtn)
    {
        switch (rowIndex)
        {
            case 0:
                levelText = _vidaLevelText;
                previewText = _vidaPreviewText;
                plusBtn = _vidaPlusButton;
                minusBtn = _vidaMinusButton;
                break;
            case 1:
                levelText = _staminaLevelText;
                previewText = _staminaPreviewText;
                plusBtn = _staminaPlusButton;
                minusBtn = _staminaMinusButton;
                break;
            case 2:
                levelText = _fuerzaLevelText;
                previewText = _fuerzaPreviewText;
                plusBtn = _fuerzaPlusButton;
                minusBtn = _fuerzaMinusButton;
                break;
            default:
                levelText = _agilidadLevelText;
                previewText = _agilidadPreviewText;
                plusBtn = _agilidadPlusButton;
                minusBtn = _agilidadMinusButton;
                break;
        }
    }

    private async void OnConfirmStatsClicked()
    {
        if (_hasConfirmedStats) return;
        _hasConfirmedStats = true;

        if (_confirmStatsButton != null)
            _confirmStatsButton.interactable = false;

        if (SaveManager.Instance != null)
        {
            await SaveManager.Instance.ConfirmInitialStatsAsync(_vidaLevel, _staminaLevel, _fuerzaLevel, _agilidadLevel);
        }

        if (_statsContainer != null)
            _statsContainer.SetActive(false);

        if (_dialogueManager != null && _introDialogueSequence != null)
        {
            _dialogueManager.SetCloseFadeDuration(_dialogueFadeOutDuration);
            _dialogueManager.StartDialogue(_introDialogueSequence);
        }
        else
        {
            HandleIntroDialogueFinished();
        }
    }

    private async void HandleIntroDialogueFinished()
    {
        if (_isLoadingNextScene) return;
        _isLoadingNextScene = true;

        if (_delayBeforeSceneLoad > 0f)
        {
            await Task.Delay(Mathf.RoundToInt(_delayBeforeSceneLoad * 1000f));
        }

        if (!string.IsNullOrWhiteSpace(_stage1SceneName))
        {
            SceneManager.LoadScene(_stage1SceneName);
        }
    }
}
