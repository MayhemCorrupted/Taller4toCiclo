using System;
using System.Collections.Generic;
using UnityEngine;
[Serializable] public struct LocalLootEntry
{
    public GameObject prefab;
    [Tooltip("Probabilidad individual (1 a 100) de que este objeto salga al evaluarse.")]
    [Range(1, 100)]
    public int dropChance;
    [Tooltip("Si está activo, una vez que este objeto aparezca, quedará bloqueado y no volverá a salir.")]
    public bool oneTimeOnly;
}
public class LootSpawner : MonoBehaviour
{
    [Header("Punto de Aparición")]
    [Tooltip("Punto exacto de spawn. Si se deja vacío, usará el Transform de este mismo objeto.")]
    [SerializeField] private Transform _spawnPoint;
    [Tooltip("Desplazamiento respecto al punto de spawn para evitar que el ítem nazca enterrado en el suelo.")]
    [SerializeField] private Vector3 _spawnOffset = new(0f, 0.35f, 0f);

    [Header("Modo de Loot")]
    [Tooltip("Desactivado: usa las tablas globales de rareza de LootingManager. Activado: usa solo el array local de abajo.")]
    [SerializeField] private bool _useLocalLoot = false;

    [Header("Configuración de Loot Local (Sin Rarezas)")]
    [Tooltip("Lista plana de posibles drops locales con su propia probabilidad de aparecer.")]
    [SerializeField] private LocalLootEntry[] _localLoot;
    [Tooltip("Si está activo, evalúa la probabilidad de TODOS los elementos del array (pueden caer varios). Si está desactivado, elige uno al azar y evalúa su probabilidad.")]
    [SerializeField] private bool _evaluateAllLocalEntries = false;
    private readonly List<LocalLootEntry> _validLocalBuffer = new();
    /// <summary>
    /// Método principal para UnityEvents: recibe un entero del 1 al 100 como probabilidad general de activar el drop.
    /// </summary>
    public void SpawnLootWithChance(int spawnChance)
    {
        SpawnLootAndGet(spawnChance);
    }
    /// <summary>
    /// Método alternativo para UnityEvents sin parámetros (100% de probabilidad de evaluar el drop).
    /// </summary>
    public void SpawnLoot()
    {
        SpawnLootAndGet(100);
    }
    /// <summary>
    /// Evalúa la probabilidad de activación (1 a 100) y ejecuta el loot local o global según corresponda.
    /// </summary>
    public GameObject SpawnLootAndGet(int spawnChance)
    {
        int clampedChance = Mathf.Clamp(spawnChance, 0, 100);
        if (clampedChance <= 0)
        {
            return null;
        }

        if (clampedChance < 100)
        {
            int triggerRoll = UnityEngine.Random.Range(1, 101);
            if (triggerRoll > clampedChance)
            {
                return null;
            }
        }

        Vector3 finalSpawnPos = GetFinalSpawnPosition();

        if (_useLocalLoot)
        {
            return SpawnLocalLoot(finalSpawnPos);
        }

        if (LootingManager.Instance == null)
        {
            Debug.LogWarning($"[ObjectLootSpawner] No hay un LootingManager activo en la escena para {gameObject.name}.");
            return null;
        }

        return LootingManager.Instance.SpawnGlobalLoot(finalSpawnPos);
    }
    private GameObject SpawnLocalLoot(Vector3 spawnPosition)
    {
        if (_localLoot == null || _localLoot.Length == 0)
        {
            return null;
        }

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
        {
            return null;
        }

        if (_evaluateAllLocalEntries)
        {
            GameObject lastSpawned = null;
            for (int i = 0; i < _validLocalBuffer.Count; i++)
            {
                LocalLootEntry entry = _validLocalBuffer[i];
                int itemRoll = UnityEngine.Random.Range(1, 101);
                if (itemRoll <= entry.dropChance)
                {
                    lastSpawned = InstantiateLocalEntry(entry, spawnPosition);
                }
            }
            return lastSpawned;
        }
        else
        {
            int randomIndex = UnityEngine.Random.Range(0, _validLocalBuffer.Count);
            LocalLootEntry chosenEntry = _validLocalBuffer[randomIndex];

            int itemRoll = UnityEngine.Random.Range(1, 101);
            if (itemRoll > chosenEntry.dropChance)
            {
                return null;
            }

            return InstantiateLocalEntry(chosenEntry, spawnPosition);
        }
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
        Transform target = _spawnPoint != null ? _spawnPoint : transform;
        return target.position + _spawnOffset;
    }
}