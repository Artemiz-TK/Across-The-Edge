# Across The Edge

> Plataforma 2D com movimentação fluida, wall-jump, dash, transições de fase e exploração narrativa — construída em Unity.

---

## Visão Geral

**Across The Edge** é um jogo de plataforma 2D focado em *game feel*: controle preciso, coyote time, jump buffering, wall-slide, wall-jump com *push/off*, air-control e momentum de plataformas móveis. A arquitetura é organizada em **interfaces granulares** (`I*Processor`, `I*Provider`, `I*Checker`) e **controllers compostos** que se comunicam por injeção via `GetComponent`, favorecendo **Composição sobre Herança** e o **Princípio da Segregação de Interfaces (SOLID)**.

| Categoria | Tecnologia |
|-----------|-----------|
| Engine | Unity 6.3+ (2D) |
| Linguagem | C# 9+ / .NET Standard 2.1 |
| Input | Unity Input System (Multi-scheme: Keyboard/Gamepad) |
| Async | `UnityEngine.Awaitable` + `CancellationToken` |
| Áudio | `AudioMixer` + Pooling + Crossfade |
| UI/Transições | `CanvasGroup` fade async + Scene additive loading |


## Clonar repo
```bash
git clone --depth=1 https://github.com/Artemiz-TK/Across-The-Edge.git ~/Across-The-Edge
cd ~/Across-The-Edge
# abra o Unity Hub e adicione o projeto pelo disco.
# se você fizer esse passo a passo, possivelmente
# vai estar na home do seu PC.
```

## Arquitetura em Camadas

```mermaid
flowchart TD
    subgraph Boot["Bootstrap"]
        BI[BootstrapInitializer]
    end
    subgraph Input["Input"]
        PIC[PlayerInputController]
    end
    subgraph Gameplay["Gameplay / Player"]
        PMC[PlayerMovementController]
        PJC[PlayerJumpController]
        PWJC[PlayerWallJumpController]
        PWSC[PlayerWallSlideController]
        PGC[PlayerGroundChecker]
        PWC[PlayerWallChecker]
        PSP[PlayerStateProvider]
    end
    subgraph Combat["Health & Damage"]
        PHC[PlayerHealthController]
        PIM[PlayerImpactController]
        PH[PlayerHurtbox]
        DC[DamageControler]
    end
    subgraph Managers["Managers / Globals"]
        GM[GameManager]
        AM[AudioManager]
        CPB[ChangePhaseBehaviour]
        TR[SceneTransition]
        TM[TutorialManager]
        SR[ScoreReacherBehaviour]
    end
    subgraph Audio["Audio"]
        ABC[AudioCollectBehaviour]
        ACC[AudioClipCollection]
        ATC[AudioTrackCollection]
    end

    BI --> GM
    PIC --> PMC
    PIC --> PJC
    PIC --> PWJC
    PMC --> PGC
    PMC --> PWC
    PJC --> PGC
    PJC --> PWC
    PWJC --> PWC
    PWSC --> PWC
    PIM --> PHC
    PIM --> TR
    DC --> PHC
    DC --> AM
    CPB --> GM
    CPB --> TR
    AM --> ABC
    ABC --> ACC
    ABC --> ATC
```

---

## Sistema de Jogador

### Visão Geral dos Controllers

