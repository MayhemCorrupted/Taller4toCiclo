using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
[RequireComponent(typeof(PlayerInputs))]
[RequireComponent(typeof(PlayerFSM))]
[RequireComponent(typeof(PlayerStats))]
[RequireComponent(typeof(PlayerMovement))]
[RequireComponent(typeof(PlayerStamina))]
[RequireComponent(typeof(PlayerHealth))]
public class PlayerCombat : MonoBehaviour
{
    public event Action<Health> OnAreaSkillHitEnemy;
    [Header("Estado de Arma Equipada")]
    [Tooltip("Si es falso, el jugador no podrá atacar, bloquear ni usar habilidades, y se ocultará el contenedor de ataques.")]
    [SerializeField] private bool _isWeaponActive = true;
    [Tooltip("Opcional: Objeto visual del arma en la mano del jugador para activarlo/desactivarlo junto con el estado.")]
    [SerializeField] private GameObject _weaponVisualObject;
    [Header("Weapon & Damage")]
    [SerializeField] private WeaponHitbox _weaponHitbox;
    [SerializeField] private float _baseWeaponDamage = 20f;
    [SerializeField] private float _lightAttackImpulse = 3f;
    [SerializeField] private float _heavyAttackImpulse = 4.5f;
    [SerializeField] private LayerMask _enemyLayer;
    [Header("Ataque tras Dash y Riposte de Parry")]
    [Min(0.05f)][SerializeField] private float _dashAttackWindow = 0.45f;
    [Min(0f)][SerializeField] private float _dashAttackImpulseBonus = 2.6f;
    [Min(1f)][SerializeField] private float _dashAttackDamageMultiplier = 1.25f;
    [Min(0.05f)][SerializeField] private float _dashCancelMinAttackTime = 0.16f;
    [Min(0.5f)][SerializeField] private float _riposteWindowDuration = 2.0f;
    [Min(1f)][SerializeField] private float _riposteDamageMultiplier = 1.5f;
    [Header("Mobile Aim-Assist Settings")]
    [Tooltip("Radio de auto-apuntado suave hacia enemigos cuando se juega en móvil sin Lock-On.")]
    [SerializeField] private float _mobileSoftAimRadius = 6.5f;
    [Tooltip("Ángulo máximo (en grados) respecto a la dirección del jugador/joystick para asistir el golpe.")]
    [Range(15f, 180f)][SerializeField] private float _mobileSoftAimAngle = 85f;
    [Header("Lock-On Settings")]
    [SerializeField] private float _lockOnRadius = 15f;
    [Tooltip("Cooldown breve para evitar saltar múltiples enemigos con un solo giro de la rueda.")]
    [SerializeField] private float _targetSwitchCooldown = 0.15f;
    [Tooltip("Si está activo, al recibir daño sin tener un objetivo fijado, fija automáticamente al enemigo atacante.")]
    [SerializeField] private bool _autoLockOnWhenDamaged = true;
    [Tooltip("Lista de Tags que el sistema de Lock-On ignorará por completo (ej: Breakable, Chest).")]
    [SerializeField] private List<string> _lockOnTagBlacklist = new() { "Breakable" };
    [Tooltip("Prefab del Quad u objeto pequeño que aparecerá en los pies del enemigo fijado. Si se deja vacío, se crea un Quad básico automáticamente.")]
    [SerializeField] private GameObject _lockOnFootIndicatorPrefab;
    [SerializeField] private float _indicatorGroundOffset = 0.05f;

    [Header("Lock-On Indicator Animation (LeanTween)")]
    [Tooltip("Multiplicador de escala en reposo respecto al tamaño base del Prefab.")]
    [SerializeField] private float _indicatorNormalScale = 1f;
    [Tooltip("Multiplicador inicial al fijar enemigo (ej: 2.4 = aparece al 240% y se encoge).")]
    [SerializeField] private float _indicatorStartScaleMultiplier = 2.4f;
    [Tooltip("Duración en segundos de la contracción hacia la escala normal.")]
    [SerializeField] private float _indicatorAppearDuration = 0.18f;
    [Tooltip("Curva de suavizado de LeanTween para la contracción del aro.")]
    [SerializeField] private LeanTweenType _indicatorEaseType = LeanTweenType.easeOutCubic;

    [Header("Skills Settings")]
    [SerializeField] private GameObject _rangedProjectilePrefab;
    [SerializeField] private Transform _projectileSpawnPoint;
    [SerializeField] private float _areaSkillRadius = 4f;
    [SerializeField] private float _distanceSelfDamage = 2.5f;

    [Header("Burst Settings")]
    [SerializeField] private int _burstCount = 3;
    [SerializeField] private float _burstDelay = 0.15f;
    [SerializeField][Range(0, 360)] private float _burstSpreadAngle = 15f;

    [Header("Skills Cooldowns")]
    [SerializeField] private float _distanceSkillCooldownDuration = 3f;
    [SerializeField] private float _areaSkillCooldownDuration = 5f;
    [SerializeField] private float _swapCooldownDuration = 0.5f;

    [Header("Apuntado con Gamepad (Retícula Direccional Limitada)")]
    [Tooltip("Radio máximo fijo en unidades de mundo alrededor del jugador para la retícula con mando.")]
    [SerializeField] private float _gamepadAimMaxRadius = 2.8f;
    [Tooltip("Radio de reposo alrededor del jugador cuando el stick derecho está centrado.")]
    [SerializeField] private float _gamepadAimIdleRadius = 1.25f;
    [Range(0.05f, 0.5f)]
    [SerializeField] private float _gamepadAimDeadzone = 0.18f;
    [SerializeField] private float _gamepadAimHeightOffset = 0.9f;
    [SerializeField] private float _gamepadReticleLerpSpeed = 20f;

