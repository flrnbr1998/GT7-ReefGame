using UnityEngine;

public struct CameraPose
{
    public Vector3 position;
    public Quaternion rotation;
    public float fieldOfView;

    public CameraPose(Vector3 position, Quaternion rotation, float fieldOfView)
    {
        this.position = position;
        this.rotation = rotation;
        this.fieldOfView = fieldOfView;
    }

    public static CameraPose Lerp(CameraPose from, CameraPose to, float t) => new CameraPose(
        Vector3.Lerp(from.position, to.position, t),
        Quaternion.Slerp(from.rotation, to.rotation, t),
        Mathf.Lerp(from.fieldOfView, to.fieldOfView, t));
}

// One framed character: body position, the point the camera aims at, and its bounds radius.
public struct DialogShotSubject
{
    public Vector3 position;
    public Vector3 lookTarget;
    public float size;

    public DialogShotSubject(Vector3 position, Vector3 lookTarget, float size)
    {
        this.position = position;
        this.lookTarget = lookTarget;
        this.size = size;
    }
}

// Camera shots computed from the two subjects only — no per-NPC cameras. Pure apart from the bounds helper,
// so the framing is covered by EditMode tests. side = +1 puts the camera on the player's right, -1 mirrors.
public static class DialogShotMath
{
    public static CameraPose Compute(DialogCameraShot shot, DialogShotSubject player, DialogShotSubject npc,
                                     float side, float aspect, DialogCameraConfig config)
    {
        config = DialogCameraConfig.OrDefault(config);
        side = side < 0f ? -1f : 1f;
        float playerSize = ClampSize(player.size, config);
        float npcSize = ClampSize(npc.size, config);

        switch (shot)
        {
            // Both close-ups stay on the same side of the player→NPC line as the over-shoulder shot (180° rule);
            // the subject is framed off-centre away from where it looks, leaving room towards the other one.
            case DialogCameraShot.NpcCloseUp:
                return CloseUp(npc, npcSize, true, player, npc, side, side, aspect, config);

            case DialogCameraShot.PlayerCloseUp:
                return CloseUp(player, playerSize, false, player, npc, side, -side, aspect, config);

            case DialogCameraShot.Wide:
                return Wide(player, npc, playerSize, npcSize, side, config);

            default:
                return OverShoulder(player, npc, playerSize, side, aspect, config);
        }
    }

    // Behind and beside the player, aimed so the NPC lands on the third line opposite the shoulder.
    private static CameraPose OverShoulder(DialogShotSubject player, DialogShotSubject npc, float playerSize,
                                           float side, float aspect, DialogCameraConfig config)
    {
        Vector3 forward = FlatDirection(npc.position - player.position, Vector3.forward);
        Vector3 right = Vector3.Cross(Vector3.up, forward);

        Vector3 position = player.lookTarget
                           - forward * (config.overShoulderBack * playerSize)
                           + right * (side * config.overShoulderSide * playerSize)
                           + Vector3.up * (config.overShoulderHeight * playerSize);

        float npcSize = ClampSize(npc.size, config);
        float fov = FitFov(config.overShoulderFov, npcSize, Vector3.Distance(position, npc.lookTarget),
                           config.overShoulderMaxFill, config.maxFov);
        return Frame(position, npc.lookTarget, side * config.overShoulderThirds, fov, aspect);
    }

    // Frontal but angled towards the camera side of the line; the distance follows the subject size.
    private static CameraPose CloseUp(DialogShotSubject subject, float subjectSize, bool subjectIsNpc, DialogShotSubject player,
                                      DialogShotSubject npc, float side, float framing, float aspect,
                                      DialogCameraConfig config)
    {
        Vector3 axis = FlatDirection(npc.position - player.position, Vector3.forward);
        Vector3 lineRight = Vector3.Cross(Vector3.up, axis);
        Vector3 towardsOther = subjectIsNpc ? -axis : axis;
        float angle = config.closeUpAngle * Mathf.Deg2Rad;
        Vector3 direction = (towardsOther * Mathf.Cos(angle) + lineRight * (side * Mathf.Sin(angle))).normalized;
        float separation = Vector3.Distance(player.lookTarget, npc.lookTarget);
        float distance = CloseUpDistance(subjectSize, separation, config, out float fov);

        Vector3 position = subject.lookTarget + direction * distance
                           + Vector3.up * (config.closeUpHeight * subjectSize);

        return Frame(position, subject.lookTarget, framing * config.closeUpThirds, fov, aspect);
    }