```mermaid
classDiagram
    direction LR
    class IMovementInputProvider {
        <<interface>>
        +float MoveInputX
        +float MoveInputY
        +Vector2 MoveInput
        +float MoveInputMagnitude
        +bool IsPressingMove
        +bool IsPressingHorizontal
        +bool IsPressingVertical
    }
    class IJumpInputProvider {
        <<interface>>
        +bool IsPressingJump
        +bool JumpReleased
        +bool IsPressingMove
        +LastJumpPressedTime() float
        +ConsumeJumpBuffer() void
        +WasJumpPressedThisFrame() bool
    }
    class IDashInputProvider {
        <<interface>>
        +bool IsPressingDash
    }
    class IMovementProcessor {
        <<interface>>
        +float Speed
        +ApplyMovement(float moveInput) void
    }
    class IJumpProcessor {
        <<interface>>
        +ProcessJump() void
        +bool IsJumping
    }
    class IDoubleJumpProcessor {
        <<interface>>
        +bool CanDoubleJump
        +bool IsDoubleJumping
        +event Action OnDoubleJumpStarted
    }
    class IWallJumpProcessor {
        <<interface>>
        +ProcessWallJump() void
        +bool IsWallJumping
        +float ControlLockTimer
        +float FlipLockTimer
    }
    class IWallSlideProcessor {
        <<interface>>
        +ApplyWallSlide() void
        +bool IsWallSliding
        +bool CanPerformWallJump
    }
    class IGroundChecker {
        <<interface>>
        +bool IsOnGround
        +Collider2D GroundCollider
    }
    class IGroundCheckerCollidable~T~ {
        <<interface>>
        +T Collider
    }
    class IWallChecker {
        <<interface>>
        +bool IsTouchingWall
        +int WallDirection
    }
    class IInputLockProvider {
        <<interface>>
        +bool AreInputsLocked
    }
    class IPlayerState {
        <<interface>>
        +bool IsIdle
        +bool IsWalking
        +bool IsJumping
        +bool IsWallSliding
        +bool IsWallJumping
        +bool IsOnGround
        +bool IsDashing
    }

    class PlayerInputController {
        -PlayerInput m_Input
        -float m_StickDeadzone
        -float m_MinimumMoveMagnitude
        -Vector2 m_MoveInput
        -List~Vector2Control~ m_TrackedMoveControls
        +MoveInput Vector2
        +JumpReleased bool
        +IsPressingJump bool
        +IsPressingDash bool
        -OnMove(ctx)
        -OnJump(ctx)
        -OnDash(ctx)
        -ApplyRadialDeadzone(Vector2) Vector2
    }
    class PlayerMovementController {
        -float m_Speed
        -float m_LaunchLockTimer
        -Rigidbody2D m_Body
        +Speed float
        +ApplyMovement(float moveInputX) void
        +LockMovementForLaunch(float duration) void
    }
    class PlayerJumpController {
        -float m_JumpForce
        -float m_JumpBufferTime
        -float m_CoyoteTime
        -float m_RiseGravityMultiplier
        -float m_DoubleJumpForce
        -bool IsJumping
        -bool IsDoubleJumping
        -bool CanDoubleJump
        +ProcessJump() void
        +IsJumping bool
        +IsDoubleJumping bool
        +CanDoubleJump bool
        +event OnDoubleJumpStarted
    }
    class PlayerWallJumpController {
        -Vector2 m_WallJumpOff
        -Vector2 m_WallJumpPush
        -float m_PushLockTime
        -float m_OffLockTime
        -int LastWallJumpedFromDirection
        +ProcessWallJump() void
        +IsWallJumping bool
        +ControlLockTimer float
        +FlipLockTimer float
    }
    class PlayerWallSlideController {
        -float m_SlideSpeed
        -float m_SlideAcceleration
        -float m_MinTimeOnWallToJump
        -bool IsWallSliding
        -bool CanPerformWallJump
        +ApplyWallSlide() void
        +RequestWallSlideAfterDash(int wallDirection) void
        +CancelWallSlideForDash() void
    }
    class PlayerGroundChecker {
        -float m_GroundProbeDistance
        -float m_MinGroundNormalY
        -LayerMask m_GroundLayer
        -RaycastHit2D[] m_GroundHits
        +IsOnGround bool
        +CurrentPlatformBehaviour PlatformBehaviour
        +IsOnMovingPlatform bool
        +CurrentPlatformVelocity Vector2
        +GetPlatformMomentum() Vector2
    }
    class PlayerWallChecker {
        -float m_CheckDistance
        -float m_MinWallNormalX
        -LayerMask m_WallLayer
        +CheckWall() void
        +RegisterDashWallContact(int dir) void
        +IsTouchingWallInDirection(float dirX) bool
        +TryGetWallHitInDirection(float dirX, float dist, out RaycastHit2D) bool
    }
    class PlayerStateProvider {
        -float m_WalkInputMagnitudeThreshold
        -float m_MinimumWalkingVelocity
        +CurrentState PlayerState
        +IsIdle bool
        +IsWalking bool
        +IsJumping bool
        +IsWallSliding bool
        +IsWallJumping bool
        +IsDashing bool
    }

    PlayerInputController ..|> IMovementInputProvider
    PlayerInputController ..|> IJumpInputProvider
    PlayerInputController ..|> IDashInputProvider

    PlayerMovementController ..|> IMovementProcessor
    PlayerJumpController ..|> IJumpProcessor
    PlayerJumpController ..|> IDoubleJumpProcessor
    PlayerWallJumpController ..|> IWallJumpProcessor
    PlayerWallSlideController ..|> IWallSlideProcessor
    PlayerGroundChecker ..|> IGroundCheckerCollidable
    PlayerWallChecker ..|> IWallChecker
    PlayerStateProvider ..|> IPlayerState

    PlayerMovementController --> IMovementInputProvider
    PlayerMovementController --> IJumpProcessor
    PlayerMovementController --> IWallJumpProcessor
    PlayerMovementController --> IDashProcessor
    PlayerMovementController --> IGroundChecker
    PlayerMovementController --> PlayerGroundChecker

    PlayerJumpController --> IJumpInputProvider
    PlayerJumpController --> IGroundCheckerCollidable
    PlayerJumpController --> IWallChecker
    PlayerJumpController --> IWallSlideProcessor
    PlayerJumpController --> IWallJumpProcessor
    PlayerJumpController --> PlatformBehaviour

    PlayerWallJumpController --> IWallChecker
    PlayerWallJumpController --> IGroundChecker
    PlayerWallJumpController --> IJumpInputProvider
    PlayerWallSlideController --> IWallChecker
    PlayerWallSlideController --> IGroundChecker
    PlayerStateProvider --> IGroundChecker
    PlayerStateProvider --> IWallSlideProcessor
    PlayerStateProvider --> IWallJumpProcessor
    PlayerStateProvider --> IDashProcessor
```

