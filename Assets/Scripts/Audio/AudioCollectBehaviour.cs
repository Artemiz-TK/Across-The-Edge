
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AcrossTheEdge.Audio
{
    [Serializable]
    public class AudioClipCollection
    {
        [SerializeField] private AudioCue m_Cue;

        [SerializeField]
        private List<AudioClip> m_AudioClips = new();

        [Header("Audio Settings")]
        [SerializeField, Range(0f, 2f)]
        private float m_Volume = 1f;

        public float Volume
        {
            get => m_Volume;
            set => m_Volume = Mathf.Clamp(value, 0f, 2f);
        }

        [SerializeField, Min(0.01f)]
        private float m_MinPitch = 0.95f;

        [SerializeField, Min(0.01f)]
        private float m_MaxPitch = 1.05f;

        [Header("Spatial Settings")]
        [SerializeField, Range(0f, 1f)]
        private float m_SpatialBlend;

        [SerializeField, Min(0.01f)]
        private float m_MinDistance = 1f;

        [SerializeField, Min(0.01f)]
        private float m_MaxDistance = 20f;

        public AudioCue Cue => m_Cue;

        public float SpatialBlend => m_SpatialBlend;

        public float MinDistance => m_MinDistance;
        public float MaxDistance => m_MaxDistance;

        public float RandomPitch =>
            UnityEngine.Random.Range(
                Mathf.Min(m_MinPitch, m_MaxPitch),
                Mathf.Max(m_MinPitch, m_MaxPitch)
            );

        public AudioClip GetRandomClip()
        {
            if (m_AudioClips == null || m_AudioClips.Count == 0)
                return null;

            int startIndex =
                UnityEngine.Random.Range(0, m_AudioClips.Count);

            for (int i = 0; i < m_AudioClips.Count; i++)
            {
                int index = (startIndex + i) % m_AudioClips.Count;

                if (m_AudioClips[index] != null)
                    return m_AudioClips[index];
            }

            return null;
        }
    }

    [Serializable]
    public class AudioTrackCollection
    {
        [SerializeField] private AudioTrack m_Track;
        [SerializeField] private AudioClip m_AudioClip;

        [Header("Music Settings")]
        [SerializeField, Range(0f, 2f)]
        private float m_Volume = 1f;

        public float Volume
        {
            get => m_Volume;
            set => m_Volume = Mathf.Clamp(value, 0f, 2f);
        }

        [SerializeField]
        private bool m_Loop = true;

        public AudioTrack Track => m_Track;
        public AudioClip Clip => m_AudioClip;

        public bool Loop => m_Loop;
    }

    public class AudioCollectBehaviour : MonoBehaviour
    {
        [Header("Sound Effects")]
        [SerializeField]
        private List<AudioClipCollection> m_AudioCollections = new();

        [Header("Music Tracks")]
        [SerializeField]
        private List<AudioTrackCollection> m_AudioTracks = new();

        private void OnValidate()
        {
            foreach (var audioClip in m_AudioCollections)
            {
                if (audioClip != null)
                    audioClip.Volume = audioClip.Volume;
            }

            foreach (var audioTrack in m_AudioTracks)
            {
                if (audioTrack != null)
                    audioTrack.Volume = audioTrack.Volume;
            }
        }

        public bool TryGetCollection(
            AudioCue cue,
            out AudioClipCollection collection)
        {
            collection = null;

            foreach (AudioClipCollection item in m_AudioCollections)
            {
                if (item == null || item.Cue != cue)
                    continue;

                collection = item;
                return true;
            }

            return false;
        }

        public bool TryGetTrack(
            AudioTrack track,
            out AudioTrackCollection collection)
        {
            collection = null;

            foreach (AudioTrackCollection item in m_AudioTracks)
            {
                if (item == null || item.Track != track)
                    continue;

                collection = item;
                return true;
            }

            return false;
        }
    }
}
