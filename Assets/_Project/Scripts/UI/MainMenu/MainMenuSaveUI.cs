using System;
using System.Collections;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
[Serializable] public struct SaveSlotButtonBinding
{
    public Button slotButton;
    public Button deleteButton;
    public TMP_Text characterNameText;
    public TMP_Text playTimeText;
}
public class MainMenuSaveUI : MonoBehaviour
{
    private enum SlotMenuMode { NewGame, LoadGame }

    [Header("Controlador de Paneles")]
    [SerializeField] private MainMenuPanelUI _mainMenuPanelUI;

    [Header("Botones Principales (En MainMenuContainer)")]
    [SerializeField] private Button _newGameButton;
    [SerializeField] private Button _loadGameButton;

    [Header("Panel Principal de Partida (Slots + Nombre)")]
    [Tooltip("Contenedor raíz que agrupa los slots, el subcontenedor de nombre y el botón Return principal.")]
    [SerializeField] private GameObject _playRootContainer;
    [Tooltip("Contenedor específico de los 3 botones de slot.")]
    [SerializeField] private GameObject _slotsContainer;
    [Tooltip("Botón Return principal para volver al Menú Principal (se apaga al abrir el subcontenedor de nombre).")]
    [SerializeField] private Button _closeSlotsButton;
    [SerializeField] private SaveSlotButtonBinding[] _slotBindings = new SaveSlotButtonBinding[3];

    [Header("Sub-Contenedor de Nombre (Nueva Partida)")]
    [SerializeField] private GameObject _nameInputSubContainer;
    [SerializeField] private TMP_InputField _nicknameInputField;
    [SerializeField] private Button _confirmNameButton;
    [SerializeField] private Button _cancelNameButton;
    [Tooltip("Si está activo y _slotsContainer es independiente de _nameInputSubContainer, oculta los slots mientras se escribe el nombre.")]
    [SerializeField] private bool _hideSlotsWhileNaming = false;

    [Header("Textos por Defecto")]
    [SerializeField] private string _emptySlotLabel = "Ranura Vacía";
    [SerializeField] private string _emptyTimeLabel = "--:--:--";
    [SerializeField] private string _defaultNickname = "Faulvalier";

