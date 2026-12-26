using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;

[Serializable]
public struct EntityHealthEvent
{
    public UnityEvent OnHealthReached;
    public float requiredHealth;
}

[RequireComponent(typeof(Health))]
public class BreakableObject : MonoBehaviour
{
    public event Action OnObjectShattered;

    private struct PlayerDashTracker
    {
        public PlayerFSM fsm;
        public CharacterController controller;
    }

    [Header("Modularidad de Rotura")]
    [Tooltip("Permite activar o desactivar si el objeto puede romperse (ej: se desactiva mientras un cofre se está abriendo).")]
    [SerializeField] private bool _isBreakable = true;
    [SerializeField] private bool _canBeBrokenByAttack = true;
    [SerializeField] private bool _canBeBrokenByDash = false;
    [SerializeField] private float _dashDamageAmount = 999f;
    [Tooltip("Margen extra de contacto (en metros) para detectar al CharacterController pegado a un collider sólido al hacer Dash.")]
    [SerializeField] private float _dashContactMargin = 0.12f;
    [SerializeField] private bool _ES_MADERA = true;
    [Tooltip("Aplica un micro-shake de cámara sutil al romper este objeto (más marcado si es de piedra).")]
    [SerializeField] private bool _shakeCameraOnBreak = true;

    [Header("Eventos por Umbral de Vida")]
    [SerializeField] private EntityHealthEvent[] _objectEvents;

    [Header("Piezas Mesh y Físicas de Destrucción")]
    [Tooltip("Opcional: Malla intacta que se ocultará al romperse (si usas un modelo entero + piezas aparte).")]
    [SerializeField] private GameObject _intactVisual;
    [Tooltip("Opcional: Contenedor padre de las piezas fracturadas que se activará al romperse.")]
    [SerializeField] private GameObject _fracturedContainer;
    [Tooltip("Array de piezas mesh que recibirán Rigidbody y Collider al romperse.")]
    [SerializeField] private Renderer[] _meshPieces;

    [Header("Fuerza de Explosión y Colisiones")]
    [SerializeField] private float _explosionForce = 3.5f;
    [SerializeField] private float _explosionRadius = 1.5f;
    [SerializeField] private float _upwardModifier = 0.45f;
    [SerializeField] private float _pieceMass = 0.4f;
    [Header("Físicas Pesadas (Anti-Cartoon)")]
    [Tooltip("Usa velocidades controladas, fricción alta, rebote mínimo, rotación limitada y gravedad extra para dar peso real.")]
    [SerializeField] private bool _useHeavyGroundedPhysics = true;
    [Range(1f, 3.5f)][SerializeField] private float _woodGravityMultiplier = 1.55f;
    [Range(1f, 3.5f)][SerializeField] private float _stoneGravityMultiplier = 2.15f;
    [SerializeField] private float _woodMaxHorizontalSpeed = 2.1f;
    [SerializeField] private float _woodMaxUpwardSpeed = 0.95f;
    [SerializeField] private float _stoneMaxHorizontalSpeed = 1.15f;
    [SerializeField] private float _stoneMaxUpwardSpeed = 0.45f;
    [SerializeField] private float _woodMaxAngularSpeed = 2.8f;
    [SerializeField] private float _stoneMaxAngularSpeed = 1.35f;
    [Tooltip("Modo de detección de colisión de las piezas rotas. ContinuousSpeculative es más barato que ContinuousDynamic y evita traspasar suelos.")]
    [SerializeField] private CollisionDetectionMode _pieceCollisionMode = CollisionDetectionMode.ContinuousSpeculative;
    [Tooltip("Desactiva las sombras de las piezas fracturadas al romperse para ahorrar draw calls durante la explosión.")]
    [SerializeField] private bool _disablePieceShadowsOnBreak = true;
    [Tooltip("Ignora colisiones entre piezas hermanas. Se omite automáticamente en objetos con demasiadas piezas para evitar picos O(N²).")]
    [SerializeField] private bool _ignoreSiblingCollisions = true;
    [Min(0)][SerializeField] private int _maxSiblingIgnoreCount = 48;
    [Tooltip("Capas que las piezas rotas ignorarán (ej: Player, Ignore) para no bloquear el paso.")]
    [SerializeField] private LayerMask _piecesExcludeLayers;

    [Header("Efectos Visuales (VFX Humo/Polvo por Pieza)")]
    [Tooltip("Prefab del ParticleSystem (ej: VFX_SmokeDust). El script leerá su 'Duration' configurada en el Inspector.")]
    [SerializeField] private ParticleSystem _smokeVfxPrefab;
    [Tooltip("Cantidad máxima de sistemas de partículas de humo creados al romper un objeto (evita spikes en objetos con decenas/cientos de piezas).")]
    [Min(1)][SerializeField] private int _maxSmokeVfxPerShatter = 3;
    [Tooltip("Desplazamiento respecto al centro (bounds.center) de cada pieza mesh.")]
    [SerializeField] private Vector3 _vfxSpawnOffset = Vector3.zero;
    [Tooltip("Si está activo, ajusta automáticamente el retraso de desaparición de los meshes para que acaben al mismo tiempo que la Duration del ParticleSystem.")]
    [SerializeField] private bool _syncFadeWithVfxDuration = true;

    [Header("Desaparición de Piezas por Alpha (LeanTween)")]
    [Tooltip("Segundos que las piezas permanecen en el suelo con físicas antes de empezar a desvanecerse (si no se sincroniza con el VFX).")]
    [SerializeField] private float _delayBeforeFade = 2.0f;
    [Tooltip("Duración en segundos del desvanecimiento de Alpha hasta desaparecer.")]
    [SerializeField] private float _fadeDuration = 0.45f;
    [SerializeField] private LeanTweenType _fadeEaseType = LeanTweenType.easeInQuad;
    [Header("Reaparición al Purificar")]
    [Tooltip("Si está activo, el objeto se rearmará al purificarse (los cofres nunca se rearman).")]
    [SerializeField] private bool _resetOnPurify = true;

