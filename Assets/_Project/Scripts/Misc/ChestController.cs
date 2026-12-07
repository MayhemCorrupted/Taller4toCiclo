using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization;
using System.Collections;
using System.Collections.Generic;
public class ChestController : MonoBehaviour, IInteractable
{
    public enum HingeAxis { X, Y, Z }
    [Header("Prompt de Interacción")]
    [SerializeField] private bool _showInteractionPrompt = true;
    [Tooltip("Texto localizado con '{key}' (Ej: '[{key}] Abrir cofre').")]
    [SerializeField] private LocalizedString _interactionPrompt;

    [Header("Configuración de Tapa / Bisagra")]
    [Tooltip("Transform pivote de la tapa del cofre que rotará al abrirse.")]
    [SerializeField] private Transform _lidHinge;
    [Tooltip("Eje local alrededor del cual gira la tapa (X por defecto para abrir hacia arriba y abajo).")]
    [SerializeField] private HingeAxis _hingeAxis = HingeAxis.X;
    [Tooltip("Ángulo de apertura en grados.")]
    [SerializeField] private float _openAngle = -95f;
    [Tooltip("Invierte el sentido de rotación de la tapa si abre hacia adentro en lugar de hacia arriba.")]
    [SerializeField] private bool _invertOpenDirection = false;
    [Tooltip("Duración en segundos de la apertura/cierre de la tapa.")]
    [SerializeField] private float _lidSpeed = 0.5f;
    [Tooltip("Si está desactivado, el cofre permanece abierto tras entregar su loot para no interferir con la recogida del ítem.")]
    [SerializeField] private bool _allowCloseAfterOpen = false;

    [Header("Protección y Destrucción")]
    [Tooltip("Si está activo, el cofre puede seguir rompiéndose después de haber sido abierto (sin volver a soltar loot).")]
    [SerializeField] private bool _canBreakAfterOpened = true;
    [Tooltip("Colliders del cofre que se desactivan temporalmente durante la animación de apertura para evitar que sea destruido mientras se abre.")]
    [SerializeField] private Collider[] _chestColliders;

    [Header("Punto de Aparición de Loot")]
    [Tooltip("Punto exacto donde aparecerá el objeto. Si se deja vacío, usa el Transform del cofre.")]
    [SerializeField] private Transform _lootSpawnPoint;
    [Tooltip("Desplazamiento respecto al punto de spawn para evitar que el objeto quede enterrado en el cofre.")]
    [SerializeField] private Vector3 _lootSpawnOffset = new(0f, 0.55f, 0f);

    [Header("Modo de Loot")]
    [Tooltip("Probabilidad general (0 a 100) de soltar loot al abrirse o romperse.")]
    [Range(0, 100)]
    [SerializeField] private int _lootSpawnChance = 100;
    [Tooltip("Desactivado: usa las tablas globales de rareza de LootingManager. Activado: usa solo el array propio del cofre.")]
    [SerializeField] private bool _useLocalLoot = true;

    [Header("Configuración de Loot Propio del Cofre")]
    [Tooltip("Lista de posibles prefabs propios de este cofre con su probabilidad individual.")]
    [SerializeField] private LocalLootEntry[] _localLoot;
    [Tooltip("Si está activo, evalúa todos los elementos del array. Si está desactivado, elige uno al azar y evalúa su probabilidad.")]
    [SerializeField] private bool _evaluateAllLocalEntries = false;

