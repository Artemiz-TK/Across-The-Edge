using AcrossTheEdge.Dialogue;
using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace AcrossTheEdge.Callback
{
    public static class CallbackTrigger
    {
        public static event Callback<Awaitable> OnGameplaySceneLoadFinished;

        public static async Awaitable GameplaySceneLoadFinishedAsync()
        {
            await OnGameplaySceneLoadFinished?.Invoke()!;
        }

        public static event Callback<Awaitable> OnOverlayWithoutSceneOrPanelLoaded;

        public static async Awaitable OverlayWithoutSceneOrPanelLoadAsync()
        {
            await OnOverlayWithoutSceneOrPanelLoaded?.Invoke()!;
        }

        public static event Callback<Awaitable> OnBackMenuButtonPressed;

        public static async Awaitable BackButtonPressedAsync()
        {
            await OnBackMenuButtonPressed?.Invoke()!;
        }

        public static event Callback OnChangedGameplayToUI;

        public static void ChangedGameplayToUI()
        {
            OnChangedGameplayToUI?.Invoke();
        }

        public static Callback<Awaitable, CancellationToken> OnPanelFaded;

        public static event Callback<Awaitable, string> OnMovementTutorialRequested;

        public static async Awaitable MovementTutorialRequest(string s)
        {
            await OnMovementTutorialRequested?.Invoke(s)!;
        }
        
        public static event Action OnPlayerCollectedCoin;
        
        public static void PlayerCollectedCoin()
        {
            OnPlayerCollectedCoin?.Invoke();
        }

        public static event Action<int> OnLoadCoinUI;
        
        public static void LoadCoinUI(int coin)
        {
            OnLoadCoinUI?.Invoke(coin);
        }

        public static event Predicate<int> OnScoreReached;
        
        public static bool ScoreReached(int score)
        {
            return OnScoreReached?.Invoke(score) ?? false;
        }

        public static event Action<string> OnShowUIConfirmText;
        
        public static void ShowUIConfirmText(string lettter)
        {
            OnShowUIConfirmText?.Invoke(lettter);
        }
        
        public static event Action OnHideUIConfirmText;
        
        public static void HideUIConfirmText()
        {
            OnHideUIConfirmText?.Invoke();
        }
        
        public static event Func<Awaitable> OnPlayerDied;

        public static async Awaitable NotifyPlayerDied()
        {
            await OnPlayerDied?.Invoke()!;
        }

        public static event Func<IReadOnlyList<DialogueContext>, Awaitable>
            OnDialogueWithPlayerStarted;

        public static Awaitable StartDialogueWithPlayer(string ctx)
        {
            return StartDialogueWithPlayer(
                new[]
                {
                    new DialogueContext()
                    {
                        Text = ctx
                    }
                }
            );
        }

        public static async Awaitable StartDialogueWithPlayer(
            IReadOnlyList<DialogueContext> context)
        {
            if (context == null || context.Count == 0)
                return;

            var handlers = OnDialogueWithPlayerStarted;

            if (handlers == null)
            {
                Debug.LogError(
                    "Não há nenhum listener inscrito em " +
                    "OnDialogueWithPlayerStarted."
                );

                return;
            }

            foreach (Delegate listener in handlers.GetInvocationList())
            {
                var handler =
                    (Func<IReadOnlyList<DialogueContext>, Awaitable>)listener;

                await handler(context);
            }
        }
    }
}