### Máquina de Estados do Jogador

```mermaid
stateDiagram-v2
    [*] --> OnGround
    OnGround --> Jumping: input Jump + (grounded || coyote)
    OnGround --> WallSliding: touchingWall && !grounded && pressingAgainst
    OnGround --> Dashing: input Dash
    Jumping --> OnGround: pousa
    Jumping --> WallSliding: encosta na parede & pressiona contra
    Jumping --> Dashing: input Dash
    WallSliding --> WallJumping: input Jump (buffered)
    WallSliding --> OnGround: pousa
    WallSliding --> Dashing: input Dash
    WallJumping --> Jumping: lock terminou (arco)
    WallJumping --> WallSliding: bate na parede oposta
    Dashing --> OnGround: fim do dash no chão
    Dashing --> Jumping: fim do dash no ar
    Dashing --> WallSliding: forced após dash
```

**Prioridade de resolução** (`PlayerStateProvider.Update`):

1. `Dashing` (`IDashProcessor.IsDashing`)
2. `WallJumping` (`IWallJumpProcessor.IsWallJumping`)
3. `WallSliding` (`IWallSlideProcessor.IsWallSliding`)
4. `OnGround` (`IGroundChecker.IsOnGround`)
5. `Jumping` (fallback)

---

## Saúde, Dano e Impactos