    private SaveSlotSummary[] _cachedSummaries;
    private CloudCharacterData[] _cloudDataPerSlot = new CloudCharacterData[BinarySaveService.MAX_SLOTS];
    private SlotMenuMode _currentMode = SlotMenuMode.NewGame;
    private int _selectedSlotIndex = -1;
    private bool _isStartingGame;
    private bool _isRefreshing;
    private bool _pendingRefresh;
    private void Awake()
    {
        if (_mainMenuPanelUI == null)
            _mainMenuPanelUI = GetComponentInParent<MainMenuPanelUI>(true);

        if (_mainMenuPanelUI == null)
            _mainMenuPanelUI = FindAnyObjectByType<MainMenuPanelUI>(FindObjectsInactive.Include);
    }
    private async void Start()
    {
        BinarySaveService.Initialize();

        SetActiveSafe(_nameInputSubContainer, false);
        SetActiveSafe(_slotsContainer, false);
        SetActiveSafe(_playRootContainer, false);

        RegisterListeners();
        await RefreshSlotsDataAsync();
    }
    private void OnDestroy()
    {
        UnregisterListeners();
    }
    private void RegisterListeners()
    {
        if (_newGameButton != null) _newGameButton.onClick.AddListener(OnClickNewGameButton);
        if (_loadGameButton != null) _loadGameButton.onClick.AddListener(OnClickLoadGameButton);
        if (_closeSlotsButton != null) _closeSlotsButton.onClick.AddListener(CloseSlotsContainer);

        if (_confirmNameButton != null) _confirmNameButton.onClick.AddListener(OnClickConfirmNewGame);
        if (_cancelNameButton != null) _cancelNameButton.onClick.AddListener(OnClickCancelNameInput);

        for (int i = 0; i < _slotBindings.Length; i++)
        {
            int capturedIndex = i;
            if (_slotBindings[i].slotButton != null)
                _slotBindings[i].slotButton.onClick.AddListener(() => OnClickSlot(capturedIndex));

            if (_slotBindings[i].deleteButton != null)
                _slotBindings[i].deleteButton.onClick.AddListener(() => OnClickDeleteSlot(capturedIndex));
        }
    }
    private void UnregisterListeners()
    {
        if (_newGameButton != null) _newGameButton.onClick.RemoveListener(OnClickNewGameButton);
        if (_loadGameButton != null) _loadGameButton.onClick.RemoveListener(OnClickLoadGameButton);
        if (_closeSlotsButton != null) _closeSlotsButton.onClick.RemoveListener(CloseSlotsContainer);

        if (_confirmNameButton != null) _confirmNameButton.onClick.RemoveListener(OnClickConfirmNewGame);
        if (_cancelNameButton != null) _cancelNameButton.onClick.RemoveListener(OnClickCancelNameInput);

        for (int i = 0; i < _slotBindings.Length; i++)
        {
            if (_slotBindings[i].slotButton != null)
                _slotBindings[i].slotButton.onClick.RemoveAllListeners();

            if (_slotBindings[i].deleteButton != null)
                _slotBindings[i].deleteButton.onClick.RemoveAllListeners();
        }
    }
    public async Task RefreshSlotsDataAsync()
    {
        if (_isRefreshing)
        {
            _pendingRefresh = true;
            return;
        }

        _isRefreshing = true;
        try
        {
            do
            {
                _pendingRefresh = false;
                await RefreshSlotsCoreAsync();
            }
            while (_pendingRefresh);
        }
        finally
        {
            _isRefreshing = false;
        }
    }
    private async Task RefreshSlotsCoreAsync()
    {
        _cachedSummaries = new SaveSlotSummary[BinarySaveService.MAX_SLOTS];
        _cloudDataPerSlot = new CloudCharacterData[BinarySaveService.MAX_SLOTS];

        if (DatabaseManager.Instance != null && DatabaseManager.Instance.IsOnline())
        {
            int userId = DatabaseManager.Instance.currentUserId;
            var cloudChars = DatabaseManager.Instance.Characters.myCharacters;

            if (cloudChars != null)
            {
                for (int i = 0; i < cloudChars.Length; i++)
                {
                    var c = cloudChars[i];
                    int slotIdx = Mathf.Clamp(c.slot_index, 0, BinarySaveService.MAX_SLOTS - 1);
                    if (c.is_occupied && c.character_id > 0)
                        _cloudDataPerSlot[slotIdx] = c;
                }
            }

            for (int i = 0; i < BinarySaveService.MAX_SLOTS; i++)
            {
                CloudCharacterData cloud = _cloudDataPerSlot[i];

                if (cloud != null && cloud.is_occupied && cloud.character_id > 0)
                {
                    bool isPlayable = string.IsNullOrEmpty(cloud.result) ||
                                      string.Equals(cloud.result, "active", StringComparison.OrdinalIgnoreCase);

                    if (isPlayable && SaveManager.Instance != null)
                    {
                        GameSaveContainer container = SaveManager.Instance.BuildContainerFromCloud(cloud);
                        if (container != null)
                            await BinarySaveService.SaveCloudCacheAsync(userId, i, container);
                    }
                    else
                    {
                        BinarySaveService.DeleteCloudCache(userId, i);
                    }

                    _cachedSummaries[i] = BuildSummaryFromCloud(i, cloud);
                }
                else
                {
                    BinarySaveService.DeleteCloudCache(userId, i);
                    _cachedSummaries[i] = BuildSummaryFromLocal(i, null);
                }
            }
        }
        else
        {
            _cachedSummaries = await BinarySaveService.GetAllSlotSummariesAsync();
        }

        bool hasAnyPlayableSave = false;
        for (int i = 0; i < _cachedSummaries.Length; i++)
        {
            if (IsRunPlayable(_cachedSummaries[i]))
            {
                hasAnyPlayableSave = true;
                break;
            }
        }

        if (_loadGameButton != null)
            _loadGameButton.gameObject.SetActive(hasAnyPlayableSave);

        UpdateSlotButtonsVisuals(slotsInteractable: true);

        if (_playRootContainer != null && _playRootContainer.activeInHierarchy &&
            (_nameInputSubContainer == null || !_nameInputSubContainer.activeInHierarchy))
        {
            EnsureValidSelectionInSlotsView();
        }
    }
    private static SaveSlotSummary BuildSummaryFromCloud(int slotIndex, CloudCharacterData cloud)
    {
        return new SaveSlotSummary
        {
            slotIndex = slotIndex,
            characterId = cloud.character_id,
            isOccupied = true,
            nickname = cloud.nickname,
            playTimeSeconds = cloud.play_time,
            currentScene = cloud.zone_name,
            runResult = cloud.result
        };
    }
    private static SaveSlotSummary BuildSummaryFromLocal(int slotIndex, GameSaveContainer data)
    {
        if (data == null || data.player == null)
        {
            return new SaveSlotSummary
            {
                slotIndex = slotIndex,
                characterId = -1,
                isOccupied = false
            };
        }

        return new SaveSlotSummary
        {
            slotIndex = slotIndex,
            characterId = data.player.characterId,
            isOccupied = true,
            nickname = data.player.nickname,
            playTimeSeconds = data.player.playTimeSeconds,
            currentScene = data.player.currentScene,
            runResult = "active"
        };
    }
    private static bool IsRunPlayable(SaveSlotSummary summary)
    {
        if (!summary.isOccupied) return false;
        return string.IsNullOrEmpty(summary.runResult) ||
               string.Equals(summary.runResult, "active", StringComparison.OrdinalIgnoreCase);
    }
    private void UpdateSlotButtonsVisuals(bool slotsInteractable)
    {
        if (_cachedSummaries == null) return;

        for (int i = 0; i < _slotBindings.Length && i < _cachedSummaries.Length; i++)
        {
            SaveSlotSummary summary = _cachedSummaries[i];
            SaveSlotButtonBinding binding = _slotBindings[i];

            if (summary.isOccupied)
            {
                string statusTag = summary.runResult == "win" ? " [VICTORIA]"
                                 : summary.runResult == "lose" ? " [MUERTO]"
                                 : "";

                if (binding.characterNameText != null)
                    binding.characterNameText.text = summary.nickname + statusTag;

                if (binding.playTimeText != null)
                    binding.playTimeText.text = FormatPlayTime(summary.playTimeSeconds);

                if (binding.deleteButton != null)
                    binding.deleteButton.gameObject.SetActive(true);
            }
            else
            {
                if (binding.characterNameText != null)
                    binding.characterNameText.text = _emptySlotLabel;

                if (binding.playTimeText != null)
                    binding.playTimeText.text = _emptyTimeLabel;

                if (binding.deleteButton != null)
                    binding.deleteButton.gameObject.SetActive(false);
            }

            if (binding.slotButton != null)
            {
                bool isPlayable = IsRunPlayable(summary);
                bool modeAllowsClick = (_currentMode == SlotMenuMode.NewGame) || isPlayable;
                binding.slotButton.interactable = slotsInteractable && modeAllowsClick;
            }

            if (binding.deleteButton != null && binding.deleteButton.gameObject.activeSelf)
            {
                binding.deleteButton.interactable = slotsInteractable;
            }
        }

        ConfigureExplicitSlotsNavigation();
    }