    private struct PieceInitialState
    {
        public Renderer renderer;
        public GameObject gameObject;
        public Transform transform;
        public Vector3 localPosition;
        public Quaternion localRotation;
        public Vector3 localScale;
        public bool initialActive;
        public Material[] initialSharedMaterials;
        public ShadowCastingMode initialShadowCastingMode;
        public bool hadInitialCollider;
        public bool initialColliderEnabled;
        public bool hadInitialRigidbody;
    }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int MainColorId = Shader.PropertyToID("_MainColor");
    private static readonly int AlphaFloatId = Shader.PropertyToID("_Alpha");
    private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
    private static readonly int BlendId = Shader.PropertyToID("_Blend");
    private static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");
    private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
    private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
    private static readonly int SrcBlendAlphaId = Shader.PropertyToID("_SrcBlendAlpha");
    private static readonly int DstBlendAlphaId = Shader.PropertyToID("_DstBlendAlpha");
    private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
    private static readonly List<PlayerDashTracker> _cachedPlayers = new();
    private static int _lastPlayerCacheFrame = -1;
    private static PhysicsMaterial s_WoodDebrisMaterial;
    private static PhysicsMaterial s_StoneDebrisMaterial;

    private sealed class HeavyDebrisGravityDriver : MonoBehaviour
    {
        private Rigidbody[] _bodies;
        private Vector3 _extraGravity;

        public void Initialize(Rigidbody[] bodies, float gravityMultiplier)
        {
            _bodies = bodies;
            _extraGravity = Physics.gravity * Mathf.Max(0f, gravityMultiplier - 1f);
            enabled = _bodies != null && _bodies.Length > 0 && _extraGravity.sqrMagnitude > 0.001f;
        }

        private void FixedUpdate()
        {
            if (_bodies == null)
            {
                enabled = false;
                return;
            }

            bool anyAwake = false;
            for (int i = 0; i < _bodies.Length; i++)
            {
                Rigidbody rb = _bodies[i];
                if (rb == null || rb.isKinematic || !rb.gameObject.activeInHierarchy) continue;
                if (rb.IsSleeping()) continue;

                rb.AddForce(_extraGravity, ForceMode.Acceleration);
                anyAwake = true;
            }

            if (!anyAwake)
                enabled = false;
        }
    }

    private static PhysicsMaterial GetDebrisPhysicsMaterial(bool isWood)
    {
        if (isWood)
        {
            if (s_WoodDebrisMaterial == null)
            {
                s_WoodDebrisMaterial = new PhysicsMaterial("Debris_Wood")
                {
                    bounciness = 0.04f,
                    dynamicFriction = 0.82f,
                    staticFriction = 0.9f,
                    bounceCombine = PhysicsMaterialCombine.Minimum,
                    frictionCombine = PhysicsMaterialCombine.Maximum
                };
            }
            return s_WoodDebrisMaterial;
        }

        if (s_StoneDebrisMaterial == null)
        {
            s_StoneDebrisMaterial = new PhysicsMaterial("Debris_Stone")
            {
                bounciness = 0.015f,
                dynamicFriction = 0.92f,
                staticFriction = 0.96f,
                bounceCombine = PhysicsMaterialCombine.Minimum,
                frictionCombine = PhysicsMaterialCombine.Maximum
            };
        }
        return s_StoneDebrisMaterial;
    }
    private Health _health;
    private bool[] _eventTriggeredState;
    private bool _isBroken;
    private PlayerFSM _overlappingPlayer;
    private readonly List<Collider> _intactColliders = new();
    private readonly List<Collider> _spawnedPieceColliders = new();
    private readonly List<int> _activeTweenIds = new();
    private readonly List<Material> _instancedMaterials = new();
    private readonly List<ParticleSystem> _activeVfxInstances = new();
    private PieceInitialState[] _pieceInitialStates;
    private bool[] _intactColliderInitialEnabled;
    private bool _initialIntactVisualActive;
    private bool _initialFracturedContainerActive;
    private bool _initialRootActive;
    private bool _hasCapturedInitialState;

    public bool IsBreakable
    {
        get => _isBreakable;
        set
        {
            _isBreakable = value;
            if (!_isBreakable)
            {
                _overlappingPlayer = null;
            }
        }
    }
    public bool IsBroken => _isBroken;

    public static bool TryBreakFromProjectile(Collider hit, float projectileDamage)
    {
        if (hit == null) return false;
        BreakableObject breakable = hit.GetComponentInParent<BreakableObject>();
        return breakable != null && breakable.BreakByProjectile(projectileDamage);
    }

