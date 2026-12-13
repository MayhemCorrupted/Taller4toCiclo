using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Interactions;

public class PlayerInputs : MonoBehaviour
{
    public event Action OnLightAttack;
    public event Action OnHeavyAttack;
    public event Action OnSkill;
    public event Action OnInteract;
    public event Action OnOpenInventory;
    public event Action OnLockOn;
    public event Action OnLockOnTap;
    public event Action OnLockOnHold;
    public event Action<float> OnSwitchTarget;
    public event Action OnDodge;
    public event Action OnPause;
    public event Action OnCancelUI;
    public event Action OnSwap;
    public event Action OnUseItem;
    public event Action<string> OnDeviceModeChanged;

    [Header("Componente PlayerInput (New Input System)")]
    [Tooltip("Componente PlayerInput usado para gestionar Control Schemes y cambios automáticos de dispositivo.")]
    [SerializeField] private PlayerInput _playerInputComponent;

    [Header("Configuración Móvil / Editor")]
    [Tooltip("Para probar el HUD y controles táctiles con el mouse.")]
    [SerializeField] private bool _simulateMobileInEditor = false;

    public Vector2 MoveInput { get; private set; }
    public Vector2 AimInput { get; private set; }
    public bool InputRun { get; private set; }
    public bool InputBlock { get; private set; }
    public bool AreGameplayInputsEnabled { get; private set; } = true;
    public bool IsDialogueInteractEnabled { get; private set; } = false;
    public string CurrentControlScheme { get; private set; } = "KeyboardMouse";
    public string CurrentDeviceMode { get; private set; } = "PC_KeyboardMouse";
    public bool IsMobileMode => CurrentDeviceMode == "Mobile_Touch";
    public bool IsGamepadMode => CurrentDeviceMode == "PC_Gamepad";
    public PlayerInput UnityPlayerInput => _playerInputComponent;
    public PlayerInputActions InputSystemAsset => _inputActions;

    private PlayerInputActions _inputActions;
    private Vector2 _virtualMoveInput;
    private bool _virtualRunInput;
    private bool _virtualBlockInput;
    private bool _rightStickFlickReady = true;
    private float _nextStickSwitchTime;

    private const float StickSwitchTriggerThreshold = 0.75f;
    private const float StickSwitchResetThreshold = 0.35f;
    private const float StickSwitchCooldown = 0.3f;

    private void Awake()
    {
        _inputActions = new PlayerInputActions();
        ConfigurePlayerInputComponent();
        BindInputActionCallbacks();
        InitializeDeviceMode();
    }

    private void ConfigurePlayerInputComponent()
    {
        if (_playerInputComponent == null)
            TryGetComponent(out _playerInputComponent);

        if (_playerInputComponent == null)
        {
            bool wasActive = gameObject.activeSelf;
            if (wasActive) gameObject.SetActive(false);

            _playerInputComponent = gameObject.AddComponent<PlayerInput>();
            _playerInputComponent.notificationBehavior = PlayerNotifications.InvokeCSharpEvents;
            _playerInputComponent.defaultControlScheme = "KeyboardMouse";
            _playerInputComponent.defaultActionMap = "Gameplay";
            _playerInputComponent.neverAutoSwitchControlSchemes = false;
            _playerInputComponent.actions = _inputActions.asset;

            if (wasActive) gameObject.SetActive(true);
        }
        else
        {
            _playerInputComponent.notificationBehavior = PlayerNotifications.InvokeCSharpEvents;
            _playerInputComponent.neverAutoSwitchControlSchemes = false;
            _playerInputComponent.actions = _inputActions.asset;
        }
    }

