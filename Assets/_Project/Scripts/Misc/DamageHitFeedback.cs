using UnityEngine;

public class DamageHitFeedback : MonoBehaviour
{
    [Header("Referencias de Vida y Meshes")]
    [Tooltip("Si se deja vacío, buscará el componente Health en este objeto o en sus padres.")]
    [SerializeField] private Health _health;

    [Tooltip("Arrastra aquí todos los MeshRenderer o SkinnedMeshRenderer que cambiarán su emisión al recibir daño.")]
    [SerializeField] private Renderer[] _targetRenderers;

    [Header("Efecto de Emisión (Hit Flash)")]
    [Tooltip("Color HDR que brillará al recibir daño.")]
    [ColorUsage(true, true)]
    [SerializeField] private Color _hitEmissionColor = new(2.5f, 0.25f, 0.25f, 1f);

    [Tooltip("Duración en segundos del destello antes de volver a su emisión original.")]
    [SerializeField] private float _flashDuration = 0.16f;

    [Header("Partículas por Golpe (Sangre / Impacto)")]
    [Tooltip("Prefab de partículas que se instanciará en cada hit (sangre para jugador/enemigos, astillas para rompibles).")]
    [SerializeField] private GameObject _hitParticlePrefab;

    [Tooltip("Punto exacto donde aparecerán las partículas (ej: pecho). Si se deja vacío, usa la posición de este objeto.")]
    [SerializeField] private Transform _particleSpawnPoint;

    [Tooltip("Desplazamiento extra respecto al punto de aparición.")]
    [SerializeField] private Vector3 _particleOffset = new(0f, 1f, 0f);

    [Tooltip("Rotación aleatoria en Y para que los impactos seguidos no se vean idénticos.")]
    [SerializeField] private bool _randomYRotation = true;

    [Tooltip("Tiempo en segundos antes de destruir la instancia de partículas.")]
    [SerializeField] private float _particleLifetime = 2.5f;
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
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
    private void Awake()
    {
        if (_health == null)
            _health = GetComponentInParent<Health>();

        _propertyBlock = new MaterialPropertyBlock();
        CacheRendererMaterials();
    }
    private void OnEnable()
    {
        if (_health != null)
            _health.OnTakeDamage += HandleTakeDamage;
    }
    private void OnDisable()
    {
        if (_health != null)
            _health.OnTakeDamage -= HandleTakeDamage;

        ResetEmissionToOriginal();
    }
    private void Update()
    {
        if (!_isFlashing) return;

        _flashTimer -= Time.deltaTime;
        if (_flashTimer <= 0f)
        {
            _flashTimer = 0f;
            _isFlashing = false;
            ResetEmissionToOriginal();
            return;
        }

        float t = _flashDuration > 0.001f ? (_flashTimer / _flashDuration) : 0f;
        ApplyEmissionBlend(t);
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

        var slotsList = new System.Collections.Generic.List<RendererSlotData>(_targetRenderers.Length);

        for (int i = 0; i < _targetRenderers.Length; i++)
        {
            Renderer rend = _targetRenderers[i];
            if (rend == null) continue;

            Material[] mats = rend.materials;
            for (int m = 0; m < mats.Length; m++)
            {
                Material mat = mats[m];
                if (mat == null || !mat.HasProperty(EmissionColorId)) continue;

                Color originalColor = mat.IsKeywordEnabled("_EMISSION")
                    ? mat.GetColor(EmissionColorId)
                    : Color.black;

                mat.EnableKeyword("_EMISSION");

                slotsList.Add(new RendererSlotData
                {
                    Renderer = rend,
                    MaterialIndex = m,
                    OriginalEmissionColor = originalColor
                });
            }
        }

        _cachedSlots = slotsList.ToArray();
    }
    private void HandleTakeDamage(float damageAmount)
    {
        TriggerFlash();
        SpawnHitParticles();
    }
    public void TriggerFlash()
    {
        if (_cachedSlots == null || _cachedSlots.Length == 0) return;

        _flashTimer = _flashDuration;
        _isFlashing = true;
        ApplyEmissionBlend(1f);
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
    private void ApplyEmissionBlend(float intensityFactor)
    {
        for (int i = 0; i < _cachedSlots.Length; i++)
        {
            RendererSlotData slot = _cachedSlots[i];
            if (slot.Renderer == null) continue;

            Color blendedColor = Color.Lerp(slot.OriginalEmissionColor, _hitEmissionColor, intensityFactor);
            slot.Renderer.GetPropertyBlock(_propertyBlock, slot.MaterialIndex);
            _propertyBlock.SetColor(EmissionColorId, blendedColor);
            slot.Renderer.SetPropertyBlock(_propertyBlock, slot.MaterialIndex);
        }
    }
    private void ResetEmissionToOriginal()
    {
        _isFlashing = false;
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
