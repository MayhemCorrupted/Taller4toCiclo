using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
public interface IInteractable
{
    LocalizedString InteractionPrompt => null;
    bool ShowInteractionPrompt => true;
    void Interact();
}
[RequireComponent(typeof(PlayerInputs))]
[RequireComponent(typeof(PlayerFSM))]
public class PlayerInteraction : MonoBehaviour
{
    public event Action<bool> OnCanInteractChanged;
    public bool CanInteract { get; private set; }

    [Header("Detección")]
    [SerializeField] private LayerMask _interactLayer;
    [SerializeField] private float _interactRange = 3f;
    [Tooltip("Tag del Transform hijo donde aparecerá el texto sobre el objeto interactuable.")]
    [SerializeField] private string _promptAnchorTag = "InteractPrompt";

    [Header("Prompt UI (Canvas)")]
    [Tooltip("Si está desactivado, nunca se mostrará el cartel flotante aunque el jugador pueda interactuar.")]
    [SerializeField] private bool _showInteractionPrompts = true;
    [SerializeField] private RectTransform _promptContainer;
    [SerializeField] private CanvasGroup _promptCanvasGroup;
    [SerializeField] private TextMeshProUGUI _promptText;
    [Tooltip("Texto localizado de respaldo si un objeto interactuable deja vacío su propio LocalizedString.")]
    [SerializeField] private LocalizedString _defaultPrompt;

    [Header("Posicionamiento y Fade")]
    [SerializeField] private Vector2 _screenOffset = new(0f, 35f);
    [Min(0.01f)][SerializeField] private float _fadeDuration = 0.2f;

    private readonly Collider[] _interactBuffer = new Collider[8];
    private readonly Dictionary<Transform, Transform> _anchorCache = new();
    private PlayerFSM _playerFSM;
    private PlayerInputs _playerInputs;
    private Camera _mainCamera;
    private Canvas _parentCanvas;
    private IInteractable _currentClosestInteractable;
    private IInteractable _boundInteractable;
    private Transform _currentAnchorTransform;
    private string _cachedRawLocalizedText;
    private string _lastDeviceMode;
    private bool _isPromptBound;
    private bool _isPromptActive;
    public bool ShowInteractionPrompts
    {
        get => _showInteractionPrompts;
        set => SetShowInteractionPrompts(value);
    }
    private void Awake()
    {
        _playerFSM = GetComponent<PlayerFSM>();
        _playerInputs = GetComponent<PlayerInputs>();
        _mainCamera = Camera.main;

        if (_promptText != null)
            _promptText.text = string.Empty;

        if (_promptContainer != null)
        {
            _parentCanvas = _promptContainer.GetComponentInParent<Canvas>();
            if (_promptCanvasGroup == null)
                _promptCanvasGroup = _promptContainer.GetComponent<CanvasGroup>();

            if (_promptCanvasGroup != null)
                _promptCanvasGroup.alpha = 0f;

            _promptContainer.gameObject.SetActive(false);
        }
    }
    private void OnEnable()
    {
        if (_playerInputs != null)
            _playerInputs.OnInteract += TryInteract;
    }
    private void OnDisable()
    {
        if (_playerInputs != null)
            _playerInputs.OnInteract -= TryInteract;

        _currentClosestInteractable = null;
        _currentAnchorTransform = null;
        SetCanInteractState(false, immediateHide: true);
    }
    private void OnDestroy()
    {
        if (_promptContainer != null)
            LeanTween.cancel(_promptContainer.gameObject);

        UnbindPromptText();
    }
    public void SetShowInteractionPrompts(bool show)
    {
        if (_showInteractionPrompts == show) return;
        _showInteractionPrompts = show;

        if (!_showInteractionPrompts)
        {
            HidePrompt(immediate: false);
        }
        else if (CanInteract && ShouldShowPromptFor(_currentClosestInteractable))
        {
            ShowPrompt();
        }
    }
    private bool ShouldShowPromptFor(IInteractable target)
    {
        return _showInteractionPrompts && target != null && target.ShowInteractionPrompt;
    }
    private void Update()
    {
        _currentClosestInteractable = FindClosestValidInteractable(out Transform detectedAnchor);
        _currentAnchorTransform = detectedAnchor;

        bool hasValidTarget = _currentClosestInteractable != null && _currentAnchorTransform != null;
        SetCanInteractState(hasValidTarget, immediateHide: false);

        if (CanInteract)
        {
            if (ShouldShowPromptFor(_currentClosestInteractable))
            {
                if (_currentClosestInteractable != _boundInteractable)
                {
                    BindTargetPrompt(_currentClosestInteractable, fadeInWhenReady: !_isPromptActive);
                }

                if (_playerInputs != null && _playerInputs.CurrentDeviceMode != _lastDeviceMode)
                {
                    RefreshPromptKeyDisplay();
                }
            }
            else if (_isPromptActive || _boundInteractable != null)
            {
                HidePrompt(immediate: false);
            }
        }
    }
    private void LateUpdate()
    {
        if (!CanInteract || !_isPromptActive || _currentAnchorTransform == null || _promptContainer == null)
            return;

        UpdatePromptScreenPosition();
    }
    private void TryInteract()
    {
        IInteractable target = _currentClosestInteractable ?? FindClosestValidInteractable(out _);
        target?.Interact();
    }
    private IInteractable FindClosestValidInteractable(out Transform bestAnchor)
    {
        bestAnchor = null;
        if (_playerFSM == null) return null;

        if (UIManager.Instance != null && UIManager.Instance.CurrentState != GameState.Gameplay)
            return null;

        if (_playerFSM.CurrentState != PlayerState.Idle &&
            _playerFSM.CurrentState != PlayerState.Walking &&
            _playerFSM.CurrentState != PlayerState.Running)
        {
            return null;
        }

        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, _interactRange, _interactBuffer, _interactLayer);
        if (hitCount == 0) return null;

