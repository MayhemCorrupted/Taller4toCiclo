using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Aplica efectos visuales progresivos de post-procesado (viñeta carmesí pulsante,
/// desaturación, tinte y aberración cromática) según el nivel de Vesania (1 al 4).
/// Crea un Volume global temporal en runtime para funcionar en Stage 1 y Stage 2 sin editar escenas.
/// </summary>
[DisallowMultipleComponent]
public class VesaniaAtmosphereController : MonoBehaviour
{
    [Header("Nivel Visual por Vesania (0/1 = Normal)")]
    [SerializeField] private Color _vignetteColor = new(0.38f, 0.015f, 0.02f, 1f);
    [SerializeField] private Color _tintLevel2 = new(0.96f, 0.91f, 0.91f, 1f);
    [SerializeField] private Color _tintLevel3 = new(0.92f, 0.80f, 0.80f, 1f);
    [SerializeField] private Color _tintLevel4 = new(0.86f, 0.68f, 0.68f, 1f);

    [Header("Transición y Pulso")]
    [Min(0.5f)][SerializeField] private float _blendSpeed = 2.8f;
    [SerializeField] private bool _shakeOnVesaniaRise = true;
    [SerializeField] private float _riseFlashStrength = 0.22f;

    private Volume _volume;
    private VolumeProfile _profile;
    private Vignette _vignette;
    private ColorAdjustments _colorAdjustments;
    private ChromaticAberration _chromaticAberration;

    private int _currentLevel = 1;
    private int _lastNotifiedLevel = -1;
    private float _pulsePhase;
    private float _riseFlashTimer;

    private float _currentVignetteIntensity;
    private float _currentSaturation;
    private float _currentContrast;
    private float _currentChromatic;
    private Color _currentColorFilter = Color.white;

    private void Awake()
    {
        SetupRuntimeVolume();
    }

    private void OnEnable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnVesaniaChanged -= HandleVesaniaChanged;
            GameManager.Instance.OnVesaniaChanged += HandleVesaniaChanged;
            _lastNotifiedLevel = GameManager.Instance.CurrentVesania;
            _currentLevel = Mathf.Clamp(_lastNotifiedLevel, 0, 4);
        }
    }

    private void Start()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnVesaniaChanged -= HandleVesaniaChanged;
            GameManager.Instance.OnVesaniaChanged += HandleVesaniaChanged;
            _lastNotifiedLevel = GameManager.Instance.CurrentVesania;
            _currentLevel = Mathf.Clamp(_lastNotifiedLevel, 0, 4);
        }
    }

    private void OnDisable()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.OnVesaniaChanged -= HandleVesaniaChanged;

        if (_volume != null)
            _volume.weight = 0f;
    }

    private void OnDestroy()
    {
        if (_profile != null)
            Destroy(_profile);

        if (_volume != null)
            Destroy(_volume.gameObject);
    }

    private void SetupRuntimeVolume()
    {
        GameObject volGo = new("Vesania_RuntimePostProcess");
        volGo.transform.SetParent(transform, false);
        volGo.layer = gameObject.layer;

        _volume = volGo.AddComponent<Volume>();
        _volume.isGlobal = true;
        _volume.priority = 20f;
        _volume.weight = 0f;

        _profile = ScriptableObject.CreateInstance<VolumeProfile>();
        _volume.profile = _profile;

        _vignette = _profile.Add<Vignette>(true);
        _vignette.color.Override(_vignetteColor);
        _vignette.intensity.Override(0f);
        _vignette.smoothness.Override(0.48f);
        _vignette.rounded.Override(false);

        _colorAdjustments = _profile.Add<ColorAdjustments>(true);
        _colorAdjustments.saturation.Override(0f);
        _colorAdjustments.contrast.Override(0f);
        _colorAdjustments.colorFilter.Override(Color.white);

        _chromaticAberration = _profile.Add<ChromaticAberration>(true);
        _chromaticAberration.intensity.Override(0f);
    }

    private void HandleVesaniaChanged(int newLevel)
    {
        int clamped = Mathf.Clamp(newLevel, 0, 4);
        bool increased = _lastNotifiedLevel >= 0 && clamped > _lastNotifiedLevel && clamped >= 2;

        _lastNotifiedLevel = clamped;
        _currentLevel = clamped;

        if (increased)
        {
            _riseFlashTimer = 0.55f;
            if (_shakeOnVesaniaRise && CameraShakeManager.Instance != null)
            {
                float shakeStrength = clamped >= 4 ? 3.8f : (clamped == 3 ? 2.6f : 1.7f);
                CameraShakeManager.Instance.Shake(shakeStrength, 3.2f, 0.28f);
            }
        }
    }

    private void Update()
    {
        if (_volume == null) return;

        bool isGameplay = UIManager.Instance == null || UIManager.Instance.CurrentState == GameState.Gameplay;
        if (!isGameplay)
        {
            _volume.weight = Mathf.MoveTowards(_volume.weight, 0f, Time.unscaledDeltaTime * 4f);
            return;
        }

        float dt = Time.unscaledDeltaTime;
        if (_riseFlashTimer > 0f)
            _riseFlashTimer = Mathf.Max(0f, _riseFlashTimer - dt);

        GetTargetsForLevel(
            _currentLevel,
            out float baseVignette,
            out float pulseAmp,
            out float pulseSpeed,
            out float targetSat,
            out float targetContrast,
            out float targetChromatic,
            out Color targetTint);

        _pulsePhase += dt * pulseSpeed;
        float pulse = _currentLevel >= 2 ? (0.5f + 0.5f * Mathf.Sin(_pulsePhase)) : 0f;
        float riseBoost = (_riseFlashTimer / 0.55f) * _riseFlashStrength;

        float targetVignette = Mathf.Clamp01(baseVignette + (pulse * pulseAmp) + riseBoost);
        float targetWeight = _currentLevel >= 2 || _riseFlashTimer > 0f ? 1f : 0f;

        float t = 1f - Mathf.Exp(-_blendSpeed * dt);
        _currentVignetteIntensity = Mathf.Lerp(_currentVignetteIntensity, targetVignette, t);
        _currentSaturation = Mathf.Lerp(_currentSaturation, targetSat, t);
        _currentContrast = Mathf.Lerp(_currentContrast, targetContrast, t);
        _currentChromatic = Mathf.Lerp(_currentChromatic, targetChromatic + (pulse * (pulseAmp * 0.65f)), t);
        _currentColorFilter = Color.Lerp(_currentColorFilter, targetTint, t);

        _volume.weight = Mathf.Lerp(_volume.weight, targetWeight, t);

        if (_vignette != null)
        {
            _vignette.color.Override(_vignetteColor);
            _vignette.intensity.Override(_currentVignetteIntensity);
        }
        if (_colorAdjustments != null)
        {
            _colorAdjustments.saturation.Override(_currentSaturation);
            _colorAdjustments.contrast.Override(_currentContrast);
            _colorAdjustments.colorFilter.Override(_currentColorFilter);
        }
        if (_chromaticAberration != null)
        {
            _chromaticAberration.intensity.Override(_currentChromatic);
        }
    }

    private void GetTargetsForLevel(
        int level,
        out float vignette,
        out float pulseAmp,
        out float pulseSpeed,
        out float saturation,
        out float contrast,
        out float chromatic,
        out Color tint)
    {
        switch (level)
        {
            case 2:
                vignette = 0.24f;
                pulseAmp = 0.08f;
                pulseSpeed = 2.0f;
                saturation = -12f;
                contrast = 6f;
                chromatic = 0.06f;
                tint = _tintLevel2;
                break;

            case 3:
                vignette = 0.36f;
                pulseAmp = 0.12f;
                pulseSpeed = 3.4f;
                saturation = -26f;
                contrast = 12f;
                chromatic = 0.18f;
                tint = _tintLevel3;
                break;

            case 4:
                vignette = 0.46f;
                pulseAmp = 0.16f;
                pulseSpeed = 5.2f;
                saturation = -40f;
                contrast = 18f;
                chromatic = 0.34f;
                tint = _tintLevel4;
                break;

            default:
                vignette = 0f;
                pulseAmp = 0f;
                pulseSpeed = 1f;
                saturation = 0f;
                contrast = 0f;
                chromatic = 0f;
                tint = Color.white;
                break;
        }
    }

    public static VesaniaAtmosphereController EnsureAttached(GameObject host)
    {
        if (host == null) return null;

        VesaniaAtmosphereController existing = FindAnyObjectByType<VesaniaAtmosphereController>(FindObjectsInactive.Include);
        if (existing != null) return existing;

        return host.AddComponent<VesaniaAtmosphereController>();
    }
}
