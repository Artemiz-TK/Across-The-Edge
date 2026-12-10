
using System;
using System.Collections.Generic;
using System.Threading;
using AcrossTheEdge.Audio;
using UnityEngine;
using UnityEngine.Audio;

namespace AcrossTheEdge.Managers
{
    /// <summary>
    /// Gerencia efeitos sonoros e músicas do jogo.
    /// </summary>
    public class AudioManager : MonoBehaviour, IManageable<AudioManager>
    {
        private static AudioManager s_Instance;

        public static AudioManager Singleton => s_Instance;

        [Header("Audio Library")]
        [SerializeField]
        private AudioCollectBehaviour m_GlobalAudioCollection;

        [Header("SFX Settings")]
        [SerializeField, Range(0f, 1f)]
        private float m_MasterSfxVolume = 1f;

        [SerializeField]
        private AudioMixerGroup m_SfxMixerGroup;

        [Header("BGM Settings")]
        [SerializeField, Range(0f, 1f)]
        private float m_MasterMusicVolume = 1f;

        [SerializeField]
        private AudioMixerGroup m_MusicMixerGroup;

        [SerializeField, Min(0f)]
        private float m_DefaultMusicFadeDuration = 1f;

        [Header("SFX Pool")]
        [SerializeField, Min(1)]
        private int m_InitialPoolSize = 10;
        
        [Header("SFX Replacement")]
        [SerializeField, Min(0f)]
        private float m_DefaultSfxFadeOutDuration = 0.08f;

        private readonly Dictionary<AudioCue, AudioSource> m_ActiveSfxByCue = new();

        private readonly Dictionary<AudioSource, float> m_SfxEnvelopes = new();

        private readonly Dictionary<AudioSource, CancellationTokenSource> m_SfxFadeCts = new();

        private readonly List<AudioSource> m_AudioSources = new();
        // Guarda o volume individual de cada SFX em reprodução.
        private readonly Dictionary<AudioSource, float> m_SfxBaseVolumes = new();

        // Volume individual das duas fontes de música.
        private float m_MusicBaseVolumeA = 1f;
        private float m_MusicBaseVolumeB = 1f;

        // Intensidade atual do crossfade de cada fonte.
        private float m_MusicEnvelopeA;
        private float m_MusicEnvelopeB;

        private AudioSource m_MusicSourceA;
        private AudioSource m_MusicSourceB;

        private AudioSource m_CurrentMusicSource;

        private CancellationTokenSource m_MusicFadeCts;

        private AudioTrack m_CurrentTrack;
        private bool m_HasCurrentTrack;
        private bool m_IsPlayingMusic;

        public float MasterSfxVolume => m_MasterSfxVolume;
        public float MasterMusicVolume => m_MasterMusicVolume;
        
        public bool IsPlayingMusic => m_IsPlayingMusic;

        public AudioCollectBehaviour GlobalAudioCollection => m_GlobalAudioCollection;
        
        public AudioTrack? CurrentTrack =>
            m_HasCurrentTrack ? m_CurrentTrack : null;

        private void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_Instance = this;
            DontDestroyOnLoad(gameObject);

            if (m_GlobalAudioCollection == null)
            {
                m_GlobalAudioCollection =
                    GetComponent<AudioCollectBehaviour>();
            }

            if (m_GlobalAudioCollection == null)
            {
                Debug.LogWarning(
                    "AudioManager: AudioCollectBehaviour global não encontrado.",
                    this
                );
            }

            InitializeSfxPool();
            InitializeMusicSources();
        }

        private void OnValidate()
        {
            m_MasterMusicVolume = Mathf.Clamp01(m_MasterMusicVolume);
            m_MasterSfxVolume = Mathf.Clamp01(m_MasterSfxVolume);
        }

        private void OnDestroy()
        {
            m_MusicFadeCts?.Cancel();

            foreach (CancellationTokenSource cts in m_SfxFadeCts.Values)
                cts.Cancel();

            m_SfxFadeCts.Clear();

            if (s_Instance == this)
                s_Instance = null;
        }

        // ==================================================
        // INITIALIZATION
        // ==================================================

        private void InitializeSfxPool()
        {
            for (int i = 0; i < m_InitialPoolSize; i++)
            {
                AudioSource source = CreateAudioSource($"SFX_Source_{i}", m_SfxMixerGroup);
                source.loop = false;

                m_AudioSources.Add(source);

                m_SfxBaseVolumes[source] = 0f;
                m_SfxEnvelopes[source] = 0f;
            }
        }

