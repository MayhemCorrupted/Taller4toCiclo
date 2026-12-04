using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization;
public class CathedralPortal : MonoBehaviour, IInteractable
{
    [Header("Prompt de Interacción")]
    [SerializeField] private bool _showInteractionPrompt = true;
    [Tooltip("Texto localizado con '{key}' (Ej: '[{key}] Cruzar umbral').")]
    [SerializeField] private LocalizedString _interactionPrompt;

    [Header("Configuración del Portal")]
    [Tooltip("Desactívalo en el Portal A y déjalo activo en el Portal B")]
    [SerializeField] private bool isUnlocked = false;
    [SerializeField] private CathedralPortal linkedPortal;

    [Header("Visuales y Destino")]
    [Tooltip("Objeto interior del portal")]
    [SerializeField] private GameObject portalInteriorVisual;
    [Tooltip("Punto frente al portal donde aparecerá el Player")]
    [SerializeField] private Transform spawnPoint;

    [Header("Configuración del Viaje")]
    [SerializeField] private float teleportDelay = 1.5f;
    [SerializeField] private string playerTag = "Player";

    [Header("Eventos")]
    public UnityEvent onPortalUnlocked;
    public UnityEvent onTeleportStarted;
    public UnityEvent onTeleportCompleted;

    public LocalizedString InteractionPrompt => _interactionPrompt;
    public bool ShowInteractionPrompt => _showInteractionPrompt && isUnlocked && !isTeleporting;

    private bool isTeleporting = false;
    private GameObject cachedPlayer;
    private CharacterController playerCC;
    private PlayerInputs playerInputs;

    private WaitForSeconds _teleportWait;
    private static readonly WaitForSeconds _cooldownWait = new(0.2f);

    private void Awake()
    {
        _teleportWait = new WaitForSeconds(teleportDelay);

        if (portalInteriorVisual != null)
        {
            portalInteriorVisual.SetActive(isUnlocked);
        }
    }

    private void Start()
    {
        cachedPlayer = GameObject.FindGameObjectWithTag(playerTag);
        if (cachedPlayer != null)
        {
            playerCC = cachedPlayer.GetComponent<CharacterController>();
            playerInputs = cachedPlayer.GetComponent<PlayerInputs>();
        }

        if (!isUnlocked &&
            SaveManager.Instance != null &&
            SaveManager.Instance.HasActiveSession &&
            SaveManager.Instance.CurrentRun != null &&
            SaveManager.Instance.CurrentRun.player.isPortalUnlocked)
        {
            isUnlocked = true;
            if (portalInteriorVisual != null)
            {
                portalInteriorVisual.SetActive(true);
            }
        }
    }

    public void Interact()
    {
        if (isTeleporting) return;
        if (!isUnlocked) return;

        if (linkedPortal != null && !linkedPortal.isUnlocked)
        {
            linkedPortal.UnlockPortal();
        }

        if (linkedPortal != null && cachedPlayer != null)
        {
            StartCoroutine(TeleportRoutine());
        }
    }

    public void UnlockPortal()
    {
        if (isUnlocked) return;

        isUnlocked = true;

        if (portalInteriorVisual != null)
        {
            portalInteriorVisual.SetActive(true);
        }

        if (SaveManager.Instance != null && SaveManager.Instance.HasActiveSession && SaveManager.Instance.CurrentRun != null)
        {
            SaveManager.Instance.CurrentRun.player.isPortalUnlocked = true;
            _ = SaveManager.Instance.AutoSaveRunAsync();
        }

        onPortalUnlocked?.Invoke();
    }

    private IEnumerator TeleportRoutine()
    {
        isTeleporting = true;
        linkedPortal.isTeleporting = true;

        if (playerInputs != null)
        {
            playerInputs.enabled = false;
        }

        onTeleportStarted?.Invoke();

        yield return _teleportWait;

        Transform destination = linkedPortal.spawnPoint != null ? linkedPortal.spawnPoint : linkedPortal.transform;

        if (playerCC != null)
        {
            playerCC.enabled = false;
            cachedPlayer.transform.SetPositionAndRotation(destination.position, destination.rotation);
            playerCC.enabled = true;
        }
        else
        {
            cachedPlayer.transform.SetPositionAndRotation(destination.position, destination.rotation);
        }

        onTeleportCompleted?.Invoke();

        if (playerInputs != null)
        {
            playerInputs.enabled = true;
        }

        yield return _cooldownWait;

        isTeleporting = false;
        linkedPortal.isTeleporting = false;
    }
}