    private void ConfigureExplicitSlotsNavigation()
    {
        System.Collections.Generic.List<int> activeRows = new();
        for (int i = 0; i < _slotBindings.Length; i++)
        {
            Button slotBtn = _slotBindings[i].slotButton;
            Button delBtn = _slotBindings[i].deleteButton;
            bool slotUsable = slotBtn != null && slotBtn.gameObject.activeSelf && slotBtn.interactable;
            bool delUsable = delBtn != null && delBtn.gameObject.activeSelf && delBtn.interactable;
            if (slotUsable || delUsable)
                activeRows.Add(i);
        }

        bool closeUsable = _closeSlotsButton != null && _closeSlotsButton.gameObject.activeSelf && _closeSlotsButton.interactable;

        for (int r = 0; r < activeRows.Count; r++)
        {
            int idx = activeRows[r];
            Button slotBtn = _slotBindings[idx].slotButton;
            Button delBtn = _slotBindings[idx].deleteButton;
            bool slotUsable = slotBtn != null && slotBtn.gameObject.activeSelf && slotBtn.interactable;
            bool delUsable = delBtn != null && delBtn.gameObject.activeSelf && delBtn.interactable;

            Selectable prevRowMain = null;
            Selectable prevRowDel = null;
            if (r > 0)
            {
                int prevIdx = activeRows[r - 1];
                Button pSlot = _slotBindings[prevIdx].slotButton;
                Button pDel = _slotBindings[prevIdx].deleteButton;
                bool pSlotOk = pSlot != null && pSlot.gameObject.activeSelf && pSlot.interactable;
                bool pDelOk = pDel != null && pDel.gameObject.activeSelf && pDel.interactable;
                prevRowMain = pSlotOk ? pSlot : (pDelOk ? pDel : null);
                prevRowDel = pDelOk ? pDel : prevRowMain;
            }

            Selectable nextRowMain = closeUsable ? _closeSlotsButton : null;
            Selectable nextRowDel = closeUsable ? _closeSlotsButton : null;
            if (r < activeRows.Count - 1)
            {
                int nextIdx = activeRows[r + 1];
                Button nSlot = _slotBindings[nextIdx].slotButton;
                Button nDel = _slotBindings[nextIdx].deleteButton;
                bool nSlotOk = nSlot != null && nSlot.gameObject.activeSelf && nSlot.interactable;
                bool nDelOk = nDel != null && nDel.gameObject.activeSelf && nDel.interactable;
                nextRowMain = nSlotOk ? nSlot : (nDelOk ? nDel : nextRowMain);
                nextRowDel = nDelOk ? nDel : nextRowMain;
            }

            if (slotBtn != null)
            {
                Navigation nav = slotBtn.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = prevRowMain;
                nav.selectOnDown = nextRowMain;
                nav.selectOnLeft = null;
                nav.selectOnRight = delUsable ? delBtn : null;
                slotBtn.navigation = nav;
            }

            if (delBtn != null)
            {
                Navigation nav = delBtn.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = prevRowDel;
                nav.selectOnDown = nextRowDel;
                nav.selectOnLeft = slotUsable ? slotBtn : null;
                nav.selectOnRight = null;
                delBtn.navigation = nav;
            }
        }

        if (_closeSlotsButton != null)
        {
            Selectable upTarget = null;
            if (activeRows.Count > 0)
            {
                int lastIdx = activeRows[activeRows.Count - 1];
                Button lSlot = _slotBindings[lastIdx].slotButton;
                Button lDel = _slotBindings[lastIdx].deleteButton;
                if (lSlot != null && lSlot.gameObject.activeSelf && lSlot.interactable)
                    upTarget = lSlot;
                else if (lDel != null && lDel.gameObject.activeSelf && lDel.interactable)
                    upTarget = lDel;
            }

            Navigation nav = _closeSlotsButton.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = upTarget;
            nav.selectOnDown = null;
            nav.selectOnLeft = null;
            nav.selectOnRight = null;
            _closeSlotsButton.navigation = nav;
        }

        ConfigureNameInputNavigation();
    }

