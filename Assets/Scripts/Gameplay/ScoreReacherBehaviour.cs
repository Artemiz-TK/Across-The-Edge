using System;
using AcrossTheEdge.Callback;
using UnityEngine;

namespace Gameplay
{
    public class ScoreReacherBehaviour : MonoBehaviour
    {
        private static ScoreReacherBehaviour s_Instance;
        
        [SerializeField] private int m_Score;

        public static ScoreReacherBehaviour Singleton => s_Instance;

        public class ScoreContext
        {
            private readonly ScoreReacherBehaviour m_Parent;
            public readonly int Score;
            
            public ScoreContext()
            {
                m_Parent = Singleton.Get();
                Score = m_Parent.m_Score;
            }
        }

        private void Awake()
        {
            s_Instance = this;
        }

        private void OnEnable()
        {
            CallbackTrigger.OnScoreReached += ScoreReachedHandle;
        }

        private void OnDisable()
        {
            CallbackTrigger.OnScoreReached -= ScoreReachedHandle;
        }

        private bool ScoreReachedHandle(int score)
        {
            return score >= m_Score;
        }

        public ScoreReacherBehaviour Get() => this;
    }
}
