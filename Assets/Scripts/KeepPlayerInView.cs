using UnityEngine;
using Unity.Cinemachine;

// Safety net for a very fast player (speed and dash upgrades, long falls): the camera may lag behind, but never so far
// that the player leaves the picture. It does nothing while the player is inside the frame. Added by CameraShake.
public class KeepPlayerInView : CinemachineExtension
{
    [Range(0.2f, 0.5f)] public float frameX = 0.44f;    // Distance from the centre of the screen, 0.5 = the edge
    [Range(0.2f, 0.5f)] public float frameY = 0.44f;
    public float catchUpSpeed = 120f;                   // Units per second, so a long dash gives a quick pan and not a jump

    private Vector2 correction;

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        // After the body stage, so the limits of the level have already been applied
        if (stage != CinemachineCore.Stage.Aim || vcam.Follow == null || !state.Lens.Orthographic)
            return;

        float height = state.Lens.OrthographicSize * 2f, width = height * state.Lens.Aspect;
        Vector2 offset = vcam.Follow.position - state.GetCorrectedPosition();
        Vector2 inside = new Vector2(Mathf.Clamp(offset.x, -width * frameX, width * frameX), Mathf.Clamp(offset.y, -height * frameY, height * frameY));
        Vector2 wanted = offset - inside;
        correction = deltaTime < 0f ? wanted : Vector2.MoveTowards(correction, wanted, catchUpSpeed * deltaTime);
        state.PositionCorrection += (Vector3)correction;
    }
}
