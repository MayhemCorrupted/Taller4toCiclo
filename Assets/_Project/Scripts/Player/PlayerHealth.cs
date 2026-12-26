using System;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(PlayerStats))]
[RequireComponent(typeof(PlayerStamina))]
[RequireComponent(typeof(PlayerFSM))]
public class PlayerHealth : Health
{
    public event Action OnHurt;
    public event Action OnHealed;
    public event Action OnBlockHit;
    public event Action OnParrySuccess;
    public event Action OnPlayerDeath;
    [SerializeField] private float _invulnerabilityDuration = 0.5f;
    [Header("Parry / Bloqueo Perfecto y Retroceso de Bloqueo")]
    [SerializeField] private bool _enableParry = true;
    [Min(0.05f)][SerializeField] private float _parryWindow = 0.24f;
    [Min(0f)][SerializeField] private float _parryStaminaRestore = 20f;
    [Min(0f)][SerializeField] private float _parryEnemyKnockbackForce = 14.5f;
    [Min(0.05f)][SerializeField] private float _parryEnemyKnockbackDuration = 0.28f;
    [SerializeField] private float _parryHitStopDuration = 0.12f;
    [Min(0f)][SerializeField] private float _blockPlayerKnockbackForce = 11.5f;
    [SerializeField] private float _blockHitStopDuration = 0.045f;
    [SerializeField] private float _bossMaxHealthThreshold = 450f;
    private float _invulnerabilityTimer = 0f;
    private float _blockEnteredTime = -999f;
    private PlayerMovement _playerMovement;
    private PlayerStats _statsSystem;
    private PlayerStamina _staminaSystem;
    private PlayerFSM _playerFSM;
    private Transform _recentAttacker;
    private int _recentAttackerFrame = -1;
    private bool _hasInitializedHealth = false;
    public bool IsDodgeInvulnerable { get; set; } = false;
    protected override void Awake()
    {
        _statsSystem = GetComponent<PlayerStats>();
        _staminaSystem = GetComponent<PlayerStamina>();
        _playerFSM = GetComponent<PlayerFSM>();
        _playerMovement = GetComponent<PlayerMovement>();

        _statsSystem.OnStatsUpdated += SetHealth;
        if (_playerFSM != null)
            _playerFSM.OnStateChanged += HandleFSMStateChanged;
    }
    private void OnDestroy()
    {
        _statsSystem.OnStatsUpdated -= SetHealth;
        if (_playerFSM != null)
            _playerFSM.OnStateChanged -= HandleFSMStateChanged;
    }
    private void HandleFSMStateChanged(PlayerState newState)
    {
        if (newState == PlayerState.Blocking)
        {
            _blockEnteredTime = Time.time;
        }
    }
    private void Update()
    {
        if (_invulnerabilityTimer > 0)
        {
            _invulnerabilityTimer -= Time.deltaTime;
        }
    }
    public override void ResetHealth()
    {
        base.ResetHealth();
        _hasInitializedHealth = true;
        _invulnerabilityTimer = 0f;
        IsDodgeInvulnerable = false;
        _recentAttacker = null;
        _recentAttackerFrame = -1;
    }
    public void SetHealth()
    {
        _maxHealth = _statsSystem.MaxHealth;
        _defense = _statsSystem.Defense;

        bool isDeadState = _playerFSM != null &&
                           (_playerFSM.CurrentState == PlayerState.Knockout || _playerFSM.CurrentState == PlayerState.Death);

        if (!_hasInitializedHealth && !isDeadState && _currentHealth <= 0)
        {
            _currentHealth = _maxHealth;
            _hasInitializedHealth = true;
            NotifyHealthChanged();
        }
        else if (_currentHealth > 0)
        {
            _hasInitializedHealth = true;
        }
    }
    public void RegisterAttacker(Transform attacker)
    {
        _recentAttacker = attacker;
        _recentAttackerFrame = Time.frameCount;
    }
    public Transform ConsumeRecentAttacker()
    {
        Transform attacker = _recentAttackerFrame == Time.frameCount ? _recentAttacker : null;
        _recentAttacker = null;
        _recentAttackerFrame = -1;
        return attacker;
    }
    public bool TakeDamage(float incomingDamage, Transform attacker)
    {
        RegisterAttacker(attacker);
        bool damaged = TakeDamage(incomingDamage);
        if (!damaged)
        {
            _recentAttacker = null;
            _recentAttackerFrame = -1;
        }
        return damaged;
    }
    public override bool TakeDamage(float incomingDamage)
    {
        if (_currentHealth <= 0 || _invulnerabilityTimer > 0 || IsDodgeInvulnerable)
            return false;

        float unmitigatedDamage = (incomingDamage * 100f) / (100f + _defense);
        if (_statsSystem != null)
            unmitigatedDamage *= _statsSystem.VesaniaIncomingDamageMultiplier;

        float finalDamage = unmitigatedDamage;

        if (_playerFSM.CurrentState == PlayerState.Blocking)
        {
            bool isPerfectParry = _enableParry && (Time.time - _blockEnteredTime) <= _parryWindow;
            if (isPerfectParry)
            {
                if (_parryStaminaRestore > 0f && _staminaSystem != null)
                    _staminaSystem.RestoreStamina(_parryStaminaRestore);

                if (AudioManager.Instance != null)
                    AudioManager.Instance.PlayPlayerAttackConnect();

                if (CameraShakeManager.Instance != null)
                {
                    CameraShakeManager.Instance.ShakeParryHit();
                    CameraShakeManager.Instance.TriggerHitStop(_parryHitStopDuration);
                }

                ApplyParryKnockbackToAttacker();
                _invulnerabilityTimer = _invulnerabilityDuration;
                OnBlockHit?.Invoke();
                OnParrySuccess?.Invoke();
                return false;
            }

            AudioManager.Instance.PlayPlayerHurt();
            finalDamage *= 0.4f;
            float blockStaminaCost = 10f + (unmitigatedDamage * 0.5f);

            if (_staminaSystem.HasEnoughStamina(blockStaminaCost))
            {
                _staminaSystem.UseStamina(blockStaminaCost);
                _currentHealth -= finalDamage;
                OnTakingDamage(finalDamage);
                ApplyPlayerBlockRecoil();

                if (CameraShakeManager.Instance != null)
                {
                    CameraShakeManager.Instance.ShakeBlockHit();
                    if (_blockHitStopDuration > 0f)
                        CameraShakeManager.Instance.TriggerHitStop(_blockHitStopDuration);
                }

                OnBlockHit?.Invoke();
            }
            else
            {
                _staminaSystem.ExhaustStamina();
                _currentHealth -= unmitigatedDamage;
                OnTakingDamage(unmitigatedDamage);
                if (_currentHealth > 0)
                {
                    _playerFSM.ChangeState(PlayerState.Hurt);
                    OnHurt?.Invoke();
                }
            }
        }
        else
        {
            AudioManager.Instance.PlayPlayerHurt();
            _currentHealth -= finalDamage;
            OnTakingDamage(finalDamage);
            if (_currentHealth > 0)
            {
                _playerFSM.ChangeState(PlayerState.Hurt);
                OnHurt?.Invoke();
            }
        }

        _invulnerabilityTimer = _invulnerabilityDuration;
        NotifyHealthChanged();

        if (_currentHealth <= 0)
        {
            _currentHealth = 0;
            Die();
        }
        return true;
    }
    public void ConsumeHealth(float amount)
    {
        if (_currentHealth <= 0) return;

        _currentHealth -= amount;
        NotifyHealthChanged();

        if (_currentHealth <= 0)
        {
            _currentHealth = 0;
            Die();
        }
    }
    public void Heal(float amount)
    {
        if (_currentHealth <= 0) return;

        _currentHealth += amount;
        if (_currentHealth > _maxHealth) _currentHealth = _maxHealth;
        NotifyHealthChanged();
        OnHealed?.Invoke();
    }
    public void TakeDirectDamage(float amount)
    {
        if (_currentHealth <= 0) return;

        _currentHealth -= amount;
        NotifyHealthChanged();

        if (_currentHealth <= 0)
        {
            _currentHealth = 0;
            Die();
        }
    }
    private void ApplyPlayerBlockRecoil()
    {
        if (_playerMovement == null || _blockPlayerKnockbackForce <= 0f) return;

        Vector3 recoilDir = -transform.forward;
        Transform attacker = _recentAttackerFrame == Time.frameCount ? _recentAttacker : null;
        if (attacker != null)
        {
            Vector3 away = transform.position - attacker.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.0001f)
                recoilDir = away.normalized;
        }

