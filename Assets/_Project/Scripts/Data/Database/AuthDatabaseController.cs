using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
public class AuthDatabaseController : MonoBehaviour
{
    public AuthResponse lastResponse;
    public IEnumerator LoginUser(string username, string password)
    {
        int testerFlag = (SaveManager.Instance != null && SaveManager.Instance.IsTesterBuild) ? 1 : 0;

        WWWForm form = new();
        form.AddField("username", username);
        form.AddField("password", password);
        form.AddField("is_tester", testerFlag);

        string url = DatabaseManager.Instance.BaseUrl + "/login.php";

        using UnityWebRequest www = UnityWebRequest.Post(url, form);
        www.timeout = 8;
        yield return www.SendWebRequest();

        if (www.result == UnityWebRequest.Result.Success)
        {
            DatabaseManager.Instance.NotifyConnectionRestored();
            lastResponse = JsonUtility.FromJson<AuthResponse>(www.downloadHandler.text);
            if (lastResponse != null && lastResponse.success)
            {
                DatabaseManager.Instance.isOfflineMode = false;
                DatabaseManager.Instance.currentUserId = lastResponse.user_id;
                DatabaseManager.Instance.currentUsername = lastResponse.username;
                DatabaseManager.Instance.isTesterUser = (lastResponse.is_tester == 1 || testerFlag == 1);
            }
        }
        else
        {
            DatabaseManager.Instance.NotifyConnectionLost();
            lastResponse = new AuthResponse { success = false, message = "Error de conexion con el servidor" };
            Debug.LogError("Error en login: " + www.error);
        }
    }
    public IEnumerator RegisterUser(string username, string password)
    {
        int testerFlag = (SaveManager.Instance != null && SaveManager.Instance.IsTesterBuild) ? 1 : 0;

        WWWForm form = new();
        form.AddField("username", username);
        form.AddField("password", password);
        form.AddField("is_tester", testerFlag);

        string url = DatabaseManager.Instance.BaseUrl + "/register.php";

        using UnityWebRequest www = UnityWebRequest.Post(url, form);
        www.timeout = 8;
        yield return www.SendWebRequest();

        if (www.result == UnityWebRequest.Result.Success)
        {
            DatabaseManager.Instance.NotifyConnectionRestored();
            lastResponse = JsonUtility.FromJson<AuthResponse>(www.downloadHandler.text);
            if (lastResponse != null && lastResponse.success)
            {
                DatabaseManager.Instance.isOfflineMode = false;
                DatabaseManager.Instance.currentUserId = lastResponse.user_id;
                DatabaseManager.Instance.currentUsername = lastResponse.username;
                DatabaseManager.Instance.isTesterUser = (lastResponse.is_tester == 1 || testerFlag == 1);
            }
        }
        else
        {
            DatabaseManager.Instance.NotifyConnectionLost();
            lastResponse = new AuthResponse { success = false, message = "Error de conexion con el servidor" };
            Debug.LogError("Error en register: " + www.error);
        }
    }
}