    private void BindInputActionCallbacks()
    {
        _inputActions.Gameplay.Move.performed += ctx =>
        {
            if (AreGameplayInputsEnabled) MoveInput = ctx.ReadValue<Vector2>();
        };
        _inputActions.Gameplay.Move.canceled += _ =>
        {
            MoveInput = AreGameplayInputsEnabled ? _virtualMoveInput : Vector2.zero;
        };

        _inputActions.Gameplay.Aim.performed += ctx =>
        {
            if (!AreGameplayInputsEnabled) return;
            AimInput = ctx.ReadValue<Vector2>();
            EvaluateGamepadRightStickTargetSwitch(AimInput);
        };
        _inputActions.Gameplay.Aim.canceled += _ =>
        {
            if (IsGamepadMode)
                AimInput = Vector2.zero;
            _rightStickFlickReady = true;
        };

        _inputActions.Gameplay.Run.performed += _ =>
        {
            if (AreGameplayInputsEnabled) InputRun = true;
        };
        _inputActions.Gameplay.Run.canceled += _ =>
        {
            InputRun = AreGameplayInputsEnabled && _virtualRunInput;
        };

        _inputActions.Gameplay.Block.performed += _ =>
        {
            if (AreGameplayInputsEnabled) InputBlock = true;
        };
        _inputActions.Gameplay.Block.canceled += _ =>
        {
            InputBlock = AreGameplayInputsEnabled && _virtualBlockInput;
        };

        _inputActions.Gameplay.LightAttack.performed += _ => { if (AreGameplayInputsEnabled) OnLightAttack?.Invoke(); };
        _inputActions.Gameplay.HeavyAttack.performed += _ => { if (AreGameplayInputsEnabled) OnHeavyAttack?.Invoke(); };
        _inputActions.Gameplay.Skill.performed += _ => { if (AreGameplayInputsEnabled) OnSkill?.Invoke(); };
        _inputActions.Gameplay.Dodge.performed += _ => { if (AreGameplayInputsEnabled) OnDodge?.Invoke(); };
        _inputActions.Gameplay.Interact.performed += _ =>
        {
            if (AreGameplayInputsEnabled || IsDialogueInteractEnabled) OnInteract?.Invoke();
        };

        _inputActions.Gameplay.LockOn.performed += ctx =>
        {
            if (!AreGameplayInputsEnabled) return;

            if (ctx.interaction is HoldInteraction)
            {
                OnLockOnHold?.Invoke();
            }
            else
            {
                OnLockOn?.Invoke();
                OnLockOnTap?.Invoke();
            }
        };

        _inputActions.Gameplay.SwitchTarget.performed += ctx =>
        {
            if (!AreGameplayInputsEnabled || IsMobileMode) return;

            float axis = ctx.ReadValue<float>();
            if (Mathf.Abs(axis) > 0.01f)
            {
                OnSwitchTarget?.Invoke(Mathf.Sign(axis));
            }
        };

        _inputActions.Gameplay.UseItem.performed += _ => { if (AreGameplayInputsEnabled) OnUseItem?.Invoke(); };
        _inputActions.Gameplay.Swap.performed += _ => { if (AreGameplayInputsEnabled) OnSwap?.Invoke(); };

        _inputActions.UI.OpenInventory.performed += _ => OnOpenInventory?.Invoke();
        _inputActions.UI.Pause.performed += _ => OnPause?.Invoke();
        _inputActions.UI.Cancel.performed += _ =>
        {
            if (!AreGameplayInputsEnabled)
                OnCancelUI?.Invoke();
        };
    }

    private void OnEnable()
    {
        if (_playerInputComponent != null)
        {
            _playerInputComponent.onControlsChanged -= HandleControlsChanged;
            _playerInputComponent.onControlsChanged += HandleControlsChanged;

            if (!_playerInputComponent.inputIsActive)
                _playerInputComponent.ActivateInput();
        }

        _inputActions.UI.Enable();

        if (UIManager.Instance != null)
        {
            SetGameplayRestricted(UIManager.Instance.IsGameplayRestricted, UIManager.Instance.CurrentState == GameState.Dialogue);
        }
        else
        {
            SetGameplayRestricted(false, false);
        }

        SyncSchemeFromPlayerInput();
    }

    private void OnDisable()
    {
        if (_playerInputComponent != null)
            _playerInputComponent.onControlsChanged -= HandleControlsChanged;

        ResetContinuousInputs();
        _inputActions?.Disable();
    }