```mermaid
classDiagram
    class IHealable~T~ {
        <<interface>>
        +int MaxHealth
        +int CurrentHealth
        +int MinHealth
        +bool IsPlayerDead
        +ApplyHealth(int health) Awaitable
    }
    class IDamageable~TTarget~ {
        <<interface>>
        +int Damage
        +TryApplyDamage(TTarget source, int damage, out int remainingHealth) bool
    }
    class IInputLockProvider {
        <<interface>>
        +bool AreInputsLocked
    }

    class PlayerHealthController {
        -int m_MaxHealth
        -int m_CurrentHealth
        -float m_InvincibleUntil
        +MaxHealth int
        +CurrentHealth int
        +MinHealth int
        +IsInvincible bool
        +IsPlayerDead bool
        +GrantInvincibility() void
        +ApplyHealth(int) Awaitable
        +OnHealthUpdated Func
        +OnPlayerDied Func
        +OnMaxHealthUpdated Action
    }
    class PlayerHurtbox {
        -Collider2D[] m_HurtboxColliders
        +Contains(Collider2D) bool
    }
    class PlayerImpactController {
        -float m_GroundKnockbackUpForce
        -float m_GroundKnockbackHorizontalForce
        -float m_CeilingKnockbackForce
        -float m_KnockbackInputLockDuration
        -float m_InvincibilityDuration
        -float m_SafePlaceFadeDuration
        -float m_DeathFadeDuration
        -CancellationTokenSource m_Cts
        +AreInputsLocked bool
        +IsInvincible bool
        +OnTakeImpact(ImpactType, Vector2, bool) void
        +SetLandingInputLock(bool) void
        -ProcessImpactAsync(...) Awaitable
        -FlashSpriteAsync(float, token) Awaitable
        -ResetPlayerState(Vector2) void
    }
    class PlayerSafePlaceTracker {
        -float m_RequiredStabilityTime
        -float m_GroundStabilityTimer
        +InitialSafePosition Vector2
        +LastSafePosition Vector2
        +ResetSafePositionToInitial() void
    }
    class DamageControler {
        +CameraShakeAsset Asset
        +int Damage
        +TryApplyDamage(PlayerHealthController, int, out int) bool
    }
    class CameraShakeAsset
    class ImpactType {
        <<enumeration>>
        Standard
        HazardReset
    }

    PlayerHealthController ..|> IHealable
    PlayerImpactController ..|> IInputLockProvider
    DamageControler ..|> IDamageable
    PlayerImpactController --> PlayerHealthController
    PlayerImpactController --> PlayerSafePlaceTracker
    PlayerImpactController --> SceneTransition
    PlayerImpactController --> ImpactType
    DamageControler --> PlayerHealthController
    DamageControler --> CameraShakeAsset
    DamageControler --> AudioManager
    PlayerHurtbox --> PlayerHealthController
```

### Fluxo de Aplicação de Dano

```mermaid
sequenceDiagram
    autonumber
    participant Hazard as Hazard/Inimigo
    participant DC as DamageControler
    participant PHC as PlayerHealthController
    participant PIM as PlayerImpactController
    participant AM as AudioManager
    participant ST as SceneTransition

    Hazard->>DC: TryApplyDamage(player, dmg, out remaining)
    DC->>PHC: IsInvincible?
    alt Inválido (inv. ou morto)
        DC-->>Hazard: false
    else Válido
        DC->>PHC: GrantInvincibility()
        alt damage >= CurrentHealth
            DC->>AM: Play(PlayerDamage)
            DC->>PHC: CurrentHealth = Min
            DC->>PHC: OnHealthUpdated?.Invoke
            DC->>PHC: OnPlayerDied?.Invoke
        else dano parcial
            DC->>PHC: CurrentHealth -= dmg
            DC->>AM: Play(PlayerDamage)
            DC->>PHC: OnHealthUpdated?.Invoke
        end
        DC-->>Hazard: true
    end
    PHC->>PIM: OnTakeImpact(ImpactType, direction, isCeiling)
    PIM->>PIM: Knockback + flash + input lock
    alt ImpactType == HazardReset
        PIM->>ST: PlayManualFadeCycleAsync
        ST-->>PIM: reposiciona LastSafePosition
    end
```

---

## Plataformas

