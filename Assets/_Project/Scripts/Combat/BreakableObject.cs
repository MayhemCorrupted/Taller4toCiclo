using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
[Serializable] public struct EntityHealthEvent
{
    public UnityEvent OnHealthReached;
    public float requiredHealth;
}
[RequireComponent(typeof(Health))]
public class BreakableObject : MonoBehaviour
{
    [Header("Modularidad de Rotura")]
    [SerializeField] private bool _canBeBrokenByAttack = true;
    [SerializeField] private bool _canBeBrokenByDash = false;
    [SerializeField] private float _dashDamageAmount = 999f;

    [Header("Eventos por Umbral de Vida")]
    [SerializeField] private EntityHealthEvent[] _objectEvents;

    [Header("Piezas Mesh y Físicas de Destrucción")]
    [Tooltip("Opcional: Malla intacta que se ocultará al romperse (si usas un modelo entero + piezas aparte).")]
    [SerializeField] private GameObject _intactVisual;
    [Tooltip("Opcional: Contenedor padre de las piezas fracturadas que se activará al romperse.")]
    [SerializeField] private GameObject _fracturedContainer;
    [Tooltip("Array de piezas mesh que recibirán Rigidbody y Collider al romperse.")]
    [SerializeField] private Renderer[] _meshPieces;
    [Header("Fuerza de Explosión y Colisiones")]
    [SerializeField] private float _explosionForce = 3.5f;
    [SerializeField] private float _explosionRadius = 1.5f;
    [SerializeField] private float _upwardModifier = 0.45f;
    [SerializeField] private float _pieceMass = 0.4f;
    [Tooltip("Capas que las piezas rotas ignorarán (ej: Player, Ignore) para no bloquear el paso.")]
    [SerializeField] private LayerMask _piecesExcludeLayers;
    [Header("Desaparición de Piezas (LeanTween)")]
    [Tooltip("Segundos que las piezas permanecen en el suelo con físicas antes de encogerse.")]
    [SerializeField] private float _delayBeforeShrink = 2.0f;
    [Tooltip("Duración en segundos del encogimiento hasta desaparecer.")]
    [SerializeField] private float _shrinkDuration = 0.45f;
    [SerializeField] private LeanTweenType _shrinkEaseType = LeanTweenType.easeInBack;
    private Health _health;
    private bool[] _eventTriggeredState;
    private bool _isBroken;
    private readonly List<int> _activeTweenIds = new();
    private void Awake()
    {
        _health = GetComponent<Health>();

        if (_objectEvents != null)
        {
            _eventTriggeredState = new bool[_objectEvents.Length];
        }

        if (_health != null)
        {
            if (_canBeBrokenByAttack)
                _health.OnHealthChanged += CheckHealthThresholds;

            _health.OnDeath += HandleDeath;
        }
    }
    private void OnDestroy()
    {
        if (_health != null)
        {
            _health.OnHealthChanged -= CheckHealthThresholds;
            _health.OnDeath -= HandleDeath;
        }

        for (int i = 0; i < _activeTweenIds.Count; i++)
        {
            LeanTween.cancel(_activeTweenIds[i]);
        }
        _activeTweenIds.Clear();
    }
    [ContextMenu("Auto-Detectar Piezas Mesh en Hijos")]
    private void AutoDetectMeshPieces()
    {
        if (_fracturedContainer != null)
            _meshPieces = _fracturedContainer.GetComponentsInChildren<Renderer>(true);
        else
            _meshPieces = GetComponentsInChildren<Renderer>(true);
    }
    private void CheckHealthThresholds()
    {
        if (!_canBeBrokenByAttack || _objectEvents == null) return;

        for (int i = 0; i < _objectEvents.Length; i++)
        {
            if (_eventTriggeredState[i]) continue;

            if (_health.CurrentHealth <= _objectEvents[i].requiredHealth)
            {
                _eventTriggeredState[i] = true;
                _objectEvents[i].OnHealthReached?.Invoke();
            }
        }
    }
    private void HandleDeath()
    {
        ShatterObject();
    }
    private void OnCollisionEnter(Collision collision)
    {
        TryBreakByDash(collision.gameObject);
    }
    private void OnTriggerEnter(Collider other)
    {
        TryBreakByDash(other.gameObject);
    }
    private void TryBreakByDash(GameObject hitObject)
    {
        if (!_canBeBrokenByDash || _isBroken) return;

        PlayerFSM playerFSM = hitObject.GetComponentInParent<PlayerFSM>();
        if (playerFSM != null && playerFSM.CurrentState == PlayerState.Dodging)
        {
            BreakByDash();
        }
    }
    private void BreakByDash()
    {
        if (_health != null && _canBeBrokenByAttack)
        {
            _health.TakeDamage(_dashDamageAmount);
        }
        else
        {
            if (_objectEvents != null)
            {
                for (int i = 0; i < _objectEvents.Length; i++)
                {
                    if (!_eventTriggeredState[i])
                    {
                        _eventTriggeredState[i] = true;
                        _objectEvents[i].OnHealthReached?.Invoke();
                    }
                }
            }
            ShatterObject();
        }
    }
    private void ShatterObject()
    {
        if (_isBroken) return;
        _isBroken = true;

        Collider[] rootColliders = GetComponents<Collider>();
        for (int i = 0; i < rootColliders.Length; i++)
        {
            rootColliders[i].enabled = false;
        }

        if (_intactVisual != null)
        {
            Collider[] intactCols = _intactVisual.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < intactCols.Length; i++)
                intactCols[i].enabled = false;

            _intactVisual.SetActive(false);
        }