    [Header("Eventos del Cofre")]
    public UnityEvent OnChestOpened;
    public UnityEvent<GameObject> OnLootSpawned;
    public LocalizedString InteractionPrompt => _interactionPrompt;
    public bool ShowInteractionPrompt => _showInteractionPrompt && !_isOpen && !_isOpening && !_isBroken;
    public bool IsOpen => _isOpen;
    public bool IsOpening => _isOpening;
    public bool IsBroken => _isBroken;
    public bool LootDelivered => _lootDelivered;
    private Quaternion _closedRotation;
    private bool _isOpen = false;
    private bool _isOpening = false;
    private bool _isBroken = false;
    private bool _lootDelivered = false;
    private BreakableObject _breakableObject;
    private Health _health;
    private Coroutine _lidCoroutine;
    private readonly List<LocalLootEntry> _validLocalBuffer = new();
    private void Awake()
    {
        _breakableObject = GetComponent<BreakableObject>();
        _health = GetComponent<Health>();

        if (_lidHinge == null && transform.childCount > 0)
        {
            _lidHinge = transform.GetChild(0);
        }

        if (_lidHinge != null)
        {
            _closedRotation = _lidHinge.localRotation;
        }
        else
        {
            Debug.LogWarning($"[ChestController] No se asignó un Lid Hinge en {gameObject.name}.");
        }

        if (_chestColliders == null || _chestColliders.Length == 0)
        {
            _chestColliders = GetComponentsInChildren<Collider>(true);
        }
    }
    private void OnEnable()
    {
        if (_breakableObject != null)
            _breakableObject.OnObjectShattered += HandleChestBroken;

        if (_health != null)
            _health.OnDeath += HandleChestBroken;
    }
    private void OnDisable()
    {
        if (_breakableObject != null)
            _breakableObject.OnObjectShattered -= HandleChestBroken;

        if (_health != null)
            _health.OnDeath -= HandleChestBroken;
    }
    public void Interact()
    {
        if (_isBroken || _isOpening) return;

        if (!_isOpen)
        {
            OpenChest();
        }
        else if (_allowCloseAfterOpen)
        {
            CloseChest();
        }
    }
    public void OpenChest()
    {
        if (_isBroken || _isOpening || _isOpen) return;

        float effectiveAngle = _invertOpenDirection ? -_openAngle : _openAngle;
        StartLidMovement(effectiveAngle, targetOpenState: true);
    }
    public void CloseChest()
    {
        if (_isBroken || _isOpening || !_isOpen) return;

        StartLidMovement(0f, targetOpenState: false);
    }
    private void HandleChestBroken()
    {
        if (_isBroken) return;

        _isBroken = true;
        _isOpening = false;

        if (_lidCoroutine != null)
        {
            StopCoroutine(_lidCoroutine);
            _lidCoroutine = null;
        }

        DeliverLoot();
        enabled = false;
    }
    private void StartLidMovement(float targetAngle, bool targetOpenState)
    {
        if (_lidCoroutine != null)
        {
            StopCoroutine(_lidCoroutine);
            _lidCoroutine = null;
        }

        Quaternion endRot = _closedRotation * Quaternion.Euler(BuildAxisEuler(targetAngle));

        if (_lidHinge == null || !isActiveAndEnabled || _lidSpeed <= 0f)
        {
            if (_lidHinge != null)
                _lidHinge.localRotation = endRot;

            _isOpening = false;
            _isOpen = targetOpenState;

            if (targetOpenState)
            {
                CompleteOpeningSequence();
            }
            return;
        }

        _lidCoroutine = StartCoroutine(MoveLidRoutine(endRot, targetOpenState));
    }
    private IEnumerator MoveLidRoutine(Quaternion endRot, bool targetOpenState)
    {
        _isOpening = true;

        if (targetOpenState)
        {
            SetChestProtectionDuringOpening(true);
        }

        Quaternion startRot = _lidHinge.localRotation;
        float elapsed = 0f;

        while (elapsed < _lidSpeed)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / _lidSpeed);
            _lidHinge.localRotation = Quaternion.Slerp(startRot, endRot, t);
            yield return null;
        }

        _lidHinge.localRotation = endRot;
        _isOpening = false;
        _isOpen = targetOpenState;
        _lidCoroutine = null;

        if (targetOpenState)
        {
            CompleteOpeningSequence();
        }
    }
    private void CompleteOpeningSequence()
    {
        SetChestProtectionDuringOpening(false);

        if (_breakableObject != null)
        {
            _breakableObject.IsBreakable = _canBreakAfterOpened;
        }

        DeliverLoot();
        OnChestOpened?.Invoke();

        if (!_allowCloseAfterOpen)
        {
            enabled = false;
        }
    }
    private void SetChestProtectionDuringOpening(bool protect)
    {
        if (_breakableObject != null)
        {
            _breakableObject.IsBreakable = !protect;
        }

        if (_chestColliders == null) return;

        for (int i = 0; i < _chestColliders.Length; i++)
        {
            if (_chestColliders[i] != null)
            {
                _chestColliders[i].enabled = !protect;
            }
        }
    }
    private Vector3 BuildAxisEuler(float angle)
    {
        return _hingeAxis switch
        {
            HingeAxis.X => new Vector3(angle, 0f, 0f),
            HingeAxis.Y => new Vector3(0f, angle, 0f),
            HingeAxis.Z => new Vector3(0f, 0f, angle),
            _ => new Vector3(angle, 0f, 0f)
        };
    }
    private void DeliverLoot()
    {
        if (_lootDelivered) return;
        _lootDelivered = true;

        int clampedChance = Mathf.Clamp(_lootSpawnChance, 0, 100);
        if (clampedChance <= 0) return;

        if (clampedChance < 100 && Random.Range(1, 101) > clampedChance)
            return;

        Vector3 spawnPos = GetFinalSpawnPosition();
        GameObject spawnedObject = _useLocalLoot
            ? SpawnLocalLoot(spawnPos)
            : SpawnGlobalLoot(spawnPos);

        OnLootSpawned?.Invoke(spawnedObject);
    }
    private GameObject SpawnGlobalLoot(Vector3 spawnPosition)
    {
        if (LootingManager.Instance == null)
        {
            Debug.LogWarning($"[ChestController] No hay un LootingManager activo en la escena para {gameObject.name}.");
            return null;
        }

        return LootingManager.Instance.SpawnGlobalLoot(spawnPosition);
    }
    private GameObject SpawnLocalLoot(Vector3 spawnPosition)
    {
        if (_localLoot == null || _localLoot.Length == 0)
            return null;

        _validLocalBuffer.Clear();
        for (int i = 0; i < _localLoot.Length; i++)
        {
            LocalLootEntry entry = _localLoot[i];
            if (entry.prefab == null) continue;

            if (entry.oneTimeOnly && LootingManager.IsLootAlreadyClaimed(entry.prefab))
                continue;

            _validLocalBuffer.Add(entry);
        }

        if (_validLocalBuffer.Count == 0)
            return null;

        if (_evaluateAllLocalEntries)
        {
            GameObject lastSpawned = null;
            for (int i = 0; i < _validLocalBuffer.Count; i++)
            {
                LocalLootEntry entry = _validLocalBuffer[i];
                if (Random.Range(1, 101) <= entry.dropChance)
                {
                    lastSpawned = InstantiateLocalEntry(entry, spawnPosition);
                }
            }
            return lastSpawned;
        }

        int randomIndex = Random.Range(0, _validLocalBuffer.Count);
        LocalLootEntry chosenEntry = _validLocalBuffer[randomIndex];

        if (Random.Range(1, 101) > chosenEntry.dropChance)
            return null;

        return InstantiateLocalEntry(chosenEntry, spawnPosition);
    }
    private GameObject InstantiateLocalEntry(LocalLootEntry entry, Vector3 spawnPosition)
    {
        if (entry.oneTimeOnly)
        {
            LootingManager.MarkLootAsClaimed(entry.prefab);
        }

        return Instantiate(entry.prefab, spawnPosition, Quaternion.identity);
    }
    private Vector3 GetFinalSpawnPosition()
    {
        Transform target = _lootSpawnPoint != null ? _lootSpawnPoint : transform;
        return target.position + _lootSpawnOffset;
    }
}