    private void ConfigureNameInputNavigation()
    {
        if (_nicknameInputField != null)
        {
            Navigation nav = _nicknameInputField.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = null;
            nav.selectOnDown = _confirmNameButton != null ? _confirmNameButton : _cancelNameButton;
            nav.selectOnLeft = null;
            nav.selectOnRight = null;
            _nicknameInputField.navigation = nav;
        }

        if (_confirmNameButton != null)
        {
            Navigation nav = _confirmNameButton.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = _nicknameInputField;
            nav.selectOnDown = _cancelNameButton;
            nav.selectOnLeft = _cancelNameButton;
            nav.selectOnRight = _cancelNameButton;
            _confirmNameButton.navigation = nav;
        }

        if (_cancelNameButton != null)
        {
            Navigation nav = _cancelNameButton.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = _nicknameInputField != null ? (Selectable)_nicknameInputField : _confirmNameButton;
            nav.selectOnDown = null;
            nav.selectOnLeft = _confirmNameButton;
            nav.selectOnRight = _confirmNameButton;
            _cancelNameButton.navigation = nav;
        }
    }

    private void EnsureValidSelectionInSlotsView()
    {
        if (EventSystem.current == null || _playRootContainer == null) return;

        GameObject current = EventSystem.current.currentSelectedGameObject;
        if (current != null &&
            current.activeInHierarchy &&
            current.transform.IsChildOf(_playRootContainer.transform) &&
            current.TryGetComponent<Selectable>(out var sel) &&
            sel.IsInteractable())
        {
            return;
        }

        FocusFirstAvailableSlotOrReturn();
    }
    private void OnClickNewGameButton()
    {
        if (_isStartingGame) return;
        OpenPlayPanelWithMode(SlotMenuMode.NewGame);
    }
    private void OnClickLoadGameButton()
    {
        if (_isStartingGame) return;
        OpenPlayPanelWithMode(SlotMenuMode.LoadGame);
    }
    private void OpenPlayPanelWithMode(SlotMenuMode mode)
    {
        _currentMode = mode;
        _selectedSlotIndex = -1;

        if (_mainMenuPanelUI != null)
        {
            _mainMenuPanelUI.OpenPlayPanel();
        }

        SetActiveSafe(_playRootContainer, true);
        SetActiveSafe(_slotsContainer, true);
        SetActiveSafe(_nameInputSubContainer, false);

        if (_closeSlotsButton != null)
            _closeSlotsButton.gameObject.SetActive(true);

        UpdateSlotButtonsVisuals(slotsInteractable: true);
        FocusFirstAvailableSlotOrReturn();
    }
    private void CloseSlotsContainer()
    {
        if (_isStartingGame) return;

        _selectedSlotIndex = -1;
        SetActiveSafe(_nameInputSubContainer, false);
        SetActiveSafe(_slotsContainer, false);
        SetActiveSafe(_playRootContainer, false);

        if (_mainMenuPanelUI != null)
        {
            _mainMenuPanelUI.ClosePlayPanelToMainMenu();
        }
    }
    private async void OnClickSlot(int slotIndex)
    {
        if (_isStartingGame || _cachedSummaries == null || slotIndex < 0 || slotIndex >= _cachedSummaries.Length)
            return;

        if (_currentMode == SlotMenuMode.LoadGame)
        {
            var summary = _cachedSummaries[slotIndex];
            if (!IsRunPlayable(summary)) return;

            _isStartingGame = true;
            if (SaveManager.Instance != null)
            {
                if (DatabaseManager.Instance != null && DatabaseManager.Instance.IsOnline())
                {
                    int userId = DatabaseManager.Instance.currentUserId;
                    if (BinarySaveService.HasCloudCache(userId, slotIndex))
                    {
                        await SaveManager.Instance.ContinueSavedGameAsync(slotIndex);
                    }
                    else
                    {
                        CloudCharacterData cloudData = _cloudDataPerSlot[slotIndex];
                        if (cloudData != null)
                            await SaveManager.Instance.ContinueFromCloudAsync(cloudData);
                        else
                            await SaveManager.Instance.ContinueFromCloudAsync(slotIndex, string.Empty, summary.characterId, summary.nickname, summary.playTimeSeconds);
                    }
                }
                else
                {
                    await SaveManager.Instance.ContinueSavedGameAsync(slotIndex);
                }
            }
            _isStartingGame = false;
        }
        else
        {
            _selectedSlotIndex = slotIndex;

            if (_nicknameInputField != null)
                _nicknameInputField.text = string.Empty;

            if (_closeSlotsButton != null)
                _closeSlotsButton.gameObject.SetActive(false);

            UpdateSlotButtonsVisuals(slotsInteractable: false);

            if (_hideSlotsWhileNaming && CanHideSlotsSafely())
            {
                SetActiveSafe(_slotsContainer, false);
            }

            SetActiveSafe(_nameInputSubContainer, true);

            bool usingGamepad = Gamepad.current != null &&
                                (Gamepad.current.buttonSouth.wasPressedThisFrame ||
                                 (Gamepad.current.wasUpdatedThisFrame && (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)));

            if (usingGamepad && _confirmNameButton != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
                EventSystem.current.SetSelectedGameObject(_confirmNameButton.gameObject);
            }
            else if (_nicknameInputField != null)
            {
                _nicknameInputField.ActivateInputField();
            }
        }
    }
    private async void OnClickDeleteSlot(int slotIndex)
    {
        if (_isStartingGame || _cachedSummaries == null || slotIndex < 0 || slotIndex >= _cachedSummaries.Length)
            return;

        var summary = _cachedSummaries[slotIndex];
        if (!summary.isOccupied) return;

        UpdateSlotButtonsVisuals(slotsInteractable: false);

        if (DatabaseManager.Instance != null && DatabaseManager.Instance.IsOnline())
        {
            int userId = DatabaseManager.Instance.currentUserId;
            BinarySaveService.DeleteCloudCache(userId, slotIndex);

            if (summary.characterId > 0)
            {
                bool done = false;
                StartCoroutine(DeleteCloudCharacterRoutine(summary.characterId, () => done = true));
                while (!done)
                    await Task.Yield();
            }
        }
        else
        {
            BinarySaveService.DeleteSlotSave(slotIndex);
        }

        await RefreshSlotsDataAsync();
    }
    private IEnumerator DeleteCloudCharacterRoutine(int characterId, Action onDone)
    {
        yield return StartCoroutine(DatabaseManager.Instance.Characters.DeleteChar(characterId));
        onDone?.Invoke();
    }
    private void OnClickCancelNameInput()
    {
        if (_isStartingGame) return;

        _selectedSlotIndex = -1;
        SetActiveSafe(_nameInputSubContainer, false);
        SetActiveSafe(_slotsContainer, true);

        if (_closeSlotsButton != null)
            _closeSlotsButton.gameObject.SetActive(true);

        UpdateSlotButtonsVisuals(slotsInteractable: true);
        FocusFirstAvailableSlotOrReturn();
    }

