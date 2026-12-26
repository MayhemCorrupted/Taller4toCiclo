using System;
using System.Collections;
using Unity.Cinemachine;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Splines;
public enum IsometricCameraState
{
    Exploration,
    LockOn,
    Override
}

[DefaultExecutionOrder(-50)]
public class IsometricCameraManager : MonoBehaviour
{
    public static IsometricCameraManager Instance { get; private set; }
    public event Action<IsometricCameraState> OnCameraStateChanged;
    public event Action<float> OnYawChanged;
    [Header("Referencias Principales")]
    [SerializeField] private CinemachineCamera _cinemachineCamera;
    [Tooltip("Transform raíz del jugador. Si se deja vacío, se buscará por Tag 'Player'.")]
    [SerializeField] private Transform _playerTarget;
    [Tooltip("Offset adicional del pivote (dejar en 0,0,0 si CinemachinePositionComposer ya tiene Target Offset configurado).")]
    [SerializeField] private Vector3 _basePivotOffset = Vector3.zero;

    [Header("Rotación Isométrica (Eje Y)")]
    [Tooltip("Tiempo de suavizado al rotar la cámara en Y.")]
    [Min(0.01f)][SerializeField] private float _defaultYawSmoothTime = 0.35f;

    [Header("Offset Base por Mirada del Jugador (Exploración)")]
    [SerializeField] private bool _enablePlayerLookOffset = true;
    [Tooltip("Distancia en unidades de mundo hacia adelante de donde mira el jugador.")]
    [Min(0f)][SerializeField] private float _playerLookOffsetDistance = 1.6f;
    [Tooltip("Suavizado de cámara cuando el jugador gira su dirección de mirada.")]
    [Min(0.01f)][SerializeField] private float _lookOffsetSmoothTime = 0.25f;

    [Header("Offset Circular Superpuesto por Mouse (PC_KeyboardMouse)")]
    [SerializeField] private bool _enableMouseCircularOffset = true;
    [Tooltip("Radio máximo adicional que el cursor desplaza la cámara sobre el offset de mirada.")]
    [Min(0f)][SerializeField] private float _mouseMaxOffsetRadius = 2.8f;
    [Tooltip("Zona muerta central (0 a 1) para mantener solo el offset de mirada cuando el cursor está centrado.")]
    [Range(0f, 0.5f)][SerializeField] private float _mouseCenterDeadzone = 0.12f;
    [Min(0.01f)][SerializeField] private float _mouseOffsetSmoothTime = 0.18f;

    [Header("Offset Circular Superpuesto por Stick Derecho (PC_Gamepad)")]
    [SerializeField] private bool _enableGamepadStickOffset = true;
    [Tooltip("Radio máximo adicional que el stick derecho desplaza la cámara sobre el offset de mirada.")]
    [Min(0f)][SerializeField] private float _gamepadMaxOffsetRadius = 2.8f;
    [Tooltip("Zona muerta radial del stick derecho para evitar drift.")]
    [Range(0.05f, 0.5f)][SerializeField] private float _gamepadStickDeadzone = 0.15f;
    [Min(0.01f)][SerializeField] private float _gamepadOffsetSmoothTime = 0.16f;
    [SerializeField] private bool _invertGamepadY = false;

    [Header("Límite Combinado en Exploración")]
    [Tooltip("Distancia máxima total al sumar el offset de mirada + offset del mouse/stick (0 = sin límite adicional).")]
    [Min(0f)][SerializeField] private float _maxCombinedExploratoryOffset = 4.0f;

    [Header("Offset de Fijado (Lock-On)")]
    [Tooltip("Proporción del punto medio entre jugador y enemigo (0.5 = centro exacto entre ambos).")]
    [Range(0.1f, 0.9f)][SerializeField] private float _lockOnMidpointWeight = 0.45f;
    [Tooltip("Distancia máxima en unidades de mundo que puede desplazarse el foco hacia el enemigo fijado.")]
    [Min(0f)][SerializeField] private float _maxLockOnOffset = 4.5f;
    [Min(0.01f)][SerializeField] private float _lockOnOffsetSmoothTime = 0.22f;