        private AudioSource CreateAudioSource(
            string sourceName,
            AudioMixerGroup mixerGroup)
        {
            GameObject sourceObject = new GameObject(sourceName);

            sourceObject.transform.SetParent(transform);

            AudioSource source =
                sourceObject.AddComponent<AudioSource>();

            source.playOnAwake = false;
            source.outputAudioMixerGroup = mixerGroup;

            return source;
        }

        private void InitializeMusicSources()
        {
            m_MusicSourceA = CreateAudioSource(
                "Music_Source_A",
                m_MusicMixerGroup
            );

            m_MusicSourceB = CreateAudioSource(
                "Music_Source_B",
                m_MusicMixerGroup
            );

            ConfigureMusicSource(m_MusicSourceA);
            ConfigureMusicSource(m_MusicSourceB);

            m_CurrentMusicSource = m_MusicSourceA;
        }

        private void ConfigureMusicSource(AudioSource source)
        {
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.outputAudioMixerGroup = m_MusicMixerGroup;
        }

        // ==================================================
        // SFX SOURCE MANAGEMENT
        // ==================================================

        private AudioSource GetAvailableAudioSource()
        {
            foreach (AudioSource source in m_AudioSources)
            {
                if (source != null && !source.isPlaying)
                    return source;
            }

            // Expande o pool quando todos os canais estão ocupados.
            return CreatePooledAudioSource();
        }

        private AudioSource CreatePooledAudioSource()
        {
            AudioSource source = CreateAudioSource($"SFX_Source_{m_AudioSources.Count}", m_SfxMixerGroup);
            source.loop = false;

            m_AudioSources.Add(source);

            m_SfxBaseVolumes[source] = 0f;
            m_SfxEnvelopes[source] = 0f;

            return source;
        }

        // ==================================================
        // SFX PLAYBACK
        // ==================================================

        public bool Play(AudioCue cue, Vector3 position = default, AudioCollectBehaviour collector = null, float fadePreviousDuration = -1f)
        {
            if (collector == null)
                collector = m_GlobalAudioCollection;

            if (collector == null)
                return false;

            if (!collector.TryGetCollection(
                    cue,
                    out AudioClipCollection collection))
            {
                return false;
            }

            AudioClip clip = collection.GetRandomClip();

            if (clip == null)
                return false;

            if (fadePreviousDuration < 0f)
                fadePreviousDuration = m_DefaultSfxFadeOutDuration;

            // 1. Inicia o fade-out da reprodução anterior deste mesmo Cue.
            if (m_ActiveSfxByCue.TryGetValue(
                    cue,
                    out AudioSource previousSource))
            {
                if (previousSource != null && previousSource.isPlaying)
                {
                    StartSfxFadeOut(
                        cue,
                        previousSource,
                        fadePreviousDuration
                    );
                }
                else
                {
                    m_ActiveSfxByCue.Remove(cue);
                }
            }

            // 2. Obtém um canal livre para a nova reprodução.
            AudioSource source = GetAvailableAudioSource();

            // Um canal que terminou naturalmente pode ainda possuir
            // uma operação de fade pendente.
            CancelSfxFade(source);
            RemoveActiveSfxReference(source);

            source.Stop();

            source.transform.position = position;
            source.clip = clip;

            m_SfxBaseVolumes[source] = collection.Volume;
            m_SfxEnvelopes[source] = 1f;

            ApplySfxVolume(source);

            source.pitch = collection.RandomPitch;
            source.spatialBlend = collection.SpatialBlend;
            source.minDistance = collection.MinDistance;

            source.maxDistance = Mathf.Max(
                collection.MinDistance,
                collection.MaxDistance
            );

            source.outputAudioMixerGroup = m_SfxMixerGroup;

            // 3. Registra a nova instância como reprodução atual deste Cue.
            m_ActiveSfxByCue[cue] = source;

            source.Play();

            return true;
        }

        // ==================================================
        // MUSIC PLAYBACK
        // ==================================================