        float closestDistance = Mathf.Infinity;
        IInteractable closestInteractable = null;

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = _interactBuffer[i];
            if (col == null) continue;

            IInteractable interactable = col.GetComponent<IInteractable>();
            interactable ??= col.GetComponentInParent<IInteractable>();

            if (interactable == null) continue;

            if (interactable is Behaviour behaviour && !behaviour.enabled)
                continue;

            Transform anchor = ResolveTaggedAnchor(col, interactable);
            float distance = Vector3.Distance(transform.position, anchor.position);

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestInteractable = interactable;
                bestAnchor = anchor;
            }
        }

        return closestInteractable;
    }
    private Transform ResolveTaggedAnchor(Collider col, IInteractable interactable)
    {
        Component component = interactable as Component;
        Transform root = component != null ? component.transform : col.transform;

        if (_anchorCache.TryGetValue(root, out Transform cachedAnchor) && cachedAnchor != null)
            return cachedAnchor;

        Transform foundAnchor = null;

        if (!string.IsNullOrWhiteSpace(_promptAnchorTag))
        {
            if (string.Equals(col.tag, _promptAnchorTag, StringComparison.Ordinal))
            {
                foundAnchor = col.transform;
            }
            else
            {
                Transform[] children = root.GetComponentsInChildren<Transform>(includeInactive: true);
                for (int i = 0; i < children.Length; i++)
                {
                    if (string.Equals(children[i].tag, _promptAnchorTag, StringComparison.Ordinal))
                    {
                        foundAnchor = children[i];
                        break;
                    }
                }
            }
        }

        foundAnchor = foundAnchor != null ? foundAnchor : root;
        _anchorCache[root] = foundAnchor;
        return foundAnchor;
    }
    private void SetCanInteractState(bool newState, bool immediateHide)
    {
        if (CanInteract == newState && !immediateHide) return;

        CanInteract = newState;
        OnCanInteractChanged?.Invoke(CanInteract);

        if (UIManager.Instance != null)
        {
            UIManager.Instance.SetInteractableCursor(CanInteract);
        }

        if (CanInteract && ShouldShowPromptFor(_currentClosestInteractable))
        {
            ShowPrompt();
        }
        else
        {
            HidePrompt(immediateHide);
        }
    }
    private void ShowPrompt()
    {
        if (_promptContainer == null || !ShouldShowPromptFor(_currentClosestInteractable)) return;

        LeanTween.cancel(_promptContainer.gameObject);
        _isPromptActive = false;

        if (_promptCanvasGroup != null && !_promptContainer.gameObject.activeSelf)
        {
            _promptCanvasGroup.alpha = 0f;
        }

        BindTargetPrompt(_currentClosestInteractable, fadeInWhenReady: true);
    }
    private void BeginFadeIn()
    {
        if (!CanInteract || !ShouldShowPromptFor(_currentClosestInteractable) || _promptContainer == null) return;

        _isPromptActive = true;
        LeanTween.cancel(_promptContainer.gameObject);

        _promptContainer.gameObject.SetActive(true);
        UpdatePromptScreenPosition();

        if (_promptCanvasGroup != null)
        {
            LeanTween.alphaCanvas(_promptCanvasGroup, 1f, _fadeDuration)
                     .setEaseOutCubic();
        }
    }
    private void HidePrompt(bool immediate)
    {
        if (_promptContainer == null) return;

        _isPromptActive = false;
        LeanTween.cancel(_promptContainer.gameObject);

        if (immediate || _promptCanvasGroup == null || !_promptContainer.gameObject.activeInHierarchy)
        {
            if (_promptCanvasGroup != null) _promptCanvasGroup.alpha = 0f;
            _promptContainer.gameObject.SetActive(false);
            UnbindPromptText();
            return;
        }

        LeanTween.alphaCanvas(_promptCanvasGroup, 0f, _fadeDuration)
                 .setEaseInCubic()
                 .setOnComplete(() =>
                 {
                     if ((!CanInteract || !ShouldShowPromptFor(_currentClosestInteractable)) && _promptContainer != null)
                     {
                         _promptContainer.gameObject.SetActive(false);
                         UnbindPromptText();
                     }
                 });
    }
    private void BindTargetPrompt(IInteractable target, bool fadeInWhenReady)
    {
        UnbindPromptText();
        _boundInteractable = target;

        if (_promptText == null)
        {
            if (fadeInWhenReady) BeginFadeIn();
            return;
        }

        LocalizedString objectPrompt = target?.InteractionPrompt;
        LocalizedString targetString = (objectPrompt != null && !objectPrompt.IsEmpty)
            ? objectPrompt
            : _defaultPrompt;

        if (targetString == null || targetString.IsEmpty || LanguageManager.Instance == null)
        {
            _promptText.text = string.Empty;
            if (fadeInWhenReady) BeginFadeIn();
            return;
        }

        _isPromptBound = true;
        LanguageManager.Instance.BindText(_promptText, targetString, rawText =>
        {
            if (!CanInteract || _boundInteractable != target || !ShouldShowPromptFor(target)) return;

            _cachedRawLocalizedText = rawText;
            RefreshPromptKeyDisplay();

            if (fadeInWhenReady || !_isPromptActive)
            {
                BeginFadeIn();
            }
        });
    }
    private void UnbindPromptText()
    {
        if (_isPromptBound && _promptText != null && LanguageManager.Instance != null)
        {
            LanguageManager.Instance.UnbindText(_promptText);
        }

        if (_promptText != null)
        {
            _promptText.text = string.Empty;
        }

        _isPromptBound = false;
        _boundInteractable = null;
        _cachedRawLocalizedText = null;
    }
    private void RefreshPromptKeyDisplay()
    {
        if (_promptText == null || string.IsNullOrEmpty(_cachedRawLocalizedText)) return;

        string keyName = GetCurrentInteractKeyName();
        _promptText.text = _cachedRawLocalizedText.Replace("{key}", keyName);
        _promptText.ForceMeshUpdate();
    }
    private string GetCurrentInteractKeyName()
    {
        if (_playerInputs == null || _playerInputs.InputSystemAsset == null)
            return "E";

        _lastDeviceMode = _playerInputs.CurrentDeviceMode;

        if (_lastDeviceMode == "Mobile_Touch")
            return "Touch";

        string controlScheme = _lastDeviceMode == "PC_Gamepad" ? "Gamepad" : "KeyboardMouse";
        InputAction interactAction = _playerInputs.InputSystemAsset.Gameplay.Interact;

        for (int i = 0; i < interactAction.bindings.Count; i++)
        {
            if (interactAction.bindings[i].groups.Contains(controlScheme))
            {
                return interactAction.GetBindingDisplayString(i);
            }
        }

        return "E";
    }
    private void UpdatePromptScreenPosition()
    {
        if (_currentAnchorTransform == null || _promptContainer == null) return;

        if (_mainCamera == null)
            _mainCamera = Camera.main;

        if (_mainCamera == null) return;

        Vector3 screenPos = _mainCamera.WorldToScreenPoint(_currentAnchorTransform.position);

        if (screenPos.z < 0f)
        {
            if (_promptContainer.gameObject.activeSelf)
                _promptContainer.gameObject.SetActive(false);
            return;
        }

        if (!_promptContainer.gameObject.activeSelf)
            _promptContainer.gameObject.SetActive(true);

        Vector2 finalScreenPoint = (Vector2)screenPos + _screenOffset;

        if (_parentCanvas == null || _parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            _promptContainer.position = finalScreenPoint;
        }
        else if (_promptContainer.parent is RectTransform parentRect)
        {
            Camera uiCam = _parentCanvas.renderMode == RenderMode.ScreenSpaceCamera ? _parentCanvas.worldCamera : null;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, finalScreenPoint, uiCam, out Vector2 localPoint))
            {
                _promptContainer.anchoredPosition = localPoint;
            }
        }
    }
}