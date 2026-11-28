using System.Collections;
using UnityEngine;
[RequireComponent(typeof(Rigidbody))]
public class Pendulum : MonoBehaviour
{
    public enum SwingAxis { X, Y, Z }
    [Header("Movimiento del Péndulo")]
    [SerializeField] private float _speed = 1.5f;
    [Tooltip("90 = llega totalmente horizontal a ambos lados (-90° a +90°).")]
    [SerializeField] private float _limit = 90f;
    [SerializeField] private SwingAxis _axis = SwingAxis.Z;
    [SerializeField] private bool _invertDirection = false;
    [Tooltip("Desincroniza varios péndulos con un ángulo inicial aleatorio.")]
    [SerializeField] private bool _randomStart = false;
    [Tooltip("1.57 = empieza arriba en horizontal, 0 = empieza abajo en vertical.")]
    [SerializeField] private float _startOffset = 0f;
    [Header("Detección Trigger (Sin Collider Sólido)")]
    [Tooltip("Opcional: Collider de la hoja/hacha. Si se deja vacío, se busca automáticamente en los hijos.")]
    [SerializeField] private Collider _bladeTrigger;
    [Header("Daño y Empuje Fuerte (Knockback)")]
    [SerializeField] private float _damage = 60f;
    [SerializeField] private bool _applyKnockback = true;
    [SerializeField] private float _knockbackForce = 24f;
    [SerializeField] private float _knockbackDuration = 0.32f;
    [Range(0f, 1f)]
    [SerializeField] private float _blockKnockbackMultiplier = 0.6f;
    private Rigidbody _rb;
    private Vector3 _lastBladePosition;
    private Vector3 _swingVelocity;
    private Coroutine _knockbackCoroutine;

    private void Awake()
    {
        if (_randomStart)
        {
            _startOffset = Random.Range(0f, Mathf.PI * 2f);
        }

        ConfigurePhysicsAsTrigger();
    }
    private void Start()
    {
        _lastBladePosition = GetBladeWorldPosition();
    }
    private void Update()
    {
        float direction = _invertDirection ? -1f : 1f;
        float angle = _limit * direction * Mathf.Sin((Time.time * _speed) + _startOffset);

        Vector3 euler = Vector3.zero;
        switch (_axis)
        {
            case SwingAxis.X: euler.x = angle; break;
            case SwingAxis.Y: euler.y = angle; break;
            case SwingAxis.Z: euler.z = angle; break;
        }

        transform.localRotation = Quaternion.Euler(euler);
    }
    private void LateUpdate()
    {
        Vector3 currentBladePos = GetBladeWorldPosition();

        if (Time.deltaTime > 0f)
        {
            _swingVelocity = (currentBladePos - _lastBladePosition) / Time.deltaTime;
        }

        _lastBladePosition = currentBladePos;
    }
    private void ConfigurePhysicsAsTrigger()
    {
        _rb = GetComponent<Rigidbody>();
        _rb.isKinematic = true;
        _rb.useGravity = false;
        _rb.interpolation = RigidbodyInterpolation.Interpolate;

        Collider[] allColliders = GetComponentsInChildren<Collider>(includeInactive: true);
        for (int i = 0; i < allColliders.Length; i++)
        {
            allColliders[i].isTrigger = true;
            if (_bladeTrigger == null)
            {
                _bladeTrigger = allColliders[i];
            }
        }
    }
    private Vector3 GetBladeWorldPosition()
    {
        return _bladeTrigger != null ? _bladeTrigger.bounds.center : transform.position;
    }
    private void OnTriggerEnter(Collider other)
    {
        TryApplyPendulumHit(other);
    }
    private void OnTriggerStay(Collider other)
    {
        TryApplyPendulumHit(other);
    }
    private void TryApplyPendulumHit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        PlayerHealth playerHealth = other.GetComponent<PlayerHealth>();
        if (playerHealth == null)
            playerHealth = other.GetComponentInParent<PlayerHealth>();

        if (playerHealth == null) return;

        bool wasBlocking = playerHealth.TryGetComponent(out PlayerFSM fsm) && fsm.CurrentState == PlayerState.Blocking;

        bool hitConnected = playerHealth.TakeDamage(_damage);

        if (hitConnected && _applyKnockback)
        {
            if (playerHealth.TryGetComponent(out CharacterController cc))
            {
                Vector3 pushDir = CalculatePushDirection(playerHealth.transform.position);
                float finalForce = wasBlocking ? _knockbackForce * _blockKnockbackMultiplier : _knockbackForce;

                if (_knockbackCoroutine != null)
                {
                    StopCoroutine(_knockbackCoroutine);
                }

                _knockbackCoroutine = StartCoroutine(ApplyKnockbackRoutine(cc, pushDir, finalForce));
            }
        }
    }
    private Vector3 CalculatePushDirection(Vector3 playerPosition)
    {
        Vector3 horizontalVelocity = new Vector3(_swingVelocity.x, 0f, _swingVelocity.z);

        if (horizontalVelocity.sqrMagnitude < 0.05f)
        {
            Vector3 awayFromBlade = playerPosition - GetBladeWorldPosition();
            awayFromBlade.y = 0f;
            return awayFromBlade.sqrMagnitude > 0.001f ? awayFromBlade.normalized : transform.right;
        }

        return horizontalVelocity.normalized;
    }
    private IEnumerator ApplyKnockbackRoutine(CharacterController cc, Vector3 direction, float force)
    {
        float timer = 0f;

        while (timer < _knockbackDuration && cc != null && cc.enabled)
        {
            float progress = timer / _knockbackDuration;
            float currentForce = force * (1f - progress) * (1f - progress);

            cc.Move(direction * currentForce * Time.deltaTime);

            timer += Time.deltaTime;
            yield return null;
        }

        _knockbackCoroutine = null;
    }
}