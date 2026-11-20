using NUnit.Framework;
using UnityEngine;

public class DialogShotMathTests
{
    private const float Aspect = 16f / 9f;

    private DialogCameraConfig _config;
    private DialogShotSubject _player;
    private DialogShotSubject _crab;

    [SetUp]
    public void SetUp()
    {
        _config = ScriptableObject.CreateInstance<DialogCameraConfig>();
        _player = new DialogShotSubject(new Vector3(0f, 10f, 0f), new Vector3(0f, 10.5f, 0f), 0.8f);
        _crab = new DialogShotSubject(new Vector3(0f, 9f, 3f), new Vector3(0f, 9.15f, 3f), 0.3f);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_config);

    private CameraPose Shot(DialogCameraShot shot, float side, DialogShotSubject? npc = null) =>
        DialogShotMath.Compute(shot, _player, npc ?? _crab, side, Aspect, _config);

    [Test]
    public void OverShoulder_SitsBehindThePlayer_OnTheChosenSide()
    {
        CameraPose pose = Shot(DialogCameraShot.OverShoulder, 1f);
        Vector3 forward = (_crab.position - _player.position).normalized;
        Vector3 offset = pose.position - _player.position;

        Assert.Less(Vector3.Dot(offset, forward), 0f, "behind the player");
        Assert.Greater(offset.x, 0f, "side +1 = player's right");
        Assert.Greater(pose.position.y, _player.lookTarget.y, "slightly above");
    }

    [Test]
    public void OverShoulder_PutsTheNpcOnTheThirdLine()
    {
        CameraPose pose = Shot(DialogCameraShot.OverShoulder, 1f);
        Vector2 screen = DialogShotMath.ScreenOffset(pose, _crab.lookTarget, Aspect, out float depth);

        Assert.Greater(depth, 0f);
        // Pitching down towards the smaller animal pulls the point slightly inwards.
        Assert.AreEqual(_config.overShoulderThirds, screen.x, 0.04f);
    }

    [Test]
    public void OverShoulder_Mirrored_PutsTheNpcLeft()
    {
        CameraPose pose = Shot(DialogCameraShot.OverShoulder, -1f);
        Vector2 screen = DialogShotMath.ScreenOffset(pose, _crab.lookTarget, Aspect, out _);

        Assert.Less(pose.position.x, 0f);
        Assert.AreEqual(-_config.overShoulderThirds, screen.x, 0.04f);
    }

    [Test]
    public void OverShoulder_KeepsThePlayerOnTheOppositeSide()
    {
        CameraPose pose = Shot(DialogCameraShot.OverShoulder, 1f);
        Vector2 player = DialogShotMath.ScreenOffset(pose, _player.lookTarget, Aspect, out float depth);

        Assert.Greater(depth, 0f, "player is in front of the camera");
        Assert.Less(player.x, -0.2f, "shoulder on the left third");
    }

    [Test]
    public void NpcCloseUp_FacesTheNpc_FromThePlayersSide()
    {
        CameraPose pose = Shot(DialogCameraShot.NpcCloseUp, 1f);
        Vector2 screen = DialogShotMath.ScreenOffset(pose, _crab.lookTarget, Aspect, out float depth);

        Assert.Greater(depth, 0f);
        Assert.Less(Mathf.Abs(screen.x), 0.5f);
        Assert.Less(pose.position.z, _crab.position.z, "between NPC and player, not behind the NPC");
    }

    [Test]
    public void NpcCloseUp_SmallAnimal_IsLowAndClose()
    {
        CameraPose pose = Shot(DialogCameraShot.NpcCloseUp, 1f);
        float distance = Vector3.Distance(pose.position, _crab.lookTarget);

        Assert.AreEqual(Mathf.Max(_config.closeUpMinDistance, _config.closeUpDistance * _crab.size),
            distance, 0.15f);
        Assert.Less(pose.position.y - _crab.lookTarget.y, 0.2f, "camera stays at the crab's height");
    }

    [Test]
    public void NpcCloseUp_DistanceGrowsWithTheAnimal()
    {
        var turtle = new DialogShotSubject(_crab.position, _crab.lookTarget + Vector3.up, 1.6f);
        float crabDistance = Vector3.Distance(Shot(DialogCameraShot.NpcCloseUp, 1f).position, _crab.lookTarget);
        float turtleDistance = Vector3.Distance(Shot(DialogCameraShot.NpcCloseUp, 1f, turtle).position, turtle.lookTarget);

        Assert.Greater(turtleDistance, crabDistance * 2f);
    }