        if (_fracturedContainer != null)
        {
            _fracturedContainer.SetActive(true);
        }

        if (_meshPieces == null || _meshPieces.Length == 0)
        {
            gameObject.SetActive(false);
            return;
        }

        Vector3 explosionOrigin = transform.position;
        int remainingPieces = 0;

        for (int i = 0; i < _meshPieces.Length; i++)
        {
            Renderer pieceRenderer = _meshPieces[i];
            if (pieceRenderer == null) continue;

            GameObject pieceObj = pieceRenderer.gameObject;
            pieceObj.SetActive(true);
            remainingPieces++;

            Collider pieceCollider = SetupPieceCollider(pieceObj);
            if (pieceCollider != null)
            {
                pieceCollider.enabled = true;
                pieceCollider.excludeLayers = _piecesExcludeLayers;
            }

            if (!pieceObj.TryGetComponent(out Rigidbody rb))
                rb = pieceObj.AddComponent<Rigidbody>();

            rb.mass = Mathf.Max(0.05f, _pieceMass);
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.excludeLayers = _piecesExcludeLayers;

            rb.AddExplosionForce(_explosionForce, explosionOrigin, _explosionRadius, _upwardModifier, ForceMode.Impulse);
            rb.AddTorque(UnityEngine.Random.insideUnitSphere * (_explosionForce * 0.5f), ForceMode.Impulse);

            int tweenId = LeanTween.scale(pieceObj, Vector3.zero, _shrinkDuration)
                .setDelay(_delayBeforeShrink)
                .setEase(_shrinkEaseType)
                .setOnComplete(() =>
                {
                    if (pieceObj != null)
                        Destroy(pieceObj);

                    remainingPieces--;
                    if (remainingPieces <= 0 && this != null)
                    {
                        gameObject.SetActive(false);
                    }
                })
                .id;

            _activeTweenIds.Add(tweenId);
        }

        if (remainingPieces == 0)
        {
            gameObject.SetActive(false);
        }
    }
    private Collider SetupPieceCollider(GameObject pieceObj)
    {
        if (pieceObj.TryGetComponent(out Collider existingCol))
            return existingCol;

        if (pieceObj.TryGetComponent(out MeshFilter meshFilter) && meshFilter.sharedMesh != null)
        {
            MeshCollider meshCol = pieceObj.AddComponent<MeshCollider>();
            meshCol.sharedMesh = meshFilter.sharedMesh;
            meshCol.convex = true;
            return meshCol;
        }
        return pieceObj.AddComponent<BoxCollider>();
    }
}