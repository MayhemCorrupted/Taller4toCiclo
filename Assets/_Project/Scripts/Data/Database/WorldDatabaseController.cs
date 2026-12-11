using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
public class WorldDatabaseController : MonoBehaviour
{
    public RemainsData[] zoneRemains;
    public RankingsResponse lastRankings;
    public IEnumerator GetCorpses(string zoneName)
    {
        zoneRemains = new RemainsData[0];

        WWWForm form = new();
        form.AddField("zone_name", zoneName);

        string url = DatabaseManager.Instance.BaseUrl + "/get_remains.php";

        using UnityWebRequest www = UnityWebRequest.Post(url, form);
        www.timeout = 8;
        yield return www.SendWebRequest();

        if (www.result == UnityWebRequest.Result.Success)
        {
            DatabaseManager.Instance.NotifyConnectionRestored();
            RemainsListResponse res = JsonUtility.FromJson<RemainsListResponse>(www.downloadHandler.text);
            if (res != null && res.remains != null)
            {
                zoneRemains = res.remains;
            }
        }
        else
        {
            DatabaseManager.Instance.NotifyConnectionLost();
            Debug.LogWarning("Error al instanciar los cuerpos: " + www.error);
        }
    }
    public IEnumerator GetRankings()
    {
        lastRankings = new RankingsResponse();
        WWWForm form = new();

        string url = DatabaseManager.Instance.BaseUrl + "/get_rankings.php";

        using UnityWebRequest www = UnityWebRequest.Post(url, form);
        www.timeout = 8;
        yield return www.SendWebRequest();

        if (www.result == UnityWebRequest.Result.Success)
        {
            DatabaseManager.Instance.NotifyConnectionRestored();
            lastRankings = JsonUtility.FromJson<RankingsResponse>(www.downloadHandler.text);
        }
        else
        {
            DatabaseManager.Instance.NotifyConnectionLost();
            Debug.LogWarning("Error al obtener los rankings: " + www.error);
        }
    }
}