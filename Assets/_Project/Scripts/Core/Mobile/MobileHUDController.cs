using TMPro;
using UnityEngine;
using UnityEngine.UI;
public class MobileHUDController : MonoBehaviour
{
    [Header("Contenedores de Interfaz")]
    [Tooltip("Contenedor raíz del HUD táctil (solo activo en Mobile_Touch).")]
    [SerializeField] private GameObject _mobileHudRoot;
    [Tooltip("Contenedor de controles de combate y movimiento (se oculta cuando un panel restringe acciones del jugador).")]
    [SerializeField] private GameObject _gameplayControlsGroup;
    [Tooltip("Opcional: Contenedor de botones superiores (Inventario/Pausa) que pueden mantenerse visibles sobre paneles.")]
    [SerializeField] private GameObject _topMenuControlsGroup;
    [Tooltip("Botón transparente de pantalla completa que aparece solo en Diálogos para avanzar el texto al tocar.")]
    [SerializeField] private Button _dialogueTapAdvanceButton;

    [Header("Joystick Virtual")]
    [SerializeField] private MobileVirtualJoystick _moveJoystick;

    [Header("Botones de Combate")]
    [Tooltip("Configurar 'Use Tap And Hold Split = true' para hacer Ataque Ligero al tocar y Pesado al mantener.")]
    [SerializeField] private MobileActionButton _attackButton;
    [Tooltip("Opcional: Botón dedicado para Ataque Pesado si prefieres tenerlos separados.")]
    [SerializeField] private MobileActionButton _heavyAttackButton;
    [SerializeField] private MobileActionButton _blockButton;
    [SerializeField] private MobileActionButton _dodgeButton;
    [SerializeField] private MobileActionButton _skillButton;
    [SerializeField] private MobileActionButton _swapSkillButton;
    [SerializeField] private MobileActionButton _useItemButton;

    [Header("Botones Contextuales y Menús")]
    [SerializeField] private MobileActionButton _interactButton;
    [SerializeField] private MobileActionButton _lockOnButton;
    [SerializeField] private MobileActionButton _switchTargetButton;
    [SerializeField] private Button _inventoryButton;
    [SerializeField] private Button _pauseButton;
    [SerializeField] private Button _statsButton;

    [Header("Visual de Habilidades en Botón")]
    [SerializeField] private Image _skillIconImage;
    [SerializeField] private Image _skillCooldownFill;
    [SerializeField] private Sprite _distanceSkillSprite;
    [SerializeField] private Sprite _areaSkillSprite;
    [SerializeField] private Vector3 _skillSwapPunchScale = new(1.25f, 1.25f, 1f);
    [SerializeField] private float _skillSwapTweenDuration = 0.22f;

