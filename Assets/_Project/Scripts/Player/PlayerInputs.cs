using System;
using UnityEngine;
using UnityEngine.InputSystem;
public class PlayerInputs : MonoBehaviour
{
    public event Action OnLightAttack;
    public event Action OnHeavyAttack;
    public event Action OnSkill;
    public event Action OnInteract;
    public event Action OnOpenInventory;
    public event Action OnLockOn;
    public event Action<float> OnSwitchTarget;
    public event Action OnDodge;
    public event Action OnPause;
    public event Action OnSwap;
    public event Action OnUseItem;
    public event Action<string> OnDeviceModeChanged;
    [Header("Configuración Móvil / Editor")]
    [SerializeField] private bool _simulateMobileInEditor = false;
    public Vector2 MoveInput { get; private set; }
    public bool InputRun { get; private set; }
    public bool InputBlock { get; private set; }
    public bool AreGameplayInputsEnabled { get; private set; } = true;
    public bool IsDialogueInteractEnabled { get; private set; } = false;
    public string CurrentDeviceMode { get; private set; } = "PC_KeyboardMouse";
    public bool IsMobileMode => CurrentDeviceMode == "Mobile_Touch";
    private PlayerInputActions _inputActions;
    private Vector2 _virtualMoveInput;
    private bool _virtualRunInput;
    private bool _virtualBlockInput;
    private void Awake()
    {
        _inputActions = new();

        _inputActions.Gameplay.Move.performed += ctx => MoveInput = ctx.ReadValue<Vector2>();
        _inputActions.Gameplay.Move.canceled += ctx => MoveInput = _virtualMoveInput;

        _inputActions.Gameplay.Run.performed += ctx => InputRun = true;
        _inputActions.Gameplay.Run.canceled += ctx => InputRun = _virtualRunInput;

        _inputActions.Gameplay.Block.performed += ctx => InputBlock = true;
        _inputActions.Gameplay.Block.canceled += ctx => InputBlock = _virtualBlockInput;

        _inputActions.Gameplay.LightAttack.performed += ctx => OnLightAttack?.Invoke();
        _inputActions.Gameplay.HeavyAttack.performed += ctx => OnHeavyAttack?.Invoke();
        _inputActions.Gameplay.Skill.performed += ctx => OnSkill?.Invoke();
        _inputActions.Gameplay.Dodge.performed += ctx => OnDodge?.Invoke();
        _inputActions.Gameplay.Interact.performed += ctx => OnInteract?.Invoke();
        _inputActions.Gameplay.LockOn.performed += ctx => OnLockOn?.Invoke();
        _inputActions.Gameplay.UseItem.performed += ctx => OnUseItem?.Invoke();
        _inputActions.Gameplay.Swap.performed += ctx => OnSwap?.Invoke();

        _inputActions.UI.OpenInventory.performed += ctx => OnOpenInventory?.Invoke();
        _inputActions.UI.Pause.performed += ctx => OnPause?.Invoke();

        InitializeDeviceMode();
    }
    private void OnEnable()
    {
        _inputActions.UI.Enable();

        GameState currentState = UIManager.Instance != null ? UIManager.Instance.CurrentState : GameState.Gameplay;
        ApplyGameStateInputs(currentState);
    }
    private void OnDisable()
    {
        ResetContinuousInputs();
        _inputActions.Disable();
    }
    private void OnDestroy()
    {
        _inputActions.Dispose();
    }
    public void ApplyGameStateInputs(GameState state)
    {
        if (_inputActions == null) return;

        _inputActions.UI.Enable();

        if (state == GameState.Gameplay)
        {
            AreGameplayInputsEnabled = true;
            IsDialogueInteractEnabled = true;
            _inputActions.Gameplay.Enable();
        }
        else if (state == GameState.Dialogue)
        {
            AreGameplayInputsEnabled = false;
            IsDialogueInteractEnabled = true;
            ResetContinuousInputs();
            _inputActions.Gameplay.Disable();
            _inputActions.Gameplay.Interact.Enable();
        }
        else
        {
            AreGameplayInputsEnabled = false;
            IsDialogueInteractEnabled = false;
            ResetContinuousInputs();
            _inputActions.Gameplay.Disable();
        }
    }
    public void ResetContinuousInputs()
    {
        _virtualMoveInput = Vector2.zero;
        _virtualRunInput = false;
        _virtualBlockInput = false;

        MoveInput = Vector2.zero;
        InputRun = false;
        InputBlock = false;
    }
    private void Update()
    {
        DetectCurrentDevice();

        if (AreGameplayInputsEnabled)
        {
            ReadMouseScroll();
        }
    }
    private void InitializeDeviceMode()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        SetDeviceMode("Mobile_Touch");
#else
        SetDeviceMode(_simulateMobileInEditor ? "Mobile_Touch" : "PC_KeyboardMouse");
#endif
    }
    private void ReadMouseScroll()
    {
        if (Mouse.current == null || IsMobileMode) return;

        float scrollY = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(scrollY) > 0.01f)
        {
            OnSwitchTarget?.Invoke(Mathf.Sign(scrollY));
        }
    }
    private void DetectCurrentDevice()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        SetDeviceMode("Mobile_Touch");