    private float _distanceSkillTimer = 0f;
    private float _areaSkillTimer = 0f;
    private float _swapCooldownTimer = 0f;
    private float _switchTargetTimer = 0f;
    private float _riposteTimer = 0f;
    private float _lastAttackStartTime = -999f;
    private bool _isDashAttackActive = false;
    private Vector3 _currentGamepadAimDirection = Vector3.forward;
    private Vector3 _currentGamepadAimOffset = Vector3.forward;

    private Transform _lockOnTarget;
    private Collider _lockOnTargetCollider;
    private GameObject _footIndicatorInstance;
    private Vector3 _baseIndicatorScale = Vector3.one;
    private int _indicatorTweenId = -1;

    private readonly List<Transform> _nearbyEnemiesCache = new(32);
    private readonly List<string> _nearbyTagsCache = new(12);
    private readonly Collider[] _hitEnemiesBuffer = new Collider[64];

    private PlayerInputs _playerInputs;
    private PlayerFSM _playerFSM;
    private PlayerStats _playerStats;
    private PlayerMovement _playerMovement;
    private PlayerStamina _playerStamina;
    private PlayerHealth _playerHealth;
    private PlayerAnimator _playerAnimator;
    private Camera _mainCamera;
    public bool IsHeavyAttackActive { get; private set; } = false;
    public bool IsRiposteReady => _riposteTimer > 0f;
    public bool IsWeaponActive
    {
        get => _isWeaponActive;
        set
        {
            if (_isWeaponActive == value) return;
            _isWeaponActive = value;
            ApplyWeaponActiveState(_isWeaponActive);
        }
    }
    public Transform LockOnTarget => _lockOnTarget;
    public int CurrentSkillID { get; private set; } = 0;
    public Vector3 GamepadReticleAnchorWorldPos => transform.position + (Vector3.up * _gamepadAimHeightOffset);
    public Vector3 GamepadReticleWorldPos { get; private set; }
    public bool IsGamepadAimStickActive { get; private set; }
    public float GamepadAimMaxRadius => _gamepadAimMaxRadius;
    public event Action<bool> OnWeaponActiveChanged;
    public event Action<int> OnSkillSwapped;
    public event Action<Transform> OnLockOnTargetChanged;
    public event Action<bool> OnAttackSwing;
    public event Action<int> OnSkillExecuted;
    public event Action OnRangedProjectileFired;


    private float attackSFXInterval = 1.0f;
    private float attackTimer;

