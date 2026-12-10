namespace AcrossTheEdge.Audio
{
    public enum AudioCue
    {
        // Player
        PlayerJump,
        PlayerDoubleJump,
        PlayerDash,
        PlayerWallSlide,
        PlayerWallJump,
        PlayerLand,
        PlayerDamage,
        PlayerDeath,
        PlayerWalk,

        // Environment
        CoinCollect,
        ItemCollect,
        DoorOpen,
        DoorClose,

        // Characters
        NpcInteraction,
        NpcVoice,

        // UI
        UIButtonClick,
        UIButtonHover,
        UIConfirm,
        UICancel
    }
}