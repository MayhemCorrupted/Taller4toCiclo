using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(Rigidbody))]
public class EntityProjectile : MonoBehaviour
{
    [SerializeField] private LayerMask _wallLayer;
    private Vector3 _direction;
    private float _speed;
    private float _damage;
    private float _knockbackForce;
    private Transform _owner;
    private bool _isInitialized = false;
    private readonly HashSet<PlayerHealth> _hitPlayers = new();

    private void Awake()
    {
        if (TryGetComponent(out Collider col))
            col.isTrigger = true;

        if (TryGetComponent(out Rigidbody rb))
        {
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        if (_wallLayer == 0)
            _wallLayer = LayerMask.GetMask("Wall");
    }

    public void Init(Vector3 direction, float speed, float dmg, float lifetime, Transform owner, float knockbackForce = 0f)
    {
        _direction = direction;
        _direction.y = 0f;
        _direction.Normalize();

        _speed = speed;
        _damage = dmg;
        _knockbackForce = knockbackForce;
        _owner = owner;
        _isInitialized = true;

        Destroy(gameObject, lifetime);
    }
    private void Update()
    {
        if (!_isInitialized) return;
        transform.position += _speed * Time.deltaTime * _direction;
    }
    private void OnTriggerEnter(Collider other)
    {
        if (_owner != null && (other.transform == _owner || other.transform.IsChildOf(_owner)))
            return;

        if (_wallLayer != 0 && ((1 << other.gameObject.layer) & _wallLayer) != 0)
        {
            Destroy(gameObject);
            return;
        }

        if (BreakableObject.TryBreakFromProjectile(other, _damage))
            return;

        if (other.CompareTag("Enemy"))
            return;

        PlayerHealth health = other.GetComponentInParent<PlayerHealth>();
        if (health != null && !_hitPlayers.Contains(health))
        {
            bool damageApplied = health.TakeDamage(_damage);
            if (damageApplied)
            {
                _hitPlayers.Add(health);
                if (_knockbackForce > 0f)
                {
                    PlayerMovement movement = other.GetComponentInParent<PlayerMovement>();
                    if (movement != null)
                    {
                        movement.ApplyKnockback(_direction, _knockbackForce);
                    }
                }
            }
        }
    }
}