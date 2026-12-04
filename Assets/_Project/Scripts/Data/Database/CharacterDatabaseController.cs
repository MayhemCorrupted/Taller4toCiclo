using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

public class CharacterDatabaseController : MonoBehaviour
{
    public CloudCharacterData[] myCharacters;

    public IEnumerator GetChars()
    {
        myCharacters = new CloudCharacterData[0];
        if (!DatabaseManager.Instance.IsOnline()) yield break;

        WWWForm form = new ();
        form.AddField("user_id", DatabaseManager.Instance.currentUserId);

        string url = DatabaseManager.Instance.BaseUrl + "/get_characters.php";

        using (UnityWebRequest www = UnityWebRequest.Post(url, form))
        {
            yield return www.SendWebRequest();

            if (www.result == UnityWebRequest.Result.Success)
            {
                CharacterListResponse res = JsonUtility.FromJson<CharacterListResponse>(www.downloadHandler.text);
                if (res != null && res.characters != null)
                {
                    myCharacters = res.characters;
                }
            }
            else
            {
                Debug.LogError("Error al descargar tus partidas: " + www.error);
            }
        }
    }

    public IEnumerator AddChar(string nickname, GameSaveContainer data)
    {
        if (!DatabaseManager.Instance.IsOnline() || data == null) yield break;

        WWWForm form = new WWWForm();
        form.AddField("user_id", DatabaseManager.Instance.currentUserId);
        form.AddField("nickname", nickname);
        form.AddField("save_json", JsonUtility.ToJson(data, false));

        string url = DatabaseManager.Instance.BaseUrl + "/create_character.php";

        using (UnityWebRequest www = UnityWebRequest.Post(url, form))
        {
            yield return www.SendWebRequest();

            if (www.result == UnityWebRequest.Result.Success)
            {
                CreateCharacterResponse res = JsonUtility.FromJson<CreateCharacterResponse>(www.downloadHandler.text);
                if (res != null && res.success)
                {
                    data.player.characterId = res.character_id;
                    yield return StartCoroutine(PostSaveChar(data));
                }
            }
            else
            {
                Debug.LogError("Error al crear personaje: " + www.error);
            }
        }
    }

    public void SaveChar(GameSaveContainer data)
    {
        if (!DatabaseManager.Instance.IsOnline() || data == null || data.player.characterId <= 0) return;
        StartCoroutine(PostSaveChar(data));
    }

    private IEnumerator PostSaveChar(GameSaveContainer data)
    {
        WWWForm form = new();
        form.AddField("character_id", data.player.characterId);
        form.AddField("play_time", Mathf.RoundToInt(data.player.playTimeSeconds));
        form.AddField("save_json", JsonUtility.ToJson(data, false));

        string url = DatabaseManager.Instance.BaseUrl + "/save_progress.php";

        using (UnityWebRequest www = UnityWebRequest.Post(url, form))
        {
            yield return www.SendWebRequest();

            if (www.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("Error al guardar partida: " + www.error);
            }
        }
    }

    public void SendLose(int characterId, int score, float playTimeSeconds, string sceneName, Vector3 deahtPos)
    {
        if (!DatabaseManager.Instance.IsOnline() || characterId <= 0) return;
        StartCoroutine(PostLose(characterId, score, Mathf.RoundToInt(playTimeSeconds), sceneName, deahtPos));
    }

    private IEnumerator PostLose(int characterId, int score, int playTime, string sceneName, Vector3 deahtPos)
    {
        string posX = deahtPos.x.ToString().Replace(',', '.');
        string posY = deahtPos.y.ToString().Replace(',', '.');
        string posZ = deahtPos.z.ToString().Replace(',', '.');

        WWWForm form = new WWWForm();
        form.AddField("character_id", characterId);
        form.AddField("result", "lose");
        form.AddField("score", score);
        form.AddField("play_time", playTime);
        form.AddField("zone_name", sceneName);
        form.AddField("pos_x", posX);
        form.AddField("pos_y", posY);
        form.AddField("pos_z", posZ);

        string url = DatabaseManager.Instance.BaseUrl + "/finish_run.php";

        using (UnityWebRequest www = UnityWebRequest.Post(url, form))
        {
            yield return www.SendWebRequest();

            if (www.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("Error al guardar muerte: " + www.error);
            }
        }
    }

    public void SendWin(int characterId, int score, float playTimeSeconds)
    {
        if (!DatabaseManager.Instance.IsOnline() || characterId <= 0) return;
        StartCoroutine(PostWin(characterId, score, Mathf.RoundToInt(playTimeSeconds)));
    }

    private IEnumerator PostWin(int characterId, int score, int playTime)
    {
        WWWForm form = new WWWForm();
        form.AddField("character_id", characterId);
        form.AddField("result", "win");
        form.AddField("score", score);
        form.AddField("play_time", playTime);

        string url = DatabaseManager.Instance.BaseUrl + "/finish_run.php";

        using (UnityWebRequest www = UnityWebRequest.Post(url, form))
        {
            yield return www.SendWebRequest();

            if (www.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("Error al guardar victoria: " + www.error);
            }
        }
    }

    public IEnumerator DeleteChar(int characterId)
    {
        if (!DatabaseManager.Instance.IsOnline() || characterId <= 0) yield break;

        WWWForm form = new WWWForm();
        form.AddField("character_id", characterId);
        form.AddField("user_id", DatabaseManager.Instance.currentUserId);

        string url = DatabaseManager.Instance.BaseUrl + "/delete_character.php";

        using (UnityWebRequest www = UnityWebRequest.Post(url, form))
        {
            yield return www.SendWebRequest();

            if (www.result == UnityWebRequest.Result.Success)
            {
                if (myCharacters != null)
                {
                    List<CloudCharacterData> list = new();
                    for (int i = 0; i < myCharacters.Length; i++)
                    {
                        if (myCharacters[i].character_id != characterId)
                            list.Add(myCharacters[i]);
                    }
                    myCharacters = list.ToArray();
                }
                yield return StartCoroutine(GetChars());
            }
            else
            {
                Debug.LogError("Error al borrar tu partida: " + www.error);
            }
        }
    }
}