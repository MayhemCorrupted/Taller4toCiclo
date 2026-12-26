using UnityEngine;
using UnityEngine.AI;
using System;
using System.Collections.Generic;

[RequireComponent(typeof(Collider))]
public class WeaponHitbox : MonoBehaviour
{
    public event Action OnEntityHit;
    public event Action<Health, bool> OnHitTarget;

    [Header("Knockback Direccional (Enemigos Normales)")]
    [SerializeField] private bool _enableEnemyKnockback = true;
    [Min(0f)][SerializeField] private float _lightKnockbackForce = 9.0f;
    [Min(0f)][SerializeField] private float _heavyKnockbackForce = 14.5f;
    [Min(0.05f)][SerializeField] private float _knockbackDuration = 0.22f;
    [SerializeField] private float _bossMaxHealthThreshold = 450f;

    private float _currentDamage;
    private Collider _hitboxCollider;
    private bool _isHeavyAttack;
    private readonly List<Health> _alreadyHitEntities = new();
    public bool IsActive => _hitboxCollider != null && _hitboxCollider.enabled;
    private void Awake()
    {
        _hitboxCollider = GetComponent<Collider>();
        _hitboxCollider.isTrigger = true;
        _hitboxCollider.enabled = false;
    }
    public void SetDamage(float damage, bool isHeavy = false)
    {
        _currentDamage = damage;
        _isHeavyAttack = isHeavy;
    }
    public void EnableHitbox()
    {
        _alreadyHitEntities.Clear();
        _hitboxCollider.enabled = true;
    }
    public void DisableHitbox()
    {
        _hitboxCollider.enabled = false;
    }
    private void OnTriggerEnter(Collider other)
    {
        TryHit(other);
    }
    private void TryHit(Collider other)
    {
        Health targetHealth = other.GetComponentInParent<Health>();
        if (targetHealth == null || targetHealth is PlayerHealth) return;
        if (_alreadyHitEntities.Contains(targetHealth)) return;

        if (!targetHealth.TakeDamage(_currentDamage)) return;

        _alreadyHitEntities.Add(targetHealth);
        OnEntityHit?.Invoke();
        OnHitTarget?.Invoke(targetHealth, _isHeavyAttack);

        bool isBreakable = targetHealth.GetComponent<BreakableObject>() != null;
        if (!isBreakable)
        {
            bool isBoss = IsBossTarget(targetHealth);
            bool killedTarget = targetHealth.CurrentHealth <= 0f;

            if (CameraShakeManager.Instance != null)
            {
                if (_isHeavyAttack) CameraShakeManager.Instance.ShakeHeavyHit();
                else CameraShakeManager.Instance.ShakeLightHit();

                if (killedTarget)
                {
                    if (isBoss) CameraShakeManager.Instance.TriggerBossKillHitStop();
                    else CameraShakeManager.Instance.TriggerKillHitStop();
                }
                else if (_isHeavyAttack)
                {
                    CameraShakeManager.Instance.TriggerHeavyHitStop();
                }
            }

            if (_enableEnemyKnockback && !killedTarget && !isBoss)
            {
                ApplyDirectionalKnockback(targetHealth);
            }
        }
#if UNITY_EDITOR
        Debug.Log($"{gameObject.name} Pegó a {other.name} daño inflingido: {_currentDamage}");
#endif
    }

    private bool IsBossTarget(Health targetHealth)
    {
        if (targetHealth == null) return false;
        if (targetHealth.MaxHealth >= _bossMaxHealthThreshold) return true;
        return targetHealth.gameObject.name.IndexOf("Vileutch", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void ApplyDirectionalKnockback(Health targetHealth)
    {
        float force = _isHeavyAttack ? _heavyKnockbackForce : _lightKnockbackForce;
        if (force <= 0f) return;

        Transform attackerRoot = transform.root;
        Vector3 pushDir = targetHealth.transform.position - attackerRoot.position;
        pushDir.y = 0f;

        if (pushDir.sqrMagnitude < 0.0001f)
            pushDir = attackerRoot.forward;

        pushDir.y = 0f;
        if (pushDir.sqrMagnitude < 0.0001f) return;
        pushDir.Normalize();

        EntityMovement entityMovement = targetHealth.GetComponent<EntityMovement>();
        if (entityMovement == null)
            entityMovement = targetHealth.GetComponentInParent<EntityMovement>();

        if (entityMovement != null)
        {
            entityMovement.ApplyExternalKnockback(pushDir, force, _knockbackDuration);
            return;
        }

        NavMeshAgent agent = targetHealth.GetComponent<NavMeshAgent>();
        if (agent == null)
            agent = targetHealth.GetComponentInParent<NavMeshAgent>();

        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.Move(pushDir * (force * 0.08f));
        }
    }
}