    private void Awake()
    {
        _playerInputs = GetComponent<PlayerInputs>();
        _playerFSM = GetComponent<PlayerFSM>();
        _playerStats = GetComponent<PlayerStats>();
        _playerMovement = GetComponent<PlayerMovement>();
        _playerStamina = GetComponent<PlayerStamina>();
        _playerHealth = GetComponent<PlayerHealth>();
        _playerAnimator = GetComponentInChildren<PlayerAnimator>();
        _mainCamera = Camera.main;

        InitializeFootIndicator();
    }
    private void Start()
    {
        if (IsCheckpointAlreadyActivated())
        {
            _isWeaponActive = true;
        }

        ApplyWeaponActiveState(_isWeaponActive);
    }
    private static bool IsCheckpointAlreadyActivated()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsCheckpointActivated)
            return true;

        return SaveManager.Instance != null &&
               SaveManager.Instance.HasActiveSession &&
               SaveManager.Instance.CurrentRun != null &&
               SaveManager.Instance.CurrentRun.player != null &&
               SaveManager.Instance.CurrentRun.player.isCheckpointActivated;
    }
    private void OnEnable()
    {
        _playerInputs.OnLockOnTap += HandleLockOnTap;
        _playerInputs.OnLockOnHold += HandleLockOnHold;
        _playerInputs.OnSwitchTarget += SwitchLockOnTarget;
        _playerInputs.OnSwap += SwapSkill;
        _playerHealth.OnPlayerDeath += HandlePlayerDeath;
        _playerHealth.OnTakeDamage += HandlePlayerTakeDamage;
        _playerHealth.OnParrySuccess += HandleParrySuccess;
    }
    private void OnDisable()
    {
        _playerInputs.OnLockOnTap -= HandleLockOnTap;
        _playerInputs.OnLockOnHold -= HandleLockOnHold;
        _playerInputs.OnSwitchTarget -= SwitchLockOnTarget;
        _playerInputs.OnSwap -= SwapSkill;
        _playerHealth.OnPlayerDeath -= HandlePlayerDeath;
        _playerHealth.OnTakeDamage -= HandlePlayerTakeDamage;
        _playerHealth.OnParrySuccess -= HandleParrySuccess;
    }
    private void HandleParrySuccess()
    {
        _riposteTimer = _riposteWindowDuration;
    }
    public bool CanDashCancelAttack()
    {
        if (_playerFSM == null || _playerFSM.CurrentState != PlayerState.Attacking)
            return false;

        bool hitboxInactive = _weaponHitbox == null || !_weaponHitbox.IsActive;
        return hitboxInactive && (Time.time - _lastAttackStartTime) >= _dashCancelMinAttackTime;
    }
    private void OnDestroy()
    {
        CancelIndicatorTween();
        if (_footIndicatorInstance != null)
            Destroy(_footIndicatorInstance);
    }
    private void HandlePlayerDeath()
    {
        DeactivateWeapon();
        SetLockOnTarget(null);
    }
    private bool IsPlayerDead()
    {
        if (_playerHealth != null && _playerHealth.CurrentHealth <= 0f)
            return true;

        return _playerFSM != null &&
               (_playerFSM.CurrentState == PlayerState.Death || _playerFSM.CurrentState == PlayerState.Knockout);
    }
    private bool IsBlockedByLayingOrStandUp()
    {
        return _playerAnimator != null && (_playerAnimator.IsLaying || _playerAnimator.IsStandingUp);
    }
    private void ApplyWeaponActiveState(bool isActive)
    {
        if (!isActive)
        {
            DeactivateWeapon();
        }

        if (_weaponVisualObject != null)
        {
            _weaponVisualObject.SetActive(isActive);
        }

        OnWeaponActiveChanged?.Invoke(isActive);
    }
    private void Update()
    {
        if (_mainCamera == null)
            _mainCamera = Camera.main;

        UpdateCooldowns();
        CheckLockTargetValid();
        UpdateGamepadAimVector();

        if (_playerInputs.AreGameplayInputsEnabled && !IsBlockedByLayingOrStandUp() && !IsPlayerDead())
        {
            CombatRotation();
        }
    }
    private void LateUpdate()
    {
        UpdateFootIndicatorPosition();
    }
    private void InitializeFootIndicator()
    {
        if (_lockOnFootIndicatorPrefab != null)
        {
            _footIndicatorInstance = Instantiate(_lockOnFootIndicatorPrefab);
            _baseIndicatorScale = _footIndicatorInstance.transform.localScale;
        }
        else
        {
            _footIndicatorInstance = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _footIndicatorInstance.name = "LockOnFootIndicator_Temp";
            if (_footIndicatorInstance.TryGetComponent(out Collider col)) Destroy(col);
            _footIndicatorInstance.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _baseIndicatorScale = Vector3.one * 0.85f;
            _footIndicatorInstance.transform.localScale = _baseIndicatorScale;
        }

        _footIndicatorInstance.SetActive(false);
    }
    private void UpdateFootIndicatorPosition()
    {
        if (_footIndicatorInstance == null) return;

        if (_lockOnTarget == null)
        {
            if (_footIndicatorInstance.activeSelf)
                _footIndicatorInstance.SetActive(false);
            return;
        }

        if (!_footIndicatorInstance.activeSelf)
            _footIndicatorInstance.SetActive(true);

        float footY = _lockOnTarget.position.y;
        if (_lockOnTargetCollider != null)
        {
            footY = _lockOnTargetCollider.bounds.min.y;
        }

        _footIndicatorInstance.transform.position = new Vector3(
            _lockOnTarget.position.x,
            footY + _indicatorGroundOffset,
            _lockOnTarget.position.z
        );
    }
    private void PlayFootIndicatorScaleTween()
    {
        if (_footIndicatorInstance == null) return;

        CancelIndicatorTween();

        _footIndicatorInstance.transform.localScale =
            _baseIndicatorScale * (_indicatorNormalScale * _indicatorStartScaleMultiplier);

        Vector3 targetScale = _baseIndicatorScale * _indicatorNormalScale;
        _indicatorTweenId = LeanTween
            .scale(_footIndicatorInstance, targetScale, _indicatorAppearDuration)
            .setEase(_indicatorEaseType)
            .setOnComplete(() => _indicatorTweenId = -1)
            .id;
    }
    private void CancelIndicatorTween()
    {
        if (_indicatorTweenId != -1)
        {
            LeanTween.cancel(_indicatorTweenId);
            _indicatorTweenId = -1;
        }
    }
    private void UpdateCooldowns()
    {
        if (_distanceSkillTimer > 0f) _distanceSkillTimer -= Time.deltaTime;
        if (_areaSkillTimer > 0f) _areaSkillTimer -= Time.deltaTime;
        if (_swapCooldownTimer > 0f) _swapCooldownTimer -= Time.deltaTime;
        if (_switchTargetTimer > 0f) _switchTargetTimer -= Time.deltaTime;
        if (_riposteTimer > 0f) _riposteTimer -= Time.deltaTime;
    }
    public float GetSkillCooldownPercentage(int skillID)
    {
        if (skillID == 0) return _distanceSkillCooldownDuration > 0f ? Mathf.Clamp01(_distanceSkillTimer / _distanceSkillCooldownDuration) : 0f;
        return _areaSkillCooldownDuration > 0f ? Mathf.Clamp01(_areaSkillTimer / _areaSkillCooldownDuration) : 0f;
    }
    public void SwapSkill()
    {
        if (!_playerInputs.AreGameplayInputsEnabled || IsBlockedByLayingOrStandUp() || IsPlayerDead()) return;
        if (!_isWeaponActive || _swapCooldownTimer > 0f) return;

        CurrentSkillID = CurrentSkillID == 0 ? 1 : 0;
        _swapCooldownTimer = _swapCooldownDuration;

        OnSkillSwapped?.Invoke(CurrentSkillID);
    }
    public bool IsSkillOnCooldown(int skillID)
    {
        return skillID == 0 ? _distanceSkillTimer > 0f : _areaSkillTimer > 0f;
    }
    public bool TrySkillAttack()
    {
        if (!_playerInputs.AreGameplayInputsEnabled || IsBlockedByLayingOrStandUp() || IsPlayerDead()) return false;
        if (!_isWeaponActive) return false;

        if (_playerFSM.CurrentState != PlayerState.Idle &&
            _playerFSM.CurrentState != PlayerState.Walking &&
            _playerFSM.CurrentState != PlayerState.Running) return false;

        if (IsSkillOnCooldown(CurrentSkillID)) return false;

        if (CurrentSkillID == 0)
        {
            if (!_playerStamina.HasEnoughStamina(15f) || _playerHealth.CurrentHealth <= 20f) return false;
        }
        else
        {
            if (!_playerStamina.HasEnoughStamina(60f)) return false;
        }

        if (CurrentSkillID == 0)
        {
            _playerStamina.UseStamina(15f);
            _playerHealth.ConsumeHealth(_distanceSelfDamage);
            _distanceSkillTimer = _distanceSkillCooldownDuration;
        }
        else
        {
            _playerStamina.UseStamina(60f);
            _areaSkillTimer = _areaSkillCooldownDuration;
        }

        FaceAttackDirectionOnce();

        _playerFSM.ChangeState(PlayerState.Skill);
        return true;
    }
    private float CalculateGrossDamage(float attackMultiplier)
    {
        float sumBonus = _playerStats.FuerzaMult + _playerStats.VesaniaDamageBonus + _playerStats.ConsumableDamageBonus;
        return _baseWeaponDamage * attackMultiplier * (1f + sumBonus);
    }
    public void ExecuteSkill()
    {
        _swapCooldownTimer = _swapCooldownDuration;
        OnSkillExecuted?.Invoke(CurrentSkillID);
        if (CurrentSkillID == 0)
        {
            float damage = CalculateGrossDamage(2.5f);
            StartCoroutine(ShootBurstRoutine(damage));
        }
        else if (CurrentSkillID == 1)
        {
            float damage = CalculateGrossDamage(3.0f);
            int hitCount = Physics.OverlapSphereNonAlloc(transform.position, _areaSkillRadius, _hitEnemiesBuffer, _enemyLayer);
            bool hitAnyEnemy = false;

            for (int i = 0; i < hitCount; i++)
            {
                Health enemyHealth = _hitEnemiesBuffer[i].GetComponentInParent<Health>();
                if (enemyHealth != null && enemyHealth.TakeDamage(damage))
                {
                    hitAnyEnemy = true;
                    OnAreaSkillHitEnemy?.Invoke(enemyHealth);
                }
            }

            if (hitAnyEnemy && CameraShakeManager.Instance != null)
            {
                CameraShakeManager.Instance.ShakeSkillHit();
            }
        }
    }
    private IEnumerator ShootBurstRoutine(float damage)
    {
        for (int i = 0; i < _burstCount; i++)
        {
            if (_rangedProjectilePrefab != null && _projectileSpawnPoint != null)
            {
                float angle = 0f;
                if (i > 0)
                {
                    float directionMultiplier = (i % 2 != 0) ? 1f : -1f;
                    angle = Mathf.Ceil(i / 2f) * _burstSpreadAngle * directionMultiplier;
                }

                Quaternion spreadRotation = transform.rotation * Quaternion.Euler(0f, angle, 0f);
                Vector3 shootDirection = spreadRotation * Vector3.forward;

                GameObject proj = Instantiate(_rangedProjectilePrefab, _projectileSpawnPoint.position, spreadRotation);
                if (proj.TryGetComponent(out PlayerProjectile projectile))
                {
                    projectile.Init(shootDirection, damage);
                }
                OnRangedProjectileFired?.Invoke();
            }
            yield return new WaitForSeconds(_burstDelay);
        }
    }
    public bool TryLightAttack()
    {
        if (!_playerInputs.AreGameplayInputsEnabled || IsBlockedByLayingOrStandUp() || IsPlayerDead()) return false;
        if (!_isWeaponActive)
        {
            attackTimer = 0.0f;
            return false;
        }

        if (_playerFSM.CurrentState != PlayerState.Idle &&
            _playerFSM.CurrentState != PlayerState.Walking &&
            _playerFSM.CurrentState != PlayerState.Running &&
            !(_playerFSM.CurrentState == PlayerState.Blocking && _riposteTimer > 0f))
        {
            attackTimer = 0.0f;
            return false;
        }

        FaceAttackDirectionOnce();

        attackTimer -= Time.deltaTime;

        if (attackTimer <= 0.0f)
        {
            AudioManager.Instance.PlayPlayerAttackSwing();
            attackTimer = attackSFXInterval;
        }

        _isDashAttackActive = (Time.time - _playerFSM.LastDodgeEndTime) <= _dashAttackWindow;
        _lastAttackStartTime = Time.time;
        _playerFSM.ChangeState(PlayerState.Attacking);
        return true;
    }
    public bool TryHeavyAttack()
    {
        if (!_playerInputs.AreGameplayInputsEnabled || IsBlockedByLayingOrStandUp() || IsPlayerDead()) return false;
        if (!_isWeaponActive)
        {
            attackTimer = 0.0f;
            return false;
        }

        if (_playerFSM.CurrentState != PlayerState.Idle &&
            _playerFSM.CurrentState != PlayerState.Walking &&
            _playerFSM.CurrentState != PlayerState.Running &&
            !(_playerFSM.CurrentState == PlayerState.Blocking && _riposteTimer > 0f))
        {
            attackTimer = 0.0f;
            return false;
        }

        FaceAttackDirectionOnce();

        attackTimer -= Time.deltaTime;

        if (attackTimer <= 0.0f)
        {
            AudioManager.Instance.PlayPlayerAttackSwing();
            attackTimer = attackSFXInterval;
        }

        _isDashAttackActive = false;
        _lastAttackStartTime = Time.time;
        _playerFSM.ChangeState(PlayerState.Attacking);
        return true;
    }
    public void EndAttackRoutine()
    {
        DeactivateWeapon();

        if (_playerFSM.CurrentState == PlayerState.Attacking || _playerFSM.CurrentState == PlayerState.Skill)
        {
            _playerFSM.ChangeState(PlayerState.Idle);
        }
    }
    public void ActivateWeapon(bool isHeavyAttack)
    {
        if (!_isWeaponActive || IsPlayerDead()) return;

        IsHeavyAttackActive = isHeavyAttack;
        OnAttackSwing?.Invoke(isHeavyAttack);
        float attackMultiplier = isHeavyAttack ? 2.2f : 1.0f;

        if (_isDashAttackActive && !isHeavyAttack)
        {
            attackMultiplier *= _dashAttackDamageMultiplier;
        }

        if (_riposteTimer > 0f)
        {
            attackMultiplier *= _riposteDamageMultiplier;
            _riposteTimer = 0f;
        }

        float grossDamage = CalculateGrossDamage(attackMultiplier);

        if (_weaponHitbox != null)
        {
            _weaponHitbox.SetDamage(grossDamage, isHeavyAttack);
            _weaponHitbox.EnableHitbox();
        }

        float impulseForce = isHeavyAttack ? _heavyAttackImpulse : _lightAttackImpulse;
        if (_isDashAttackActive && !isHeavyAttack)
        {
            impulseForce += _dashAttackImpulseBonus;
        }

        if (_playerMovement != null)
        {
            _playerMovement.ApplyCombatImpulse(impulseForce);
        }
    }
    public void DeactivateWeapon()
    {
        IsHeavyAttackActive = false;
        _isDashAttackActive = false;
        if (_weaponHitbox != null) _weaponHitbox.DisableHitbox();
    }
    private void SetLockOnTarget(Transform newTarget)
    {
        if (_lockOnTarget == newTarget) return;

        _lockOnTarget = newTarget;
        _lockOnTargetCollider = null;

        if (_lockOnTarget != null)
        {
            if (!_lockOnTarget.TryGetComponent(out _lockOnTargetCollider))
                _lockOnTargetCollider = _lockOnTarget.GetComponentInChildren<Collider>();

            UpdateFootIndicatorPosition();
            PlayFootIndicatorScaleTween();
        }
        else
        {
            CancelIndicatorTween();
            if (_footIndicatorInstance != null && _footIndicatorInstance.activeSelf)
                _footIndicatorInstance.SetActive(false);
        }

        OnLockOnTargetChanged?.Invoke(_lockOnTarget);
    }
    private Transform ResolveTargetTransform(Collider col)
    {
        if (col == null) return null;

        Health health = col.GetComponentInParent<Health>();
        if (health != null)
            return health.transform;

        if (col.attachedRigidbody != null)
            return col.attachedRigidbody.transform;

        return col.transform;
    }
    private bool IsTagBlacklisted(string tagToCheck)
    {
        if (string.IsNullOrWhiteSpace(tagToCheck) || _lockOnTagBlacklist == null || _lockOnTagBlacklist.Count == 0)
            return false;

        string trimmedTag = tagToCheck.Trim();
        for (int i = 0; i < _lockOnTagBlacklist.Count; i++)
        {
            string blacklisted = _lockOnTagBlacklist[i];
            if (string.IsNullOrWhiteSpace(blacklisted)) continue;

            if (string.Equals(trimmedTag, blacklisted.Trim(), StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
    private bool IsTargetBlacklisted(Transform target, Collider sourceCollider = null)
    {
        if (target == null) return true;

        if (IsTagBlacklisted(target.tag))
            return true;

        if (sourceCollider != null && IsTagBlacklisted(sourceCollider.tag))
            return true;

        string categoryTag = GetTargetCategoryTag(target, sourceCollider);
        return IsTagBlacklisted(categoryTag);
    }
    /// <summary>
    /// Obtiene el Tag de categoría del objetivo revisando su jerarquía ascendente, el collider detectado y sus hijos directos.
    /// </summary>
    private string GetTargetCategoryTag(Transform target, Collider sourceCollider = null)
    {
        if (target == null) return "Untagged";

        Transform current = target;
        while (current != null)
        {
            if (!current.CompareTag("Untagged"))
                return current.tag;

            current = current.parent;
        }

        if (sourceCollider != null)
        {
            Transform colCurrent = sourceCollider.transform;
            while (colCurrent != null && colCurrent != target)
            {
                if (!colCurrent.CompareTag("Untagged"))
                    return colCurrent.tag;

                colCurrent = colCurrent.parent;
            }
        }

        for (int i = 0; i < target.childCount; i++)
        {
            Transform child = target.GetChild(i);
            if (!child.CompareTag("Untagged") && !child.CompareTag("InteractPrompt"))
                return child.tag;
        }

        return "Untagged";
    }
    private bool IsEnemyValid(Transform enemyTransform, Collider sourceCollider = null)
    {
        if (enemyTransform == null || !enemyTransform.gameObject.activeInHierarchy)
            return false;

        if (IsTargetBlacklisted(enemyTransform, sourceCollider))
            return false;

        Health enemyHealth = enemyTransform.GetComponentInParent<Health>();
        if (enemyHealth != null && enemyHealth.CurrentHealth <= 0f)
            return false;

        return Vector3.Distance(transform.position, enemyTransform.position) <= _lockOnRadius;
    }
    private Transform FindClosestEnemyInRange(Transform excludeTarget = null, string requiredTag = null)
    {
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, _lockOnRadius, _hitEnemiesBuffer, _enemyLayer);
        float closestDistance = Mathf.Infinity;
        Transform closestEnemy = null;

        bool filterByTag = !string.IsNullOrEmpty(requiredTag);

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = _hitEnemiesBuffer[i];
            Transform candidate = ResolveTargetTransform(col);
            if (candidate == null || candidate == excludeTarget || !IsEnemyValid(candidate, col))
                continue;

            if (filterByTag)
            {
                string candidateTag = GetTargetCategoryTag(candidate, col);
                if (!string.Equals(candidateTag, requiredTag, StringComparison.OrdinalIgnoreCase))
                    continue;
            }

            float distance = Vector3.Distance(transform.position, candidate.position);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestEnemy = candidate;
            }
        }

        return closestEnemy;
    }
    /// <summary>
    /// Cuando el jugador recibe daño y NO tiene objetivo fijado previamente,
    /// fija automáticamente al enemigo atacante sin interrumpir fijados ya activos.
    /// </summary>
    private void HandlePlayerTakeDamage(float damageAmount)
    {
        if (!_autoLockOnWhenDamaged || IsPlayerDead()) return;

        // Solo asistir si no hay un enemigo fijado previamente
        if (_lockOnTarget != null) return;

        Transform attackerTarget = null;

        if (_playerHealth != null)
        {
            Transform explicitAttacker = _playerHealth.ConsumeRecentAttacker();
            if (explicitAttacker != null)
            {
                Health attackerHealth = explicitAttacker.GetComponentInParent<Health>();
                Transform resolvedAttacker = attackerHealth != null ? attackerHealth.transform : explicitAttacker;

                if (IsEnemyValid(resolvedAttacker))
                {
                    attackerTarget = resolvedAttacker;
                }
            }
        }

        if (attackerTarget == null)
        {
            attackerTarget = FindBestAttackerInRange();
        }

        if (attackerTarget != null)
        {
            SetLockOnTarget(attackerTarget);
        }
    }
    private Transform FindBestAttackerInRange()
    {
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, _lockOnRadius, _hitEnemiesBuffer, _enemyLayer);
        float bestScore = Mathf.Infinity;
        Transform bestAttacker = null;

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = _hitEnemiesBuffer[i];
            Transform candidate = ResolveTargetTransform(col);
            if (candidate == null || !IsEnemyValid(candidate, col))
                continue;

            Vector3 toPlayer = transform.position - candidate.position;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;

            float facingBonus = 0f;
            if (distance > 0.05f)
            {
                float dot = Vector3.Dot(candidate.forward, toPlayer / distance);
                if (dot > 0.35f)
                    facingBonus = -1.25f * dot;
            }

            float score = distance + facingBonus;
            if (score < bestScore)
            {
                bestScore = score;
                bestAttacker = candidate;
            }
        }

        return bestAttacker;
    }
    private void HandleLockOnTap()
    {
        if (!_playerInputs.AreGameplayInputsEnabled || IsBlockedByLayingOrStandUp() || IsPlayerDead()) return;

        if (_lockOnTarget == null)
        {
            SetLockOnTarget(FindClosestEnemyInRange());
            return;
        }

        if (!TrySwitchLockOnCategory())
        {
            SetLockOnTarget(null);
        }
    }
    private void HandleLockOnHold()
    {
        if (!_playerInputs.AreGameplayInputsEnabled || IsBlockedByLayingOrStandUp() || IsPlayerDead()) return;

        if (_lockOnTarget != null)
        {
            SetLockOnTarget(null);
        }
    }
    private void SwitchLockOnTarget(float scrollDirection)
    {
        if (!_playerInputs.AreGameplayInputsEnabled || IsBlockedByLayingOrStandUp() || IsPlayerDead()) return;
        if (_lockOnTarget == null || _switchTargetTimer > 0f) return;

        string currentTag = GetTargetCategoryTag(_lockOnTarget);
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, _lockOnRadius, _hitEnemiesBuffer, _enemyLayer);
        _nearbyEnemiesCache.Clear();

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = _hitEnemiesBuffer[i];
            Transform candidate = ResolveTargetTransform(col);
            if (candidate == null || !IsEnemyValid(candidate, col))
                continue;

            if (!string.Equals(GetTargetCategoryTag(candidate, col), currentTag, StringComparison.OrdinalIgnoreCase))
                continue;

            if (!_nearbyEnemiesCache.Contains(candidate))
                _nearbyEnemiesCache.Add(candidate);
        }

        if (IsEnemyValid(_lockOnTarget) && !_nearbyEnemiesCache.Contains(_lockOnTarget))
        {
            _nearbyEnemiesCache.Add(_lockOnTarget);
        }

        if (_nearbyEnemiesCache.Count <= 1) return;

        _nearbyEnemiesCache.Sort((a, b) =>
        {
            if (_mainCamera != null)
            {
                float screenXA = _mainCamera.WorldToScreenPoint(a.position).x;
                float screenXB = _mainCamera.WorldToScreenPoint(b.position).x;
                return screenXA.CompareTo(screenXB);
            }

            Vector3 dirA = a.position - transform.position;
            Vector3 dirB = b.position - transform.position;
            return Mathf.Atan2(dirA.z, dirA.x).CompareTo(Mathf.Atan2(dirB.z, dirB.x));
        });

        int currentIndex = _nearbyEnemiesCache.IndexOf(_lockOnTarget);
        if (currentIndex == -1) currentIndex = 0;

        int step = scrollDirection > 0f ? 1 : -1;
        int nextIndex = (currentIndex + step + _nearbyEnemiesCache.Count) % _nearbyEnemiesCache.Count;

        _switchTargetTimer = _targetSwitchCooldown;
        SetLockOnTarget(_nearbyEnemiesCache[nextIndex]);
    }
    public bool TrySwitchLockOnCategory()
    {
        if (_lockOnTarget == null) return false;

        string currentTag = GetTargetCategoryTag(_lockOnTarget);
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, _lockOnRadius, _hitEnemiesBuffer, _enemyLayer);
        _nearbyTagsCache.Clear();

        if (!string.IsNullOrEmpty(currentTag) && !IsTagBlacklisted(currentTag))
        {
            _nearbyTagsCache.Add(currentTag);
        }

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = _hitEnemiesBuffer[i];
            Transform candidate = ResolveTargetTransform(col);
            if (candidate == null || !IsEnemyValid(candidate, col))
                continue;

            string candidateTag = GetTargetCategoryTag(candidate, col);
            if (string.IsNullOrEmpty(candidateTag) || IsTagBlacklisted(candidateTag))
                continue;

            bool alreadyCached = false;
            for (int t = 0; t < _nearbyTagsCache.Count; t++)
            {
                if (string.Equals(_nearbyTagsCache[t], candidateTag, StringComparison.OrdinalIgnoreCase))
                {
                    alreadyCached = true;
                    break;
                }
            }

            if (!alreadyCached)
            {
                _nearbyTagsCache.Add(candidateTag);
            }
        }

        if (_nearbyTagsCache.Count <= 1) return false;

        _nearbyTagsCache.Sort(StringComparer.OrdinalIgnoreCase);

        int currentTagIndex = -1;
        for (int i = 0; i < _nearbyTagsCache.Count; i++)
        {
            if (string.Equals(_nearbyTagsCache[i], currentTag, StringComparison.OrdinalIgnoreCase))
            {
                currentTagIndex = i;
                break;
            }
        }
        if (currentTagIndex == -1) currentTagIndex = 0;

        for (int offset = 1; offset < _nearbyTagsCache.Count; offset++)
        {
            int nextTagIndex = (currentTagIndex + offset) % _nearbyTagsCache.Count;
            string nextTag = _nearbyTagsCache[nextTagIndex];

            Transform nextCategoryTarget = FindClosestEnemyInRange(_lockOnTarget, nextTag);
            if (nextCategoryTarget != null)
            {
                _switchTargetTimer = _targetSwitchCooldown;
                SetLockOnTarget(nextCategoryTarget);
                return true;
            }
        }

        return false;
    }
    private void CheckLockTargetValid()
    {
        if (_lockOnTarget == null) return;

        if (IsPlayerDead())
        {
            SetLockOnTarget(null);
            return;
        }

        if (!IsEnemyValid(_lockOnTarget))
        {
            string previousTag = GetTargetCategoryTag(_lockOnTarget);
            Transform nextEnemy = FindClosestEnemyInRange(_lockOnTarget, previousTag);

            if (nextEnemy == null)
            {
                nextEnemy = FindClosestEnemyInRange(_lockOnTarget);
            }

            SetLockOnTarget(nextEnemy);
        }
    }
    private void FaceAttackDirectionOnce()
    {
        if (_lockOnTarget != null)
        {
            Vector3 directionToTarget = _lockOnTarget.position - transform.position;
            directionToTarget.y = 0f;
            if (directionToTarget.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(directionToTarget);
            }
        }
        else if (_playerInputs.CurrentDeviceMode == "Mobile_Touch")
        {
            SnapForMobileTouch();
        }
        else if (_playerInputs.IsGamepadMode)
        {
            SnapToGamepadAim();
        }
        else
        {
            SnapToMouse();
        }
    }

    private void UpdateGamepadAimVector()
    {
        if (_playerInputs == null)
            return;

        float maxRadius = Mathf.Max(0.5f, _gamepadAimMaxRadius);
        float idleRadius = Mathf.Clamp(_gamepadAimIdleRadius, 0.25f, maxRadius);

        Vector2 rawAim = _playerInputs.IsGamepadMode
            ? Vector2.ClampMagnitude(_playerInputs.AimInput, 1f)
            : Vector2.zero;

        float aimMagnitude = rawAim.magnitude;
        IsGamepadAimStickActive = _playerInputs.IsGamepadMode &&
                                  _playerInputs.AreGameplayInputsEnabled &&
                                  aimMagnitude >= _gamepadAimDeadzone;

        Vector3 targetOffset;
        if (IsGamepadAimStickActive)
        {
            Vector3 stickWorldDir = ConvertStickToWorldDirection(rawAim);
            if (stickWorldDir.sqrMagnitude > 0.001f)
                _currentGamepadAimDirection = stickWorldDir;

            float t = Mathf.InverseLerp(_gamepadAimDeadzone, 1f, aimMagnitude);
            float radius = Mathf.Lerp(idleRadius, maxRadius, t);
            targetOffset = _currentGamepadAimDirection * radius;
        }
        else
        {
            Vector3 moveDir = ConvertStickToWorldDirection(_playerInputs.MoveInput);
            if (moveDir.sqrMagnitude > 0.001f)
            {
                _currentGamepadAimDirection = moveDir;
            }
            else
            {
                Vector3 forwardXZ = transform.forward;
                forwardXZ.y = 0f;
                if (forwardXZ.sqrMagnitude > 0.001f)
                    _currentGamepadAimDirection = forwardXZ.normalized;
            }

            targetOffset = _currentGamepadAimDirection * idleRadius;
        }

        float blend = 1f - Mathf.Exp(-Mathf.Max(1f, _gamepadReticleLerpSpeed) * Time.deltaTime);
        _currentGamepadAimOffset = Vector3.Lerp(_currentGamepadAimOffset, targetOffset, blend);
        _currentGamepadAimOffset = Vector3.ClampMagnitude(_currentGamepadAimOffset, maxRadius);

        GamepadReticleWorldPos = GamepadReticleAnchorWorldPos + _currentGamepadAimOffset;
    }

    private Vector3 ConvertStickToWorldDirection(Vector2 stickInput)
    {
        if (stickInput.sqrMagnitude < 0.01f)
            return Vector3.zero;

        float targetAngle = Mathf.Atan2(stickInput.x, stickInput.y) * Mathf.Rad2Deg;
        if (_mainCamera != null)
            targetAngle += _mainCamera.transform.eulerAngles.y;

        return (Quaternion.Euler(0f, targetAngle, 0f) * Vector3.forward).normalized;
    }

    private void SnapToGamepadAim()
    {
        if (IsGamepadAimStickActive && _currentGamepadAimDirection.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(_currentGamepadAimDirection);
            return;
        }

        Vector3 moveDir = ConvertStickToWorldDirection(_playerInputs.MoveInput);
        Vector3 searchForward = moveDir.sqrMagnitude > 0.01f ? moveDir : transform.forward;
        searchForward.y = 0f;

        Transform assistedEnemy = FindBestMobileSoftAimTarget(searchForward.normalized);
        if (assistedEnemy != null)
        {
            Vector3 toEnemy = assistedEnemy.position - transform.position;
            toEnemy.y = 0f;
            if (toEnemy.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(toEnemy.normalized);
                return;
            }
        }

        if (moveDir.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(moveDir);
        }
    }
    private void SnapForMobileTouch()
    {
        Vector3 desiredDir = GetMobileStickWorldDirection();
        Vector3 searchForward = desiredDir.sqrMagnitude > 0.01f ? desiredDir : transform.forward;

        Transform assistedEnemy = FindBestMobileSoftAimTarget(searchForward);
        if (assistedEnemy != null)
        {
            Vector3 toEnemy = assistedEnemy.position - transform.position;
            toEnemy.y = 0f;
            if (toEnemy.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(toEnemy.normalized);
                return;
            }
        }

        if (desiredDir.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(desiredDir);
        }
    }
    private Vector3 GetMobileStickWorldDirection()
    {
        Vector2 input = _playerInputs.MoveInput;
        if (input.sqrMagnitude < 0.01f) return Vector3.zero;

        float targetAngle = Mathf.Atan2(input.x, input.y) * Mathf.Rad2Deg;
        if (_mainCamera != null)
        {
            targetAngle += _mainCamera.transform.eulerAngles.y;
        }

        return (Quaternion.Euler(0f, targetAngle, 0f) * Vector3.forward).normalized;
    }
    private Transform FindBestMobileSoftAimTarget(Vector3 referenceDirection)
    {
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, _mobileSoftAimRadius, _hitEnemiesBuffer, _enemyLayer);
        Transform bestTarget = null;
        float bestScore = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = _hitEnemiesBuffer[i];
            Transform candidate = ResolveTargetTransform(col);
            if (candidate == null || !IsEnemyValid(candidate, col)) continue;

            Vector3 toCandidate = candidate.position - transform.position;
            toCandidate.y = 0f;
            float dist = toCandidate.magnitude;
            if (dist < 0.05f) continue;

            float angle = Vector3.Angle(referenceDirection, toCandidate / dist);
            if (angle <= _mobileSoftAimAngle)
            {
                float score = dist + (angle * 0.04f);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestTarget = candidate;
                }
            }
        }

        return bestTarget;
    }
    private void SnapToMouse()
    {
        if (_playerInputs.CurrentDeviceMode == "PC_KeyboardMouse" && _mainCamera != null && Mouse.current != null)
        {
            Ray ray = _mainCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            Plane groundPlane = new(Vector3.up, transform.position);
            if (groundPlane.Raycast(ray, out float rayDistance))
            {
                Vector3 point = ray.GetPoint(rayDistance);
                Vector3 directionToMouse = point - transform.position;
                directionToMouse.y = 0f;
                if (directionToMouse.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(directionToMouse);
                }
            }
        }
    }
    private void CombatRotation()
    {
        if (_playerFSM.CurrentState == PlayerState.Dodging ||
            _playerFSM.CurrentState == PlayerState.Attacking ||
            _playerFSM.CurrentState == PlayerState.Skill)
        {
            return;
        }

        if (_lockOnTarget != null)
        {
            Vector3 directionToTarget = _lockOnTarget.position - transform.position;
            directionToTarget.y = 0f;

            if (directionToTarget.sqrMagnitude > 0.1f)
            {
                transform.rotation = Quaternion.LookRotation(directionToTarget);
            }
        }
        else if (_playerFSM.CurrentState == PlayerState.Blocking)
        {
            if (_playerInputs.CurrentDeviceMode == "Mobile_Touch")
            {
                Vector3 stickDir = GetMobileStickWorldDirection();
                if (stickDir.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(stickDir);
                }
            }
            else if (_playerInputs.IsGamepadMode)
            {
                if (_currentGamepadAimDirection.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(_currentGamepadAimDirection);
                }
            }
            else
            {
                SnapToMouse();
            }
        }
        else if (_playerInputs.IsGamepadMode && IsGamepadAimStickActive && _currentGamepadAimDirection.sqrMagnitude > 0.01f)
        {
            Quaternion targetRot = Quaternion.LookRotation(_currentGamepadAimDirection);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 16f * Time.deltaTime);
        }
    }
}