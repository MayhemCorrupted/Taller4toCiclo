using System;
using UnityEngine;
public class PlayerStats : MonoBehaviour
{
    public event Action OnStatsUpdated;

    [Range(1, 10)] public int _lifeLevel = 1;
    [Range(1, 10)] public int _staminaLevel = 1;
    [Range(1, 10)] public int _strengthLevel = 1;
    [Range(1, 10)] public int _agilityLevel = 1;
    [SerializeField] private int _invulnerableFrames = 12;
    public float _armorDefense = 0;

    [Header("Pacto Riesgo–Recompensa de Vesania")]
    [Tooltip("Bono de daño por nivel de Vesania (índice 0=Nvl1, 1=Nvl2, 2=Nvl3, 3=Nvl4).")]
    [SerializeField] private float[] _vesaniaDamageBonuses = { 0f, 0.15f, 0.30f, 0.45f };
    [Tooltip("Reducción porcentual de defensa por nivel de Vesania (0.3 = -30% defensa).")]
    [SerializeField] private float[] _vesaniaDefensePenalties = { 0f, 0.15f, 0.30f, 0.45f };
    [Tooltip("Multiplicador de daño recibido por nivel de Vesania (premia cometer menos errores).")]
    [SerializeField] private float[] _vesaniaIncomingDamageMultipliers = { 1f, 1.15f, 1.30f, 1.50f };

    public float MaxHealth { get; private set; }
    public float MaxStamina { get; private set; }
    public float FuerzaMult { get; private set; }
    public float SpeedMultiplier { get; private set; }
    public int Iframes { get; private set; }
    public float Defense { get; private set; }
    public float VesaniaDamageBonus { get; private set; }
    public float VesaniaDefensePenalty { get; private set; }
    public float VesaniaIncomingDamageMultiplier { get; private set; } = 1f;
    public float ConsumableDamageBonus { get; private set; }
    private void Awake()
    {
        SyncLevelsFromSaveManager();
        RecalculateStats();
    }
    private void Start()
    {
        SyncLevelsFromSaveManager();
        RecalculateStats();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnVesaniaChanged += HandleVesaniaChanged;
            UpdateVesaniaBonus(GameManager.Instance.CurrentVesania);
        }
    }
    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnVesaniaChanged -= HandleVesaniaChanged;
        }
    }
    private void SyncLevelsFromSaveManager()
    {
        if (SaveManager.Instance == null || !SaveManager.Instance.HasActiveSession || SaveManager.Instance.CurrentRun == null)
            return;

        PlayerSaveData pData = SaveManager.Instance.CurrentRun.player;
        _lifeLevel = Mathf.Clamp(pData.statVida, 1, 10);
        _staminaLevel = Mathf.Clamp(pData.statStamina, 1, 10);
        _strengthLevel = Mathf.Clamp(pData.statFuerza, 1, 10);
        _agilityLevel = Mathf.Clamp(pData.statAgilidad, 1, 10);
    }
    private void HandleVesaniaChanged(int newVesaniaLevel)
    {
        UpdateVesaniaBonus(newVesaniaLevel);
    }
    private void UpdateVesaniaBonus(int level)
    {
        int tierIndex = Mathf.Clamp(level - 1, 0, 3);

        VesaniaDamageBonus = GetTierValue(_vesaniaDamageBonuses, tierIndex, 0f);
        VesaniaDefensePenalty = Mathf.Clamp01(GetTierValue(_vesaniaDefensePenalties, tierIndex, 0f));
        VesaniaIncomingDamageMultiplier = Mathf.Max(1f, GetTierValue(_vesaniaIncomingDamageMultipliers, tierIndex, 1f));

        RecalculateStats();
    }
    private static float GetTierValue(float[] array, int index, float fallback)
    {
        if (array == null || array.Length == 0) return fallback;
        int clamped = Mathf.Clamp(index, 0, array.Length - 1);
        return array[clamped];
    }
    public void ApplyTemporaryDamageBoost(float amount)
    {
        ConsumableDamageBonus = amount;
        RecalculateStats();
    }
    public void RecalculateStats()
    {
        MaxHealth = 80 + (12 * _lifeLevel);
        MaxStamina = 60 + (8 * _staminaLevel);
        float strengthBonus;
        if (_strengthLevel <= 6) strengthBonus = _strengthLevel * 0.05f;
        else strengthBonus = (6 * 0.05f) + ((_strengthLevel - 6) * 0.03f);
        FuerzaMult = strengthBonus;

        SpeedMultiplier = 1 + (_agilityLevel * 0.03f);
        Iframes = Mathf.CeilToInt(_invulnerableFrames + (_agilityLevel - 1) / 2f);
        Defense = Mathf.Max(0f, (10f + _armorDefense) * (1f - VesaniaDefensePenalty));
        OnStatsUpdated?.Invoke();
    }
}