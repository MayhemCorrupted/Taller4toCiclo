using System;
using System.Collections;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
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
                GameSaveContainer local = await BinarySaveService.LoadCloudCacheAsync(userId, i);
                CloudCharacterData cloud = _cloudDataPerSlot[i];

                if (local != null && local.player != null)
                {
                    if (cloud == null || !cloud.is_occupied || cloud.character_id <= 0)
                    {
                        local.player.characterId = -1;
                        if (SaveManager.Instance != null)
                            await SaveManager.Instance.SyncLocalSlotToCloudAsync(i, local);

                        _cachedSummaries[i] = BuildSummaryFromLocal(i, local);
                        continue;
                    }

                    bool isCloudFinished = !string.IsNullOrEmpty(cloud.result) &&
                                           !string.Equals(cloud.result, "active", StringComparison.OrdinalIgnoreCase);

                    if (local.player.characterId <= 0)
                    {
                        if (SaveManager.Instance != null)
                            await SaveManager.Instance.SyncLocalSlotToCloudAsync(i, local);

                        _cachedSummaries[i] = BuildSummaryFromLocal(i, local);
                        continue;
                    }

                    if (local.player.characterId == cloud.character_id)
                    {
                        if (isCloudFinished)
                        {
                            BinarySaveService.DeleteCloudCache(userId, i);
                            _cachedSummaries[i] = BuildSummaryFromCloud(i, cloud);
                            continue;
                        }

                        if (cloud.play_time > local.player.playTimeSeconds + 2f && SaveManager.Instance != null)
                        {
                            GameSaveContainer updatedFromCloud = SaveManager.Instance.BuildContainerFromCloud(cloud);
                            if (updatedFromCloud != null)
                            {
                                await BinarySaveService.SaveCloudCacheAsync(userId, i, updatedFromCloud);
                                local = updatedFromCloud;
                            }
                        }
                        else if (local.player.playTimeSeconds > cloud.play_time + 0.5f && SaveManager.Instance != null)
                        {
                            await SaveManager.Instance.SyncLocalSlotToCloudAsync(i, local);
                        }

                        _cachedSummaries[i] = BuildSummaryFromLocal(i, local);
                    }
                    else
                    {
                        if (isCloudFinished)
                        {
                            BinarySaveService.DeleteCloudCache(userId, i);
                            _cachedSummaries[i] = BuildSummaryFromCloud(i, cloud);
                        }
                        else if (SaveManager.Instance != null)
                        {
                            GameSaveContainer updatedFromCloud = SaveManager.Instance.BuildContainerFromCloud(cloud);
                            if (updatedFromCloud != null)
                            {
                                await BinarySaveService.SaveCloudCacheAsync(userId, i, updatedFromCloud);
                                local = updatedFromCloud;
                            }
                            _cachedSummaries[i] = BuildSummaryFromLocal(i, local);
                        }
                    }
                }
                else if (cloud != null && cloud.is_occupied && cloud.character_id > 0)
                {
                    bool isCloudPlayable = string.IsNullOrEmpty(cloud.result) ||
                                           string.Equals(cloud.result, "active", StringComparison.OrdinalIgnoreCase);

                    if (isCloudPlayable && SaveManager.Instance != null)
                    {
                        GameSaveContainer instantiated = SaveManager.Instance.BuildContainerFromCloud(cloud);
                        if (instantiated != null)
                        {
                            await BinarySaveService.SaveCloudCacheAsync(userId, i, instantiated);
                            _cachedSummaries[i] = BuildSummaryFromLocal(i, instantiated);
                            continue;
                        }
                    }

                    _cachedSummaries[i] = BuildSummaryFromCloud(i, cloud);
                }
                else
                {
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
        }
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

            if (_nicknameInputField != null)
                _nicknameInputField.ActivateInputField();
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