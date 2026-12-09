using System.Collections.Generic;
using UnityEngine;

public class DamageHitFeedback : MonoBehaviour
{
    [Header("Referencias de Vida y Meshes")]
    [Tooltip("Opcional: Si se deja vacío, buscará Health en este objeto o sus padres. Si no existe, funcionará solo el tintineo.")]
    [SerializeField] private Health _health;

    [Tooltip("Arrastra aquí todos los MeshRenderer o SkinnedMeshRenderer que usarán emisión.")]
    [SerializeField] private Renderer[] _targetRenderers;

    [Header("Efecto de Emisión por Daño (Hit Flash)")]
    [Tooltip("Color HDR que brillará al recibir daño.")]
    [ColorUsage(true, true)]
    [SerializeField] private Color _hitEmissionColor = new(2.5f, 0.25f, 0.25f, 1f);

    [Tooltip("Duración en segundos del destello de daño antes de volver a su emisión original.")]
    [Min(0.01f)]
    [SerializeField] private float _flashDuration = 0.16f;

    [Header("Tintineo / Parpadeo Periódico (Emisión)")]
    [Tooltip("Activa el parpadeo periódico por emisión (ideal para loot, cofres u objetos destacables).")]
    [SerializeField] private bool _enableBlink = false;

    [Tooltip("Color HDR del parpadeo periódico.")]
    [ColorUsage(true, true)]
    [SerializeField] private Color _blinkEmissionColor = new(1.6f, 1.35f, 0.45f, 1f);

    [Tooltip("Duración en segundos de cada parpadeo (subida y bajada de brillo).")]
    [Min(0.01f)]
    [SerializeField] private float _blinkDuration = 0.45f;

    [Tooltip("Tiempo de espera en segundos entre un parpadeo y el siguiente.")]
    [Min(0f)]
    [SerializeField] private float _timeBetweenBlinks = 2.0f;

    [Tooltip("Desfasa el inicio del primer parpadeo para que varios objetos en escena no parpadeen sincronizados.")]
    [SerializeField] private bool _randomizeInitialBlinkDelay = true;

    [Header("Partículas por Golpe (Sangre / Impacto)")]
    [Tooltip("Prefab de partículas que se instanciará en cada hit.")]
    [SerializeField] private GameObject _hitParticlePrefab;

    [Tooltip("Punto exacto donde aparecerán las partículas. Si se deja vacío, usa la posición de este objeto.")]
    [SerializeField] private Transform _particleSpawnPoint;

    [Tooltip("Desplazamiento extra respecto al punto de aparición.")]
    [SerializeField] private Vector3 _particleOffset = new(0f, 1f, 0f);

    [Tooltip("Rotación aleatoria en Y para que los impactos seguidos no se vean idénticos.")]
    [SerializeField] private bool _randomYRotation = true;

    [Tooltip("Tiempo en segundos antes de destruir la instancia de partículas.")]
    [SerializeField] private float _particleLifetime = 2.5f;
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private const string EmissionKeyword = "_EMISSION";
    private struct RendererSlotData
    {
        public Renderer Renderer;
        public int MaterialIndex;
        public Color OriginalEmissionColor;
    }
    private RendererSlotData[] _cachedSlots;
    private MaterialPropertyBlock _propertyBlock;
    private float _flashTimer;
    private bool _isFlashing;
    private float _blinkTimer;
    private bool _isBlinkingPhase;