        /// <summary>
        /// Reproduz uma faixa musical utilizando crossfade.
        /// </summary>
        public bool Play(
            AudioTrack track,
            float fadeDuration = -1f)
        {
            if (m_GlobalAudioCollection == null)
            {
                Debug.LogError(
                    "AudioManager: biblioteca global não atribuída.",
                    this
                );

                return false;
            }

            if (!m_GlobalAudioCollection.TryGetTrack(
                    track,
                    out AudioTrackCollection collection))
            {
                Debug.LogWarning(
                    $"AudioManager: faixa {track} não encontrada.",
                    this
                );

                return false;
            }

            if (collection.Clip == null)
                return false;

            // Evita reiniciar a mesma música quando ela já está tocando.
            if (m_HasCurrentTrack &&
                m_CurrentTrack == track &&
                m_CurrentMusicSource.isPlaying)
            {
                return true;
            }

            if (fadeDuration < 0f)
                fadeDuration = m_DefaultMusicFadeDuration;

            _ = CrossFadeMusicAsync(collection, track, fadeDuration);

            return true;
        }

        private async Awaitable CrossFadeMusicAsync(
            AudioTrackCollection collection,
            AudioTrack track,
            float duration)
        {
            var cts = new CancellationTokenSource();

            CancellationTokenSource previousCts = m_MusicFadeCts;

            m_MusicFadeCts = cts;

            previousCts?.Cancel();

            CancellationToken token = cts.Token;

            AudioSource outgoing = m_CurrentMusicSource;

            AudioSource incoming =
                outgoing == m_MusicSourceA
                    ? m_MusicSourceB
                    : m_MusicSourceA;

            float outgoingInitialEnvelope =
                GetMusicEnvelope(outgoing);

            // Prepara a nova música.
            incoming.Stop();

            incoming.clip = collection.Clip;
            incoming.loop = collection.Loop;
            incoming.spatialBlend = 0f;
            incoming.outputAudioMixerGroup = m_MusicMixerGroup;

            SetMusicBaseVolume(incoming, collection.Volume);
            SetMusicEnvelope(incoming, 0f);

            incoming.Play();

            m_CurrentMusicSource = incoming;
            m_CurrentTrack = track;
            m_HasCurrentTrack = true;
            m_IsPlayingMusic = true;

            try
            {
                if (duration <= 0f)
                {
                    outgoing.Stop();

                    SetMusicBaseVolume(outgoing, 0f);
                    SetMusicEnvelope(outgoing, 0f);

                    SetMusicEnvelope(incoming, 1f);

                    ApplyMusicVolumes();
                    return;
                }

                float elapsed = 0f;

                while (elapsed < duration)
                {
                    token.ThrowIfCancellationRequested();

                    float t = Mathf.Clamp01(elapsed / duration);

                    // Diminui a música anterior.
                    SetMusicEnvelope(
                        outgoing,
                        Mathf.Lerp(outgoingInitialEnvelope, 0f, t)
                    );

                    // Aumenta a nova música.
                    SetMusicEnvelope(incoming, t);

                    // Sempre utiliza o Master Music Volume ATUAL.
                    ApplyMusicVolumes();

                    await Awaitable.NextFrameAsync(token);

                    elapsed += Time.unscaledDeltaTime;
                }

                token.ThrowIfCancellationRequested();

                outgoing.Stop();

                SetMusicBaseVolume(outgoing, 0f);
                SetMusicEnvelope(outgoing, 0f);

                SetMusicEnvelope(incoming, 1f);

                ApplyMusicVolumes();
            }
            catch (OperationCanceledException)
            {
                // Uma nova solicitação de áudio substituiu a transição.
            }
            finally
            {
                if (m_MusicFadeCts == cts)
                    m_MusicFadeCts = null;

                cts.Dispose();
            }
        }


        // ==================================================
        // STOP MUSIC
        // ==================================================

        public void StopMusic(float fadeDuration = -1f)
        {
            if (!m_HasCurrentTrack &&
                !m_MusicSourceA.isPlaying &&
                !m_MusicSourceB.isPlaying)
            {
                m_IsPlayingMusic = false;
                return;
            }

            if (fadeDuration < 0f)
                fadeDuration = m_DefaultMusicFadeDuration;

            var cts = new CancellationTokenSource();

            CancellationTokenSource previousCts = m_MusicFadeCts;

            m_MusicFadeCts = cts;

            previousCts?.Cancel();

            m_HasCurrentTrack = false;

            _ = FadeOutMusicAsync(fadeDuration, cts);
        }
        
