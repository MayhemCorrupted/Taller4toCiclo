using System.Collections.Generic;
using UnityEngine;
using System;

[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(Rigidbody))]
public class PlayerProjectile : MonoBehaviour
{
    [SerializeField] private float _speed = 18f;
    [SerializeField] private float _lifetime = 3f;
    [SerializeField] private LayerMask _enemyLayer;
    [SerializeField] private LayerMask _wallLayer;
    [Min(0.05f)][SerializeField] private float _wallCheckRadius = 0.2f;
    [Range(0.1f, 0.95f)][SerializeField] private float _maxWallNormalY = 0.7f;

    private Vector3 _direction;
    private float _damage;
    private bool _isInitialized = false;
    private readonly HashSet<Health> _hitEnemies = new();
    private readonly RaycastHit[] _wallHitBuffer = new RaycastHit[4];
    public static event Action<Health> OnAnyProjectileHitEnemy;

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

    public void Init(Vector3 direction, float damageAmount)
    {
        Vector3 flatDirection = new(direction.x, 0f, direction.z);
        _direction = flatDirection.sqrMagnitude > 0.0001f ? flatDirection.normalized : transform.forward;
        _damage = damageAmount;
        _isInitialized = true;

        Vector3 backOrigin = transform.position - (_direction * 0.85f);
        if (CheckWallSweep(backOrigin, _direction, 0.85f + _wallCheckRadius))
        {
            Destroy(gameObject);
            return;
        }

        Destroy(gameObject, _lifetime);
    }

    private void Update()
    {
        if (!_isInitialized) return;

        float step = _speed * Time.deltaTime;
        if (CheckWallSweep(transform.position, _direction, step))
        {
            Destroy(gameObject);
            return;
        }

        transform.position += step * _direction;
    }

    private bool CheckWallSweep(Vector3 origin, Vector3 direction, float distance)
    {
        if (_wallLayer == 0 || distance <= 0f) return false;

        int hitCount = Physics.SphereCastNonAlloc(origin, _wallCheckRadius, direction, _wallHitBuffer, distance, _wallLayer, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hitCount; i++)
        {
            if (Mathf.Abs(_wallHitBuffer[i].normal.y) < _maxWallNormalY)
                return true;
        }

        return false;
    }

    private bool IsConvexVerticalWallHit(Collider other)
    {
        if (other is MeshCollider meshCol && !meshCol.convex)
            return false;

        Vector3 closest = other.ClosestPoint(transform.position);
        Vector3 offset = transform.position - closest;
        if (offset.sqrMagnitude < 0.00001f)
            return true;

        Vector3 normal = offset.normalized;
        return Mathf.Abs(normal.y) < _maxWallNormalY;
    }

    private void OnTriggerEnter(Collider other)
    {
        int otherLayer = 1 << other.gameObject.layer;

        if ((otherLayer & _wallLayer) != 0)
        {
            if (IsConvexVerticalWallHit(other))
                Destroy(gameObject);
            return;
        }

        if (BreakableObject.TryBreakFromProjectile(other, _damage))
            return;

        if ((otherLayer & _enemyLayer) != 0)
        {
            Health enemyHealth = other.GetComponentInParent<Health>();
            if (enemyHealth != null && !_hitEnemies.Contains(enemyHealth))
            {
                AudioManager.Instance.PlayEnemyGrunt();
                enemyHealth.TakeDamage(_damage);

                _hitEnemies.Add(enemyHealth);
                OnAnyProjectileHitEnemy?.Invoke(enemyHealth);
            }
            CameraShakeManager.Instance.ShakeLightHit();
        }
    }
}