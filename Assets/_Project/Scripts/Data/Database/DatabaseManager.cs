using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
[RequireComponent(typeof(AuthDatabaseController))]
[RequireComponent(typeof(CharacterDatabaseController))]
[RequireComponent(typeof(WorldDatabaseController))]
public class DatabaseManager : MonoBehaviour
{
    public static DatabaseManager Instance;
    public event Action<bool> OnConnectionStatusChanged;
    [SerializeField] private string baseUrl = "https://progra262chgrupo1.samidareno.com/rotbound_php";
    public int currentUserId = -1;
    public string currentUsername = "";
    public bool isTesterUser = false;
    public bool isOfflineMode = false;
    public bool IsServerReachable { get; private set; } = true;
    public AuthDatabaseController Auth { get; private set; }
    public CharacterDatabaseController Characters { get; private set; }
    public WorldDatabaseController World { get; private set; }
    public string BaseUrl => baseUrl;
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        Auth = GetComponent<AuthDatabaseController>();
        Characters = GetComponent<CharacterDatabaseController>();
        World = GetComponent<WorldDatabaseController>();
    }
    public bool IsOnline()
    {
        return !isOfflineMode && currentUserId > 0;
    }
    public bool IsTesterSession()
    {
        bool buildTester = SaveManager.Instance != null && SaveManager.Instance.IsTesterBuild;
        return isTesterUser || buildTester;
    }
    public void SetOffline(bool value)
    {
        isOfflineMode = value;
        if (value)
        {
            currentUserId = -1;
            currentUsername = "";
            isTesterUser = false;
        }
    }
    public void ClearUser()
    {
        currentUserId = -1;
        currentUsername = "";
        isTesterUser = false;
        isOfflineMode = false;
        IsServerReachable = true;

        if (Characters != null)
            Characters.myCharacters = new CloudCharacterData[0];
    }
    public void NotifyConnectionLost()
    {
        if (!IsServerReachable) return;
        IsServerReachable = false;
        OnConnectionStatusChanged?.Invoke(false);
    }
    public void NotifyConnectionRestored()
    {
        if (IsServerReachable) return;
        IsServerReachable = true;
        OnConnectionStatusChanged?.Invoke(true);
    }
    public IEnumerator VerifyServerConnection(Action<bool> onComplete = null)
    {
        string url = baseUrl + "/ping.php";

        using UnityWebRequest www = UnityWebRequest.Get(url);
        www.timeout = 5;
        yield return www.SendWebRequest();

        bool ok = www.result == UnityWebRequest.Result.Success;
        if (ok) NotifyConnectionRestored();
        else NotifyConnectionLost();
        onComplete?.Invoke(ok);
    }
}