```mermaid
classDiagram
    class IPlatformVelocityProvider {
        <<interface>>
        +Vector2 CurrentVelocity
    }
    class PlatformBehaviour {
        <<abstract>>
        #Rigidbody2D m_Body
        +ExtractJumpMomentum()* Vector2
        +OnPlayerLanded(GameObject) void
        +OnPlayerLeft(GameObject) void
    }
    class StaticPlatform {
        +ExtractJumpMomentum() Vector2
    }
    class StaticObstacle
    class Obstacle

    PlatformBehaviour <|-- StaticPlatform
    Obstacle <|-- StaticObstacle
    PlatformBehaviour ..> IPlatformVelocityProvider : opcional
    PlayerGroundChecker --> PlatformBehaviour
    PlayerJumpController --> PlatformBehaviour
```

> **Nota:** `PlayerGroundChecker` detecta `PlatformBehaviour` via `GetComponentInParent` e calcula momentum relativo à velocidade da plataforma, evitando considerar o chão como válido durante saltos em plataformas ascendentes.

---

## Sistema de Áudio

```mermaid
classDiagram
    class IManageable~T~ {
        <<interface>>
        +T Singleton$
    }
    class AudioManager {
        -AudioCollectBehaviour m_GlobalAudioCollection
        -float m_MasterSfxVolume
        -float m_MasterMusicVolume
        -AudioMixerGroup m_SfxMixerGroup
        -AudioMixerGroup m_MusicMixerGroup
        -float m_DefaultMusicFadeDuration
        -int m_InitialPoolSize
        -Dictionary~AudioCue, AudioSource~ m_ActiveSfxByCue
        -Dictionary~AudioSource, float~ m_SfxEnvelopes
        -List~AudioSource~ m_AudioSources
        -AudioSource m_MusicSourceA
        -AudioSource m_MusicSourceB
        +Play(AudioCue, Vector3, AudioCollectBehaviour, float) bool
        +Play(AudioTrack, float) bool
        +StopSFX(AudioCue, float) void
        -InitializeSfxPool() void
        -InitializeMusicSources() void
        -CrossFadeMusicAsync(...) Awaitable
    }
    class AudioCollectBehaviour {
        +TryGetCollection(AudioCue, out AudioClipCollection) bool
        +TryGetTrack(AudioTrack, out AudioTrackCollection) bool
    }
    class AudioClipCollection {
        +float Volume
        +float RandomPitch
        +float SpatialBlend
        +float MinDistance
        +float MaxDistance
        +GetRandomClip() AudioClip
    }
    class AudioTrackCollection {
        +AudioClip Clip
    }
    class AudioCue {
        <<enumeration>>
        PlayerJump
        PlayerDoubleJump
        PlayerDash
        PlayerWallSlide
        PlayerWallJump
        PlayerLand
        PlayerDamage
        PlayerDeath
        PlayerWalk
        CoinCollect
        ItemCollect
        DoorOpen
        DoorClose
        NpcInteraction
        NpcVoice
        UIButtonClick
        UIButtonHover
        UIConfirm
        UICancel
    }
    class AudioTrack {
        <<enumeration>>
        MainMenuTrack
        NpcInteractionTrack
        CreditsTrack
    }

    AudioManager ..|> IManageable
    AudioManager --> AudioCollectBehaviour
    AudioCollectBehaviour --> AudioClipCollection
    AudioCollectBehaviour --> AudioTrackCollection
    AudioManager --> AudioCue
    AudioManager --> AudioTrack
    AudioManager --> AudioMixerGroup
```

### Estratégia de Reprodução

| Recurso | Estratégia |
|---------|-----------|
| SFX | **Pool dinâmico** — expande se todos ocupados; *fade-out* automático da instância anterior do mesmo `AudioCue`; volume/pitch por `AudioClipCollection` |
| BGM | **Crossfade A/B** com `CancellationTokenSource`; evita reinício se faixa já está tocando |
| Mixagem | Canais separados: `SfxMixerGroup` e `MusicMixerGroup` |
| Persistência | `DontDestroyOnLoad` + singleton defensivo |

---

## Managers e Fluxo de Jogo

