using UnityEngine;

[CreateAssetMenu(fileName = "SmokeProfileAsset", menuName = "Profile/SmokeAsset")]
public class SmokeAsset : ScriptableObject
{
    public Texture2D SmokeTexture;
    [Range(.1f, 5000f)] public float SmokeSize = 66f;
    public Color SmokeColor = new(1, 1, 1, Mathf.InverseLerp(0, 255, 30));
    [Tooltip("Valores positivos fazem a fumaça ir para posições negativas. A exemplo do valor padrão onde 0.07 é um valor positivo e está fazendo a fumaça ir para a esquerda. 0.006 está fazendo a fumaça ir para baixo")]
    public Vector2 SmokeVelocity = new(0.07f, 0.006f);
}
