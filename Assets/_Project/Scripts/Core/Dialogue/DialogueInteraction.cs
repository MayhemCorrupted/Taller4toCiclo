using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization;
using UnityEngine.Splines;
[Serializable] public class DialogueBranch
{
    [Tooltip("Nombre descriptivo para identificar este diálogo en el Inspector.")]
    public string title = "Rama de Diálogo";

    [Tooltip("Estado requerido en StateManager para activar este diálogo.")]
    public int state = 0;

    [Tooltip("Banderas necesarias (Ej: 'EnemigosLimpios', 'PilaresRotos'). Gana la rama que cumpla más banderas.")]
    public string[] requiredFlags;

    [Tooltip("Secuencia de texto a reproducir.")]
    public DialogueSequence dialogue;

    [Header("Evento al Hablar")]
    [Tooltip("Si está activo, el evento 'onStart' solo se dispara la primera vez.")]
    public bool runOnce = true;

    public UnityEvent onStart;

    [Header("Opcional")]
    [Tooltip("Deja vacío para usar la interfaz por defecto.")]
    public string customUIID;

    [Tooltip("Transform específico para enfocar la cámara en esta rama (si se deja vacío, usa el Default Camera Target).")]
    public Transform cameraTarget;
    public Vector3 cameraOffset;
    [Tooltip("Ruta Spline opcional para guiar la transición de cámara en esta rama.")]
    public SplineContainer cameraSpline;
}
public class DialogueInteraction : MonoBehaviour, IInteractable
{
    private struct DynamicDialogueEntry
    {
        public DialogueSequence Sequence;
        public string OverrideUIID;
        public Transform CameraTarget;
        public Vector3 CameraOffset;
        public SplineContainer CameraSpline;
    }
    [Header("Prompt de Interacción")]
    [SerializeField] private bool _showInteractionPrompt = true;
    [Tooltip("Texto localizado con '{key}' (Ej: '[{key}] Hablar').")]
    [SerializeField] private LocalizedString _interactionPrompt;

    [Header("Diálogo por Defecto")]
    [Tooltip("Se reproduce si ningún estado configurado coincide.")]
    [SerializeField] private DialogueSequence _defaultDialogue;

    [Header("Diálogos por Estado y Condiciones")]
    [SerializeField] private DialogueBranch[] _branches;

    [Header("Enfoque de Cámara al Iniciar")]
    [Tooltip("Transform al que enfocará la cámara mientras dure el diálogo (ej: el NPC, un altar o este mismo objeto).")]
    [SerializeField] private Transform _defaultCameraTarget;
    [SerializeField] private Vector3 _defaultCameraOffset = Vector3.zero;
    [Tooltip("Ruta Spline opcional para guiar la cámara hacia el objetivo al iniciar el diálogo.")]
    [SerializeField] private SplineContainer _defaultCameraSpline;

    [Header("Configuración General")]
    [SerializeField] private string _defaultUIID;
    [SerializeField] private bool _canRepeat = true;