```mermaid
classDiagram
    class GameManager {
        +Singleton GameManager$
        +GoToNextPhase(List~SceneLoadStep~) Awaitable
        +GetPlayerInputAsync() Awaitable~PlayerInput~
    }
    class ChangePhaseBehaviour {
        -PhaseChangeMode m_ChangeMode
        -InputActionReference m_ConfirmInput
        -string m_TargetSceneName
        -string m_SecretTargetSceneName
        -CanvasGroup m_TargetCanvasGroup
        -CutSceneTriggerController m_CutSceneController
        -HashSet~Collider2D~ m_PlayerCollidersInside
        +OnTriggerEnter2D(Collider2D) void
        -TryBeginAutomaticTransition() void
        -HandlePhaseTransition(ctx) void
        -BuildSceneLoadSteps() List
        -ExecutePhaseTransitionAsync(List) Awaitable
    }
    class ScoreReacherBehaviour {
        +Singleton ScoreReacherBehaviour$
        -int m_Score
        +ScoreReachedHandle(int) bool
        +Get() ScoreReacherBehaviour
    }
    class TutorialManager {
        +Singleton TutorialManager$
        -float m_StartDelay
        +IsPressingAnyKey bool
    }
    class SceneTransition {
        +Singleton SceneTransition$
        +PlayManualFadeCycleAsync(Func~Awaitable~, token, float) Awaitable
    }
    class DialogueProgressManager {
        +Singleton DialogueProgressManager$
        +bool IsSecretPhaseUnlocked
        +int TotalCompletedDialogues
        +int RequiredTotalDialogueCount
        +event OnProgressChanged
    }
    class QuantityManager {
        +Singleton QuantityManager$
        +int Coin
        +event OnCoinCountChanged
    }
    class CutSceneTriggerController {
        +bool AllRequiredCoinsCollected
        +bool AllRequiredDialoguesCompleted
        +bool HasPlayedToCompletion
        +event OnCutSceneCompleted
    }
    class PhaseChangeMode {
        <<enumeration>>
        Interaction
        OnPlayerEnter
    }
    class SceneLoadStep {
        +string SceneName
        +LoadSceneMode Mode
        +bool AutoLoad
        +FadeMode OverrideFadeMode
        +float OverrideTransitionDuration
    }

    GameManager ..|> IManageable
    SceneTransition ..|> IManageable
    ScoreReacherBehaviour ..|> IManageable
    TutorialManager ..|> IManageable
    DialogueProgressManager ..|> IManageable
    QuantityManager ..|> IManageable

    ChangePhaseBehaviour --> GameManager
    ChangePhaseBehaviour --> SceneTransition
    ChangePhaseBehaviour --> DialogueProgressManager
    ChangePhaseBehaviour --> QuantityManager
    ChangePhaseBehaviour --> CutSceneTriggerController
    ChangePhaseBehaviour --> PhaseChangeMode
    ChangePhaseBehaviour --> SceneLoadStep
    GameManager --> SceneLoadStep
    ChangePhaseBehaviour ..> ScoreReacherBehaviour
    TutorialManager --> GameManager
```

### Fluxo de Transição de Fase

```mermaid
sequenceDiagram
    autonumber
    actor Player
    participant CPB as ChangePhaseBehaviour
    participant Cut as CutSceneTriggerController
    participant DPM as DialogueProgressManager
    participant QM as QuantityManager
    participant GM as GameManager
    participant ST as SceneTransition

    Player->>CPB: OnTriggerEnter2D
    alt Modo == Interaction
        CPB->>CPB: PrepareInteractionAsync()
        CPB->>CPB: FadeIn CanvasGroup
        Player->>CPB: Input Confirm
        CPB->>CPB: BeginPhaseTransition()
    else Modo == OnPlayerEnter
        CPB->>Cut: AllRequiredCoinsCollected &&<br/>AllRequiredDialoguesCompleted &&<br/>HasPlayedToCompletion
        CPB->>QM: Coin >= ScoreReacher.Score?
        CPB->>DPM: IsSecretPhaseUnlocked?
        CPB->>CPB: RefreshTargetSceneName()
        CPB->>CPB: BeginPhaseTransition()
    end
    CPB->>CPB: LockPlayerForCutScene()
    CPB->>GM: GoToNextPhase(steps)
    GM->>ST: PlayFade + LoadSceneAsync
    ST-->>GM: transição concluída
    GM-->>CPB: Awaitable completa
```

