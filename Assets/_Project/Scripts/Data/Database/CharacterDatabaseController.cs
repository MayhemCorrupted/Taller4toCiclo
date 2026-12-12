using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;
public class CharacterDatabaseController : MonoBehaviour
{
    private const int MAX_RETRIES = 3;
    private const int REQUEST_TIMEOUT_SECONDS = 8;
    public CloudCharacterData[] myCharacters;
    private bool _isUploadingSave;
    private GameSaveContainer _pendingUploadData;
    public IEnumerator GetChars()
    {
        myCharacters = new CloudCharacterData[0];
        if (!DatabaseManager.Instance.IsOnline()) yield break;

        yield return StartCoroutine(FlushPendingRuns());

        string url = DatabaseManager.Instance.BaseUrl + "/get_characters.php";

        yield return StartCoroutine(SendPostWithRetry(url, () =>
        {
            WWWForm form = new();
            form.AddField("user_id", DatabaseManager.Instance.currentUserId);
            return form;
        },
        (success, responseText) =>
        {
            if (success)
            {
                CharacterListResponse res = JsonUtility.FromJson<CharacterListResponse>(responseText);
                if (res != null && res.characters != null)
                {
                    myCharacters = res.characters;
                }
            }
            else
            {
                Debug.LogWarning("[Database] No se pudieron descargar tus partidas tras reintentos.");
            }
        }));
    }
    public IEnumerator AddChar(string nickname, GameSaveContainer data)
    {
        int slotIdx = data != null ? data.player.slotIndex : 0;
        yield return StartCoroutine(AddChar(slotIdx, nickname, data));
    }
    public IEnumerator AddChar(int slotIndex, string nickname, GameSaveContainer data)
    {
        if (!DatabaseManager.Instance.IsOnline() || data == null) yield break;

        string url = DatabaseManager.Instance.BaseUrl + "/create_character.php";

        yield return StartCoroutine(SendPostWithRetry(url, () =>
        {
            WWWForm form = new();
            form.AddField("user_id", DatabaseManager.Instance.currentUserId);
            form.AddField("slot_index", slotIndex);
            form.AddField("nickname", nickname);
            form.AddField("zone_name", data.player.currentScene);
            form.AddField("save_json", JsonUtility.ToJson(data, false));
            form.AddField("is_tester", DatabaseManager.Instance.IsTesterSession() ? 1 : 0);
            return form;
        },
        (success, responseText) =>
        {
            if (success)
            {
                CreateCharacterResponse res = JsonUtility.FromJson<CreateCharacterResponse>(responseText);
                if (res != null && res.success)
                {
                    data.player.characterId = res.character_id;
                    data.player.ownerUserId = DatabaseManager.Instance.currentUserId;
                    data.player.slotIndex = slotIndex;
                }
            }
            else
            {
                Debug.LogError("[Database] Error al crear personaje en la nube.");
            }
        }));

        if (data.player.characterId > 0)
        {
            yield return StartCoroutine(PostSaveChar(data));
        }
    }
    public void SaveChar(GameSaveContainer data)
    {
        if (!DatabaseManager.Instance.IsOnline() || data == null || data.player.characterId <= 0) return;
        if (_isUploadingSave)
        {
            _pendingUploadData = data;
            return;
        }

        StartCoroutine(PostSaveChar(data));
    }
    public IEnumerator SaveCharRoutine(GameSaveContainer data)
    {
        if (!DatabaseManager.Instance.IsOnline() || data == null || data.player.characterId <= 0) yield break;
        while (_isUploadingSave)
            yield return null;

        yield return StartCoroutine(PostSaveChar(data));
    }
    private IEnumerator PostSaveChar(GameSaveContainer data)
    {
        _isUploadingSave = true;
        GameSaveContainer currentData = data;
        string url = DatabaseManager.Instance.BaseUrl + "/save_progress.php";

        while (currentData != null)
        {
            _pendingUploadData = null;

            yield return StartCoroutine(SendPostWithRetry(url, () => BuildProgressForm(currentData), (success, _) =>
            {
                if (!success)
                {
                    Debug.LogWarning("[Database] Fallo sincronizacion en la nube. Progreso resguardado localmente.");
                }
            }));

            currentData = _pendingUploadData;
        }

        _isUploadingSave = false;
    }
    private WWWForm BuildProgressForm(GameSaveContainer data)
    {
        PlayerSaveData p = data.player;
        int currentState = data.world != null && data.world.stage1 != null ? data.world.stage1.currentState : 0;
        int currentScore = SaveManager.Instance != null ? SaveManager.Instance.CalculateCurrentScore() : 0;

        WWWForm form = new();
        form.AddField("user_id", DatabaseManager.Instance.currentUserId);
        form.AddField("character_id", p.characterId);
        form.AddField("score", currentScore);
        form.AddField("play_time", Mathf.RoundToInt(p.playTimeSeconds));
        form.AddField("zone_name", p.currentScene);
        form.AddField("current_state", currentState);
        form.AddField("is_checkpoint_activated", p.isCheckpointActivated ? 1 : 0);
        form.AddField("remaining_lives", p.remainingLives);
        form.AddField("base_vesania", p.baseVesania);
        form.AddField("total_deaths", p.totalDeaths);
        form.AddField("stat_vida", p.statVida);
        form.AddField("stat_stamina", p.statStamina);
        form.AddField("stat_fuerza", p.statFuerza);
        form.AddField("stat_agilidad", p.statAgilidad);
        form.AddField("save_json", JsonUtility.ToJson(data, false));
        form.AddField("is_tester", DatabaseManager.Instance.IsTesterSession() ? 1 : 0);
        return form;
    }
    public void SendLose(int characterId, int score, float playTimeSeconds, string sceneName, Vector3 deathPos, GameSaveContainer runSnapshot = null)
    {
        if (!DatabaseManager.Instance.IsOnline() || characterId <= 0) return;

        int testerFlag = DatabaseManager.Instance.IsTesterSession() ? 1 : 0;

        PendingRunResult pending = new()
        {
            userId = DatabaseManager.Instance.currentUserId,
            characterId = characterId,
            result = "lose",
            score = score,
            playTime = Mathf.RoundToInt(playTimeSeconds),
            zoneName = sceneName,
            posX = deathPos.x,
            posY = deathPos.y,
            posZ = deathPos.z,
            isTester = testerFlag
        };

        PopulatePendingTelemetry(pending, runSnapshot, isVictory: false);
        BinarySaveService.EnqueuePendingRun(pending);
        StartCoroutine(FlushPendingRuns());
    }
    public void SendWin(int characterId, int score, float playTimeSeconds, string sceneName = "Stage2_Catedral", GameSaveContainer runSnapshot = null)
    {
        if (!DatabaseManager.Instance.IsOnline() || characterId <= 0) return;

        int testerFlag = DatabaseManager.Instance.IsTesterSession() ? 1 : 0;

        PendingRunResult pending = new()
        {
            userId = DatabaseManager.Instance.currentUserId,
            characterId = characterId,
            result = "win",
            score = score,
            playTime = Mathf.RoundToInt(playTimeSeconds),
            zoneName = sceneName,
            isTester = testerFlag
        };

        PopulatePendingTelemetry(pending, runSnapshot, isVictory: true);
        BinarySaveService.EnqueuePendingRun(pending);
        StartCoroutine(FlushPendingRuns());
    }
    private static void PopulatePendingTelemetry(PendingRunResult pending, GameSaveContainer snapshot, bool isVictory)
    {
        if (pending == null || snapshot == null || snapshot.player == null) return;

        StageSaveData activeStage = snapshot.world != null
            ? snapshot.world.GetStageData(pending.zoneName, "Stage1_Bosque", "Stage2_Catedral")
            : null;

        pending.hasTelemetry = true;
        pending.currentState = activeStage != null ? activeStage.currentState : 0;
        pending.isCheckpointActivated = snapshot.player.isCheckpointActivated ? 1 : 0;
        pending.remainingLives = isVictory ? Mathf.Max(0, snapshot.player.remainingLives) : 0;
        pending.baseVesania = snapshot.player.baseVesania;
        pending.totalDeaths = snapshot.player.totalDeaths;
    }
    public IEnumerator FlushPendingRuns()
    {
        if (!DatabaseManager.Instance.IsOnline()) yield break;

        List<PendingRunResult> pendingList = BinarySaveService.GetPendingRuns();
        if (pendingList == null || pendingList.Count == 0) yield break;

        List<PendingRunResult> stillPending = new();
        string url = DatabaseManager.Instance.BaseUrl + "/finish_run.php";

        for (int i = 0; i < pendingList.Count; i++)
        {
            PendingRunResult item = pendingList[i];
            if (item.userId != DatabaseManager.Instance.currentUserId)
            {
                stillPending.Add(item);
                continue;
            }

            bool uploaded = false;
            yield return StartCoroutine(SendPostWithRetry(url, () =>
            {
                WWWForm form = new();
                form.AddField("user_id", item.userId);
                form.AddField("character_id", item.characterId);
                form.AddField("result", item.result);
                form.AddField("score", item.score);
                form.AddField("play_time", item.playTime);
                form.AddField("is_tester", item.isTester);

                string fallbackZone = item.result == "win" ? "Stage2_Catedral" : "Stage1_Bosque";
                form.AddField("zone_name", string.IsNullOrWhiteSpace(item.zoneName) ? fallbackZone : item.zoneName);

                if (item.hasTelemetry)
                {
                    form.AddField("current_state", item.currentState);
                    form.AddField("is_checkpoint_activated", item.isCheckpointActivated);
                    form.AddField("remaining_lives", item.remainingLives);
                    form.AddField("base_vesania", item.baseVesania);
                    form.AddField("total_deaths", item.totalDeaths);
                }

                if (item.result == "lose")
                {
                    form.AddField("pos_x", item.posX.ToString(CultureInfo.InvariantCulture));
                    form.AddField("pos_y", item.posY.ToString(CultureInfo.InvariantCulture));
                    form.AddField("pos_z", item.posZ.ToString(CultureInfo.InvariantCulture));
                }

                return form;
            },
            (success, _) => uploaded = success));

            if (!uploaded)
            {
                stillPending.Add(item);
            }
        }

        BinarySaveService.OverwritePendingRuns(stillPending);
    }
    public IEnumerator DeleteChar(int characterId)
    {
        if (!DatabaseManager.Instance.IsOnline() || characterId <= 0) yield break;

        string url = DatabaseManager.Instance.BaseUrl + "/delete_character.php";

        yield return StartCoroutine(SendPostWithRetry(url, () =>
        {
            WWWForm form = new();
            form.AddField("character_id", characterId);
            form.AddField("user_id", DatabaseManager.Instance.currentUserId);
            return form;
        },
        (success, _) =>
        {
            if (!success)
                Debug.LogError("[Database] Error al borrar tu partida.");
        }));

        yield return StartCoroutine(GetChars());
    }
    private IEnumerator SendPostWithRetry(string url, Func<WWWForm> formFactory, Action<bool, string> onComplete)
    {
        for (int attempt = 1; attempt <= MAX_RETRIES; attempt++)
        {
            using (UnityWebRequest www = UnityWebRequest.Post(url, formFactory()))
            {
                www.timeout = REQUEST_TIMEOUT_SECONDS;
                yield return www.SendWebRequest();

                if (www.result == UnityWebRequest.Result.Success)
                {
                    if (DatabaseManager.Instance != null)
                        DatabaseManager.Instance.NotifyConnectionRestored();

                    onComplete?.Invoke(true, www.downloadHandler.text);
                    yield break;
                }
            }

            if (attempt < MAX_RETRIES)
            {
                yield return new WaitForSecondsRealtime(attempt);
            }
        }

        if (DatabaseManager.Instance != null)
            DatabaseManager.Instance.NotifyConnectionLost();

        onComplete?.Invoke(false, null);
    }
}