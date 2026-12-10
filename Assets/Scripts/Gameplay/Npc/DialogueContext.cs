using System;
using UnityEngine;

namespace AcrossTheEdge.Dialogue
{
    [Serializable]
    public struct DialogueContext
    {
        [Header("Speaker")]
        public string SpeakerName;
        public Sprite SpeakerSprite;

        [Tooltip("Indica se o nome do personagem deve aparecer com Fade In.")]
        public bool IsFirstTimeNameComeUp;

        [Header("Dialogue")]
        [TextArea(2, 20)]
        public string Text;
    }
}