    [Header("Visual de Consumible en Botón")]
    [SerializeField] private Image _consumableIconImage;
    [SerializeField] private TextMeshProUGUI _consumableCountText;
    private PlayerInputs _playerInputs;
    private PlayerCombat _playerCombat;
    private PlayerInteraction _playerInteraction;
    private InventoryManager _inventoryManager;
    public bool IsDialogueTapAdvanceActive =>
        _dialogueTapAdvanceButton != null &&
        _dialogueTapAdvanceButton.gameObject.activeInHierarchy &&
        _dialogueTapAdvanceButton.interactable;
    private void Awake()
    {
        ResolveReferences();
    }
    private void ResolveReferences()
    {
        if (_playerInputs == null) _playerInputs = FindAnyObjectByType<PlayerInputs>();
        if (_playerCombat == null) _playerCombat = FindAnyObjectByType<PlayerCombat>();
        if (_playerInteraction == null) _playerInteraction = FindAnyObjectByType<PlayerInteraction>();
        if (_inventoryManager == null) _inventoryManager = FindAnyObjectByType<InventoryManager>();
    }
    private void OnEnable()
    {
        ResolveReferences();

        if (_playerInputs != null)
            _playerInputs.OnDeviceModeChanged += HandleDeviceModeChanged;

        if (_playerInteraction != null)
            _playerInteraction.OnCanInteractChanged += HandleCanInteractChanged;

        if (_playerCombat != null)
        {
            _playerCombat.OnLockOnTargetChanged += HandleLockOnTargetChanged;
            _playerCombat.OnSkillSwapped += HandleSkillSwappedAnimated;
            _playerCombat.OnWeaponActiveChanged += HandleWeaponActiveChanged;
        }

        if (_inventoryManager != null)
            _inventoryManager.OnConsumableEquipped += HandleConsumableEquipped;

        if (UIManager.Instance != null)
            UIManager.Instance.OnGameStateChanged += HandleGameStateChanged;

        BindButtons();
        RefreshAllVisibility();
    }
    private void OnDisable()
    {
        if (_playerInputs != null)
            _playerInputs.OnDeviceModeChanged -= HandleDeviceModeChanged;

        if (_playerInteraction != null)
            _playerInteraction.OnCanInteractChanged -= HandleCanInteractChanged;

        if (_playerCombat != null)
        {
            _playerCombat.OnLockOnTargetChanged -= HandleLockOnTargetChanged;
            _playerCombat.OnSkillSwapped -= HandleSkillSwappedAnimated;
            _playerCombat.OnWeaponActiveChanged -= HandleWeaponActiveChanged;
        }

        if (_inventoryManager != null)
            _inventoryManager.OnConsumableEquipped -= HandleConsumableEquipped;

        if (UIManager.Instance != null)
            UIManager.Instance.OnGameStateChanged -= HandleGameStateChanged;

        UnbindButtons();
    }
    private void Start()
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
            UIManager.Instance.OnGameStateChanged += HandleGameStateChanged;
        }

        RefreshAllVisibility();
    }
    private void BindButtons()
    {
        if (_attackButton != null)
        {
            _attackButton.OnTapTriggered += OnAttackTap;
            _attackButton.OnHoldTriggered += OnAttackHold;
        }

        if (_heavyAttackButton != null && _heavyAttackButton != _attackButton)
            _heavyAttackButton.OnTapTriggered += OnAttackHold;

        if (_blockButton != null)
            _blockButton.OnPressStateChanged += OnBlockChanged;

        if (_dodgeButton != null)
            _dodgeButton.OnTapTriggered += OnDodgeTap;

        if (_skillButton != null)
            _skillButton.OnTapTriggered += OnSkillTap;

        if (_swapSkillButton != null)
            _swapSkillButton.OnTapTriggered += OnSwapSkillTap;

        if (_useItemButton != null)
            _useItemButton.OnTapTriggered += OnUseItemTap;

        if (_interactButton != null)
            _interactButton.OnTapTriggered += OnInteractTap;

        if (_lockOnButton != null)
        {
            _lockOnButton.OnTapTriggered += OnLockOnTap;
            _lockOnButton.OnHoldTriggered += OnLockOnHold;
        }

        if (_switchTargetButton != null)
            _switchTargetButton.OnTapTriggered += OnSwitchTargetTap;

        if (_inventoryButton != null)
            _inventoryButton.onClick.AddListener(OnInventoryClick);

        if (_pauseButton != null)
            _pauseButton.onClick.AddListener(OnPauseClick);

        if (_statsButton != null)
            _statsButton.onClick.AddListener(OnStatsClick);

        if (_dialogueTapAdvanceButton != null)
            _dialogueTapAdvanceButton.onClick.AddListener(OnInteractTap);
    }
    private void UnbindButtons()
    {
        if (_attackButton != null)
        {
            _attackButton.OnTapTriggered -= OnAttackTap;
            _attackButton.OnHoldTriggered -= OnAttackHold;
        }

        if (_heavyAttackButton != null && _heavyAttackButton != _attackButton)
            _heavyAttackButton.OnTapTriggered -= OnAttackHold;

        if (_blockButton != null)
            _blockButton.OnPressStateChanged -= OnBlockChanged;

        if (_dodgeButton != null)
            _dodgeButton.OnTapTriggered -= OnDodgeTap;

        if (_skillButton != null)
            _skillButton.OnTapTriggered -= OnSkillTap;

        if (_swapSkillButton != null)
            _swapSkillButton.OnTapTriggered -= OnSwapSkillTap;

        if (_useItemButton != null)
            _useItemButton.OnTapTriggered -= OnUseItemTap;

        if (_interactButton != null)
            _interactButton.OnTapTriggered -= OnInteractTap;

        if (_lockOnButton != null)
        {
            _lockOnButton.OnTapTriggered -= OnLockOnTap;
            _lockOnButton.OnHoldTriggered -= OnLockOnHold;
        }

        if (_switchTargetButton != null)
            _switchTargetButton.OnTapTriggered -= OnSwitchTargetTap;

        if (_inventoryButton != null)
            _inventoryButton.onClick.RemoveListener(OnInventoryClick);

        if (_pauseButton != null)
            _pauseButton.onClick.RemoveListener(OnPauseClick);

        if (_statsButton != null)
            _statsButton.onClick.RemoveListener(OnStatsClick);

        if (_dialogueTapAdvanceButton != null)
            _dialogueTapAdvanceButton.onClick.RemoveListener(OnInteractTap);
    }
    private void Update()
    {
        if (_playerInputs == null) ResolveReferences();
        if (_playerInputs == null || !_playerInputs.IsMobileMode) return;

        bool canMove = UIManager.Instance == null || !UIManager.Instance.IsGameplayRestricted;
        if (canMove && _moveJoystick != null)
        {
            _playerInputs.SetMobileMoveInput(_moveJoystick.InputVector, _moveJoystick.IsAutoRunning);
        }

        if (_dialogueTapAdvanceButton != null && UIManager.Instance != null && UIManager.Instance.CurrentState == GameState.Dialogue)
        {
            bool shouldShowTapAdvance = !UIManager.Instance.IsDialogueChoiceActive;
            if (_dialogueTapAdvanceButton.gameObject.activeSelf != shouldShowTapAdvance)
                _dialogueTapAdvanceButton.gameObject.SetActive(shouldShowTapAdvance);
        }

        UpdateSkillCooldownVisual();
    }
    private void RefreshAllVisibility()
    {
        ResolveReferences();

        bool isMobile = _playerInputs != null && _playerInputs.IsMobileMode;
        if (_mobileHudRoot != null) _mobileHudRoot.SetActive(isMobile);

        GameState currentState = UIManager.Instance != null ? UIManager.Instance.CurrentState : GameState.Gameplay;
        UpdateStateGroups(currentState);

        HandleCanInteractChanged(_playerInteraction != null && _playerInteraction.CanInteract);
        HandleLockOnTargetChanged(_playerCombat != null ? _playerCombat.LockOnTarget : null);
        ApplySkillSprite(_playerCombat != null ? _playerCombat.CurrentSkillID : 0, playPunch: false);
        HandleWeaponActiveChanged(_playerCombat == null || _playerCombat.IsWeaponActive);

        if (_inventoryManager != null)
        {
            HandleConsumableEquipped(_inventoryManager.EquippedConsumable, _inventoryManager.ConsumableCount);
        }
    }
    private void HandleGameStateChanged(GameState newState)
    {
        UpdateStateGroups(newState);
    }
    private void UpdateStateGroups(GameState state)
    {
        bool isRestricted = UIManager.Instance != null && UIManager.Instance.IsGameplayRestricted;

        if (_gameplayControlsGroup != null)
            _gameplayControlsGroup.SetActive(!isRestricted);

        bool showTopMenus = state != GameState.Dialogue && state != GameState.GameOver;
        if (_topMenuControlsGroup != null)
        {
            _topMenuControlsGroup.SetActive(showTopMenus);
        }
        else
        {
            if (_inventoryButton != null) _inventoryButton.gameObject.SetActive(showTopMenus);
            if (_pauseButton != null) _pauseButton.gameObject.SetActive(showTopMenus);
            if (_statsButton != null) _statsButton.gameObject.SetActive(showTopMenus);
        }

        if (_dialogueTapAdvanceButton != null)
        {
            bool showDialogueTap = state == GameState.Dialogue &&
                                   (UIManager.Instance == null || !UIManager.Instance.IsDialogueChoiceActive);
            _dialogueTapAdvanceButton.gameObject.SetActive(showDialogueTap);
        }
    }
    private void HandleDeviceModeChanged(string newMode) => RefreshAllVisibility();
    private void HandleCanInteractChanged(bool canInteract)
    {
        if (_interactButton != null)
            _interactButton.gameObject.SetActive(canInteract);
    }
    private void HandleLockOnTargetChanged(Transform newTarget)
    {
        if (_switchTargetButton != null)
            _switchTargetButton.gameObject.SetActive(newTarget != null);
    }
    private void HandleSkillSwappedAnimated(int skillID)
    {
        bool isMobile = _playerInputs != null && _playerInputs.IsMobileMode;
        bool isGameplay = UIManager.Instance == null || UIManager.Instance.CurrentState == GameState.Gameplay;
        ApplySkillSprite(skillID, playPunch: isMobile && isGameplay && gameObject.activeInHierarchy);
    }
    private void ApplySkillSprite(int skillID, bool playPunch)
    {
        if (_skillIconImage == null) return;

        _skillIconImage.sprite = skillID == 0 ? _distanceSkillSprite : _areaSkillSprite;

        LeanTween.cancel(_skillIconImage.gameObject);
        _skillIconImage.rectTransform.localScale = Vector3.one;

        if (playPunch)
        {
            LeanTween.scale(_skillIconImage.rectTransform, _skillSwapPunchScale, _skillSwapTweenDuration)
                .setEasePunch();
        }
    }
    private void HandleWeaponActiveChanged(bool isWeaponActive)
    {
        if (_attackButton != null) _attackButton.gameObject.SetActive(isWeaponActive);
        if (_heavyAttackButton != null && _heavyAttackButton != _attackButton) _heavyAttackButton.gameObject.SetActive(isWeaponActive);
        if (_blockButton != null) _blockButton.gameObject.SetActive(isWeaponActive);
        if (_skillButton != null) _skillButton.gameObject.SetActive(isWeaponActive);
        if (_swapSkillButton != null) _swapSkillButton.gameObject.SetActive(isWeaponActive);
    }
    private void HandleConsumableEquipped(ConsumableItem item, int count)
    {
        bool hasItem = item != null && count > 0;

        if (_consumableIconImage != null)
        {
            _consumableIconImage.sprite = hasItem ? item.Icon : null;
            _consumableIconImage.enabled = hasItem;
        }

        if (_consumableCountText != null)
        {
            _consumableCountText.text = hasItem && count > 1 ? count.ToString() : string.Empty;
        }
    }
    private void UpdateSkillCooldownVisual()
    {
        if (_skillCooldownFill == null || _playerCombat == null) return;
        _skillCooldownFill.fillAmount = _playerCombat.GetSkillCooldownPercentage(_playerCombat.CurrentSkillID);
    }
    private void OnAttackTap() { if (_playerInputs != null) _playerInputs.TriggerMobileLightAttack(); }
    private void OnAttackHold() { if (_playerInputs != null) _playerInputs.TriggerMobileHeavyAttack(); }
    private void OnBlockChanged(bool pressed) { if (_playerInputs != null) _playerInputs.SetMobileBlockInput(pressed); }
    private void OnDodgeTap() { if (_playerInputs != null) _playerInputs.TriggerMobileDodge(); }
    private void OnSkillTap() { if (_playerInputs != null) _playerInputs.TriggerMobileSkill(); }
    private void OnSwapSkillTap() { if (_playerInputs != null) _playerInputs.TriggerMobileSwap(); }
    private void OnUseItemTap() { if (_playerInputs != null) _playerInputs.TriggerMobileUseItem(); }
    private void OnInteractTap() { if (_playerInputs != null) _playerInputs.TriggerMobileInteract(); }
    private void OnLockOnTap() { if (_playerInputs != null) _playerInputs.TriggerMobileLockOn(); }
    private void OnLockOnHold() { if (_playerInputs != null) _playerInputs.TriggerMobileLockOnHold(); }
    private void OnSwitchTargetTap() { if (_playerInputs != null) _playerInputs.TriggerMobileSwitchTarget(1f); }
    private void OnInventoryClick() { if (_playerInputs != null) _playerInputs.TriggerMobileOpenInventory(); }
    private void OnPauseClick() { if (_playerInputs != null) _playerInputs.TriggerMobilePause(); }
    private void OnStatsClick() { if (UIManager.Instance != null) UIManager.Instance.TogglePanel(GameState.Stadistics); }
}