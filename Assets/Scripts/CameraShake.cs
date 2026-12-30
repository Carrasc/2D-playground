using UnityEngine;
using Unity.Cinemachine;

public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance { get; private set; }

    private CinemachineBasicMultiChannelPerlin noise;
    private float shakeTimer;

    private void Awake()
    {
        Instance = this;
        noise = GetComponent<CinemachineBasicMultiChannelPerlin>();
        noise.AmplitudeGain = 0f;
        if (!TryGetComponent(out KeepPlayerInView _))
            gameObject.AddComponent<KeepPlayerInView>();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // Safe to call from anywhere, does nothing in a scene without a shaking camera
    public static void Shake(float intensity, float time)
    {
        if (Instance != null)
            Instance.ShakeCamera(intensity, time);
    }

    public void ShakeCamera(float intensity, float time)
    {
        // A small shake never cuts a stronger one short
        if (shakeTimer > 0f && noise.AmplitudeGain > intensity)
            return;

        noise.AmplitudeGain = intensity;
        shakeTimer = time;
    }

    private void Update()
    {
        if (shakeTimer > 0)
        {
            shakeTimer -= Time.deltaTime;
            if (shakeTimer <= 0f)
            {
                noise.AmplitudeGain = 0f;
            }
        }
    }
}
