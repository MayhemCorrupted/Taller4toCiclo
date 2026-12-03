using UnityEngine;
using System.Collections.Generic;
using System;
[Serializable] public struct LootItemEntry
{
    public GameObject prefab;
    [Tooltip("Si está activo, una vez que este objeto aparezca, quedará bloqueado y no volverá a salir.")]
    public bool oneTimeOnly;
}
public class LootSpawner : MonoBehaviour
{
    [Header("Prefabs por Rareza")]
    [Tooltip("Objetos de aparición frecuente.")]
    [SerializeField] private LootItemEntry[] _commonLoot;

    [Tooltip("Objetos de aparición poco frecuente.")]
    [SerializeField] private LootItemEntry[] _rareLoot;

    [Tooltip("Objetos de aparición muy baja.")]
    [SerializeField] private LootItemEntry[] _epicLoot;

    [Header("Probabilidades de Dropeo")]
    [Range(0f, 100f)]
    [SerializeField] private float _commonProbability = 70f;

    [Range(0f, 100f)]
    [SerializeField] private float _rareProbability = 25f;

    [Range(0f, 100f)]
    [SerializeField] private float _epicProbability = 5f;
    private static readonly HashSet<string> _claimedOneTimeLoots = new();

    private readonly List<LootItemEntry> _availableCommonBuffer = new();
    private readonly List<LootItemEntry> _availableRareBuffer = new();
    private readonly List<LootItemEntry> _availableEpicBuffer = new();
    /// <summary>
    /// Método principal para invocar desde código o desde UnityEvents en el Inspector.
    /// </summary>
    public void SpawnLoot(Transform spawnPoint)
    {
        SpawnLootAndGet(spawnPoint);
    }
    /// <summary>
    /// Instancia un objeto disponible en el Transform indicado y devuelve su referencia.
    /// </summary>
    public GameObject SpawnLootAndGet(Transform spawnPoint)
    {
        if (spawnPoint == null)
        {
            Debug.LogWarning($"[LootSpawner] El Transform de spawn es nulo en {gameObject.name}.");
            return null;
        }

        if (!TryPickAvailableLoot(out LootItemEntry selectedEntry))
        {
            return null;
        }

        if (selectedEntry.oneTimeOnly)
        {
            MarkLootAsClaimed(selectedEntry.prefab);
        }

        return Instantiate(selectedEntry.prefab, spawnPoint.position, Quaternion.identity);
    }
    private bool TryPickAvailableLoot(out LootItemEntry result)
    {
        result = default;

        FilterAvailableEntries(_commonLoot, _availableCommonBuffer);
        FilterAvailableEntries(_rareLoot, _availableRareBuffer);
        FilterAvailableEntries(_epicLoot, _availableEpicBuffer);

        float commonWeight = _availableCommonBuffer.Count > 0 ? _commonProbability : 0f;
        float rareWeight = _availableRareBuffer.Count > 0 ? _rareProbability : 0f;
        float epicWeight = _availableEpicBuffer.Count > 0 ? _epicProbability : 0f;

        float totalWeight = commonWeight + rareWeight + epicWeight;
        if (totalWeight <= 0f)
        {
            return false;
        }

        float roll = UnityEngine.Random.Range(0f, totalWeight);
        List<LootItemEntry> chosenPool;

        if (roll < commonWeight)
        {
            chosenPool = _availableCommonBuffer;
        }
        else if (roll < commonWeight + rareWeight)
        {
            chosenPool = _availableRareBuffer;
        }
        else
        {
            chosenPool = _availableEpicBuffer;
        }

        int randomIndex = UnityEngine.Random.Range(0, chosenPool.Count);
        result = chosenPool[randomIndex];
        return true;
    }
    private void FilterAvailableEntries(LootItemEntry[] sourceArray, List<LootItemEntry> targetBuffer)
    {
        targetBuffer.Clear();
        if (sourceArray == null || sourceArray.Length == 0) return;

        for (int i = 0; i < sourceArray.Length; i++)
        {
            LootItemEntry entry = sourceArray[i];
            if (entry.prefab == null) continue;

            if (entry.oneTimeOnly && IsLootAlreadyClaimed(entry.prefab))
                continue;

            targetBuffer.Add(entry);
        }
    }
    private static string GetLootUniqueKey(GameObject prefab)
    {
        return $"OneTimeLoot_{prefab.name}";
    }
    private static bool IsLootAlreadyClaimed(GameObject prefab)
    {
        string key = GetLootUniqueKey(prefab);

        if (_claimedOneTimeLoots.Contains(key))
            return true;

        if (StateManager.Instance != null && StateManager.Instance.HasEventTriggered(key))
        {
            _claimedOneTimeLoots.Add(key);
            return true;
        }

        return false;
    }
    private static void MarkLootAsClaimed(GameObject prefab)
    {
        string key = GetLootUniqueKey(prefab);
        _claimedOneTimeLoots.Add(key);

        if (StateManager.Instance != null)
        {
            StateManager.Instance.MarkEventAsTriggered(key);
        }
    }
    /// <summary>
    /// Limpia el historial de sesión (útil al iniciar una nueva partida desde el menú).
    /// </summary>
    public static void ResetSessionOneTimeLoots()
    {
        _claimedOneTimeLoots.Clear();
    }
}