    [Header("Transición de Target (LeanTween Ease & Splines)")]
    [Min(0f)][SerializeField] private float _defaultTargetTransitionDuration = 0.65f;
    [Tooltip("Duración por defecto cuando la transición recorre un SplineContainer.")]
    [Min(0.05f)][SerializeField] private float _defaultSplineTransitionDuration = 1.4f;
    [SerializeField] private LeanTweenType _targetEnterEase = LeanTweenType.easeInOutCubic;
    [SerializeField] private LeanTweenType _targetExitEase = LeanTweenType.easeInOutCubic;

    [Header("Confiner de Habitación (CinemachineConfiner3D)")]
    [SerializeField] private CinemachineConfiner3D _confiner3D;
    [Tooltip("Volumen inicial opcional para confinar la cámara al cargar la escena.")]
    [SerializeField] private Collider _initialBoundingVolume;
    [Min(0f)][SerializeField] private float _defaultConfinerSlowingDistance = 1.5f;

    [Header("Tamaño Ortográfico (Zoom)")]
    [Min(0.01f)][SerializeField] private float _defaultOrthoSmoothTime = 0.4f;
    [SerializeField] private float _minOrthoSize = 3f;
    [SerializeField] private float _maxOrthoSize = 20f;

    [Header("Detección de Teletransporte")]
    [Tooltip("Si el jugador se mueve más de esta distancia en un frame, la cámara hace warp instantáneo.")]
    [SerializeField] private float _warpDistanceThreshold = 6f;

    [Header("Optimización de Clip Planes y Forward+ (Ortográfica)")]
    [Tooltip("Corrige NearClipPlane negativo/cero y distancia de cámara en modo ortográfico para evitar cortes de luces Forward+, depth y SSAO.")]
    [SerializeField] private bool _enforceForwardPlusSafeClipPlanes = true;
    [Min(10f)][SerializeField] private float _minOrthoCameraDistance = 45f;
    [Min(0.1f)][SerializeField] private float _minPositiveNearClipPlane = 0.3f;
    [Min(60f)][SerializeField] private float _minFarClipPlane = 180f;
    [Tooltip("Agrega y ejecuta culling de luces locales por frustum en la cámara principal.")]
    [SerializeField] private bool _enableDynamicLightCulling = true;

    public IsometricCameraState CurrentState { get; private set; } = IsometricCameraState.Exploration;
    public float CurrentYaw => _currentYaw;
    public float TargetYaw => _targetYaw;
    public float CurrentOrthographicSize => _currentOrthoSize;
    public Transform ActiveTrackingTarget => _overrideTrackingTarget != null ? _overrideTrackingTarget : _playerTarget;
    public Collider ActiveConfinerVolume => _confiner3D != null ? _confiner3D.BoundingVolume : null;

    private CinemachinePositionComposer _positionComposer;
    private CinemachineFollow _followComponent;
    private PlayerCombat _playerCombat;
    private PlayerInputs _playerInputs;

    private Transform _followProxy;
    private Vector3 _lastPlayerPosition;
    private bool _hasLastPlayerPosition;

    private float _fixedPitch;
    private float _initialYaw;
    private float _currentYaw;
    private float _targetYaw;
    private float _yawVelocity;
    private float _activeYawSmoothTime;

    private Vector3 _currentWorldOffset;
    private Vector3 _offsetVelocity;

    private float _initialOrthoSize;
    private float _currentOrthoSize;
    private float _targetOrthoSize;
    private float _orthoVelocity;
    private float _activeOrthoSmoothTime;

