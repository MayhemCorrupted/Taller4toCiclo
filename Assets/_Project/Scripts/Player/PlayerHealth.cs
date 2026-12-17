using System;
using UnityEngine;

[RequireComponent(typeof(PlayerStats))]
[RequireComponent(typeof(PlayerStamina))]
[RequireComponent(typeof(PlayerFSM))]
public class PlayerHealth : Health
{
    public event Action OnHurt;
    public event Action OnHealed;
    public event Action OnBlockHit;
    public event Action OnPlayerDeath;
    [SerializeField] private float _invulnerabilityDuration = 0.5f;
    private float _invulnerabilityTimer = 0f;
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

        _statsSystem.OnStatsUpdated += SetHealth;
    }
    private void OnDestroy()
    {
        _statsSystem.OnStatsUpdated -= SetHealth;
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

        AudioManager.Instance.PlayPlayerHurt();

        float unmitigatedDamage = (incomingDamage * 100f) / (100f + _defense);
        float finalDamage = unmitigatedDamage;

        if (_playerFSM.CurrentState == PlayerState.Blocking)
        {
            finalDamage *= 0.4f;
            float blockStaminaCost = 10f + (unmitigatedDamage * 0.5f);

            if (_staminaSystem.HasEnoughStamina(blockStaminaCost))
            {
                _staminaSystem.UseStamina(blockStaminaCost);
                _currentHealth -= finalDamage;
                OnTakingDamage(finalDamage);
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