        // ================================================
        // STOP SFX
        // ================================================
        

        /// <summary>
        /// Interrompe a reprodução de um SFX específico.
        /// Pode utilizar Fade Out ou interromper imediatamente.
        /// </summary>
        public bool StopSFX(
            AudioCue cue,
            float fadeDuration = -1f)
        {
            if (!m_ActiveSfxByCue.TryGetValue(
                    cue,
                    out AudioSource source))
            {
                return false;
            }

            if (source == null)
            {
                m_ActiveSfxByCue.Remove(cue);
                return false;
            }

            // Utiliza a duração padrão quando nenhuma foi especificada.
            if (fadeDuration < 0f)
                fadeDuration = m_DefaultSfxFadeOutDuration;

            // Remove imediatamente a referência ativa.
            // Assim, uma nova reprodução do mesmo Cue
            // não ficará bloqueada pelo Fade Out anterior.
            if (m_ActiveSfxByCue.TryGetValue(
                    cue,
                    out AudioSource activeSource) &&
                activeSource == source)
            {
                m_ActiveSfxByCue.Remove(cue);
            }

            // Interrupção imediata.
            if (fadeDuration <= 0f)
            {
                CancelSfxFade(source);

                source.Stop();

                SetSfxEnvelope(source, 0f);

                RemoveActiveSfxReference(source);

                return true;
            }

            // Interrupção gradual.
            if (!source.isPlaying)
            {
                CancelSfxFade(source);

                SetSfxEnvelope(source, 0f);

                return false;
            }

            StartSfxFadeOut(
                cue,
                source,
                fadeDuration
            );

            return true;
        }

        private async Awaitable FadeOutMusicAsync(
            float duration,
            CancellationTokenSource cts)
        {
            CancellationToken token = cts.Token;

            float initialEnvelopeA = m_MusicEnvelopeA;
            float initialEnvelopeB = m_MusicEnvelopeB;

            try
            {
                if (duration <= 0f)
                    return;

                float elapsed = 0f;

                while (elapsed < duration)
                {
                    token.ThrowIfCancellationRequested();

                    float t = Mathf.Clamp01(elapsed / duration);

                    m_MusicEnvelopeA = Mathf.Lerp(
                        initialEnvelopeA,
                        0f,
                        t
                    );

                    m_MusicEnvelopeB = Mathf.Lerp(
                        initialEnvelopeB,
                        0f,
                        t
                    );

                    ApplyMusicVolumes();

                    await Awaitable.NextFrameAsync(token);

                    elapsed += Time.unscaledDeltaTime;
                }

                token.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (m_MusicFadeCts == cts)
                {
                    m_MusicFadeCts = null;

                    m_MusicSourceA.Stop();
                    m_MusicSourceB.Stop();

                    m_MusicSourceA.volume = 0f;
                    m_MusicSourceB.volume = 0f;

                    m_MusicBaseVolumeA = 0f;
                    m_MusicBaseVolumeB = 0f;

                    m_MusicEnvelopeA = 0f;
                    m_MusicEnvelopeB = 0f;

                    m_CurrentMusicSource = m_MusicSourceA;
                    m_HasCurrentTrack = false;

                    m_IsPlayingMusic = false;
                }

                cts.Dispose();
            }
        }

        private void CancelSfxFade(AudioSource source)
        {
            if (source == null)
                return;

            if (m_SfxFadeCts.TryGetValue(
                    source,
                    out CancellationTokenSource cts))
            {
                m_SfxFadeCts.Remove(source);
                cts.Cancel();
            }
        }

        private void RemoveActiveSfxReference(AudioSource source)
        {
            AudioCue? cueToRemove = null;

            foreach (var pair in m_ActiveSfxByCue)
            {
                if (pair.Value == source)
                {
                    cueToRemove = pair.Key;
                    break;
                }
            }

            if (cueToRemove.HasValue)
                m_ActiveSfxByCue.Remove(cueToRemove.Value);
        }

        // ==================================================
        // VOLUME SETTINGS
        // ==================================================
        
        private void ApplySfxVolume(AudioSource source)
        {
            if (source == null)
                return;

            if (!m_SfxBaseVolumes.TryGetValue(source, out float baseVolume))
                return;

            if (!m_SfxEnvelopes.TryGetValue(source, out float envelope))
                envelope = 1f;

            source.volume = Mathf.Clamp01(
                baseVolume * m_MasterSfxVolume * envelope
            );
        }