    // Size-based distance, capped at closeUpMaxSeparation × the subjects' separation so the camera stays between them;
    // when capped, the FOV widens by the same factor (tan) so the subject keeps its size on screen, up to maxFov.
    public static float CloseUpDistance(float subjectSize, float separation, DialogCameraConfig config, out float fov)
    {
        float desired = Mathf.Max(config.closeUpMinDistance, config.closeUpDistance * subjectSize);
        float limit = Mathf.Max(config.closeUpMinDistance, separation * config.closeUpMaxSeparation);
        fov = config.closeUpFov;
        if (desired <= limit) return desired;

        float halfTan = Mathf.Tan(config.closeUpFov * 0.5f * Mathf.Deg2Rad) * desired / limit;
        fov = Mathf.Clamp(2f * Mathf.Atan(halfTan) * Mathf.Rad2Deg, config.closeUpFov, Mathf.Max(config.closeUpFov, config.maxFov));
        return limit;
    }

    // Widens fov until a subject of radius size at distance fills at most maxFill × half the frame height.
    public static float FitFov(float fov, float size, float distance, float maxFill, float maxFov)
    {
        if (distance <= 1e-4f || maxFill <= 0f || size <= 0f) return fov;
        float neededHalfTan = size / (maxFill * distance);
        if (neededHalfTan <= Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad)) return fov;
        return Mathf.Clamp(2f * Mathf.Atan(neededHalfTan) * Mathf.Rad2Deg, fov, Mathf.Max(fov, maxFov));
    }

    // Side view of both, far enough that the separation and both bodies fit.
    private static CameraPose Wide(DialogShotSubject player, DialogShotSubject npc, float playerSize, float npcSize,
                                   float side, DialogCameraConfig config)
    {
        Vector3 midpoint = (player.lookTarget + npc.lookTarget) * 0.5f;
        Vector3 axis = FlatDirection(npc.position - player.position, Vector3.forward);
        Vector3 perpendicular = Vector3.Cross(Vector3.up, axis) * side;
        float separation = Vector3.Distance(player.lookTarget, npc.lookTarget);
        float distance = Mathf.Max(config.wideMinDistance,
                                   separation * config.wideDistance + playerSize + npcSize);

        Vector3 position = midpoint + perpendicular * distance + Vector3.up * config.wideHeight;
        Quaternion rotation = Quaternion.LookRotation(midpoint - position, Vector3.up);
        return new CameraPose(position, rotation, config.wideFov);
    }

    // Aims at target, then yaws so target appears at screenOffset (-1 left edge … +1 right edge).
    public static CameraPose Frame(Vector3 position, Vector3 target, float screenOffset, float verticalFov, float aspect)
    {
        Vector3 toTarget = target - position;
        if (toTarget.sqrMagnitude < 1e-8f) toTarget = Vector3.forward;
        Quaternion look = Quaternion.LookRotation(toTarget, Vector3.up);

        float halfWidth = Mathf.Tan(verticalFov * 0.5f * Mathf.Deg2Rad) * Mathf.Max(aspect, 0.01f);
        float yaw = Mathf.Atan(halfWidth * screenOffset) * Mathf.Rad2Deg;
        return new CameraPose(position, Quaternion.AngleAxis(-yaw, Vector3.up) * look, verticalFov);
    }

    // Horizontal screen position of a world point: -1 left edge, 0 centre, +1 right edge (z <= 0 = behind).
    public static Vector2 ScreenOffset(CameraPose pose, Vector3 point, float aspect, out float depth)
    {
        Vector3 local = Quaternion.Inverse(pose.rotation) * (point - pose.position);
        depth = local.z;
        if (local.z <= 1e-5f) return new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        float halfHeight = Mathf.Tan(pose.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfWidth = halfHeight * Mathf.Max(aspect, 0.01f);
        return new Vector2(local.x / local.z / halfWidth, local.y / local.z / halfHeight);
    }

    public static float ClampSize(float size, DialogCameraConfig config) =>
        Mathf.Clamp(size, config.minSubjectSize, config.maxSubjectSize);

    // Renderers farther away than maxDistance (e.g. hidden previews parked at y = -500) are ignored.
    public static bool TryGetVisualBounds(Transform root, out Bounds bounds, float maxDistance = 15f)
    {
        bounds = default;
        bool found = false;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || renderer is ParticleSystemRenderer || renderer is TrailRenderer ||
                renderer is LineRenderer) continue;
            Bounds rendererBounds = renderer.bounds;
            if ((rendererBounds.center - root.position).sqrMagnitude > maxDistance * maxDistance) continue;

            if (found) bounds.Encapsulate(rendererBounds);
            else bounds = rendererBounds;
            found = true;
        }
        return found;
    }

    private static Vector3 FlatDirection(Vector3 vector, Vector3 fallback) => SteeringMath.FlatDirection(vector, fallback);
}