    private void OnDestroy()
    {
        if (_playerInputComponent != null)
        {
            _playerInputComponent.onControlsChanged -= HandleControlsChanged;
            _playerInputComponent.actions = null;
        }

        if (_inputActions != null)
        {
            _inputActions.Disable();
            _inputActions.Dispose();
        }
    }

    /// <summary>
    /// Controla si el jugador puede moverse, atacar o usar habilidades según la configuración del panel abierto.
    /// </summary>
    public void SetGameplayRestricted(bool restrict, bool allowDialogueInteract = false)
    {
        if (_inputActions == null) return;

        _inputActions.UI.Enable();
        _inputActions.UI.Navigate.Disable();

        if (!restrict)
        {
            AreGameplayInputsEnabled = true;
            IsDialogueInteractEnabled = true;
            ResetContinuousInputs();
            _inputActions.Gameplay.Enable();
        }
        else
        {
            AreGameplayInputsEnabled = false;
            IsDialogueInteractEnabled = allowDialogueInteract;
            ResetContinuousInputs();
            _inputActions.Gameplay.Disable();

            if (allowDialogueInteract)
            {
                _inputActions.Gameplay.Interact.Enable();
            }
        }
    }

    public void ApplyGameStateInputs(GameState state)
    {
        SetGameplayRestricted(state != GameState.Gameplay, state == GameState.Dialogue);
    }

    public void ResetContinuousInputs()
    {
        _virtualMoveInput = Vector2.zero;
        _virtualRunInput = false;
        _virtualBlockInput = false;

        MoveInput = Vector2.zero;
        if (IsGamepadMode)
            AimInput = Vector2.zero;
        InputRun = false;
        InputBlock = false;
        _rightStickFlickReady = true;
    }

    private void Update()
    {
        SyncSchemeFromPlayerInput();
    }

    private void HandleControlsChanged(PlayerInput input)
    {
        ApplyControlScheme(input != null ? input.currentControlScheme : null);
    }

    private void SyncSchemeFromPlayerInput()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        CurrentControlScheme = "Touch";
        SetDeviceMode("Mobile_Touch");
        return;
#else
        if (_simulateMobileInEditor)
        {
            CurrentControlScheme = "Touch";
            SetDeviceMode("Mobile_Touch");
            return;
        }

        if (_playerInputComponent != null && !string.IsNullOrEmpty(_playerInputComponent.currentControlScheme))
        {
            ApplyControlScheme(_playerInputComponent.currentControlScheme);
        }
#endif
    }

    private void ApplyControlScheme(string schemeName)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        CurrentControlScheme = "Touch";
        SetDeviceMode("Mobile_Touch");
        return;
#else
        if (_simulateMobileInEditor)
        {
            CurrentControlScheme = "Touch";
            SetDeviceMode("Mobile_Touch");
            return;
        }

        if (string.IsNullOrEmpty(schemeName))
            return;

        CurrentControlScheme = schemeName;

        string targetMode = schemeName switch
        {
            "Gamepad" => "PC_Gamepad",
            "Touch" => "Mobile_Touch",
            _ => "PC_KeyboardMouse"
        };

        if (targetMode != "PC_Gamepad")
        {
            _rightStickFlickReady = true;
        }
        else if (_inputActions != null && _inputActions.Gameplay.Aim.enabled)
        {
            AimInput = _inputActions.Gameplay.Aim.ReadValue<Vector2>();
        }

        SetDeviceMode(targetMode);
#endif
    }

    private void EvaluateGamepadRightStickTargetSwitch(Vector2 stickInput)
    {
        if (!IsGamepadMode) return;

        float absX = Mathf.Abs(stickInput.x);
        if (absX <= StickSwitchResetThreshold)
        {
            _rightStickFlickReady = true;
            return;
        }

        if (_rightStickFlickReady &&
            absX >= StickSwitchTriggerThreshold &&
            absX > Mathf.Abs(stickInput.y) &&
            Time.unscaledTime >= _nextStickSwitchTime)
        {
            _rightStickFlickReady = false;
            _nextStickSwitchTime = Time.unscaledTime + StickSwitchCooldown;
            OnSwitchTarget?.Invoke(Mathf.Sign(stickInput.x));
        }
    }

    private void InitializeDeviceMode()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        CurrentControlScheme = "Touch";
        SetDeviceMode("Mobile_Touch");
