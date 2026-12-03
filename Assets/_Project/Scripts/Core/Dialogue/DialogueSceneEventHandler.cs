using System;
using UnityEngine;
using UnityEngine.Events;
[Serializable] public struct DialogueEventBinding
{
    [Tooltip("El ID de texto escrito en el ScriptableObject del diálogo.")]
    public string eventID;

    [Header("Enfoque de Cámara Opcional")]
    [Tooltip("Si se asigna, la cámara enfocará este Transform al dispararse el evento y volverá al jugador al terminar el diálogo.")]
    public Transform cameraTarget;
    public Vector3 cameraOffset;

    [Header("Eventos Adicionales")]
    [Tooltip("Lo que ocurrirá en la escena cuando se lea ese ID.")]
    public UnityEvent onEventTriggered;
}
public class DialogueSceneEventHandler : MonoBehaviour
{
    [SerializeField] private DialogueEventBinding[] _eventBindings;
    private DialogueManager _dialogueManager;
    private void Awake()
    {
        _dialogueManager = FindAnyObjectByType<DialogueManager>();
    }
    private void OnEnable()
    {
        if (_dialogueManager != null)
        {
            _dialogueManager.OnDialogueEventTriggered += HandleDialogueEvent;
        }
    }
    private void OnDisable()
    {
        if (_dialogueManager != null)
        {
            _dialogueManager.OnDialogueEventTriggered -= HandleDialogueEvent;
        }
    }
    private void HandleDialogueEvent(string incomingEventID)
    {
        if (_eventBindings == null) return;

        for (int i = 0; i < _eventBindings.Length; i++)
        {
            DialogueEventBinding binding = _eventBindings[i];
            if (string.Equals(binding.eventID?.Trim(), incomingEventID?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                if (binding.cameraTarget != null && IsometricCameraManager.Instance != null)
                {
                    IsometricCameraManager.Instance.SetTemporaryTrackingTarget(
                        binding.cameraTarget,
                        duration: 0f,
                        worldOffset: binding.cameraOffset
                    );

                    if (_dialogueManager != null)
                    {
                        _dialogueManager.NotifyExternalCameraFocus();
                    }
                }

                binding.onEventTriggered?.Invoke();
            }
        }
    }
}