---

## Transições e Enums Globais

```mermaid
classDiagram
    class TransitionState {
        <<enumeration>>
        None = 0
        FadingIn = 1
        FadingOut = 2
        FadingInOut = 3
    }
    class TransitionContext {
        <<enumeration>>
        Undefined
        Menu
        Scene
        FromMenuToScene
        FromSceneToMenu
    }
    class FadeMode {
        <<enumeration>>
        None
        FadeIn
        FadeOut
        FadeInOut
    }
    class TimeState {
        <<enumeration>>
        DeltaTime
        FixedDeltaTime
        UnscaledDeltaTime
    }
    class RequirementState {
        <<enumeration>>
        NotRequired
        Required
    }
    class CameraVerticalFraming {
        <<enumeration>>
        Centered
        LookUp
        LookDown
    }
    class PlayerState {
        <<enumeration>>
        OnGround
        Jumping
        WallSliding
        WallJumping
        Dashing
    }
    TransitionState ..> FadeMode : combina
    PlayerState ..> PlayerStateProvider
```

---

## Sistema de Callbacks

```mermaid
classDiagram
    class Callback {
        <<delegate>>
    }
    class Callback~TReturn~ {
        <<delegate>>
    }
    class Callback~TReturn,TValue~ {
        <<delegate>>
    }
    class Callback~TReturn,TValue1,TValue2~ {
        <<delegate>>
    }
    class Callback~TReturn,TValue1,TValue2,TValue3~ {
        <<delegate>>
    }
    class CallbackTrigger {
        +NotifyPlayerDied() Awaitable$
        +OnScoreReached(int) bool$
        +MovementTutorialRequest(scheme) Awaitable$
        +ScoreReached(int) bool$
    }
    CallbackTrigger ..> Callback
    CallbackTrigger ..> PlayerHealthController
    CallbackTrigger ..> ScoreReacherBehaviour
    CallbackTrigger ..> TutorialManager
```

---

## Catálogo de Interfaces

| Interface | Responsabilidade | Principais Implementações |
|-----------|------------------|---------------------------|
| `IMovementInputProvider` | Fornecer eixo horizontal/vertical com filtragem de *deadzone* | `PlayerInputController` |
| `IJumpInputProvider` | Buffer de pulo + detecção de release | `PlayerInputController` |
| `IDashInputProvider` | Estado de input de dash | `PlayerInputController` |
| `IMovementProcessor` | Aplicar velocidade horizontal (ground/air/platform) | `PlayerMovementController` |
| `IJumpProcessor` | Processar pulo, coyote, buffer, arco, corte | `PlayerJumpController` |
| `IDoubleJumpProcessor` | Pulo duplo + evento | `PlayerJumpController` |
| `IWallJumpProcessor` | Wall-jump com *push/off* + locks | `PlayerWallJumpController` |
| `IWallSlideProcessor` | Wall-slide com desaceleração e *grace* pós-dash | `PlayerWallSlideController` |
| `IGroundChecker` | Detecção de chão via `CapsuleCast` | `PlayerGroundChecker` |
| `IGroundCheckerCollidable<T>` | Exposição do collider usado no cast | `PlayerGroundChecker` |
| `IWallChecker` | Detecção lateral + direção da parede | `PlayerWallChecker` |
| `IHealable<T>` | Vida, cura e estado de morte | `PlayerHealthController` |
| `IDamageable<TTarget>` | Aplicação atômica de dano com invencibilidade | `DamageControler` |
| `IInputLockProvider` | Bloqueio centralizado de inputs | `PlayerImpactController` |
| `IPlayerState` | Estado observável para animações/VFX | `PlayerStateProvider` |
| `IPlatformVelocityProvider` | Velocidade de plataformas móveis | *(plataformas móveis)* |
| `IManageable<T>` | Contrato Singleton com `DontDestroyOnLoad` | `AudioManager`, `GameManager`, `SceneTransition`, `ScoreReacherBehaviour`, `TutorialManager` |