        private void SetSfxEnvelope(AudioSource source, float value)
        {
            if (source == null)
                return;

            m_SfxEnvelopes[source] = Mathf.Clamp01(value);

            ApplySfxVolume(source);
        }

        private void StartSfxFadeOut(
            AudioCue cue,
            AudioSource previousSource,
            float duration)
        {
            if (previousSource == null || !previousSource.isPlaying)
                return;

            if (m_SfxFadeCts.TryGetValue(
                    previousSource,
                    out CancellationTokenSource previousCts))
            {
                previousCts.Cancel();
            }

            var cts = new CancellationTokenSource();

            m_SfxFadeCts[previousSource] = cts;

            _ = FadeOutSfxAsync(
                cue,
                previousSource,
                duration,
                cts
            );
        }

        private async Awaitable FadeOutSfxAsync(
            AudioCue cue,
            AudioSource source,
            float duration,
            CancellationTokenSource cts)
        {
            CancellationToken token = cts.Token;

            float initialEnvelope = m_SfxEnvelopes.TryGetValue(source, out float envelope)
                    ? envelope
                    : 1f;

            try
            {
                if (duration <= 0f)
                {
                    SetSfxEnvelope(source, 0f);
                    return;
                }

                float elapsed = 0f;

                while (elapsed < duration)
                {
                    token.ThrowIfCancellationRequested();

                    float t = Mathf.Clamp01(elapsed / duration);

                    SetSfxEnvelope(source, Mathf.Lerp(initialEnvelope, 0f, t));

                    await Awaitable.NextFrameAsync(token);

                    elapsed += Time.unscaledDeltaTime;
                }

                token.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException)
            {
                // O canal foi reutilizado ou uma operação substituiu o fade.
            }
            finally
            {
                if (m_SfxFadeCts.TryGetValue(
                        source,
                        out CancellationTokenSource activeCts) &&
                    activeCts == cts)
                {
                    m_SfxFadeCts.Remove(source);

                    source.Stop();
                    SetSfxEnvelope(source, 0f);

                    if (m_ActiveSfxByCue.TryGetValue(
                            cue,
                            out AudioSource activeSource) &&
                        activeSource == source)
                    {
                        m_ActiveSfxByCue.Remove(cue);
                    }
                }

                cts.Dispose();
            }
        }

        public void SetMasterSfxVolume(float volume)
        {
            m_MasterSfxVolume = Mathf.Clamp01(volume);

            foreach (AudioSource source in m_AudioSources)
            {
                if (source != null)
                    ApplySfxVolume(source);
            }
        }

        public void SetMasterMusicVolume(float volume)
        {
            m_MasterMusicVolume = Mathf.Clamp01(volume);

            ApplyMusicVolumes();
        }

        private float GetMusicEnvelope(AudioSource source)
        {
            if (source == m_MusicSourceA)
                return m_MusicEnvelopeA;

            if (source == m_MusicSourceB)
                return m_MusicEnvelopeB;

            return 0f;
        }

        private void SetMusicEnvelope(AudioSource source, float value)
        {
            value = Mathf.Clamp01(value);

            if (source == m_MusicSourceA)
                m_MusicEnvelopeA = value;
            else if (source == m_MusicSourceB)
                m_MusicEnvelopeB = value;
        }

        private void SetMusicBaseVolume(AudioSource source, float value)
        {
            value = Mathf.Max(0f, value);

            if (source == m_MusicSourceA)
                m_MusicBaseVolumeA = value;
            else if (source == m_MusicSourceB)
                m_MusicBaseVolumeB = value;
        }

        private void ApplyMusicVolumes()
        {
            if (m_MusicSourceA != null)
            {
                m_MusicSourceA.volume = Mathf.Clamp01(
                    m_MusicBaseVolumeA *
                    m_MasterMusicVolume *
                    m_MusicEnvelopeA
                );
            }

            if (m_MusicSourceB != null)
            {
                m_MusicSourceB.volume = Mathf.Clamp01(
                    m_MusicBaseVolumeB *
                    m_MasterMusicVolume *
                    m_MusicEnvelopeB
                );
            }
        }
    }
}