        _playerMovement.ApplyBlockRecoil(recoilDir, _blockPlayerKnockbackForce);
    }

    private void ApplyParryKnockbackToAttacker()
    {
        if (_parryEnemyKnockbackForce <= 0f) return;

        Transform attacker = _recentAttackerFrame == Time.frameCount ? _recentAttacker : null;
        if (attacker == null) return;

        Health attackerHealth = attacker.GetComponentInParent<Health>();
        if (attackerHealth != null)
        {
            if (attackerHealth.MaxHealth >= _bossMaxHealthThreshold ||
                attackerHealth.gameObject.name.IndexOf("Vileutch", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return;
            }
        }

        Vector3 pushDir = attacker.position - transform.position;
        pushDir.y = 0f;
        if (pushDir.sqrMagnitude < 0.0001f)
            pushDir = transform.forward;
        pushDir.y = 0f;
        if (pushDir.sqrMagnitude < 0.0001f) return;
        pushDir.Normalize();

        EntityMovement entityMovement = attacker.GetComponentInParent<EntityMovement>();
        if (entityMovement != null)
        {
            entityMovement.ApplyExternalKnockback(pushDir, _parryEnemyKnockbackForce, _parryEnemyKnockbackDuration);
            return;
        }

        NavMeshAgent agent = attacker.GetComponentInParent<NavMeshAgent>();
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.Move(pushDir * (_parryEnemyKnockbackForce * 0.08f));
        }
    }
    protected override void Die()
    {
        _recentAttacker = null;
        _recentAttackerFrame = -1;
        OnPlayerDeath?.Invoke();
        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.CurrentLives <= 1)
            {
                _playerFSM.ChangeState(PlayerState.Death);
            }
            else
            {
                _playerFSM.ChangeState(PlayerState.Knockout);
            }
        }
    }
}