using UnityEngine;

/// <summary>
/// ManagerBehaviour é uma classe base para gerenciar comportamentos de singleton em Unity.
/// </summary>
/// <typeparam name="T">Tipo do singleton (GameManager, AudioManager, etc.)</typeparam>
public class ManagerBehaviour<T> : MonoBehaviour, IManageable<T>
    where T : ManagerBehaviour<T>
{
    protected static T s_Instance;
    public static T Singleton => s_Instance;
    
    [Header("ManagerBehaviour Settings")]
    [SerializeField] private bool m_UseDontDestroyOnLoad = true;

    protected virtual void Awake()
    {
        if (s_Instance != null && !ReferenceEquals(s_Instance, this))
        {
            Destroy(gameObject);
            return;
        }
        s_Instance = this as T;
        if (m_UseDontDestroyOnLoad)
        {
            DontDestroyOnLoad(gameObject);
        }
    }
}