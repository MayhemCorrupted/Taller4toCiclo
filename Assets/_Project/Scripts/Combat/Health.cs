using System;
using UnityEngine;
public class Health : MonoBehaviour
{
    public event Action<float> OnTakeDamage;
    public event Action OnDeath;
    public event Action OnHealthChanged;

    [SerializeField] protected float _maxHealth;
    [SerializeField] protected float _defense;
    protected float _currentHealth;
    protected float _currentDamageMultiplier = 1.0f; 
    public float MaxHealth => _maxHealth;
    public float CurrentHealth => _currentHealth;
    public float Defense => _defense;
    protected virtual void Awake()
    {
        _currentHealth = _maxHealth;
    }
    public virtual bool TakeDamage(float amount)
    {
        if (_currentHealth <= 0) return false;

        // AudioManager.Instance.PlayEnemyGrunt();

        float damage = (amount * 100) / (100 + _defense);

        damage *= _currentDamageMultiplier;

        _currentHealth -= damage;
        OnTakeDamage?.Invoke(damage);
        NotifyHealthChanged();

        Debug.Log($"{gameObject.name} Recibió {damage} daño. Vida actual: {_currentHealth}/{_maxHealth}");

        if (_currentHealth <= 0)
        {
            _currentHealth = 0;
            Die();
        }
        return true;
    }
    public void SetHealthValues(float maxHealth, float defense)
    {
        _maxHealth = maxHealth;
        _defense = defense;
        _currentHealth = _maxHealth;
        NotifyHealthChanged();
    }
    public void SetDamageMultiplier(float multiplier)
    {
        _currentDamageMultiplier = Mathf.Clamp01(multiplier);
    }
    public virtual void ResetHealth()
    {
        _currentHealth = _maxHealth;
        _currentDamageMultiplier = 1.0f;
        NotifyHealthChanged();
    }
    protected void OnTakingDamage(float damage)
    {
        OnTakeDamage?.Invoke(damage);
    }
    protected void NotifyHealthChanged()
    {
        OnHealthChanged?.Invoke();
    }
    protected virtual void Die()
    {
        OnDeath?.Invoke();
    }
}