---

## Padrões de Projeto Aplicados

| Padrão | Onde aparece |
|--------|-------------|
| **Singleton defensivo** | `IManageable<T>` + `s_Instance ??= this` — managers persistentes |
| **Strategy (Interfaces)** | Cada habilidade é um `I*Processor`; o `PlayerMovementController` nunca conhece implementações concretas |
| **Composition over Inheritance** | Controllers são *componentes* independentes no mesmo `GameObject`, conversando por interfaces |
| **Facade** | `AudioManager` encapsula pooling, crossfade, mixer e lookup de clipes |
| **State Machine** | `PlayerStateProvider` deriva estado a partir de múltiplos `I*Processor` (prioridade implícita) |
| **Observer** | `event Action`/`Func` em `PlayerHealthController`, `DialogueProgressManager`, `QuantityManager`, `CutSceneTriggerController` |
| **Object Pool** | `AudioManager` (SFX pool dinâmico), reutilização de `AudioSource` |
| **Async/Awaitable com Cancellation** | `PlayerImpactController`, `SceneTransition`, `ChangePhaseBehaviour` — cancelamento seguro em `OnDisable` |
| **Template Method** | `PlatformBehaviour` (abstrata) + `SmokeBehaviour.Play/Configure` |
| **Atomic Guard** | `DamageControler.TryApplyDamage` — verifica e marca invencibilidade **antes** do await |

---

## Estrutura de Namespaces

```
AcrossTheEdge
├── Audio           → AudioCue, AudioTrack, AudioManager, AudioCollectBehaviour
├── Callback        → Callback delegates, CallbackTrigger
├── Dialogue        → DialogueContext (struct)
├── Global
│   └── Transitions → TransitionState, TransitionContext, FadeMode, SceneLoadStep
├── Managers        → GameManager, AudioManager, ChangePhaseBehaviour, TutorialManager
└── Gameplay
    ├── Camera      → CameraVerticalFraming
    ├── CutScene    → CutSceneTriggerController
    ├── Player      → PlayerHurtbox
    └── UI          → PausePanel, ContainerPausePanel
```

---

## Bootstrap em Runtime

`BootstrapInitializer` (Editor-only) força o carregamento da cena `Boot` ao entrar em **Play Mode**, garantindo que os managers persistentes (`AudioManager`, `GameManager`, `SceneTransition`) sejam instanciados **antes** de qualquer cena de gameplay.

```mermaid
sequenceDiagram
    autonumber
    participant Editor as Unity Editor
    participant BI as BootstrapInitializer
    participant SM as SceneManager
    participant Boot as Boot Scene

    Editor->>BI: playModeStateChanged
    BI->>SM: LoadScene("Boot")
    SM->>Boot: instancia Managers persistentes
    Boot->>Boot: DontDestroyOnLoad(AudioManager, GameManager, ...)
    Boot-->>Editor: aguardando input do jogador
```

---

## Como Executar

1. [Clone o projeto](https://github.com/Artemiz-TK/Across-The-Edge.git)
2. Adicione o projeto à Unity
3. Com o projeto aberto, vá em Assets > Scenes > Boot
4. Selecione a cena Boot e dê play na mesma

---

## ✅ Convenções de Código

- Prefixos `m_` para campos privados e `s_` para estáticos.
- Interfaces `I*Processor` para **ações** (execute algo no `Update/FixedUpdate`).
- Interfaces `I*Provider` para **dados** de entrada ou contexto.
- Interfaces `I*Checker` para **consultas ambientais** (chão/parede).
- Campos `[SerializeField]` com `Min`/`Range` sempre que possível.
- `Awaitable` + `CancellationTokenSource` em **todo** fluxo assíncrono, cancelado em `OnDisable`/`OnDestroy`.
- Nenhuma dependência circular entre controllers: comunicação sempre via **interfaces** ou **eventos**.