    [Header("Evento en Cada Interacción (Opcional)")]
    public UnityEvent OnInteract;
    public LocalizedString InteractionPrompt => _interactionPrompt;
    public bool ShowInteractionPrompt => _showInteractionPrompt;
    public bool HasBeenUsed
    {
        get => _hasBeenUsed;
        set
        {
            _hasBeenUsed = value;
            enabled = !_hasBeenUsed || _canRepeat || _dynamicSequences.Count > 0;
        }
    }
    private DialogueManager _dialogueManager;
    private bool _hasBeenUsed = false;
    private readonly Queue<DynamicDialogueEntry> _dynamicSequences = new();
    private void Awake()
    {
        _dialogueManager = FindAnyObjectByType<DialogueManager>();
    }
    public void SetShowInteractionPrompt(bool show)
    {
        _showInteractionPrompt = show;
    }
    public void Interact()
    {
        if (UIManager.Instance != null && UIManager.Instance.CurrentState == GameState.Dialogue)
            return;

        bool hasDynamic = _dynamicSequences.Count > 0;
        if (_hasBeenUsed && !_canRepeat && !hasDynamic)
            return;

        DialogueSequence sequenceToPlay;
        string targetUIID;
        Transform targetCam;
        Vector3 targetCamOffset;
        SplineContainer targetCamSpline;
        DialogueBranch matchedBranch = null;
        int matchedIndex = -1;

        if (hasDynamic)
        {
            DynamicDialogueEntry entry = _dynamicSequences.Dequeue();
            sequenceToPlay = entry.Sequence;
            targetUIID = !string.IsNullOrWhiteSpace(entry.OverrideUIID) ? entry.OverrideUIID : _defaultUIID;
            targetCam = entry.CameraTarget != null ? entry.CameraTarget : _defaultCameraTarget;
            targetCamOffset = entry.CameraTarget != null ? entry.CameraOffset : _defaultCameraOffset;
            targetCamSpline = entry.CameraSpline != null ? entry.CameraSpline : _defaultCameraSpline;
        }
        else
        {
            matchedBranch = FindBestBranch(
                out sequenceToPlay,
                out targetUIID,
                out targetCam,
                out targetCamOffset,
                out targetCamSpline,
                out matchedIndex
            );
        }

        if (sequenceToPlay == null) return;

        PlaySequence(sequenceToPlay, targetUIID, targetCam, targetCamOffset, targetCamSpline);

        if (matchedBranch != null)
            TriggerBranchEvent(matchedBranch, matchedIndex);

        OnInteract?.Invoke();

        if (_dynamicSequences.Count > 0)
        {
            _hasBeenUsed = false;
            enabled = true;
        }
        else if (!_canRepeat)
        {
            _hasBeenUsed = true;
            enabled = false;
        }
    }
    private DialogueBranch FindBestBranch(
        out DialogueSequence sequence,
        out string uiID,
        out Transform cameraTarget,
        out Vector3 cameraOffset,
        out SplineContainer cameraSpline,
        out int bestIndex)
    {
        sequence = _defaultDialogue;
        uiID = _defaultUIID;
        cameraTarget = _defaultCameraTarget;
        cameraOffset = _defaultCameraOffset;
        cameraSpline = _defaultCameraSpline;
        bestIndex = -1;

        if (_branches == null || _branches.Length == 0 || StateManager.Instance == null)
            return null;

        int currentState = StateManager.Instance.CurrentState;
        DialogueBranch bestMatch = null;
        int highestFlagCount = -1;

        for (int i = 0; i < _branches.Length; i++)
        {
            DialogueBranch branch = _branches[i];
            if (branch == null || branch.dialogue == null) continue;
            if (branch.state != currentState) continue;

            if (!AreAllFlagsActive(branch.requiredFlags, out int validFlagCount))
                continue;

            if (validFlagCount > highestFlagCount)
            {
                highestFlagCount = validFlagCount;
                bestMatch = branch;
                bestIndex = i;
            }
        }

        if (bestMatch != null)
        {
            sequence = bestMatch.dialogue;
            if (!string.IsNullOrWhiteSpace(bestMatch.customUIID))
                uiID = bestMatch.customUIID;

            if (bestMatch.cameraTarget != null)
            {
                cameraTarget = bestMatch.cameraTarget;
                cameraOffset = bestMatch.cameraOffset;
            }

            if (bestMatch.cameraSpline != null)
            {
                cameraSpline = bestMatch.cameraSpline;
            }
        }

        return bestMatch;
    }
    private static bool AreAllFlagsActive(string[] flags, out int validFlagCount)
    {
        validFlagCount = 0;
        if (flags == null || flags.Length == 0) return true;

        for (int i = 0; i < flags.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(flags[i])) continue;

            if (!StateManager.Instance.CheckFlag(flags[i]))
                return false;

            validFlagCount++;
        }

        return true;
    }
    private void TriggerBranchEvent(DialogueBranch branch, int branchIndex)
    {
        if (branch.onStart == null) return;

        string autoEventKey = $"{gameObject.name}_S{branch.state}_B{branchIndex}_{branch.dialogue.name}";

        if (branch.runOnce && StateManager.Instance != null)
        {
            if (StateManager.Instance.HasEventTriggered(autoEventKey))
                return;

            StateManager.Instance.MarkEventAsTriggered(autoEventKey);
        }

        branch.onStart.Invoke();
    }
    private void PlaySequence(
        DialogueSequence sequenceToPlay,
        string uiID,
        Transform cameraTarget,
        Vector3 cameraOffset,
        SplineContainer cameraSpline)
    {
        if (_dialogueManager == null)
            _dialogueManager = FindAnyObjectByType<DialogueManager>();

        if (_dialogueManager == null) return;

        if (!string.IsNullOrWhiteSpace(uiID))
            _dialogueManager.StartDialogue(sequenceToPlay, uiID, cameraTarget, cameraOffset, cameraSpline);
        else
            _dialogueManager.StartDialogue(sequenceToPlay, cameraTarget, cameraOffset, cameraSpline);
    }
    public void ResetInteraction()
    {
        _hasBeenUsed = false;
        enabled = true;
    }
    public void SetDynamicSequence(
        DialogueSequence newSequence,
        string customUIID = null,
        Transform cameraTarget = null,
        Vector3 cameraOffset = default,
        SplineContainer cameraSpline = null)
    {
        if (newSequence == null) return;
        _dynamicSequences.Clear();
        _dynamicSequences.Enqueue(new DynamicDialogueEntry
        {
            Sequence = newSequence,
            OverrideUIID = customUIID,
            CameraTarget = cameraTarget,
            CameraOffset = cameraOffset,
            CameraSpline = cameraSpline
        });
        ResetInteraction();
    }
    public void EnqueueDynamicSequence(
        DialogueSequence newSequence,
        string customUIID = null,
        Transform cameraTarget = null,
        Vector3 cameraOffset = default,
        SplineContainer cameraSpline = null)
    {
        if (newSequence == null) return;
        _dynamicSequences.Enqueue(new DynamicDialogueEntry
        {
            Sequence = newSequence,
            OverrideUIID = customUIID,
            CameraTarget = cameraTarget,
            CameraOffset = cameraOffset,
            CameraSpline = cameraSpline
        });
        ResetInteraction();
    }
}