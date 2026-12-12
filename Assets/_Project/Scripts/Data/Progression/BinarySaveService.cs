using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
[Serializable] public class PendingRunResult
{
    public int userId;
    public int characterId;
    public string result;
    public int score;
    public int playTime;
    public string zoneName;
    public float posX;
    public float posY;
    public float posZ;
    public int isTester;
    public bool hasTelemetry;
    public int currentState;
    public int isCheckpointActivated;
    public int remainingLives;
    public int baseVesania;
    public int totalDeaths;
}
[Serializable] public class PendingRunsContainer
{
    public List<PendingRunResult> items = new();
}
public static class BinarySaveService
{
    public const int MAX_SLOTS = 3;
    private const string SLOT_FILE_PREFIX = "rotbound_slot_";
    private const string CLOUD_PREFIX = "rotbound_cloud_";
    private const string PENDING_RUNS_FILE = "rotbound_pending_runs.bin";
    private const string SLOT_FILE_EXT = ".bin";

    private static readonly byte[] AES_KEY = Encoding.UTF8.GetBytes("Rotbound_Pandemoniac_Key_2026_32");
    private static readonly byte[] AES_IV = Encoding.UTF8.GetBytes("Rotbound_IV_16By");

    private static string _baseDirectory;
    private static bool _isInitialized;
    public static void Initialize()
    {
        if (_isInitialized) return;
        _baseDirectory = Application.persistentDataPath;
        _isInitialized = true;
    }
    private static string GetSlotPath(int slotIndex)
    {
        if (!_isInitialized) Initialize();
        int clampedSlot = Mathf.Clamp(slotIndex, 0, MAX_SLOTS - 1);
        return Path.Combine(_baseDirectory, $"{SLOT_FILE_PREFIX}{clampedSlot}{SLOT_FILE_EXT}");
    }
    private static string GetCloudCachePath(int userId, int slotIndex)
    {
        if (!_isInitialized) Initialize();
        int clampedSlot = Mathf.Clamp(slotIndex, 0, MAX_SLOTS - 1);
        return Path.Combine(_baseDirectory, $"{CLOUD_PREFIX}{userId}_slot_{clampedSlot}{SLOT_FILE_EXT}");
    }
    private static string GetPendingRunsPath()
    {
        if (!_isInitialized) Initialize();
        return Path.Combine(_baseDirectory, PENDING_RUNS_FILE);
    }
    #region Slots Offline
    public static bool HasSlotSave(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= MAX_SLOTS) return false;
        return File.Exists(GetSlotPath(slotIndex));
    }
    public static bool HasAnySave()
    {
        for (int i = 0; i < MAX_SLOTS; i++)
        {
            if (HasSlotSave(i)) return true;
        }
        return false;
    }
    public static async Task SaveSlotAsync(int slotIndex, GameSaveContainer container)
    {
        if (container == null || slotIndex < 0 || slotIndex >= MAX_SLOTS) return;

        container.player.slotIndex = slotIndex;
        string path = GetSlotPath(slotIndex);
        string plainJson = JsonUtility.ToJson(container, false);

        await Task.Run(() => WriteEncryptedBinary(path, plainJson));
        GameLogger.LogInfo($"Partida guardada en Slot {slotIndex + 1}.");
    }
    public static async Task<GameSaveContainer> LoadSlotAsync(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= MAX_SLOTS) return null;

        string path = GetSlotPath(slotIndex);
        if (!File.Exists(path)) return null;

        try
        {
            string plainJson = await Task.Run(() => ReadEncryptedBinary(path));
            if (string.IsNullOrWhiteSpace(plainJson)) return null;

            return JsonUtility.FromJson<GameSaveContainer>(plainJson);
        }
        catch (Exception ex)
        {
            GameLogger.LogError($"Archivo de guardado corrupto en Slot {slotIndex + 1}: {ex.Message}");
            DeleteSlotSave(slotIndex);
            return null;
        }
    }
    public static async Task<SaveSlotSummary[]> GetAllSlotSummariesAsync()
    {
        SaveSlotSummary[] summaries = new SaveSlotSummary[MAX_SLOTS];

        for (int i = 0; i < MAX_SLOTS; i++)
        {
            if (!HasSlotSave(i))
            {
                summaries[i] = new SaveSlotSummary
                {
                    slotIndex = i,
                    isOccupied = false,
                    nickname = string.Empty,
                    playTimeSeconds = 0f,
                    currentScene = string.Empty
                };
                continue;
            }

            GameSaveContainer data = await LoadSlotAsync(i);
            if (data != null && data.player != null)
            {
                summaries[i] = new SaveSlotSummary
                {
                    slotIndex = i,
                    isOccupied = true,
                    nickname = data.player.nickname,
                    playTimeSeconds = data.player.playTimeSeconds,
                    currentScene = data.player.currentScene
                };
            }
            else
            {
                summaries[i] = new SaveSlotSummary { slotIndex = i, isOccupied = false };
            }
        }

        return summaries;
    }
    public static void DeleteSlotSave(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= MAX_SLOTS) return;
        DeleteFileSafe(GetSlotPath(slotIndex), $"Slot {slotIndex + 1} eliminado del disco.");
    }
    #endregion
    #region Caché Local de Partidas Online
    public static bool HasCloudCache(int userId, int slotIndex)
    {
        if (userId <= 0 || slotIndex < 0 || slotIndex >= MAX_SLOTS) return false;
        return File.Exists(GetCloudCachePath(userId, slotIndex));
    }
    public static async Task SaveCloudCacheAsync(int userId, int slotIndex, GameSaveContainer container)
    {
        if (userId <= 0 || container == null || slotIndex < 0 || slotIndex >= MAX_SLOTS) return;

        container.player.slotIndex = slotIndex;
        string path = GetCloudCachePath(userId, slotIndex);
        string plainJson = JsonUtility.ToJson(container, false);

        await Task.Run(() => WriteEncryptedBinary(path, plainJson));
    }
    public static async Task<GameSaveContainer> LoadCloudCacheAsync(int userId, int slotIndex)
    {
        if (userId <= 0 || slotIndex < 0 || slotIndex >= MAX_SLOTS) return null;

        string path = GetCloudCachePath(userId, slotIndex);
        if (!File.Exists(path)) return null;

        try
        {
            string plainJson = await Task.Run(() => ReadEncryptedBinary(path));
            return string.IsNullOrWhiteSpace(plainJson) ? null : JsonUtility.FromJson<GameSaveContainer>(plainJson);
        }
        catch
        {
            DeleteCloudCache(userId, slotIndex);
            return null;
        }
    }
    public static void DeleteCloudCache(int userId, int slotIndex)
    {
        if (userId <= 0 || slotIndex < 0 || slotIndex >= MAX_SLOTS) return;
        DeleteFileSafe(GetCloudCachePath(userId, slotIndex));
    }
    #endregion
    #region Cola Cifrada de Runs Finalizadas (Win / Lose)
    public static void EnqueuePendingRun(PendingRunResult pending)
    {
        if (pending == null || pending.characterId <= 0) return;

        PendingRunsContainer container = LoadPendingRunsContainer();
        container.items.RemoveAll(r => r.characterId == pending.characterId);
        container.items.Add(pending);

        string json = JsonUtility.ToJson(container, false);
        WriteEncryptedBinary(GetPendingRunsPath(), json);
    }
    public static List<PendingRunResult> GetPendingRuns()
    {
        return LoadPendingRunsContainer().items;
    }
    public static void OverwritePendingRuns(List<PendingRunResult> remaining)
    {
        string path = GetPendingRunsPath();
        if (remaining == null || remaining.Count == 0)
        {
            DeleteFileSafe(path);
            return;
        }

        PendingRunsContainer container = new() { items = remaining };
        WriteEncryptedBinary(path, JsonUtility.ToJson(container, false));
    }
    private static PendingRunsContainer LoadPendingRunsContainer()
    {
        string path = GetPendingRunsPath();
        if (!File.Exists(path)) return new PendingRunsContainer();

        try
        {
            string json = ReadEncryptedBinary(path);
            PendingRunsContainer loaded = JsonUtility.FromJson<PendingRunsContainer>(json);
            return loaded ?? new PendingRunsContainer();
        }
        catch
        {
            DeleteFileSafe(path);
            return new PendingRunsContainer();
        }
    }
    #endregion
    private static void DeleteFileSafe(string path, string logMessage = null)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
                if (!string.IsNullOrEmpty(logMessage))
                    GameLogger.LogInfo(logMessage);
            }
        }
        catch (Exception ex)
        {
            GameLogger.LogError($"Error al borrar archivo local: {ex.Message}");
        }
    }
    private static void WriteEncryptedBinary(string filePath, string plainJson)
    {
        try
        {
            byte[] encryptedBytes;
            using (Aes aes = Aes.Create())
            {
                aes.Key = AES_KEY;
                aes.IV = AES_IV;

                using MemoryStream ms = new();
                using (CryptoStream cs = new(ms, aes.CreateEncryptor(), CryptoStreamMode.Write))
                using (StreamWriter sw = new(cs, Encoding.UTF8))
                {
                    sw.Write(plainJson);
                }
                encryptedBytes = ms.ToArray();
            }

            using FileStream fs = new(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
            using BinaryWriter writer = new(fs);
            writer.Write(encryptedBytes.Length);
            writer.Write(encryptedBytes);
        }
        catch (Exception ex)
        {
            GameLogger.LogError($"Fallo de escritura binaria AES: {ex.Message}");
        }
    }
    private static string ReadEncryptedBinary(string filePath)
    {
        byte[] encryptedBytes;
        using (FileStream fs = new(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (BinaryReader reader = new(fs))
        {
            int length = reader.ReadInt32();
            encryptedBytes = reader.ReadBytes(length);
        }

        using Aes aes = Aes.Create();
        aes.Key = AES_KEY;
        aes.IV = AES_IV;

        using MemoryStream ms = new(encryptedBytes);
        using CryptoStream cs = new(ms, aes.CreateDecryptor(), CryptoStreamMode.Read);
        using StreamReader sr = new(cs, Encoding.UTF8);
        return sr.ReadToEnd();
    }
}