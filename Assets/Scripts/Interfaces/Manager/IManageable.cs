/// <summary>
/// Interface que obriga a implementação da propriedade <see langword="static"/> <see cref="T"/> Singleton
/// </summary>
/// <typeparam name="T">Tipo genérico que representa a classe que implementa</typeparam>
/// <remarks>
/// <para><b>Exemplo de uso:</b></para>
/// <code>
/// public class AudioManager : MonoBehaviour, IManageable&lt;AudioManager&gt;
/// {
///     private static AudioManager s_Instance;
///     public static AudioManager Singleton => s_Instance;
/// 
///     private void Awake()
///     {
///         s_Instance ??= this;
///         DontDestroyOnLoad(gameObject);
///     }
/// }
/// </code>
/// </remarks>
public interface IManageable<T> where T : class
{
    static T Singleton { get; }
}