#else
        if (_simulateMobileInEditor)
        {
            CurrentControlScheme = "Touch";
            SetDeviceMode("Mobile_Touch");
            return;
        }

        if (_playerInputComponent != null && !string.IsNullOrEmpty(_playerInputComponent.currentControlScheme))
        {
            ApplyControlScheme(_playerInputComponent.currentControlScheme);
        }
        else
        {
            CurrentControlScheme = "KeyboardMouse";
            SetDeviceMode("PC_KeyboardMouse");
        }
#endif
    }

    private void SetDeviceMode(string newMode)
    {
        if (CurrentDeviceMode == newMode) return;

        if (newMode == "PC_Gamepad")
            AimInput = Vector2.zero;

        CurrentDeviceMode = newMode;
        OnDeviceModeChanged?.Invoke(CurrentDeviceMode);
    }

    #region Métodos de Entrada Táctil (Mobile HUD)
    public void SetMobileMoveInput(Vector2 move, bool isRunning)
    {
        if (!AreGameplayInputsEnabled)
        {
            ResetContinuousInputs();
            return;
        }

        _virtualMoveInput = Vector2.ClampMagnitude(move, 1f);
        _virtualRunInput = isRunning && _virtualMoveInput.sqrMagnitude > 0.01f;

        MoveInput = _virtualMoveInput;
        InputRun = _virtualRunInput;
    }

    public void SetMobileBlockInput(bool isBlocking)
    {
        if (!AreGameplayInputsEnabled)
        {
            _virtualBlockInput = false;
            InputBlock = false;
            return;
        }

        _virtualBlockInput = isBlocking;
        InputBlock = isBlocking;
    }

    public void TriggerMobileLightAttack() { if (AreGameplayInputsEnabled) OnLightAttack?.Invoke(); }
    public void TriggerMobileHeavyAttack() { if (AreGameplayInputsEnabled) OnHeavyAttack?.Invoke(); }
    public void TriggerMobileSkill() { if (AreGameplayInputsEnabled) OnSkill?.Invoke(); }
    public void TriggerMobileDodge() { if (AreGameplayInputsEnabled) OnDodge?.Invoke(); }
    public void TriggerMobileInteract() { if (AreGameplayInputsEnabled || IsDialogueInteractEnabled) OnInteract?.Invoke(); }

    public void TriggerMobileLockOn()
    {
        if (!AreGameplayInputsEnabled) return;
        OnLockOn?.Invoke();
        OnLockOnTap?.Invoke();
    }

    public void TriggerMobileLockOnHold()
    {
        if (!AreGameplayInputsEnabled) return;
        OnLockOnHold?.Invoke();
    }

    public void TriggerMobileSwitchTarget(float direction = 1f) { if (AreGameplayInputsEnabled) OnSwitchTarget?.Invoke(direction); }
    public void TriggerMobileSwap() { if (AreGameplayInputsEnabled) OnSwap?.Invoke(); }
    public void TriggerMobileUseItem() { if (AreGameplayInputsEnabled) OnUseItem?.Invoke(); }
    public void TriggerMobileOpenInventory() => OnOpenInventory?.Invoke();
    public void TriggerMobilePause() => OnPause?.Invoke();
    #endregion

    public void RebindAction(InputAction actionToRebind, int bindingIndex, Action onRebindComplete)
    {
        actionToRebind.Disable();

        actionToRebind.PerformInteractiveRebinding(bindingIndex)
            .OnComplete(operation =>
            {
                operation.Dispose();
                actionToRebind.Enable();
                onRebindComplete?.Invoke();
            })
            .Start();
    }

    public void ResetAllBindings() => _inputActions.RemoveAllBindingOverrides();
    public void ResetSpecificBinding(InputAction actionToReset) => actionToReset.RemoveAllBindingOverrides();
}