    private Vector3 _defaultDamping = new(0.5f, 0.5f, 0.5f);
    private Coroutine _tempDampingCoroutine;
    private Transform _overrideTrackingTarget;
    private Vector3 _overrideTargetOffset;
    private bool _hasTargetLinkedDamping;
    private Coroutine _tempTargetCoroutine;
    private int _targetTweenId = -1;
    private bool _isTransitioningTarget = false;
    private float _targetTransitionAlpha = 1f;
    private Vector3 _transitionStartProxyPos;
    private SplineContainer _activeOverrideSpline;
    private bool _reverseActiveSplineOnExit = true;
    private SplineContainer _activeTransitionSpline;
    private bool _isTransitionSplineReversed = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        ResolveReferences();
        InitializeFollowProxy();
        CaptureInitialCameraSettings();
    }
    private void OnEnable()
    {
        if (_playerCombat != null)
        {
            _playerCombat.OnLockOnTargetChanged += HandleLockOnTargetChanged;
        }
    }
    private void OnDisable()
    {
        if (_playerCombat != null)
        {
            _playerCombat.OnLockOnTargetChanged -= HandleLockOnTargetChanged;
        }
    }
    private void OnDestroy()
    {
        CancelProxyEaseTransition();

        if (_followProxy != null)
            Destroy(_followProxy.gameObject);

        if (Instance == this)
            Instance = null;
    }
    private void ResolveReferences()
    {
        if (_cinemachineCamera == null)
            _cinemachineCamera = FindAnyObjectByType<CinemachineCamera>(FindObjectsInactive.Include);

        if (_cinemachineCamera != null)
        {
            _positionComposer = _cinemachineCamera.GetComponent<CinemachinePositionComposer>();
            _followComponent = _cinemachineCamera.GetComponent<CinemachineFollow>();

            if (_confiner3D == null)
                _confiner3D = _cinemachineCamera.GetComponent<CinemachineConfiner3D>();
        }

        if (_initialBoundingVolume != null)
        {
            SetConfinerBoundingVolume(_initialBoundingVolume, _defaultConfinerSlowingDistance);
        }

        if (_playerTarget == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) _playerTarget = playerObj.transform;
        }

        if (_playerTarget != null)
        {
            _playerCombat = _playerTarget.GetComponent<PlayerCombat>();
            if (_playerCombat == null)
                _playerCombat = _playerTarget.GetComponentInChildren<PlayerCombat>();

            _playerInputs = _playerTarget.GetComponent<PlayerInputs>();
            if (_playerInputs == null)
                _playerInputs = _playerTarget.GetComponentInChildren<PlayerInputs>();
        }
    }

    private void InitializeFollowProxy()
    {
        GameObject proxyObj = new("IsometricCamera_FollowProxy");
        _followProxy = proxyObj.transform;
        _followProxy.rotation = Quaternion.identity;

        if (_playerTarget != null)
        {
            _followProxy.position = _playerTarget.position + _basePivotOffset;
            _lastPlayerPosition = _playerTarget.position;
            _hasLastPlayerPosition = true;
        }

        if (_cinemachineCamera != null)
        {
            _cinemachineCamera.Target.TrackingTarget = _followProxy;
        }
    }
    private void CaptureInitialCameraSettings()
    {
        if (_cinemachineCamera == null) return;

        Vector3 initialEuler = _cinemachineCamera.transform.eulerAngles;
        _fixedPitch = initialEuler.x;
        _initialYaw = initialEuler.y;
        _currentYaw = _initialYaw;
        _targetYaw = _initialYaw;
        _activeYawSmoothTime = _defaultYawSmoothTime;

        _initialOrthoSize = _cinemachineCamera.Lens.OrthographicSize;
        _currentOrthoSize = _initialOrthoSize;
        _targetOrthoSize = _initialOrthoSize;
        _activeOrthoSmoothTime = _defaultOrthoSmoothTime;

        if (_positionComposer != null)
        {
            _defaultDamping = _positionComposer.Damping;
        }
        else if (_followComponent != null)
        {
            _defaultDamping = _followComponent.TrackerSettings.PositionDamping;
        }

        if (_enforceForwardPlusSafeClipPlanes || _enableDynamicLightCulling)
        {
            if (_enforceForwardPlusSafeClipPlanes)
            {
                DynamicLightOptimizer.ApplyToActiveOrthographicCamera(
                    _cinemachineCamera,
                    _minOrthoCameraDistance,
                    _minPositiveNearClipPlane,
                    _minFarClipPlane,
                    _enableDynamicLightCulling
                );
            }
            else if (Camera.main != null && Camera.main.GetComponent<DynamicLightOptimizer>() == null)
            {
                Camera.main.gameObject.AddComponent<DynamicLightOptimizer>();
            }
        }
    }
    private void LateUpdate()
    {
        if (_cinemachineCamera == null) return;

        EvaluateCameraState();
        UpdateYawRotation();
        UpdateOrthographicSize();
        UpdateFollowProxyPosition();
    }
    #region Máquina de Estados y Seguimiento
    private void HandleLockOnTargetChanged(Transform newLockTarget)
    {
        EvaluateCameraState();
    }
    private void EvaluateCameraState()
    {
        IsometricCameraState desiredState;

        if (_overrideTrackingTarget != null)
        {
            desiredState = IsometricCameraState.Override;
        }
        else if (_playerCombat != null && _playerCombat.LockOnTarget != null)
        {
            desiredState = IsometricCameraState.LockOn;
        }
        else
        {
            desiredState = IsometricCameraState.Exploration;
        }

        if (CurrentState != desiredState)
        {
            CurrentState = desiredState;
            OnCameraStateChanged?.Invoke(CurrentState);
        }
    }
    private void UpdateFollowProxyPosition()
    {
        if (_followProxy == null) return;

        if (CurrentState == IsometricCameraState.Override && _overrideTrackingTarget != null)
        {
            Vector3 desiredOverridePos = _overrideTrackingTarget.position + _overrideTargetOffset;

            if (_isTransitioningTarget)
            {
                _followProxy.position = EvaluateTransitionPosition(_transitionStartProxyPos, desiredOverridePos, _targetTransitionAlpha);
            }
            else
            {
                _currentWorldOffset = Vector3.SmoothDamp(
                    _currentWorldOffset,
                    _overrideTargetOffset,
                    ref _offsetVelocity,
                    _lockOnOffsetSmoothTime
                );

                _followProxy.position = _overrideTrackingTarget.position + _currentWorldOffset;
            }

            _hasLastPlayerPosition = false;
            return;
        }

        if (_playerTarget == null) return;

        if (_hasLastPlayerPosition)
        {
            Vector3 playerDelta = _playerTarget.position - _lastPlayerPosition;
            if (playerDelta.sqrMagnitude >= _warpDistanceThreshold * _warpDistanceThreshold)
            {
                CancelProxyEaseTransition();
                _activeOverrideSpline = null;
                _currentWorldOffset = Vector3.zero;
                _offsetVelocity = Vector3.zero;
                _followProxy.position = _playerTarget.position + _basePivotOffset;
                _cinemachineCamera.OnTargetObjectWarped(_followProxy, playerDelta);
            }
        }
        _lastPlayerPosition = _playerTarget.position;
        _hasLastPlayerPosition = true;

        Vector3 desiredOffset;
        float smoothTime;

        if (CurrentState == IsometricCameraState.LockOn && _playerCombat != null && _playerCombat.LockOnTarget != null)
        {
            desiredOffset = CalculateLockOnOffset(_playerCombat.LockOnTarget);
            smoothTime = _lockOnOffsetSmoothTime;
        }
        else
        {
            CalculateExploratoryCircularOffset(out desiredOffset, out smoothTime);
        }

        _currentWorldOffset = Vector3.SmoothDamp(
            _currentWorldOffset,
            desiredOffset,
            ref _offsetVelocity,
            smoothTime
        );

        Vector3 desiredPlayerPos = _playerTarget.position + _basePivotOffset + _currentWorldOffset;

        if (_isTransitioningTarget)
        {
            _followProxy.position = EvaluateTransitionPosition(_transitionStartProxyPos, desiredPlayerPos, _targetTransitionAlpha);
        }
        else
        {
            _followProxy.position = desiredPlayerPos;
        }
    }
    private Vector3 EvaluateTransitionPosition(Vector3 startPos, Vector3 endPos, float alpha)
    {
        if (!IsSplineValid(_activeTransitionSpline))
        {
            return Vector3.LerpUnclamped(startPos, endPos, alpha);
        }

        float clampedAlpha = Mathf.Clamp01(alpha);
        float startT = _isTransitionSplineReversed ? 1f : 0f;
        float endT = _isTransitionSplineReversed ? 0f : 1f;
        float currentT = Mathf.Lerp(startT, endT, clampedAlpha);

        Vector3 rawStart = ToVector3(_activeTransitionSpline.EvaluatePosition(startT));
        Vector3 rawEnd = ToVector3(_activeTransitionSpline.EvaluatePosition(endT));
        Vector3 rawCurrent = ToVector3(_activeTransitionSpline.EvaluatePosition(currentT));

        Vector3 startCorrection = startPos - rawStart;
        Vector3 endCorrection = endPos - rawEnd;
        Vector3 blendedCorrection = Vector3.LerpUnclamped(startCorrection, endCorrection, alpha);

        return rawCurrent + blendedCorrection;
    }
    private static bool IsSplineValid(SplineContainer container)
    {
        return container != null && container.Spline != null && container.Spline.Count >= 2;
    }
    private static Vector3 ToVector3(float3 value)
    {
        return new Vector3(value.x, value.y, value.z);
    }
    private Vector3 CalculatePlayerLookOffset()
    {
        if (!_enablePlayerLookOffset || _playerTarget == null || _playerLookOffsetDistance <= 0f)
            return Vector3.zero;

        Vector3 forwardXZ = _playerTarget.forward;
        forwardXZ.y = 0f;

        if (forwardXZ.sqrMagnitude < 0.0001f)
            return Vector3.zero;

        return forwardXZ.normalized * _playerLookOffsetDistance;
    }
    private void CalculateExploratoryCircularOffset(out Vector3 desiredOffset, out float smoothTime)
    {
        Vector3 baseLookOffset = CalculatePlayerLookOffset();
        Vector3 inputOverlayOffset = Vector3.zero;
        smoothTime = _lookOffsetSmoothTime;

        bool canReadPlayerAim = (_playerInputs == null || _playerInputs.AreGameplayInputsEnabled) &&
                                (UIManager.Instance == null || UIManager.Instance.CurrentState == GameState.Gameplay);

        if (canReadPlayerAim)
        {
            string deviceMode = _playerInputs != null ? _playerInputs.CurrentDeviceMode : "PC_KeyboardMouse";

            if (deviceMode == "PC_Gamepad")
            {
                inputOverlayOffset = CalculateGamepadStickOffset();
                if (inputOverlayOffset.sqrMagnitude > 0.0001f)
                    smoothTime = _gamepadOffsetSmoothTime;
            }
            else if (deviceMode == "PC_KeyboardMouse")
            {
                inputOverlayOffset = CalculateMouseCircularOffset();
                if (inputOverlayOffset.sqrMagnitude > 0.0001f)
                    smoothTime = _mouseOffsetSmoothTime;
            }
        }

        Vector3 combinedOffset = baseLookOffset + inputOverlayOffset;

        if (_maxCombinedExploratoryOffset > 0f)
        {
            combinedOffset = Vector3.ClampMagnitude(combinedOffset, _maxCombinedExploratoryOffset);
        }

        desiredOffset = combinedOffset;
    }
    private Vector3 CalculateGamepadStickOffset()
    {
        if (!_enableGamepadStickOffset)
            return Vector3.zero;

        Vector2 rawStick = _playerInputs != null
            ? _playerInputs.AimInput
            : (Gamepad.current != null ? Gamepad.current.rightStick.ReadValue() : Vector2.zero);

        if (_invertGamepadY)
            rawStick.y = -rawStick.y;

        Vector2 clampedStick = Vector2.ClampMagnitude(rawStick, 1f);
        float magnitude = clampedStick.magnitude;

        if (magnitude <= _gamepadStickDeadzone)
            return Vector3.zero;

        float remappedMagnitude = Mathf.InverseLerp(_gamepadStickDeadzone, 1f, magnitude);
        Vector2 circularInput = clampedStick.normalized * remappedMagnitude;

        return ProjectCircularInputToWorld(circularInput, _gamepadMaxOffsetRadius);
    }
    private Vector3 CalculateMouseCircularOffset()
    {
        if (!_enableMouseCircularOffset || Mouse.current == null)
            return Vector3.zero;

        Vector2 mousePos = Mouse.current.position.ReadValue();
        float halfWidth = Mathf.Max(1f, Screen.width * 0.5f);
        float halfHeight = Mathf.Max(1f, Screen.height * 0.5f);

        Vector2 centered = new(
            (mousePos.x - halfWidth) / halfWidth,
            (mousePos.y - halfHeight) / halfHeight
        );
        centered = Vector2.ClampMagnitude(centered, 1f);

        float magnitude = centered.magnitude;
        if (magnitude <= _mouseCenterDeadzone)
            return Vector3.zero;

        float remappedMagnitude = Mathf.InverseLerp(_mouseCenterDeadzone, 1f, magnitude);
        Vector2 circularInput = centered.normalized * remappedMagnitude;

        return ProjectCircularInputToWorld(circularInput, _mouseMaxOffsetRadius);
    }
    private Vector3 ProjectCircularInputToWorld(Vector2 circularInput, float maxRadius)
    {
        Quaternion yawRotation = Quaternion.Euler(0f, _currentYaw, 0f);
        Vector3 rightXZ = yawRotation * Vector3.right;
        Vector3 forwardXZ = yawRotation * Vector3.forward;

        return (rightXZ * circularInput.x + forwardXZ * circularInput.y) * maxRadius;
    }
    private Vector3 CalculateLockOnOffset(Transform enemyTarget)
    {
        if (_playerTarget == null || enemyTarget == null)
            return Vector3.zero;

        Vector3 toEnemy = enemyTarget.position - _playerTarget.position;
        toEnemy.y = 0f;

        Vector3 weightedOffset = toEnemy * _lockOnMidpointWeight;
        return Vector3.ClampMagnitude(weightedOffset, _maxLockOnOffset);
    }
    #endregion
    #region Rotación en Eje Y (Yaw)
    private void UpdateYawRotation()
    {
        _currentYaw = Mathf.SmoothDampAngle(_currentYaw, _targetYaw, ref _yawVelocity, _activeYawSmoothTime);
        _cinemachineCamera.transform.rotation = Quaternion.Euler(_fixedPitch, _currentYaw, 0f);
    }
    public void SetYawAngle(float targetYawAngle, float customSmoothTime = -1f)
    {
        _targetYaw = Mathf.Repeat(targetYawAngle, 360f);
        _activeYawSmoothTime = customSmoothTime > 0f ? customSmoothTime : _defaultYawSmoothTime;
        OnYawChanged?.Invoke(_targetYaw);
    }
    public void RotateYawBy(float deltaDegrees, float customSmoothTime = -1f)
    {
        SetYawAngle(_targetYaw + deltaDegrees, customSmoothTime);
    }
    public void ResetYawAngle(float customSmoothTime = -1f)
    {
        SetYawAngle(_initialYaw, customSmoothTime);
    }
    #endregion
    #region Tamaño Ortográfico (Zoom)
    private void UpdateOrthographicSize()
    {
        _currentOrthoSize = Mathf.SmoothDamp(_currentOrthoSize, _targetOrthoSize, ref _orthoVelocity, _activeOrthoSmoothTime);

        LensSettings lens = _cinemachineCamera.Lens;
        if (!Mathf.Approximately(lens.OrthographicSize, _currentOrthoSize))
        {
            lens.OrthographicSize = _currentOrthoSize;
            _cinemachineCamera.Lens = lens;
        }
    }
    public void SetOrthographicSize(float targetSize, float customSmoothTime = -1f)
    {
        _targetOrthoSize = Mathf.Clamp(targetSize, _minOrthoSize, _maxOrthoSize);
        _activeOrthoSmoothTime = customSmoothTime > 0f ? customSmoothTime : _defaultOrthoSmoothTime;
    }
    public void AddOrthographicSize(float deltaSize, float customSmoothTime = -1f)
    {
        SetOrthographicSize(_targetOrthoSize + deltaSize, customSmoothTime);
    }
    public void ResetOrthographicSize(float customSmoothTime = -1f)
    {
        SetOrthographicSize(_initialOrthoSize, customSmoothTime);
    }
    #endregion
    #region Confiner 3D de Habitación
    public void SetConfinerBoundingVolume(Collider boundingVolume, float slowingDistance = -1f)
    {
        if (_confiner3D == null && _cinemachineCamera != null)
        {
            _confiner3D = _cinemachineCamera.GetComponent<CinemachineConfiner3D>();
        }

        if (_confiner3D == null)
        {
            Debug.LogWarning("[IsometricCameraManager] No se encontró CinemachineConfiner3D en la CinemachineCamera.");
            return;
        }

        _confiner3D.BoundingVolume = boundingVolume;
        _confiner3D.SlowingDistance = slowingDistance >= 0f ? slowingDistance : _defaultConfinerSlowingDistance;
        _confiner3D.enabled = (boundingVolume != null);
    }
    public void ClearConfinerBoundingVolume()
    {
        if (_confiner3D == null) return;

        _confiner3D.BoundingVolume = null;
        _confiner3D.enabled = false;
    }
    #endregion
    #region Damping Temporal
    public void SetTemporaryDamping(Vector3 temporaryDamping, float duration = 0f)
    {
        if (_tempDampingCoroutine != null)
        {
            StopCoroutine(_tempDampingCoroutine);
            _tempDampingCoroutine = null;
        }

        ApplyDampingInternal(temporaryDamping);

        if (duration > 0f)
        {
            _tempDampingCoroutine = StartCoroutine(RestoreDampingAfterDelay(duration));
        }
    }
    public void ResetDamping()
    {
        if (_tempDampingCoroutine != null)
        {
            StopCoroutine(_tempDampingCoroutine);
            _tempDampingCoroutine = null;
        }

        ApplyDampingInternal(_defaultDamping);
    }
    private void ApplyDampingInternal(Vector3 damping)
    {
        if (_positionComposer != null)
        {
            _positionComposer.Damping = damping;
        }
        else if (_followComponent != null)
        {
            _followComponent.TrackerSettings.PositionDamping = damping;
        }
    }
    private IEnumerator RestoreDampingAfterDelay(float duration)
    {
        yield return new WaitForSeconds(duration);
        _tempDampingCoroutine = null;
        ApplyDampingInternal(_defaultDamping);
    }
    #endregion
    #region Tracking Target Temporal con Ease y Spline
    public void SetTemporaryTrackingTarget(
        Transform newTarget,
        float duration = 0f,
        Vector3 worldOffset = default,
        bool useCustomDamping = false,
        Vector3 customDamping = default,
        float customTransitionDuration = -1f,
        LeanTweenType? customEase = null,
        SplineContainer transitionSpline = null,
        bool reverseSplineOnExit = true)
    {
        if (newTarget == null)
        {
            ClearTemporaryTrackingTarget(customTransitionDuration, customEase);
            return;
        }

        if (_tempTargetCoroutine != null)
        {
            StopCoroutine(_tempTargetCoroutine);
            _tempTargetCoroutine = null;
        }

        _overrideTrackingTarget = newTarget;
        _overrideTargetOffset = worldOffset;
        _currentWorldOffset = worldOffset;
        _offsetVelocity = Vector3.zero;

        bool hasValidSpline = IsSplineValid(transitionSpline);
        _activeOverrideSpline = hasValidSpline ? transitionSpline : null;
        _reverseActiveSplineOnExit = reverseSplineOnExit;

        if (useCustomDamping)
        {
            _hasTargetLinkedDamping = true;
            SetTemporaryDamping(customDamping, 0f);
        }

        float fallbackDuration = hasValidSpline ? _defaultSplineTransitionDuration : _defaultTargetTransitionDuration;
        float transitionTime = customTransitionDuration >= 0f ? customTransitionDuration : fallbackDuration;
        LeanTweenType easeToUse = customEase ?? _targetEnterEase;

        StartProxyEaseTransition(
            transitionTime,
            easeToUse,
            spline: _activeOverrideSpline,
            reverseSpline: false
        );

        EvaluateCameraState();

        if (duration > 0f)
        {
            _tempTargetCoroutine = StartCoroutine(ClearTemporaryTargetAfterDelay(duration, customTransitionDuration, customEase));
        }
    }
    public void ClearTemporaryTrackingTarget(
        float customTransitionDuration = -1f,
        LeanTweenType? customEase = null,
        SplineContainer exitSpline = null)
    {
        if (_tempTargetCoroutine != null)
        {
            StopCoroutine(_tempTargetCoroutine);
            _tempTargetCoroutine = null;
        }

        SplineContainer splineToUseOnExit = null;
        bool shouldReverse = false;

        if (IsSplineValid(exitSpline))
        {
            splineToUseOnExit = exitSpline;
            shouldReverse = false;
        }
        else if (_reverseActiveSplineOnExit && IsSplineValid(_activeOverrideSpline))
        {
            splineToUseOnExit = _activeOverrideSpline;
            shouldReverse = true;
        }

        _activeOverrideSpline = null;
        _reverseActiveSplineOnExit = true;

        _overrideTrackingTarget = null;
        _overrideTargetOffset = Vector3.zero;
        _currentWorldOffset = Vector3.zero;
        _offsetVelocity = Vector3.zero;

        if (_hasTargetLinkedDamping)
        {
            _hasTargetLinkedDamping = false;
            ResetDamping();
        }

        float fallbackDuration = splineToUseOnExit != null ? _defaultSplineTransitionDuration : _defaultTargetTransitionDuration;
        float transitionTime = customTransitionDuration >= 0f ? customTransitionDuration : fallbackDuration;
        LeanTweenType easeToUse = customEase ?? _targetExitEase;

        StartProxyEaseTransition(
            transitionTime,
            easeToUse,
            spline: splineToUseOnExit,
            reverseSpline: shouldReverse
        );

        EvaluateCameraState();
    }
    private void StartProxyEaseTransition(
        float duration,
        LeanTweenType easeType,
        SplineContainer spline = null,
        bool reverseSpline = false)
    {
        CancelProxyEaseTransition();

        if (_followProxy == null || duration <= 0f)
        {
            _isTransitioningTarget = false;
            _targetTransitionAlpha = 1f;
            return;
        }

        _transitionStartProxyPos = _followProxy.position;
        _activeTransitionSpline = IsSplineValid(spline) ? spline : null;
        _isTransitionSplineReversed = reverseSpline;
        _isTransitioningTarget = true;
        _targetTransitionAlpha = 0f;

        _targetTweenId = LeanTween.value(gameObject, 0f, 1f, duration)
            .setEase(easeType)
            .setIgnoreTimeScale(true)
            .setOnUpdate(alpha =>
            {
                _targetTransitionAlpha = alpha;
            })
            .setOnComplete(() =>
            {
                _targetTransitionAlpha = 1f;
                _isTransitioningTarget = false;
                _activeTransitionSpline = null;
                _isTransitionSplineReversed = false;
                _targetTweenId = -1;
            })
            .id;
    }
    private void CancelProxyEaseTransition()
    {
        if (_targetTweenId != -1)
        {
            LeanTween.cancel(_targetTweenId);
            _targetTweenId = -1;
        }

        _isTransitioningTarget = false;
        _targetTransitionAlpha = 1f;
        _activeTransitionSpline = null;
        _isTransitionSplineReversed = false;
    }
    private IEnumerator ClearTemporaryTargetAfterDelay(float duration, float customTransitionDuration, LeanTweenType? customEase)
    {
        yield return new WaitForSeconds(duration);
        _tempTargetCoroutine = null;
        ClearTemporaryTrackingTarget(customTransitionDuration, customEase);
    }
    #endregion
}