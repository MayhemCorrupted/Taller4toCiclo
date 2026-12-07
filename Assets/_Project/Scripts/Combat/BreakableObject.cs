using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
[Serializable] public struct EntityHealthEvent
{
    public UnityEvent OnHealthReached;
    public float requiredHealth;
}
[RequireComponent(typeof(Health))]
public class BreakableObject : MonoBehaviour
{
    [Header("Modularidad de Rotura")]
    [SerializeField] private bool _canBeBrokenByAttack = true;
    [SerializeField] private bool _canBeBrokenByDash = false;
    [SerializeField] private float _dashDamageAmount = 999f;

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
    [Tooltip("Capas que las piezas rotas ignorarán (ej: Player, Ignore) para no bloquear el paso.")]
    [SerializeField] private LayerMask _piecesExcludeLayers;

    [Header("Efectos Visuales (VFX Humo/Polvo por Pieza)")]
    [Tooltip("Prefab del ParticleSystem (ej: VFX_SmokeDust). El script leerá su 'Duration' configurada en el Inspector.")]
    [SerializeField] private ParticleSystem _smokeVfxPrefab;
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
    private Health _health;
    private bool[] _eventTriggeredState;
    private bool _isBroken;
    private PlayerFSM _overlappingPlayer;
    private readonly List<int> _activeTweenIds = new();
    private readonly List<Material> _instancedMaterials = new();
    private readonly List<ParticleSystem> _activeVfxInstances = new();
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
    }
    private void Update()
    {
        if (!_canBeBrokenByDash || _isBroken || _overlappingPlayer == null) return;

        if (_overlappingPlayer.CurrentState == PlayerState.Dodging)
        {
            BreakByDash();
        }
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

        for (int i = 0; i < _instancedMaterials.Count; i++)
        {
            if (_instancedMaterials[i] != null)
                Destroy(_instancedMaterials[i]);
        }
        _instancedMaterials.Clear();

        for (int i = 0; i < _activeVfxInstances.Count; i++)
        {
            if (_activeVfxInstances[i] != null)
                Destroy(_activeVfxInstances[i].gameObject);
        }
        _activeVfxInstances.Clear();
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
        if (!_canBeBrokenByAttack || _objectEvents == null) return;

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
        if (!_canBeBrokenByDash || _isBroken) return;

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
    private void TryBreakByDash(GameObject hitObject)
    {
        if (!_canBeBrokenByDash || _isBroken) return;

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
        if (_isBroken) return;
        _isBroken = true;
        _overlappingPlayer = null;

        Collider[] rootColliders = GetComponents<Collider>();
        for (int i = 0; i < rootColliders.Length; i++)
        {
            rootColliders[i].enabled = false;
        }

        if (_intactVisual != null)
        {
            Collider[] intactCols = _intactVisual.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < intactCols.Length; i++)
                intactCols[i].enabled = false;

            _intactVisual.SetActive(false);
        }

        if (_fracturedContainer != null)
        {
            _fracturedContainer.SetActive(true);
        }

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

        Vector3 explosionOrigin = transform.position;
        int remainingPieces = 0;

        for (int i = 0; i < _meshPieces.Length; i++)
        {
            Renderer pieceRenderer = _meshPieces[i];
            if (pieceRenderer == null) continue;

            GameObject pieceObj = pieceRenderer.gameObject;
            pieceObj.SetActive(true);
            remainingPieces++;

            Vector3 pieceCenter = pieceRenderer.bounds.extents != Vector3.zero
                ? pieceRenderer.bounds.center
                : pieceObj.transform.position;

            ParticleSystem pieceVfx = SpawnBreakVfxAt(pieceCenter + _vfxSpawnOffset, pieceObj.transform);

            Collider pieceCollider = SetupPieceCollider(pieceObj);
            if (pieceCollider != null)
            {
                pieceCollider.enabled = true;
                pieceCollider.excludeLayers = _piecesExcludeLayers;
            }

            if (!pieceObj.TryGetComponent(out Rigidbody rb))
                rb = pieceObj.AddComponent<Rigidbody>();

            rb.mass = Mathf.Max(0.05f, _pieceMass);
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.excludeLayers = _piecesExcludeLayers;

            rb.AddExplosionForce(_explosionForce, explosionOrigin, _explosionRadius, _upwardModifier, ForceMode.Impulse);
            rb.AddTorque(UnityEngine.Random.insideUnitSphere * (_explosionForce * 0.5f), ForceMode.Impulse);

            Material[] pieceMaterials = pieceRenderer.materials;
            for (int m = 0; m < pieceMaterials.Length; m++)
            {
                if (pieceMaterials[m] != null)
                    _instancedMaterials.Add(pieceMaterials[m]);
            }

            bool transparencyPrepared = false;

            int tweenId = LeanTween.value(pieceObj, 1f, 0f, _fadeDuration)
                .setDelay(effectiveDelayBeforeFade)
                .setEase(_fadeEaseType)
                .setOnUpdate((float alpha) =>
                {
                    if (!transparencyPrepared)
                    {
                        PrepareMaterialsForFade(pieceMaterials);
                        transparencyPrepared = true;
                    }

                    SetMaterialsAlpha(pieceMaterials, alpha);
                })
                .setOnComplete(() =>
                {
                    if (pieceVfx != null)
                    {
                        pieceVfx.transform.SetParent(null, true);
                    }

                    for (int m = 0; m < pieceMaterials.Length; m++)
                    {
                        if (pieceMaterials[m] != null)
                        {
                            _instancedMaterials.Remove(pieceMaterials[m]);
                            Destroy(pieceMaterials[m]);
                        }
                    }

                    if (pieceObj != null)
                        Destroy(pieceObj);

                    remainingPieces--;
                    if (remainingPieces <= 0 && this != null)
                    {
                        gameObject.SetActive(false);
                    }
                })
                .id;

            _activeTweenIds.Add(tweenId);
        }

        if (remainingPieces == 0)
        {
            gameObject.SetActive(false);
        }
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
    private void SetMaterialsAlpha(Material[] materials, float alpha)
    {
        for (int i = 0; i < materials.Length; i++)
        {
            Material mat = materials[i];
            if (mat == null) continue;

            if (mat.HasProperty(BaseColorId))
            {
                Color color = mat.GetColor(BaseColorId);
                color.a = alpha;
                mat.SetColor(BaseColorId, color);
            }
            else if (mat.HasProperty(ColorId))
            {
                Color color = mat.GetColor(ColorId);
                color.a = alpha;
                mat.SetColor(ColorId, color);
            }
            else if (mat.HasProperty(MainColorId))
            {
                Color color = mat.GetColor(MainColorId);
                color.a = alpha;
                mat.SetColor(MainColorId, color);
            }
            else if (mat.HasProperty(AlphaFloatId))
            {
                mat.SetFloat(AlphaFloatId, alpha);
            }
        }
    }
    private Collider SetupPieceCollider(GameObject pieceObj)
    {
        if (pieceObj.TryGetComponent(out Collider existingCol))
            return existingCol;

        if (pieceObj.TryGetComponent(out MeshFilter meshFilter) && meshFilter.sharedMesh != null)
        {
            MeshCollider meshCol = pieceObj.AddComponent<MeshCollider>();
            meshCol.sharedMesh = meshFilter.sharedMesh;
            meshCol.convex = true;
            return meshCol;
        }
        return pieceObj.AddComponent<BoxCollider>();
    }
}