    public bool IsBlinkEnabled
    {
        get => _enableBlink;
        set => SetBlinkEnabled(value);
    }
    private void Awake()
    {
        if (_health == null)
            _health = GetComponentInParent<Health>();

        if (_targetRenderers == null || _targetRenderers.Length == 0)
            _targetRenderers = GetComponentsInChildren<Renderer>(true);

        _propertyBlock = new MaterialPropertyBlock();
        CacheRendererMaterials();
    }
    private void OnEnable()
    {
        if (_health != null)
            _health.OnTakeDamage += HandleTakeDamage;

        InitializeBlinkCycle();
    }
    private void OnDisable()
    {
        if (_health != null)
            _health.OnTakeDamage -= HandleTakeDamage;

        _isFlashing = false;
        _isBlinkingPhase = false;
        ResetEmissionToOriginal();
    }
    private void Update()
    {
        if (_cachedSlots == null || _cachedSlots.Length == 0) return;

        if (_isFlashing)
        {
            _flashTimer -= Time.deltaTime;
            if (_flashTimer <= 0f)
            {
                _flashTimer = 0f;
                _isFlashing = false;

                if (!_enableBlink || !_isBlinkingPhase)
                {
                    ResetEmissionToOriginal();
                }
            }
            else
            {
                float flashFactor = Mathf.Clamp01(_flashTimer / Mathf.Max(0.01f, _flashDuration));
                ApplyEmissionBlend(_hitEmissionColor, flashFactor);
                return;
            }
        }
        if (_enableBlink)
        {
            UpdateBlinkCycle();
        }
    }
    [ContextMenu("Auto-Detectar Meshes en Hijos")]
    private void AutoDetectRenderers()
    {
        _targetRenderers = GetComponentsInChildren<Renderer>(true);
    }
    private void CacheRendererMaterials()
    {
        if (_targetRenderers == null || _targetRenderers.Length == 0)
        {
            _cachedSlots = System.Array.Empty<RendererSlotData>();
            return;
        }

        var slotsList = new List<RendererSlotData>(_targetRenderers.Length);

        for (int i = 0; i < _targetRenderers.Length; i++)
        {
            Renderer rend = _targetRenderers[i];
            if (rend == null) continue;

            Material[] sharedMats = rend.sharedMaterials;
            for (int m = 0; m < sharedMats.Length; m++)
            {
                Material mat = sharedMats[m];
                if (mat == null || !mat.HasProperty(EmissionColorId)) continue;

                Color originalEmission = mat.IsKeywordEnabled(EmissionKeyword)
                    ? mat.GetColor(EmissionColorId)
                    : Color.black;

                mat.EnableKeyword(EmissionKeyword);

                slotsList.Add(new RendererSlotData
                {
                    Renderer = rend,
                    MaterialIndex = m,
                    OriginalEmissionColor = originalEmission
                });
            }
        }

        _cachedSlots = slotsList.ToArray();
    }
    private void InitializeBlinkCycle()
    {
        _isBlinkingPhase = false;

        if (!_enableBlink)
        {
            _blinkTimer = 0f;
            return;
        }

        float waitDuration = Mathf.Max(0f, _timeBetweenBlinks);
        _blinkTimer = _randomizeInitialBlinkDelay
            ? Random.Range(0f, waitDuration)
            : waitDuration;
    }
    private void UpdateBlinkCycle()
    {
        _blinkTimer -= Time.deltaTime;

        if (!_isBlinkingPhase)
        {
            if (_blinkTimer <= 0f)
            {
                _isBlinkingPhase = true;
                _blinkTimer = Mathf.Max(0.01f, _blinkDuration);
            }
            return;
        }

        if (_blinkTimer <= 0f)
        {
            _isBlinkingPhase = false;
            _blinkTimer = Mathf.Max(0f, _timeBetweenBlinks);
            ResetEmissionToOriginal();
            return;
        }

        float safeDuration = Mathf.Max(0.01f, _blinkDuration);
        float normalizedProgress = 1f - Mathf.Clamp01(_blinkTimer / safeDuration);
        float blinkIntensity = Mathf.Sin(normalizedProgress * Mathf.PI);

        ApplyEmissionBlend(_blinkEmissionColor, blinkIntensity);
    }
    /// <summary>
    /// Activa o desactiva el tintineo periódico por código.
    /// </summary>
    public void SetBlinkEnabled(bool enabled, bool startBlinkImmediately = false)
    {
        if (_enableBlink == enabled) return;

        _enableBlink = enabled;

        if (!_enableBlink)
        {
            _isBlinkingPhase = false;
            _blinkTimer = 0f;
            if (!_isFlashing)
            {
                ResetEmissionToOriginal();
            }
            return;
        }

        if (startBlinkImmediately)
        {
            _isBlinkingPhase = true;
            _blinkTimer = Mathf.Max(0.01f, _blinkDuration);
        }
        else
        {
            InitializeBlinkCycle();
        }
    }
    private void HandleTakeDamage(float damageAmount)
    {
        TriggerFlash();
        SpawnHitParticles();
    }
    public void TriggerFlash()
    {
        if (_cachedSlots == null || _cachedSlots.Length == 0) return;

        _flashTimer = Mathf.Max(0.01f, _flashDuration);
        _isFlashing = true;
        ApplyEmissionBlend(_hitEmissionColor, 1f);
    }
    public void SpawnHitParticles()
    {
        if (_hitParticlePrefab == null) return;

        Vector3 basePos = _particleSpawnPoint != null ? _particleSpawnPoint.position : transform.position;
        Vector3 spawnPos = basePos + _particleOffset;

        Quaternion spawnRot = _randomYRotation
            ? Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)
            : _hitParticlePrefab.transform.rotation;

        GameObject particleInstance = Instantiate(_hitParticlePrefab, spawnPos, spawnRot);

        if (particleInstance.TryGetComponent(out ParticleSystem rootPs))
        {
            rootPs.Play(withChildren: true);
        }

        if (_particleLifetime > 0f)
        {
            Destroy(particleInstance, _particleLifetime);
        }
    }
    private void ApplyEmissionBlend(Color targetEmissionColor, float intensityFactor)
    {
        for (int i = 0; i < _cachedSlots.Length; i++)
        {
            RendererSlotData slot = _cachedSlots[i];
            if (slot.Renderer == null) continue;

            Color blendedEmission = Color.Lerp(slot.OriginalEmissionColor, targetEmissionColor, intensityFactor);
            slot.Renderer.GetPropertyBlock(_propertyBlock, slot.MaterialIndex);
            _propertyBlock.SetColor(EmissionColorId, blendedEmission);
            slot.Renderer.SetPropertyBlock(_propertyBlock, slot.MaterialIndex);
        }
    }
    private void ResetEmissionToOriginal()
    {
        if (_cachedSlots == null) return;

        for (int i = 0; i < _cachedSlots.Length; i++)
        {
            RendererSlotData slot = _cachedSlots[i];
            if (slot.Renderer == null) continue;

            slot.Renderer.GetPropertyBlock(_propertyBlock, slot.MaterialIndex);
            _propertyBlock.SetColor(EmissionColorId, slot.OriginalEmissionColor);
            slot.Renderer.SetPropertyBlock(_propertyBlock, slot.MaterialIndex);
        }
    }
}