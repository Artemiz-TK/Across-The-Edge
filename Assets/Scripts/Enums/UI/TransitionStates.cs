namespace AcrossTheEdge.Global.Transitions
{
    /// <summary>
    /// Estado atual da transição (pode ser combinado com Flags).
    /// </summary>
    [System.Flags]
    public enum TransitionState
    {
        None = 0,
        FadingIn = 1 << 0,
        FadingOut = 1 << 1,
        FadingInOut = FadingIn | FadingOut
    }

    /// <summary>
    /// Contexto em que a transição está ocorrendo, útil para Level Design.
    /// </summary>
    public enum TransitionContext
    {
        Undefined,
        Menu,
        Scene,
        FromMenuToScene,
        FromSceneToMenu
    }

    /// <summary>
    /// Modo de fade configurável no Inspector.
    /// </summary>
    public enum FadeMode
    {
        None,
        FadeIn,
        FadeOut,
        FadeInOut
    }
}