#elif UNITY_EDITOR
        if (_simulateMobileInEditor)
        {
            SetDeviceMode("Mobile_Touch");
            return;
        }
        DetectDesktopDevice();
#elif UNITY_STANDALONE
        DetectDesktopDevice();
#endif
    }
    private void DetectDesktopDevice()
    {
        bool usedMouseOrKeyboard =
            (Mouse.current != null && (Mouse.current.delta.ReadValue().sqrMagnitude > 0.1f ||
                                       Mouse.current.leftButton.wasPressedThisFrame ||
                                       Mouse.current.rightButton.wasPressedThisFrame)) ||
            (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame);

        if (usedMouseOrKeyboard)
        {
            SetDeviceMode("PC_KeyboardMouse");
        }
        else if (Gamepad.current != null && Gamepad.current.wasUpdatedThisFrame)
        {
            SetDeviceMode("PC_Gamepad");
        }
    }
    private void SetDeviceMode(string newMode)
    {
        if (CurrentDeviceMode == newMode) return;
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
    public void TriggerMobileLightAttack()
    {
        if (AreGameplayInputsEnabled) OnLightAttack?.Invoke();
    }
    public void TriggerMobileHeavyAttack()
    {
        if (AreGameplayInputsEnabled) OnHeavyAttack?.Invoke();
    }
    public void TriggerMobileSkill()
    {
        if (AreGameplayInputsEnabled) OnSkill?.Invoke();
    }
    public void TriggerMobileDodge()
    {
        if (AreGameplayInputsEnabled) OnDodge?.Invoke();
    }
    public void TriggerMobileInteract()
    {
        if (AreGameplayInputsEnabled || IsDialogueInteractEnabled)
            OnInteract?.Invoke();
    }
    public void TriggerMobileLockOn()
    {
        if (AreGameplayInputsEnabled) OnLockOn?.Invoke();
    }
    public void TriggerMobileSwitchTarget(float direction = 1f)
    {
        if (AreGameplayInputsEnabled) OnSwitchTarget?.Invoke(direction);
    }
    public void TriggerMobileSwap()
    {
        if (AreGameplayInputsEnabled) OnSwap?.Invoke();
    }
    public void TriggerMobileUseItem()
    {
        if (AreGameplayInputsEnabled) OnUseItem?.Invoke();
    }
    public void TriggerMobileOpenInventory()
    {
        OnOpenInventory?.Invoke();
    }
    public void TriggerMobilePause()
    {
        OnPause?.Invoke();
    }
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
    public void ResetAllBindings()
    {
        _inputActions.RemoveAllBindingOverrides();
    }
    public void ResetSpecificBinding(InputAction actionToReset)
    {
        actionToReset.RemoveAllBindingOverrides();
    }
    public PlayerInputActions InputSystemAsset => _inputActions;
}