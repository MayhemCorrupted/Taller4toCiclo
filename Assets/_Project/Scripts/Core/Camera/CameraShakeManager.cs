using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Collections;
using Unity.Cinemachine;
[Serializable] public struct CameraShakeProfile
{
    [Tooltip("Amplitud máxima del movimiento de cámara (AmplitudeGain).")]
    [Min(0f)] public float intensity;

    [Tooltip("Velocidad de vibración (FrequencyGain).")]
    [Min(0f)] public float frequency;

    [Tooltip("Duración total del shake en segundos.")]
    [Min(0.01f)] public float duration;
}
public class CameraShakeManager : MonoBehaviour
{
    public static CameraShakeManager Instance { get; private set; }
    [Header("Referencia Cinemachine (Opcional si se auto-detecta)")]
    [SerializeField] private CinemachineBasicMultiChannelPerlin _noiseComponent;
    [Header("Perfiles de Impacto")]
    [SerializeField] private CameraShakeProfile _lightHitProfile = new()
    {
        intensity = 1.6f,
        frequency = 3.0f,
        duration = 0.16f
    };
    [SerializeField] private CameraShakeProfile _heavyHitProfile = new()
    {
        intensity = 3.2f,
        frequency = 3.8f,
        duration = 0.24f
    };
    [SerializeField] private CameraShakeProfile _skillHitProfile = new()
    {
        intensity = 3.8f,
        frequency = 4.0f,
        duration = 0.28f
    };
    [SerializeField] private CameraShakeProfile _blockHitProfile = new()
    {
        intensity = 4.8f,
        frequency = 4.5f,
        duration = 0.26f
    };
    [SerializeField] private CameraShakeProfile _parryHitProfile = new()
    {
        intensity = 7.2f,
        frequency = 5.8f,
        duration = 0.34f
    };
    [SerializeField] private CameraShakeProfile _woodBreakProfile = new()
    {
        intensity = 1.1f,
        frequency = 2.6f,
        duration = 0.12f
    };
    [SerializeField] private CameraShakeProfile _stoneBreakProfile = new()
    {
        intensity = 2.1f,
        frequency = 3.2f,
        duration = 0.2f
    };
    [Header("Hitstop (Micro-Pausa de Impacto)")]
    [SerializeField] private bool _enableHitStop = true;
    [Range(0.01f, 0.2f)][SerializeField] private float _hitStopTimeScale = 0.02f;
    [Min(0.01f)][SerializeField] private float _heavyHitStopDuration = 0.065f;
    [Min(0.01f)][SerializeField] private float _killHitStopDuration = 0.105f;
    [Min(0.01f)][SerializeField] private float _bossKillHitStopDuration = 0.18f;
    [Header("Mejoras de Feeling")]
    [Tooltip("Escala adicional aplicada al ruido Cinemachine (6D Shake tiene amplitud muy baja para cámara ortográfica).")]
    [Min(0.1f)][SerializeField] private float _noiseAmplitudeScale = 3.0f;
    [Tooltip("Desplazamiento direccional extra en el plano de cámara (PivotOffset) para que el shake se sienta nítido en ortográfica.")]
    [Min(0f)][SerializeField] private float _positionalKickScale = 0.09f;
    [Tooltip("Curva de decaimiento (Eje X: 0 a 1 tiempo normalizado | Eje Y: multiplicador de intensidad).")]
    [SerializeField] private AnimationCurve _falloffCurve = new(
        new Keyframe(0f, 1f, 0f, -2f),
        new Keyframe(1f, 0f, 0f, 0f)
    );
    [Tooltip("Si está activo, un shake más débil no sobrescribirá uno más fuerte que siga activo.")]
    [SerializeField] private bool _protectStrongerShake = true;
    [Tooltip("Usa tiempo sin escalar (recomendado si usas hitstop o slow-motion).")]
    [SerializeField] private bool _useUnscaledTime = true;
    private Coroutine _shakeCoroutine;
    private Coroutine _hitStopCoroutine;
    private float _currentActiveIntensity;
    private float _timeScaleBeforeHitStop = 1f;
    private bool _isHitStopActive;
    private Vector3 _basePivotOffset;
    private bool _hasCapturedBasePivotOffset;
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ResolveNoiseComponent();
    }
    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }
    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        StopShake();
        CancelHitStop();
    }
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        _currentActiveIntensity = 0f;
        _shakeCoroutine = null;
        CancelHitStop();
        ResolveNoiseComponent();
    }
    private void ResolveNoiseComponent()
    {
        if (_noiseComponent == null)
            _noiseComponent = FindAnyObjectByType<CinemachineBasicMultiChannelPerlin>();

        if (_noiseComponent != null)
        {
            if (!_hasCapturedBasePivotOffset)
            {
                _basePivotOffset = _noiseComponent.PivotOffset;
                _hasCapturedBasePivotOffset = true;
            }
            _noiseComponent.AmplitudeGain = 0f;
            _noiseComponent.FrequencyGain = 0f;
            _noiseComponent.PivotOffset = _basePivotOffset;
        }

        // Asegura que CinemachineBrain siga vibrando durante el Hitstop (Time.timeScale casi en 0).
        CinemachineBrain brain = FindAnyObjectByType<CinemachineBrain>();
        if (brain != null)
        {
            brain.IgnoreTimeScale = true;
        }
    }
    public void ShakeLightHit() => Shake(_lightHitProfile);
    public void ShakeHeavyHit() => Shake(_heavyHitProfile);
    public void ShakeSkillHit() => Shake(_skillHitProfile);
    public void ShakeBlockHit() => Shake(_blockHitProfile);
    public void ShakeParryHit() => Shake(_parryHitProfile);
    public void ShakeBreakable(bool isWood) => Shake(isWood ? _woodBreakProfile : _stoneBreakProfile);

    public void TriggerHeavyHitStop() => TriggerHitStop(_heavyHitStopDuration);
    public void TriggerKillHitStop() => TriggerHitStop(_killHitStopDuration);
    public void TriggerBossKillHitStop() => TriggerHitStop(_bossKillHitStopDuration);

    public void TriggerHitStop(float duration, float timeScale = -1f)
    {
        if (!_enableHitStop || duration <= 0f) return;

        // No interrumpir pausas reales (menú de pausa) ni sobrescribir un hitstop ya activo si es más corto.
        if (Time.timeScale <= 0f && !_isHitStopActive) return;

        float targetScale = timeScale >= 0f ? Mathf.Clamp(timeScale, 0.01f, 0.5f) : _hitStopTimeScale;
        if (!_isHitStopActive)
        {
            _timeScaleBeforeHitStop = Time.timeScale;
        }

        if (_hitStopCoroutine != null)
            StopCoroutine(_hitStopCoroutine);

        _hitStopCoroutine = StartCoroutine(HitStopRoutine(duration, targetScale));
    }

    private IEnumerator HitStopRoutine(float duration, float targetScale)
    {
        _isHitStopActive = true;
        Time.timeScale = targetScale;

        yield return new WaitForSecondsRealtime(duration);

        // Si el jugador pausó el juego (timeScale == 0) durante el hitstop, respetar la pausa.
        if (Time.timeScale > 0f && Mathf.Approximately(Time.timeScale, targetScale))
        {
            Time.timeScale = _timeScaleBeforeHitStop > 0f ? _timeScaleBeforeHitStop : 1f;
        }

        _isHitStopActive = false;
        _hitStopCoroutine = null;
    }

    private void CancelHitStop()
    {
        if (_hitStopCoroutine != null)
        {
            StopCoroutine(_hitStopCoroutine);
            _hitStopCoroutine = null;
        }

        if (_isHitStopActive)
        {
            if (Time.timeScale > 0f)
                Time.timeScale = _timeScaleBeforeHitStop > 0f ? _timeScaleBeforeHitStop : 1f;

            _isHitStopActive = false;
        }
    }
    public void Shake(CameraShakeProfile profile)
    {
        Shake(profile.intensity, profile.frequency, profile.duration);
    }
    public void Shake(float intensity, float frequency, float duration)
    {
        if (intensity <= 0f || duration <= 0f) return;

        if (_noiseComponent == null)
        {
            ResolveNoiseComponent();
            if (_noiseComponent == null) return;
        }

        if (_protectStrongerShake && _shakeCoroutine != null && intensity < _currentActiveIntensity)
            return;

        if (_shakeCoroutine != null)
            StopCoroutine(_shakeCoroutine);

        _shakeCoroutine = StartCoroutine(ShakeRoutine(intensity, frequency, duration));
    }
    public void StopShake()
    {
        if (_shakeCoroutine != null)
        {
            StopCoroutine(_shakeCoroutine);
            _shakeCoroutine = null;
        }

        _currentActiveIntensity = 0f;

        if (_noiseComponent != null)
        {
            _noiseComponent.AmplitudeGain = 0f;
            _noiseComponent.FrequencyGain = 0f;
            if (_hasCapturedBasePivotOffset)
                _noiseComponent.PivotOffset = _basePivotOffset;
        }
    }
    private IEnumerator ShakeRoutine(float maxIntensity, float frequency, float duration)
    {
        if (!_hasCapturedBasePivotOffset)
        {
            _basePivotOffset = _noiseComponent.PivotOffset;
            _hasCapturedBasePivotOffset = true;
        }

        _noiseComponent.FrequencyGain = frequency;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (_noiseComponent == null) yield break;

            elapsed += _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / duration);
            float curveFactor = _falloffCurve != null ? _falloffCurve.Evaluate(normalizedTime) : (1f - normalizedTime);

            _currentActiveIntensity = maxIntensity * Mathf.Max(0f, curveFactor);
            _noiseComponent.AmplitudeGain = _currentActiveIntensity * _noiseAmplitudeScale;

            if (_positionalKickScale > 0f)
            {
                float kick = _currentActiveIntensity * _positionalKickScale;
                Vector2 jitter = UnityEngine.Random.insideUnitCircle * kick;
                _noiseComponent.PivotOffset = _basePivotOffset + new Vector3(jitter.x, jitter.y, 0f);
            }

            yield return null;
        }

        _currentActiveIntensity = 0f;
        _shakeCoroutine = null;

        if (_noiseComponent != null)
        {
            _noiseComponent.AmplitudeGain = 0f;
            _noiseComponent.FrequencyGain = 0f;
            _noiseComponent.PivotOffset = _basePivotOffset;
        }
    }
}