    public bool BreakByProjectile(float projectileDamage = 0f)
    {
        if (!_isBreakable || !_canBeBrokenByAttack || _isBroken)
            return false;

        if (_health != null)
        {
            float lethalDamage = Mathf.Max(projectileDamage, (_health.CurrentHealth * (1f + (_health.Defense / 100f))) + 1f);
            return _health.TakeDamage(lethalDamage);
        }

        ShatterObject();
        return true;
    }
    private void Awake()
    {
        _health = GetComponent<Health>();

        if (_objectEvents != null)
        {
            _eventTriggeredState = new bool[_objectEvents.Length];
        }

        if (_health != null)
        {
            if (_canBeBrokenByAttack)
                _health.OnHealthChanged += CheckHealthThresholds;

            _health.OnDeath += HandleDeath;
        }

        CacheIntactColliders();
        CaptureInitialState();
    }
    private void Start()
    {
        RefreshPlayerCacheIfNeeded();
    }
    private void Update()
    {
        if (!_isBreakable || !_canBeBrokenByDash || _isBroken) return;

        if (_overlappingPlayer != null && _overlappingPlayer.CurrentState == PlayerState.Dodging)
        {
            BreakByDash();
            return;
        }

        CheckCharacterControllerDashContact();
    }
    private void OnDestroy()
    {
        if (_health != null)
        {
            _health.OnHealthChanged -= CheckHealthThresholds;
            _health.OnDeath -= HandleDeath;
        }

        for (int i = 0; i < _activeTweenIds.Count; i++)
        {
            LeanTween.cancel(_activeTweenIds[i]);
        }
        _activeTweenIds.Clear();

        CleanupActiveBreakEffects(destroyVfxImmediately: true);
    }

    private void CaptureInitialState()
    {
        if (_hasCapturedInitialState) return;
        _hasCapturedInitialState = true;

        _initialRootActive = gameObject.activeSelf;
        _initialIntactVisualActive = _intactVisual == null || _intactVisual.activeSelf;
        _initialFracturedContainerActive = _fracturedContainer != null && _fracturedContainer.activeSelf;

        _intactColliderInitialEnabled = new bool[_intactColliders.Count];
        for (int i = 0; i < _intactColliders.Count; i++)
        {
            _intactColliderInitialEnabled[i] = _intactColliders[i] == null || _intactColliders[i].enabled;
        }

        if (_meshPieces != null && _meshPieces.Length > 0)
        {
            _pieceInitialStates = new PieceInitialState[_meshPieces.Length];
            for (int i = 0; i < _meshPieces.Length; i++)
            {
                Renderer r = _meshPieces[i];
                if (r == null) continue;

                Transform t = r.transform;
                Collider existingCol = r.GetComponent<Collider>();
                _pieceInitialStates[i] = new PieceInitialState
                {
                    renderer = r,
                    gameObject = r.gameObject,
                    transform = t,
                    localPosition = t.localPosition,
                    localRotation = t.localRotation,
                    localScale = t.localScale,
                    initialActive = r.gameObject.activeSelf,
                    initialSharedMaterials = r.sharedMaterials,
                    initialShadowCastingMode = r.shadowCastingMode,
                    hadInitialCollider = existingCol != null,
                    initialColliderEnabled = existingCol != null && existingCol.enabled,
                    hadInitialRigidbody = r.GetComponent<Rigidbody>() != null
                };
            }
        }
    }

    private void CleanupActiveBreakEffects(bool destroyVfxImmediately)
    {
        for (int i = 0; i < _activeTweenIds.Count; i++)
        {
            LeanTween.cancel(_activeTweenIds[i]);
        }
        _activeTweenIds.Clear();

        for (int i = 0; i < _instancedMaterials.Count; i++)
        {
            if (_instancedMaterials[i] != null)
                Destroy(_instancedMaterials[i]);
        }
        _instancedMaterials.Clear();

        if (destroyVfxImmediately)
        {
            for (int i = 0; i < _activeVfxInstances.Count; i++)
            {
                if (_activeVfxInstances[i] != null)
                    Destroy(_activeVfxInstances[i].gameObject);
            }
            _activeVfxInstances.Clear();
        }
    }