    [Test]
    public void PlayerCloseUp_FramesThePlayer()
    {
        CameraPose pose = Shot(DialogCameraShot.PlayerCloseUp, 1f);
        Vector2 screen = DialogShotMath.ScreenOffset(pose, _player.lookTarget, Aspect, out float depth);

        Assert.Greater(depth, 0f);
        Assert.Less(Mathf.Abs(screen.x), 0.5f);
        Assert.Greater(pose.position.z, _player.position.z, "on the NPC's side of the player");
    }

    [TestCase(1f)]
    [TestCase(-1f)]
    public void AllShots_StayOnOneSideOfTheLine(float side)
    {
        // Line of action runs along +z, so the camera side is the sign of x.
        foreach (DialogCameraShot shot in System.Enum.GetValues(typeof(DialogCameraShot)))
            Assert.AreEqual(side, Mathf.Sign(Shot(shot, side).position.x), shot.ToString());
    }

    [Test]
    public void Wide_SeesBothSubjects()
    {
        CameraPose pose = Shot(DialogCameraShot.Wide, 1f);

        foreach (Vector3 point in new[] { _player.lookTarget, _crab.lookTarget })
        {
            Vector2 screen = DialogShotMath.ScreenOffset(pose, point, Aspect, out float depth);
            Assert.Greater(depth, 0f);
            Assert.Less(Mathf.Abs(screen.x), 1f);
            Assert.Less(Mathf.Abs(screen.y), 1f);
        }
    }

    [Test]
    public void Frame_ZeroOffset_AimsStraightAtTheTarget()
    {
        CameraPose pose = DialogShotMath.Frame(Vector3.zero, new Vector3(2f, 1f, 5f), 0f, 40f, Aspect);
        Vector2 screen = DialogShotMath.ScreenOffset(pose, new Vector3(2f, 1f, 5f), Aspect, out _);

        Assert.AreEqual(0f, screen.x, 1e-3f);
        Assert.AreEqual(0f, screen.y, 1e-3f);
    }

    // Big swimming animals (manta ray, shark): pure lens maths, no rotation involved.
    [Test]
    public void CloseUpDistance_SmallAnimal_IsUnchanged()
    {
        float distance = DialogShotMath.CloseUpDistance(0.3f, 3f, _config, out float fov);

        Assert.AreEqual(Mathf.Max(_config.closeUpMinDistance, _config.closeUpDistance * 0.3f), distance, 1e-4f);
        Assert.AreEqual(_config.closeUpFov, fov, 1e-4f);
    }

    [Test]
    public void CloseUpDistance_BigAnimal_StaysBetweenBothSubjects_AndWidensTheLens()
    {
        const float sharkSize = 3.5f;
        const float separation = 9f;
        float distance = DialogShotMath.CloseUpDistance(sharkSize, separation, _config, out float fov);

        Assert.AreEqual(separation * _config.closeUpMaxSeparation, distance, 1e-4f, "not behind the player");
        Assert.Greater(fov, _config.closeUpFov);
        Assert.LessOrEqual(fov, _config.maxFov);
        // Same apparent size as the uncapped shot would have had (until maxFov clips it).
        float desired = _config.closeUpDistance * sharkSize;
        float expected = Mathf.Tan(_config.closeUpFov * 0.5f * Mathf.Deg2Rad) * desired / distance;
        Assert.AreEqual(Mathf.Min(expected, Mathf.Tan(_config.maxFov * 0.5f * Mathf.Deg2Rad)),
            Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), 1e-3f);
    }

    [Test]
    public void FitFov_KeepsTheLensForSmallSubjects_AndWidensForBigOnes()
    {
        Assert.AreEqual(42f, DialogShotMath.FitFov(42f, 0.3f, 4f, _config.overShoulderMaxFill, _config.maxFov), 1e-4f);

        float fov = DialogShotMath.FitFov(42f, 4f, 6f, _config.overShoulderMaxFill, _config.maxFov);
        Assert.Greater(fov, 42f);
        Assert.LessOrEqual(fov, _config.maxFov);
        float halfHeight = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 6f;
        Assert.LessOrEqual(4f / halfHeight, _config.overShoulderMaxFill + 1e-3f);

        Assert.AreEqual(_config.maxFov, DialogShotMath.FitFov(42f, 40f, 1f, 1f, _config.maxFov), 1e-4f, "capped");
    }

    [Test]
    public void Compute_ClampsDegenerateSizes()
    {
        var tiny = new DialogShotSubject(_crab.position, _crab.lookTarget, 0f);
        CameraPose pose = Shot(DialogCameraShot.NpcCloseUp, 1f, tiny);

        Assert.GreaterOrEqual(Vector3.Distance(pose.position, tiny.lookTarget), _config.closeUpMinDistance - 0.01f);
    }
}
