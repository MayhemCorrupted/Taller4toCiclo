using UnityEngine;
using System.Collections;
using UnityEngine.SceneManagement;

public class CorpseSpawner : MonoBehaviour
{
    [SerializeField] private GameObject _corpsePrefab;
    [SerializeField] private float _yOffset = 0f;

    [Header("Ajuste al Suelo (Raycast)")]
    [SerializeField] private LayerMask _groundLayerMask = (1 << 0) | (1 << 10);
    [SerializeField] private float _raycastStartHeight = 2f;
    [SerializeField] private float _raycastDistance = 10f;

    private IEnumerator Start()
    {
        if (DatabaseManager.Instance == null || _corpsePrefab == null) yield break;

        string currentScene = SceneManager.GetActiveScene().name;
        yield return StartCoroutine(DatabaseManager.Instance.World.GetCorpses(currentScene));

        RemainsData[] corpses = DatabaseManager.Instance.World.zoneRemains;
        if (corpses == null) yield break;

        for (int i = 0; i < corpses.Length; i++)
        {
            Vector3 spawnPos = GetGroundedPosition(new Vector3(corpses[i].pos_x, corpses[i].pos_y, corpses[i].pos_z));
            GameObject corpseObj = Instantiate(_corpsePrefab, spawnPos, Quaternion.identity);
            corpseObj.name = "Corpse_" + corpses[i].nickname;
        }
    }

    private Vector3 GetGroundedPosition(Vector3 rawPosition)
    {
        Vector3 rayOrigin = rawPosition + Vector3.up * _raycastStartHeight;
        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, _raycastDistance, _groundLayerMask, QueryTriggerInteraction.Ignore))
        {
            return new Vector3(rawPosition.x, hit.point.y + _yOffset, rawPosition.z);
        }

        return new Vector3(rawPosition.x, rawPosition.y + _yOffset, rawPosition.z);
    }
}