    public static void ResetAllBreakablesForPurify()
    {
        BreakableObject[] breakables = FindObjectsByType<BreakableObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < breakables.Length; i++)
        {
            if (breakables[i] != null)
                breakables[i].ResetBreakable();
        }
    }

    public void ResetBreakable()
    {
        if (!_resetOnPurify || GetComponent<ChestController>() != null)
            return;

        if (!_hasCapturedInitialState)
        {
            CacheIntactColliders();
            CaptureInitialState();
        }

        if (!_isBroken && _health != null && _health.CurrentHealth >= _health.MaxHealth)
            return;

        CleanupActiveBreakEffects(destroyVfxImmediately: true);

        _isBroken = false;
        _overlappingPlayer = null;
        _spawnedPieceColliders.Clear();

        if (_eventTriggeredState != null)
        {
            for (int i = 0; i < _eventTriggeredState.Length; i++)
                _eventTriggeredState[i] = false;
        }

        if (TryGetComponent(out HeavyDebrisGravityDriver oldDriver))
            Destroy(oldDriver);

        if (_pieceInitialStates != null)
        {
            for (int i = 0; i < _pieceInitialStates.Length; i++)
            {
                PieceInitialState state = _pieceInitialStates[i];
                if (state.gameObject == null) continue;

                if (!state.hadInitialRigidbody && state.gameObject.TryGetComponent(out Rigidbody addedRb))
                    Destroy(addedRb);

                if (!state.hadInitialCollider && state.gameObject.TryGetComponent(out Collider addedCol))
                    Destroy(addedCol);
                else if (state.hadInitialCollider && state.gameObject.TryGetComponent(out Collider origCol))
                    origCol.enabled = state.initialColliderEnabled;

                state.transform.SetLocalPositionAndRotation(state.localPosition, state.localRotation);
                state.transform.localScale = state.localScale;

                if (state.renderer != null && state.initialSharedMaterials != null)
                {
                    state.renderer.sharedMaterials = state.initialSharedMaterials;
                    state.renderer.shadowCastingMode = state.initialShadowCastingMode;
                }

                state.gameObject.SetActive(state.initialActive);
            }
        }

        if (_fracturedContainer != null)
            _fracturedContainer.SetActive(_initialFracturedContainerActive);

        if (_intactVisual != null)
            _intactVisual.SetActive(_initialIntactVisualActive);

        for (int i = 0; i < _intactColliders.Count; i++)
        {
            if (_intactColliders[i] != null)
            {
                bool enabledState = _intactColliderInitialEnabled != null && i < _intactColliderInitialEnabled.Length
                    ? _intactColliderInitialEnabled[i]
                    : true;
                _intactColliders[i].enabled = enabledState;
            }
        }

        if (_initialRootActive && !gameObject.activeSelf)
            gameObject.SetActive(true);

        if (_health != null)
            _health.ResetHealth();
    }
    private void CacheIntactColliders()
    {
        _intactColliders.Clear();

        Collider[] rootCols = GetComponents<Collider>();
        for (int i = 0; i < rootCols.Length; i++)
        {
            if (rootCols[i] != null && !_intactColliders.Contains(rootCols[i]))
                _intactColliders.Add(rootCols[i]);
        }

        if (_intactVisual != null)
        {
            Collider[] childCols = _intactVisual.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < childCols.Length; i++)
            {
                if (childCols[i] != null && !_intactColliders.Contains(childCols[i]))
                    _intactColliders.Add(childCols[i]);
            }
        }
    }
    private static void RefreshPlayerCacheIfNeeded()
    {
        bool hasInvalidEntry = false;
        for (int i = 0; i < _cachedPlayers.Count; i++)
        {
            if (_cachedPlayers[i].fsm == null)
            {
                hasInvalidEntry = true;
                break;
            }
        }

        if (_cachedPlayers.Count > 0 && !hasInvalidEntry) return;
        if (_lastPlayerCacheFrame == Time.frameCount) return;

        _lastPlayerCacheFrame = Time.frameCount;
        _cachedPlayers.Clear();

        PlayerFSM[] foundPlayers = FindObjectsByType<PlayerFSM>(FindObjectsSortMode.None);
        for (int i = 0; i < foundPlayers.Length; i++)
        {
            PlayerFSM fsm = foundPlayers[i];
            if (fsm == null) continue;

            _cachedPlayers.Add(new PlayerDashTracker
            {
                fsm = fsm,
                controller = fsm.GetComponent<CharacterController>()
            });
        }
    }
    private void CheckCharacterControllerDashContact()
    {
        if (_intactColliders.Count == 0) return;

        RefreshPlayerCacheIfNeeded();

        for (int p = 0; p < _cachedPlayers.Count; p++)
        {
            PlayerDashTracker tracker = _cachedPlayers[p];
            if (tracker.fsm == null || !tracker.fsm.gameObject.activeInHierarchy) continue;
            if (tracker.fsm.CurrentState != PlayerState.Dodging) continue;

            if (tracker.controller != null && tracker.controller.enabled)
            {
                if (IsCharacterControllerTouchingIntactColliders(tracker.controller))
                {
                    BreakByDash();
                    return;
                }
            }
        }
    }
    private bool IsCharacterControllerTouchingIntactColliders(CharacterController cc)
    {
        Transform ccTransform = cc.transform;
        Vector3 lossyScale = ccTransform.lossyScale;

        float horizontalScale = Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.z));
        float verticalScale = Mathf.Abs(lossyScale.y);

        float worldRadius = cc.radius * horizontalScale;
        float worldHalfHeight = Mathf.Max(cc.height * 0.5f * verticalScale, worldRadius);
        float segmentOffset = Mathf.Max(0f, worldHalfHeight - worldRadius);

        Vector3 worldCenter = ccTransform.TransformPoint(cc.center);
        Vector3 upAxis = ccTransform.up * segmentOffset;
        Vector3 topPoint = worldCenter + upAxis;
        Vector3 bottomPoint = worldCenter - upAxis;

        float maxContactDistance = worldRadius + cc.skinWidth + _dashContactMargin;
        float maxContactDistSqr = maxContactDistance * maxContactDistance;

        for (int i = 0; i < _intactColliders.Count; i++)
        {
            Collider col = _intactColliders[i];
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;

            Bounds expandedBounds = col.bounds;
            expandedBounds.Expand(maxContactDistance * 2f);
            if (!expandedBounds.Contains(worldCenter)) continue;

            Vector3 closestCenter = GetClosestPointOnCollider(col, worldCenter);
            if ((closestCenter - worldCenter).sqrMagnitude <= maxContactDistSqr)
                return true;

            Vector3 closestBottom = GetClosestPointOnCollider(col, bottomPoint);
            if ((closestBottom - bottomPoint).sqrMagnitude <= maxContactDistSqr)
                return true;

            Vector3 closestTop = GetClosestPointOnCollider(col, topPoint);
            if ((closestTop - topPoint).sqrMagnitude <= maxContactDistSqr)
                return true;
        }

        return false;
    }
    private static Vector3 GetClosestPointOnCollider(Collider col, Vector3 point)
    {
        if (col is BoxCollider || col is SphereCollider || col is CapsuleCollider ||
            (col is MeshCollider meshCol && meshCol.convex))
        {
            return col.ClosestPoint(point);
        }

        return col.bounds.ClosestPoint(point);
    }
    [ContextMenu("Auto-Detectar Piezas Mesh en Hijos")]
    private void AutoDetectMeshPieces()
    {
        if (_fracturedContainer != null)
            _meshPieces = _fracturedContainer.GetComponentsInChildren<Renderer>(true);
        else
            _meshPieces = GetComponentsInChildren<Renderer>(true);
    }
    private void CheckHealthThresholds()
    {
        if (!_isBreakable || !_canBeBrokenByAttack || _objectEvents == null) return;

        for (int i = 0; i < _objectEvents.Length; i++)
        {
            if (_eventTriggeredState[i]) continue;

            if (_health.CurrentHealth <= _objectEvents[i].requiredHealth)
            {
                _eventTriggeredState[i] = true;
                _objectEvents[i].OnHealthReached?.Invoke();
            }
        }
    }
    private void HandleDeath()
    {
        if (!_isBreakable) return;
        ShatterObject();
    }
    private void OnCollisionEnter(Collision collision)
    {
        RegisterAndTryDash(collision.gameObject);
    }
    private void OnCollisionStay(Collision collision)
    {
        TryBreakByDash(collision.gameObject);
    }
    private void OnCollisionExit(Collision collision)
    {
        ClearOverlappingPlayer(collision.gameObject);
    }
    private void OnTriggerEnter(Collider other)
    {
        RegisterAndTryDash(other.gameObject);
    }
    private void OnTriggerStay(Collider other)
    {
        TryBreakByDash(other.gameObject);
    }
    private void OnTriggerExit(Collider other)
    {
        ClearOverlappingPlayer(other.gameObject);
    }
    private void RegisterAndTryDash(GameObject hitObject)
    {
        if (!_isBreakable || !_canBeBrokenByDash || _isBroken) return;

        PlayerFSM playerFSM = hitObject.GetComponentInParent<PlayerFSM>();
        if (playerFSM != null)
        {
            _overlappingPlayer = playerFSM;

            if (_overlappingPlayer.CurrentState == PlayerState.Dodging)
            {
                BreakByDash();
            }
        }
    }
    public void TryBreakByDash(GameObject hitObject)
    {
        if (!_isBreakable || !_canBeBrokenByDash || _isBroken || hitObject == null) return;

        PlayerFSM playerFSM = hitObject.GetComponentInParent<PlayerFSM>();
        if (playerFSM != null)
        {
            _overlappingPlayer = playerFSM;

            if (playerFSM.CurrentState == PlayerState.Dodging)
            {
                BreakByDash();
            }
        }
    }
    private void ClearOverlappingPlayer(GameObject exitObject)
    {
        if (_overlappingPlayer == null) return;

        PlayerFSM playerFSM = exitObject.GetComponentInParent<PlayerFSM>();
        if (playerFSM != null && playerFSM == _overlappingPlayer)
        {
            _overlappingPlayer = null;
        }
    }
    private void BreakByDash()
    {
        if (!_isBreakable || _isBroken) return;
        _overlappingPlayer = null;

        if (_health != null && _canBeBrokenByAttack)
        {
            _health.TakeDamage(_dashDamageAmount);
        }
        else
        {
            if (_objectEvents != null)
            {
                for (int i = 0; i < _objectEvents.Length; i++)
                {
                    if (!_eventTriggeredState[i])
                    {
                        _eventTriggeredState[i] = true;
                        _objectEvents[i].OnHealthReached?.Invoke();
                    }
                }
            }
            ShatterObject();
        }
    }
    private void ShatterObject()
    {
        if (_isBroken || !_isBreakable) return;
        _isBroken = true;
        _overlappingPlayer = null;

        AudioManager.Instance.PlayPlayerAttackConnect();

        if (_ES_MADERA)
            AudioManager.Instance.PlayWoodenPropNoisy();
        else
            AudioManager.Instance.PlayStoneBreak();

        if (_shakeCameraOnBreak && CameraShakeManager.Instance != null)
            CameraShakeManager.Instance.ShakeBreakable(_ES_MADERA);

        for (int i = 0; i < _intactColliders.Count; i++)
        {
            if (_intactColliders[i] != null)
                _intactColliders[i].enabled = false;
        }

        if (_intactVisual != null)
        {
            _intactVisual.SetActive(false);
        }

        if (_fracturedContainer != null)
        {
            _fracturedContainer.SetActive(true);
        }

        OnObjectShattered?.Invoke();

        if (_meshPieces == null || _meshPieces.Length == 0)
        {
            SpawnBreakVfxAt(transform.position + _vfxSpawnOffset, null);
            gameObject.SetActive(false);
            return;
        }

        float effectiveDelayBeforeFade = _delayBeforeFade;
        if (_syncFadeWithVfxDuration && _smokeVfxPrefab != null)
        {
            float manualVfxDuration = _smokeVfxPrefab.main.duration;
            effectiveDelayBeforeFade = Mathf.Max(0f, manualVfxDuration - _fadeDuration);
        }

        RefreshPlayerCacheIfNeeded();
        _spawnedPieceColliders.Clear();

        CollisionDetectionMode effectiveCollisionMode = _pieceCollisionMode == CollisionDetectionMode.Discrete
            ? CollisionDetectionMode.ContinuousSpeculative
            : _pieceCollisionMode;

        Vector3 explosionOrigin = transform.position;
        int validPieceCount = 0;
        for (int i = 0; i < _meshPieces.Length; i++)
        {
            if (_meshPieces[i] != null)
                validPieceCount++;
        }

        if (validPieceCount == 0)
        {
            SpawnBreakVfxAt(explosionOrigin + _vfxSpawnOffset, null);
            gameObject.SetActive(false);
            return;
        }

        int vfxBudget = _smokeVfxPrefab != null ? Mathf.Min(_maxSmokeVfxPerShatter, validPieceCount) : 0;
        int vfxStride = vfxBudget > 0 ? Mathf.Max(1, validPieceCount / vfxBudget) : int.MaxValue;
        int spawnedVfxCount = 0;
        int processedValidIndex = 0;

        // Reutiliza 1 clon de material por cada sharedMaterial único en lugar de clonar 1 por pieza.
        Dictionary<Material, Material> sharedFadeMap = new();
        List<Material> fadeMaterialsList = new();
        List<GameObject> activePieceObjects = new(validPieceCount);
        List<Rigidbody> spawnedBodies = _useHeavyGroundedPhysics ? new(validPieceCount) : null;
        List<ParticleSystem> spawnedVfxList = vfxBudget > 0 ? new(vfxBudget) : null;
        PhysicsMaterial debrisMaterial = _useHeavyGroundedPhysics ? GetDebrisPhysicsMaterial(_ES_MADERA) : null;

        for (int i = 0; i < _meshPieces.Length; i++)
        {
            Renderer pieceRenderer = _meshPieces[i];
            if (pieceRenderer == null) continue;

            GameObject pieceObj = pieceRenderer.gameObject;
            pieceObj.SetActive(true);
            activePieceObjects.Add(pieceObj);

            if (_disablePieceShadowsOnBreak)
                pieceRenderer.shadowCastingMode = ShadowCastingMode.Off;

            if (spawnedVfxCount < vfxBudget && (processedValidIndex % vfxStride == 0))
            {
                Vector3 pieceCenter = pieceRenderer.bounds.extents != Vector3.zero
                    ? pieceRenderer.bounds.center
                    : pieceObj.transform.position;

                ParticleSystem pieceVfx = SpawnBreakVfxAt(pieceCenter + _vfxSpawnOffset, pieceObj.transform);
                if (pieceVfx != null)
                    spawnedVfxList.Add(pieceVfx);
                spawnedVfxCount++;
            }
            processedValidIndex++;

            if (!pieceObj.TryGetComponent(out Rigidbody rb))
                rb = pieceObj.AddComponent<Rigidbody>();

            rb.isKinematic = false;
            rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.collisionDetectionMode = effectiveCollisionMode;
            rb.excludeLayers |= _piecesExcludeLayers;

            if (_useHeavyGroundedPhysics)
            {
                rb.mass = _ES_MADERA ? Mathf.Max(_pieceMass, 2.2f) : Mathf.Max(_pieceMass, 6.0f);
                rb.linearDamping = _ES_MADERA ? 0.65f : 1.15f;
                rb.angularDamping = _ES_MADERA ? 3.4f : 5.0f;
                rb.maxAngularVelocity = _ES_MADERA ? 4.2f : 2.2f;
                rb.sleepThreshold = 0.08f;
                spawnedBodies.Add(rb);
            }
            else
            {
                rb.mass = Mathf.Max(0.05f, _pieceMass);
            }

            Collider pieceCollider = SetupPieceCollider(pieceObj, pieceRenderer);
            if (pieceCollider != null)
            {
                pieceCollider.enabled = true;
                pieceCollider.excludeLayers |= _piecesExcludeLayers;
                if (debrisMaterial != null)
                    pieceCollider.sharedMaterial = debrisMaterial;
                ApplyExcludedCharacterControllerIgnores(pieceCollider);
                _spawnedPieceColliders.Add(pieceCollider);
            }

            if (_useHeavyGroundedPhysics)
            {
                ApplyHeavyCollapseVelocity(rb, pieceRenderer, explosionOrigin);
            }
            else
            {
                rb.AddExplosionForce(_explosionForce, explosionOrigin, _explosionRadius, _upwardModifier, ForceMode.Impulse);
                rb.AddTorque(UnityEngine.Random.insideUnitSphere * (_explosionForce * 0.5f), ForceMode.Impulse);
            }

            Material[] sharedMats = pieceRenderer.sharedMaterials;
            if (sharedMats != null && sharedMats.Length > 0)
            {
                Material[] mappedMats = new Material[sharedMats.Length];
                for (int m = 0; m < sharedMats.Length; m++)
                {
                    Material original = sharedMats[m];
                    if (original == null) continue;

                    if (!sharedFadeMap.TryGetValue(original, out Material fadeClone))
                    {
                        fadeClone = new Material(original);
                        sharedFadeMap.Add(original, fadeClone);
                        fadeMaterialsList.Add(fadeClone);
                        _instancedMaterials.Add(fadeClone);
                    }
                    mappedMats[m] = fadeClone;
                }
                pieceRenderer.sharedMaterials = mappedMats;
            }
        }

        if (_useHeavyGroundedPhysics && spawnedBodies != null && spawnedBodies.Count > 0)
        {
            HeavyDebrisGravityDriver driver = GetComponent<HeavyDebrisGravityDriver>();
            if (driver == null)
                driver = gameObject.AddComponent<HeavyDebrisGravityDriver>();

            float gravityMult = _ES_MADERA ? _woodGravityMultiplier : _stoneGravityMultiplier;
            driver.Initialize(spawnedBodies.ToArray(), gravityMult);
        }

        if (_ignoreSiblingCollisions && _spawnedPieceColliders.Count <= _maxSiblingIgnoreCount)
        {
            IgnoreSiblingPieceCollisions();
        }
        _spawnedPieceColliders.Clear();

        if (activePieceObjects.Count == 0)
        {
            gameObject.SetActive(false);
            return;
        }

        Material[] fadeMaterialsArray = fadeMaterialsList.ToArray();
        bool transparencyPrepared = false;

        // 1 solo LeanTween para todas las piezas del objeto roto (en vez de N tweens).
        int tweenId = LeanTween.value(gameObject, 1f, 0f, _fadeDuration)
            .setDelay(effectiveDelayBeforeFade)
            .setEase(_fadeEaseType)
            .setOnUpdate(alpha =>
            {
                if (!transparencyPrepared)
                {
                    PrepareMaterialsForFade(fadeMaterialsArray);
                    transparencyPrepared = true;
                }

                SetMaterialsAlpha(fadeMaterialsArray, alpha);
            })
            .setOnComplete(() =>
            {
                if (spawnedVfxList != null)
                {
                    for (int v = 0; v < spawnedVfxList.Count; v++)
                    {
                        if (spawnedVfxList[v] != null)
                            spawnedVfxList[v].transform.SetParent(null, true);
                    }
                }

                for (int m = 0; m < fadeMaterialsArray.Length; m++)
                {
                    Material mat = fadeMaterialsArray[m];
                    if (mat != null)
                    {
                        _instancedMaterials.Remove(mat);
                        Destroy(mat);
                    }
                }

                for (int p = 0; p < activePieceObjects.Count; p++)
                {
                    if (activePieceObjects[p] != null)
                        activePieceObjects[p].SetActive(false);
                }

                if (this != null)
                    gameObject.SetActive(false);
            })
            .id;

        _activeTweenIds.Add(tweenId);
    }
    private ParticleSystem SpawnBreakVfxAt(Vector3 spawnPosition, Transform followTarget)
    {
        if (_smokeVfxPrefab == null) return null;

        ParticleSystem vfxInstance = Instantiate(_smokeVfxPrefab, spawnPosition, Quaternion.identity);

        if (followTarget != null)
        {
            vfxInstance.transform.SetParent(followTarget, true);
        }

        ParticleSystem.MainModule main = vfxInstance.main;
        float manualDuration = main.duration;
        float residualParticleLife = main.startLifetime.constantMax + 0.15f;

        if (!vfxInstance.isPlaying)
        {
            vfxInstance.Play(true);
        }

        _activeVfxInstances.Add(vfxInstance);

        int finishTweenId = LeanTween.delayedCall(vfxInstance.gameObject, manualDuration, () =>
        {
            if (vfxInstance == null) return;

            _activeVfxInstances.Remove(vfxInstance);
            vfxInstance.transform.SetParent(null, true);
            vfxInstance.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(vfxInstance.gameObject, residualParticleLife);
        }).id;

        _activeTweenIds.Add(finishTweenId);

        return vfxInstance;
    }
    private void PrepareMaterialsForFade(Material[] materials)
    {
        for (int i = 0; i < materials.Length; i++)
        {
            Material mat = materials[i];
            if (mat == null) continue;

            if (mat.HasProperty(SurfaceId))
                mat.SetFloat(SurfaceId, 1f);

            if (mat.HasProperty(BlendId))
                mat.SetFloat(BlendId, 0f);

            if (mat.HasProperty(AlphaClipId))
                mat.SetFloat(AlphaClipId, 0f);

            if (mat.HasProperty(SrcBlendId))
                mat.SetInt(SrcBlendId, (int)BlendMode.SrcAlpha);

            if (mat.HasProperty(DstBlendId))
                mat.SetInt(DstBlendId, (int)BlendMode.OneMinusSrcAlpha);

            if (mat.HasProperty(SrcBlendAlphaId))
                mat.SetInt(SrcBlendAlphaId, (int)BlendMode.One);

            if (mat.HasProperty(DstBlendAlphaId))
                mat.SetInt(DstBlendAlphaId, (int)BlendMode.OneMinusSrcAlpha);

            if (mat.HasProperty(ZWriteId))
                mat.SetInt(ZWriteId, 0);

            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetShaderPassEnabled("ShadowCaster", false);
        }
    }
    private static bool HasPropertyOfType(Material mat, int propertyId, ShaderPropertyType expectedType)
    {
        if (mat == null || mat.shader == null) return false;
        int index = mat.shader.FindPropertyIndex(GetPropertyName(propertyId));
        return index >= 0 && mat.shader.GetPropertyType(index) == expectedType;
    }

    private static string GetPropertyName(int propertyId)
    {
        if (propertyId == BaseColorId) return "_BaseColor";
        if (propertyId == ColorId) return "_Color";
        if (propertyId == MainColorId) return "_MainColor";
        if (propertyId == AlphaFloatId) return "_Alpha";
        return string.Empty;
    }

    private void SetMaterialsAlpha(Material[] materials, float alpha)
    {
        for (int i = 0; i < materials.Length; i++)
        {
            Material mat = materials[i];
            if (mat == null) continue;

            if (HasPropertyOfType(mat, BaseColorId, ShaderPropertyType.Color))
            {
                Color color = mat.GetColor(BaseColorId);
                color.a = alpha;
                mat.SetColor(BaseColorId, color);
            }
            else if (HasPropertyOfType(mat, ColorId, ShaderPropertyType.Color))
            {
                Color color = mat.GetColor(ColorId);
                color.a = alpha;
                mat.SetColor(ColorId, color);
            }
            else if (HasPropertyOfType(mat, MainColorId, ShaderPropertyType.Color))
            {
                Color color = mat.GetColor(MainColorId);
                color.a = alpha;
                mat.SetColor(MainColorId, color);
            }
            else if (HasPropertyOfType(mat, AlphaFloatId, ShaderPropertyType.Float) ||
                     HasPropertyOfType(mat, AlphaFloatId, ShaderPropertyType.Range))
            {
                mat.SetFloat(AlphaFloatId, alpha);
            }
        }
    }
    private void ApplyHeavyCollapseVelocity(Rigidbody rb, Renderer pieceRenderer, Vector3 explosionOrigin)
    {
        Vector3 pieceCenter = pieceRenderer.bounds.extents != Vector3.zero
            ? pieceRenderer.bounds.center
            : rb.position;

        Vector3 horizontal = pieceCenter - explosionOrigin;
        horizontal.y = 0f;

        if (horizontal.sqrMagnitude < 0.0004f)
        {
            Vector2 randomDir = UnityEngine.Random.insideUnitCircle;
            horizontal = randomDir.sqrMagnitude > 0.0001f
                ? new Vector3(randomDir.x, 0f, randomDir.y)
                : Vector3.forward;
        }
        horizontal.Normalize();

        float maxHoriz = _ES_MADERA ? _woodMaxHorizontalSpeed : _stoneMaxHorizontalSpeed;
        float maxUp = _ES_MADERA ? _woodMaxUpwardSpeed : _stoneMaxUpwardSpeed;
        float maxSpin = _ES_MADERA ? _woodMaxAngularSpeed : _stoneMaxAngularSpeed;

        // Variación natural entre piezas pesadas (algunas apenas se abren, otras caen con más inercia).
        float horizSpeed = Mathf.Lerp(maxHoriz * 0.35f, maxHoriz, UnityEngine.Random.value);
        float upSpeed = Mathf.Lerp(maxUp * 0.25f, maxUp, UnityEngine.Random.value);

        Vector2 scatterXZ = UnityEngine.Random.insideUnitCircle * (maxHoriz * 0.22f);
        rb.linearVelocity = new Vector3(
            horizontal.x * horizSpeed + scatterXZ.x,
            upSpeed,
            horizontal.z * horizSpeed + scatterXZ.y
        );

        rb.angularVelocity = UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(maxSpin * 0.25f, maxSpin);
    }

    private void ApplyExcludedCharacterControllerIgnores(Collider pieceCollider)
    {
        if (pieceCollider == null || _piecesExcludeLayers.value == 0) return;

        int excludedMask = _piecesExcludeLayers.value;
        for (int i = 0; i < _cachedPlayers.Count; i++)
        {
            CharacterController cc = _cachedPlayers[i].controller;
            if (cc != null && ((1 << cc.gameObject.layer) & excludedMask) != 0)
            {
                Physics.IgnoreCollision(pieceCollider, cc, true);
            }
        }
    }
    private void IgnoreSiblingPieceCollisions()
    {
        for (int i = 0; i < _spawnedPieceColliders.Count; i++)
        {
            Collider colA = _spawnedPieceColliders[i];
            if (colA == null) continue;

            for (int j = i + 1; j < _spawnedPieceColliders.Count; j++)
            {
                Collider colB = _spawnedPieceColliders[j];
                if (colB != null)
                {
                    Physics.IgnoreCollision(colA, colB, true);
                }
            }
        }
    }
    private Collider SetupPieceCollider(GameObject pieceObj, Renderer pieceRenderer)
    {
        MeshFilter meshFilter = pieceObj.GetComponent<MeshFilter>();
        Mesh sharedMesh = meshFilter != null ? meshFilter.sharedMesh : null;

        if (pieceObj.TryGetComponent(out Collider existingCol))
        {
            if (existingCol is MeshCollider existingMeshCol)
            {
                existingMeshCol.convex = true;

                bool canUseExistingMesh = existingMeshCol.sharedMesh != null &&
                                          (Application.isEditor || existingMeshCol.sharedMesh.isReadable) &&
                                          existingMeshCol.bounds.extents != Vector3.zero;

                if (canUseExistingMesh)
                    return existingMeshCol;

                Destroy(existingMeshCol);
                return CreateFittedBoxCollider(pieceObj, sharedMesh, pieceRenderer);
            }

            return existingCol;
        }
        if (sharedMesh != null)
        {
            bool canBakeAtRuntime = Application.isEditor || sharedMesh.isReadable;
            if (canBakeAtRuntime)
            {
                MeshCollider meshCol = pieceObj.AddComponent<MeshCollider>();
                meshCol.sharedMesh = sharedMesh;
                meshCol.convex = true;

                if (meshCol.bounds.extents != Vector3.zero)
                {
                    return meshCol;
                }

                Destroy(meshCol);
            }
            return CreateFittedBoxCollider(pieceObj, sharedMesh, pieceRenderer);
        }
        return CreateFittedBoxCollider(pieceObj, null, pieceRenderer);
    }
    private static BoxCollider CreateFittedBoxCollider(GameObject pieceObj, Mesh mesh, Renderer pieceRenderer)
    {
        BoxCollider boxCol = pieceObj.AddComponent<BoxCollider>();
        Vector3 lossyScale = pieceObj.transform.lossyScale;
        float scaleX = Mathf.Max(0.001f, Mathf.Abs(lossyScale.x));
        float scaleY = Mathf.Max(0.001f, Mathf.Abs(lossyScale.y));
        float scaleZ = Mathf.Max(0.001f, Mathf.Abs(lossyScale.z));
        const float minWorldThickness = 0.06f;

        if (mesh != null)
        {
            Bounds localBounds = mesh.bounds;
            boxCol.center = localBounds.center;
            boxCol.size = new Vector3(
                Mathf.Max(minWorldThickness / scaleX, localBounds.size.x),
                Mathf.Max(minWorldThickness / scaleY, localBounds.size.y),
                Mathf.Max(minWorldThickness / scaleZ, localBounds.size.z)
            );
        }
        else if (pieceRenderer != null && pieceRenderer.bounds.extents != Vector3.zero)
        {
            Bounds worldBounds = pieceRenderer.bounds;
            boxCol.center = pieceObj.transform.InverseTransformPoint(worldBounds.center);
            boxCol.size = new Vector3(
                Mathf.Max(minWorldThickness / scaleX, worldBounds.size.x / scaleX),
                Mathf.Max(minWorldThickness / scaleY, worldBounds.size.y / scaleY),
                Mathf.Max(minWorldThickness / scaleZ, worldBounds.size.z / scaleZ)
            );
        }

        return boxCol;
    }
}