using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Splines;

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance { get; private set; }
    public event Action<string> OnDialogueEventTriggered;
    public event Action OnDialogueEnded;
    public bool IsDialogueActive => _isDialogueActive;
    private DialogueUI _dialogueUI;
    private PlayerInputs _playerInputs;
    private MobileHUDController _mobileHUDController;
    private DialogueSequence _currentSequence;
    private int _currentLineIndex;
    private bool _isDialogueActive = false;
    private bool _isWaitingForChoice = false;
    private bool _isTransitioning = false;
    private int _lastAdvanceFrame = -1;
    private string _pendingUIID = null;
    private float _customCloseFadeDuration = -1f;
    private Transform _pendingCameraTarget = null;
    private Vector3 _pendingCameraOffset = Vector3.zero;
    private SplineContainer _pendingCameraSpline = null;
    private float _pendingCameraTransitionDuration = -1f;
    private bool _hasActiveDialogueCameraTarget = false;
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        _playerInputs = FindAnyObjectByType<PlayerInputs>(FindObjectsInactive.Include);
        _dialogueUI = FindAnyObjectByType<DialogueUI>(FindObjectsInactive.Include);
        _mobileHUDController = FindAnyObjectByType<MobileHUDController>(FindObjectsInactive.Include);
    }
    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
    private void OnEnable()
    {
        SubscribePlayerInputs();
    }
    private void Start()
    {
        SubscribePlayerInputs();
    }
    private void OnDisable()
    {
        if (_playerInputs != null) _playerInputs.OnInteract -= AdvanceDialogue;
    }
    private void SubscribePlayerInputs()
    {
        if (_playerInputs == null)
            _playerInputs = FindAnyObjectByType<PlayerInputs>(FindObjectsInactive.Include);

        if (_playerInputs == null) return;

        _playerInputs.OnInteract -= AdvanceDialogue;
        _playerInputs.OnInteract += AdvanceDialogue;
    }
    private void Update()
    {
        if (!_isDialogueActive || _isWaitingForChoice || _isTransitioning)
            return;

        if (_playerInputs != null)
        {
            if (_playerInputs.IsMobileMode &&
                !HasActiveDialogueTapAdvanceButton() &&
                Touchscreen.current != null &&
                Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            {
                AdvanceDialogue();
            }
            return;
        }

        if (WasFallbackAdvancePressed())
        {
            AdvanceDialogue();
        }
    }
    private bool HasActiveDialogueTapAdvanceButton()
    {
        if (_mobileHUDController == null)
            _mobileHUDController = FindAnyObjectByType<MobileHUDController>(FindObjectsInactive.Include);

        return _mobileHUDController != null && _mobileHUDController.IsDialogueTapAdvanceActive;
    }
    private static bool WasFallbackAdvancePressed()
    {
        if (Keyboard.current != null &&
            (Keyboard.current.eKey.wasPressedThisFrame ||
             Keyboard.current.spaceKey.wasPressedThisFrame ||
             Keyboard.current.enterKey.wasPressedThisFrame))
        {
            return true;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            return true;
        }

        if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame)
        {
            return true;
        }

        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            return true;
        }

        return false;
    }
    public void RequestAdvanceDialogue() => AdvanceDialogue();
    public void SetPendingUI(string uiID)
    {
        _pendingUIID = uiID;
    }
    /// <summary>
    /// Permite asignar el Transform al que enfocará la cámara desde un UnityEvent (ej. TriggerEvents)
    /// justo antes de llamar a StartDialogue(DialogueSequence).
    /// </summary>
    public void SetPendingCameraTarget(Transform target)
    {
        _pendingCameraTarget = target;
    }
    /// <summary>
    /// Offset opcional en mundo para el objetivo de cámara pendiente.
    /// </summary>
    public void SetPendingCameraOffset(Vector3 worldOffset)
    {
        _pendingCameraOffset = worldOffset;
    }
    /// <summary>
    /// Asigna un SplineContainer opcional desde un UnityEvent para guiar la transición de la cámara hacia el target.
    /// </summary>
    public void SetPendingCameraSpline(SplineContainer spline)
    {
        _pendingCameraSpline = spline;
    }
    /// <summary>
    /// Define la duración personalizada (en segundos) para la transición de cámara pendiente.
    /// </summary>
    public void SetPendingCameraTransitionDuration(float duration)
    {
        _pendingCameraTransitionDuration = duration;
    }
    /// <summary>
    /// Marca que un evento interno del diálogo (como DialogueSceneEventHandler) fijó la cámara,
    /// asegurando que se restaure al jugador al finalizar el diálogo.
    /// </summary>
    public void NotifyExternalCameraFocus()
    {
        if (_isDialogueActive)
        {
            _hasActiveDialogueCameraTarget = true;
        }
    }
    /// <summary>
    /// Define una duración personalizada para el fade de cierre del diálogo actual (en segundos).
    /// Se restablece automáticamente al cerrarse el diálogo.
    /// </summary>
    public void SetCloseFadeDuration(float duration)
    {
        _customCloseFadeDuration = duration;
    }
    public void StartDialogue(DialogueSequence sequence)
    {
        StartDialogueInternal(sequence, resolveUIFromPending: true, explicitUIID: null, useCustomPreset: false, default, null, Vector3.zero, null);
    }
    public void StartDialogue(DialogueSequence sequence, Transform cameraTarget, Vector3 cameraOffset = default, SplineContainer cameraSpline = null)
    {
        StartDialogueInternal(sequence, resolveUIFromPending: true, explicitUIID: null, useCustomPreset: false, default, cameraTarget, cameraOffset, cameraSpline);
    }
    public void StartCustomDialogue(DialogueSequence sequence)
    {
        if (!CanStartDialogue(sequence)) return;

        _pendingUIID = null;

        if (!string.IsNullOrWhiteSpace(sequence.id))
            _dialogueUI.UseCustomUI(sequence.id);
        else
            _dialogueUI.UseCustomUI(0);

        BeginDialogueInternal(sequence, null, Vector3.zero, null);
    }
    public void StartDialogue(DialogueSequence sequence, string uiID)
    {
        StartDialogueInternal(sequence, resolveUIFromPending: false, explicitUIID: uiID, useCustomPreset: false, default, null, Vector3.zero, null);
    }
    public void StartDialogue(DialogueSequence sequence, string uiID, Transform cameraTarget, Vector3 cameraOffset = default, SplineContainer cameraSpline = null)
    {
        StartDialogueInternal(sequence, resolveUIFromPending: false, explicitUIID: uiID, useCustomPreset: false, default, cameraTarget, cameraOffset, cameraSpline);
    }
    public void StartDialogue(DialogueSequence sequence, DialogueUIPreset customUI)
    {
        StartDialogueInternal(sequence, resolveUIFromPending: false, explicitUIID: null, useCustomPreset: true, customUI, null, Vector3.zero, null);
    }
    public void StartDialogue(DialogueSequence sequence, DialogueUIPreset customUI, Transform cameraTarget, Vector3 cameraOffset = default, SplineContainer cameraSpline = null)
    {
        StartDialogueInternal(sequence, resolveUIFromPending: false, explicitUIID: null, useCustomPreset: true, customUI, cameraTarget, cameraOffset, cameraSpline);
    }
    private void StartDialogueInternal(
        DialogueSequence sequence,
        bool resolveUIFromPending,
        string explicitUIID,
        bool useCustomPreset,
        DialogueUIPreset customPreset,
        Transform cameraTarget,
        Vector3 cameraOffset,
        SplineContainer cameraSpline)
    {
        if (!CanStartDialogue(sequence)) return;

        if (useCustomPreset)
        {
            _pendingUIID = null;
            _dialogueUI.UseCustomUI(customPreset);
        }
        else if (resolveUIFromPending)
        {
            string targetUI = !string.IsNullOrWhiteSpace(_pendingUIID) ? _pendingUIID : sequence.id;
            _pendingUIID = null;

            if (!string.IsNullOrWhiteSpace(targetUI))
                _dialogueUI.UseCustomUI(targetUI);
            else
                _dialogueUI.UseDefaultUI();
        }
        else
        {
            _pendingUIID = null;
            _dialogueUI.UseCustomUI(explicitUIID);
        }

        BeginDialogueInternal(sequence, cameraTarget, cameraOffset, cameraSpline);
    }
    private bool CanStartDialogue(DialogueSequence sequence)
    {
        return sequence != null &&
               sequence.Lines != null &&
               sequence.Lines.Length > 0 &&
               !_isDialogueActive &&
               !_isTransitioning;
    }
    private void BeginDialogueInternal(
        DialogueSequence sequence,
        Transform cameraTarget,
        Vector3 cameraOffset,
        SplineContainer cameraSpline)
    {
        Transform finalCamTarget = cameraTarget != null ? cameraTarget : _pendingCameraTarget;
        Vector3 finalCamOffset = cameraTarget != null ? cameraOffset : _pendingCameraOffset;
        SplineContainer finalCamSpline = cameraSpline != null ? cameraSpline : _pendingCameraSpline;
        float finalTransitionDuration = _pendingCameraTransitionDuration;

        _pendingCameraTarget = null;
        _pendingCameraOffset = Vector3.zero;
        _pendingCameraSpline = null;
        _pendingCameraTransitionDuration = -1f;

        ApplyDialogueCameraFocus(finalCamTarget, finalCamOffset, finalCamSpline, finalTransitionDuration);

        if (UIManager.Instance != null)
        {
            UIManager.Instance.SetDialogueOptionsVisible(false);
            UIManager.Instance.SetGameState(GameState.Dialogue);
        }

        UpdateUIInteractKey();
        LoadSequence(sequence);
        _isTransitioning = true;

        if (_currentSequence != null && _currentLineIndex < _currentSequence.Lines.Length)
        {
            _dialogueUI.ShowLine(_currentSequence.Lines[_currentLineIndex], startTyping: false);
        }

        _dialogueUI.OpenUI(() =>
        {
            _isTransitioning = false;
            if (_isDialogueActive && _currentSequence != null)
            {
                _dialogueUI.StartTyping();
                TriggerLineStartEvent(_currentLineIndex);
            }
        });
    }
    private void ApplyDialogueCameraFocus(Transform target, Vector3 offset, SplineContainer spline, float transitionDuration)
    {
        if (target != null && IsometricCameraManager.Instance != null)
        {
            IsometricCameraManager.Instance.SetTemporaryTrackingTarget(
                target,
                duration: 0f,
                worldOffset: offset,
                customTransitionDuration: transitionDuration,
                transitionSpline: spline,
                reverseSplineOnExit: true
            );
            _hasActiveDialogueCameraTarget = true;
        }
        else if (_hasActiveDialogueCameraTarget)
        {
            ReleaseDialogueCameraFocus();
        }
    }
    private void ReleaseDialogueCameraFocus()
    {
        if (!_hasActiveDialogueCameraTarget) return;

        _hasActiveDialogueCameraTarget = false;
        if (IsometricCameraManager.Instance != null)
        {
            IsometricCameraManager.Instance.ClearTemporaryTrackingTarget();
        }
    }
    private void LoadSequence(DialogueSequence sequence)
    {
        _currentSequence = sequence;
        _currentLineIndex = 0;
        _isDialogueActive = true;
        _isWaitingForChoice = false;

        if (UIManager.Instance != null)
            UIManager.Instance.SetDialogueOptionsVisible(false);
    }
    private void AdvanceDialogue()
    {
        if (Time.frameCount == _lastAdvanceFrame) return;
        if (!_isDialogueActive || _isWaitingForChoice || _isTransitioning) return;
        if (_currentSequence == null || _currentSequence.Lines == null) return;

        _lastAdvanceFrame = Time.frameCount;
        UpdateUIInteractKey();

        if (_dialogueUI.IsTyping)
        {
            if (_dialogueUI.CanSkipCurrentLine)
            {
                _dialogueUI.SkipTypingEffect();
            }
            return;
        }

        if (_currentLineIndex < 0 || _currentLineIndex >= _currentSequence.Lines.Length)
        {
            EndDialogue();
            return;
        }

        DialogueSequence sequenceBeforeEvent = _currentSequence;
        string currentLineEvent = _currentSequence.Lines[_currentLineIndex].LineEndEventID;

        if (!string.IsNullOrEmpty(currentLineEvent))
        {
            OnDialogueEventTriggered?.Invoke(currentLineEvent);

            if (_currentSequence != sequenceBeforeEvent || !_isDialogueActive) return;
        }

        _currentLineIndex++;

        if (_currentLineIndex < _currentSequence.Lines.Length)
        {
            _dialogueUI.ShowLine(_currentSequence.Lines[_currentLineIndex]);
            TriggerLineStartEvent(_currentLineIndex);
        }
        else
        {
            if (_currentSequence.Options != null && _currentSequence.Options.Length > 0)
            {
                _isWaitingForChoice = true;
                if (UIManager.Instance != null)
                    UIManager.Instance.SetDialogueOptionsVisible(true);

                _dialogueUI.ShowOptions(_currentSequence.Options, HandleOptionSelected);
            }
            else
            {
                EndDialogue();
            }
        }
    }
    private void HandleOptionSelected(DialogueSequence nextSequence)
    {
        _isWaitingForChoice = false;
        if (UIManager.Instance != null)
            UIManager.Instance.SetDialogueOptionsVisible(false);

        _dialogueUI.HideAllOptions();

        if (nextSequence != null && nextSequence.Lines != null && nextSequence.Lines.Length > 0)
        {
            DialogueSequence sequenceBeforeEvent = _currentSequence;
            string sequenceEvent = _currentSequence != null ? _currentSequence.SequenceEndEventID : null;

            if (!string.IsNullOrEmpty(sequenceEvent))
            {
                OnDialogueEventTriggered?.Invoke(sequenceEvent);
                if (_currentSequence != sequenceBeforeEvent) return;
            }

            if (_currentSequence != null &&
                !string.Equals(_currentSequence.id?.Trim(), nextSequence.id?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                _dialogueUI.SwitchActiveUI(nextSequence.id);
            }

            LoadSequence(nextSequence);
            _dialogueUI.ShowLine(_currentSequence.Lines[_currentLineIndex]);
            TriggerLineStartEvent(_currentLineIndex);
        }
        else
        {
            EndDialogue();
        }
    }
    private void TriggerLineStartEvent(int lineIndex)
    {
        if (_currentSequence == null || _currentSequence.Lines == null) return;
        if (lineIndex < 0 || lineIndex >= _currentSequence.Lines.Length) return;

        string startEvent = _currentSequence.Lines[lineIndex].LineStartEventID;
        if (!string.IsNullOrEmpty(startEvent))
        {
            OnDialogueEventTriggered?.Invoke(startEvent);
        }
    }
    private void EndDialogue()
    {
        if (!_isDialogueActive && _isTransitioning) return;

        DialogueSequence finishedSequence = _currentSequence;
        float closeFadeDuration = _customCloseFadeDuration;
        _customCloseFadeDuration = -1f;

        _isDialogueActive = false;
        _isWaitingForChoice = false;
        _currentSequence = null;
        _isTransitioning = true;

        if (UIManager.Instance != null)
            UIManager.Instance.SetDialogueOptionsVisible(false);

        string sequenceEvent = finishedSequence != null ? finishedSequence.SequenceEndEventID : null;
        if (!string.IsNullOrEmpty(sequenceEvent))
        {
            OnDialogueEventTriggered?.Invoke(sequenceEvent);
        }

        if (_isDialogueActive) return;

        ReleaseDialogueCameraFocus();

        _dialogueUI.CloseUI(() =>
        {
            _isTransitioning = false;
            if (!_isDialogueActive)
            {
                if (UIManager.Instance != null)
                    UIManager.Instance.SetGameState(GameState.Gameplay);

                OnDialogueEnded?.Invoke();
            }
        }, closeFadeDuration);
    }
    private void UpdateUIInteractKey()
    {
        if (_playerInputs == null || _playerInputs.InputSystemAsset == null || _dialogueUI == null) return;

        if (_playerInputs.CurrentDeviceMode == "Mobile_Touch")
        {
            _dialogueUI.UpdateInteractKeyName("Tocar");
            return;
        }

        InputAction interactAction = _playerInputs.InputSystemAsset.Gameplay.Interact;
        string controlScheme = _playerInputs.CurrentDeviceMode switch
        {
            "PC_Gamepad" => "Gamepad",
            _ => "KeyboardMouse",
        };
        string finalKeyName = "E";
        for (int i = 0; i < interactAction.bindings.Count; i++)
        {
            if (interactAction.bindings[i].groups.Contains(controlScheme))
            {
                finalKeyName = interactAction.GetBindingDisplayString(i);
                break;
            }
        }
        _dialogueUI.UpdateInteractKeyName(finalKeyName);
    }
}