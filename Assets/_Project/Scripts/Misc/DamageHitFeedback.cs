using System.Collections.Generic;
using UnityEngine;

public class DamageHitFeedback : MonoBehaviour
{
    [Header("Referencias de Vida y Meshes")]
    [Tooltip("Si se deja vacío, buscará el componente Health en este objeto o en sus padres.")]
    [SerializeField] private Health _health;

    [Tooltip("Arrastra aquí todos los MeshRenderer o SkinnedMeshRenderer que cambiarán su emisión al recibir daño.")]
    [SerializeField] private Renderer[] _targetRenderers;

    [Header("Efecto de Emisión (Hit Flash)")]
    [Tooltip("Color HDR que brillará al recibir daño (requiere tener Emission activado en el material en negro).")]
    [ColorUsage(true, true)]
    [SerializeField] private Color _hitEmissionColor = new(2.5f, 0.25f, 0.25f, 1f);

    [Tooltip("Si un material no tiene Emission activado en la Build, tiñe su _BaseColor/_Color como respaldo.")]
    [SerializeField] private bool _useBaseColorFallback = true;

    [Tooltip("Color de respaldo si el material no soporta emisión en la Build.")]
    [SerializeField] private Color _fallbackTintColor = new(1f, 0.35f, 0.35f, 1f);

    [Tooltip("Duración en segundos del destello antes de volver a su apariencia original.")]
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
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private struct RendererSlotData
    {
        public Renderer Renderer;
        public int MaterialIndex;
        public bool HasEmission;
        public Color OriginalEmissionColor;
        public bool UseColorFallback;
        public int ColorPropertyId;
        public Color OriginalBaseColor;
    }
    private RendererSlotData[] _cachedSlots;
    private MaterialPropertyBlock _propertyBlock;
    private float _flashTimer;
    private bool _isFlashing;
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

        var slotsList = new List<RendererSlotData>(_targetRenderers.Length);

        for (int i = 0; i < _targetRenderers.Length; i++)
        {
            Renderer rend = _targetRenderers[i];
            if (rend == null) continue;

            Material[] sharedMats = rend.sharedMaterials;
            for (int m = 0; m < sharedMats.Length; m++)
            {
                Material mat = sharedMats[m];
                if (mat == null) continue;

                bool hasEmissionProp = mat.HasProperty(EmissionColorId);
                bool isEmissionEnabled = hasEmissionProp && mat.IsKeywordEnabled("_EMISSION");

#if !UNITY_EDITOR
                if (hasEmissionProp && !isEmissionEnabled)
                {
                    mat.EnableKeyword("_EMISSION");
                    isEmissionEnabled = mat.IsKeywordEnabled("_EMISSION");
                }
#endif

                Color originalEmission = isEmissionEnabled
                    ? mat.GetColor(EmissionColorId)
                    : Color.black;

                int colorPropId = 0;
                Color originalBaseColor = Color.white;
                bool canUseColorFallback = false;

                if (mat.HasProperty(BaseColorId))
                {
                    colorPropId = BaseColorId;
                    originalBaseColor = mat.GetColor(BaseColorId);
                    canUseColorFallback = true;
                }
                else if (mat.HasProperty(ColorId))
                {
                    colorPropId = ColorId;
                    originalBaseColor = mat.GetColor(ColorId);
                    canUseColorFallback = true;
                }

                if (!hasEmissionProp && !canUseColorFallback) continue;

                slotsList.Add(new RendererSlotData
                {
                    Renderer = rend,
                    MaterialIndex = m,
                    HasEmission = hasEmissionProp,
                    OriginalEmissionColor = originalEmission,
                    UseColorFallback = _useBaseColorFallback && !isEmissionEnabled && canUseColorFallback,
                    ColorPropertyId = colorPropId,
                    OriginalBaseColor = originalBaseColor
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

            slot.Renderer.GetPropertyBlock(_propertyBlock, slot.MaterialIndex);

            if (slot.HasEmission)
            {
                Color blendedEmission = Color.Lerp(slot.OriginalEmissionColor, _hitEmissionColor, intensityFactor);
                _propertyBlock.SetColor(EmissionColorId, blendedEmission);
            }

            if (slot.UseColorFallback)
            {
                Color targetTint = new(_fallbackTintColor.r, _fallbackTintColor.g, _fallbackTintColor.b, slot.OriginalBaseColor.a);
                Color blendedBase = Color.Lerp(slot.OriginalBaseColor, targetTint, intensityFactor);
                _propertyBlock.SetColor(slot.ColorPropertyId, blendedBase);
            }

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

            if (slot.HasEmission)
            {
                _propertyBlock.SetColor(EmissionColorId, slot.OriginalEmissionColor);
            }

            if (slot.UseColorFallback)
            {
                _propertyBlock.SetColor(slot.ColorPropertyId, slot.OriginalBaseColor);
            }

            slot.Renderer.SetPropertyBlock(_propertyBlock, slot.MaterialIndex);
        }
    }
}
