using UnityEngine;

[CreateAssetMenu(fileName = "CameraShakeProfileAsset", menuName = "Profile/CameraShakeAsset")]
public class CameraShakeAsset : ScriptableObject
{
    [Header("Impulse Listener Settings")]
    public float Gain = 1.2f;
    public bool Use2DDistance = true;
    public bool UseCameraSpace = true;

    [Header("Impulse Source Settings")]
    public AnimationCurve ImpulseShape;
    public float ImpulseDuration = .2f;
    public Vector3 DefaultVelocity = new(0f, -1f, 0f);
    public float Force = 1f;
}
