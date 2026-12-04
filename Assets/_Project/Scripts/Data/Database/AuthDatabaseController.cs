using UnityEngine;
using System.Collections;
using UnityEngine.Networking;

public class AuthDatabaseController : MonoBehaviour
{
    public AuthResponse lastResponse;

    public IEnumerator LoginUser(string username, string password)
    {
        WWWForm form = new();
        form.AddField("username", username);
        form.AddField("password", password);

        string url = DatabaseManager.Instance.BaseUrl + "/login.php";

        using (UnityWebRequest www = UnityWebRequest.Post(url, form))
        {
            yield return www.SendWebRequest();

            if (www.result == UnityWebRequest.Result.Success)
            {
                lastResponse = JsonUtility.FromJson<AuthResponse>(www.downloadHandler.text);
                if (lastResponse != null && lastResponse.success)
                {
                    DatabaseManager.Instance.isOfflineMode = false;
                    DatabaseManager.Instance.currentUserId = lastResponse.user_id;
                    DatabaseManager.Instance.currentUsername = lastResponse.username;
                }
            }
            else
            {
                lastResponse = new AuthResponse { success = false, message = "Error de conexion con el servidor" };
                Debug.LogError("Error en login: " + www.error);
            }
        }
    }

    public IEnumerator RegisterUser(string username, string password)
    {
        WWWForm form = new();
        form.AddField("username", username);
        form.AddField("password", password);

        string url = DatabaseManager.Instance.BaseUrl + "/register.php";

        using (UnityWebRequest www = UnityWebRequest.Post(url, form))
        {
            yield return www.SendWebRequest();

            if (www.result == UnityWebRequest.Result.Success)
            {
                lastResponse = JsonUtility.FromJson<AuthResponse>(www.downloadHandler.text);
                if (lastResponse != null && lastResponse.success)
                {
                    DatabaseManager.Instance.isOfflineMode = false;
                    DatabaseManager.Instance.currentUserId = lastResponse.user_id;
                    DatabaseManager.Instance.currentUsername = lastResponse.username;
                }
            }
            else
            {
                lastResponse = new AuthResponse { success = false, message = "Error de conexion con el servidor" };
                Debug.LogError("Error en register: " + www.error);
            }
        }
    }
}