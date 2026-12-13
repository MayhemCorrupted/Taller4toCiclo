using UnityEngine;
using System.Collections;
using UnityEngine.SceneManagement;

public class CorpseSpawner : MonoBehaviour
{
    [SerializeField] private GameObject _corpsePrefab;
    [SerializeField] private LayerMask _groundLayerMask;
    [SerializeField] private float _yOffset = 0f;

    private IEnumerator Start()
    {
        if (DatabaseManager.Instance == null || _corpsePrefab == null) yield break;

        string currentScene = SceneManager.GetActiveScene().name;
        yield return StartCoroutine(DatabaseManager.Instance.World.GetCorpses(currentScene));

        if (DatabaseManager.Instance.World.zoneRemains == null) yield break;

        foreach (RemainsData corpse in DatabaseManager.Instance.World.zoneRemains)
        {
            Vector3 pos = GetGroundedPosition(new Vector3(corpse.pos_x, corpse.pos_y, corpse.pos_z));
            GameObject corpseObj = Instantiate(_corpsePrefab, pos, Quaternion.identity);
            corpseObj.name = "Corpse_" + corpse.nickname;
        }
    }

    private Vector3 GetGroundedPosition(Vector3 pos)
    {
        if (Physics.Raycast(pos + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 10f, _groundLayerMask))
        {
            pos.y = hit.point.y + _yOffset;
            return pos;
        }

        pos.y += _yOffset;
        return pos;
    }
}