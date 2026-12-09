using System;
using UnityEngine;
using UnityEngine.Localization;
[Serializable] public struct DialogueLine
{
    public LocalizedString SpeakerName;
    public LocalizedString DialogueText;
    public Sprite SpeakerSprite;
    [Header("Control de Lectura y Velocidad")]
    [Tooltip("Si está activo, el jugador puede saltear el efecto de escritura de esta línea. Si está desmarcado, deberá esperar a que termine de escribirse.")]
    public bool CanSkip;
    [Tooltip("Multiplicador de velocidad para esta línea (1 = velocidad del preset, 2 = doble de rápido, 0.5 = mitad de velocidad).")]
    [Range(0.1f, 5f)] public float TextSpeedMultiplier;
    [Tooltip("Opcional: Sobrescribe directamente los segundos por carácter (0 = usar velocidad del preset * multiplicador).")]
    [Range(0f, 0.5f)] public float CustomTextSpeed;
    [Header("Eventos de Línea")]
    [Tooltip("ID de evento que se dispara apenas esta línea empieza a tipificarse (ej: 'CamaraAltar').")]
    public string LineStartEventID;
    [Tooltip("ID de evento que se dispara al terminar esta línea.")]
    public string LineEndEventID;
    public DialogueLine(LocalizedString speakerName, LocalizedString dialogueText, Sprite speakerSprite = null)
    {
        SpeakerName = speakerName;
        DialogueText = dialogueText;
        SpeakerSprite = speakerSprite;
        CanSkip = true;
        TextSpeedMultiplier = 1f;
        CustomTextSpeed = 0f;
        LineStartEventID = string.Empty;
        LineEndEventID = string.Empty;
    }
}
[Serializable] public struct DialogueOption
{
    public LocalizedString OptionText;
    public DialogueSequence NextSequence;
}
[CreateAssetMenu(fileName = "New Dialogue Sequence", menuName = "Rotbound/Dialogue Sequence")]
public class DialogueSequence : ScriptableObject
{
    [Header("Estilo de UI (Opcional)")]
    [Tooltip("Dejar vacío para la UI por defecto, o escribir el ID de DialogueUI (ej: 'Pensamiento', 'Cartel').")]
    public string id;

    [Header("Contenido")]
    public DialogueLine[] Lines;
    public DialogueOption[] Options;
    public string SequenceEndEventID;

    [ContextMenu("Marcar todas las líneas como salteables")]
    private void SetAllLinesSkippable()
    {
        if (Lines == null) return;
        for (int i = 0; i < Lines.Length; i++)
        {
            Lines[i].CanSkip = true;
            if (Lines[i].TextSpeedMultiplier <= 0f)
                Lines[i].TextSpeedMultiplier = 1f;
        }
    }
}