    private void FocusFirstAvailableSlotOrReturn()
    {
        if (EventSystem.current == null) return;

        for (int i = 0; i < _slotBindings.Length; i++)
        {
            if (_slotBindings[i].slotButton != null &&
                _slotBindings[i].slotButton.gameObject.activeInHierarchy &&
                _slotBindings[i].slotButton.interactable)
            {
                EventSystem.current.SetSelectedGameObject(null);
                EventSystem.current.SetSelectedGameObject(_slotBindings[i].slotButton.gameObject);
                return;
            }
        }

        if (_closeSlotsButton != null && _closeSlotsButton.gameObject.activeInHierarchy && _closeSlotsButton.interactable)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(_closeSlotsButton.gameObject);
        }
    }

    public bool TryStepBackFromSubPanel()
    {
        if (_isStartingGame) return true;

        if (_nameInputSubContainer != null && _nameInputSubContainer.activeSelf)
        {
            OnClickCancelNameInput();
            return true;
        }

        if (_playRootContainer != null && _playRootContainer.activeSelf)
        {
            CloseSlotsContainer();
            return true;
        }

        return false;
    }
    private async void OnClickConfirmNewGame()
    {
        if (_isStartingGame || _selectedSlotIndex < 0) return;

        _isStartingGame = true;

        string chosenNickname = _nicknameInputField != null && !string.IsNullOrWhiteSpace(_nicknameInputField.text)
            ? _nicknameInputField.text.Trim()
            : _defaultNickname;

        if (SaveManager.Instance != null)
        {
            await SaveManager.Instance.StartNewGameAsync(_selectedSlotIndex, chosenNickname);
        }

        _isStartingGame = false;
    }
    private bool CanHideSlotsSafely()
    {
        if (_slotsContainer == null || _nameInputSubContainer == null) return false;
        if (_slotsContainer == _nameInputSubContainer) return false;
        return !_nameInputSubContainer.transform.IsChildOf(_slotsContainer.transform);
    }
    private static void SetActiveSafe(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active)
            target.SetActive(active);
    }
    public static string FormatPlayTime(float totalSeconds)
    {
        int secondsInt = Mathf.Max(0, Mathf.FloorToInt(totalSeconds));
        int hours = secondsInt / 3600;
        int minutes = (secondsInt % 3600) / 60;
        int seconds = secondsInt % 60;
        return $"{hours:00}:{minutes:00}:{seconds:00}";
    }
}