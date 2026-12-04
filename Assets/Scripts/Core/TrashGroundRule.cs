using UnityEngine;

// Sinking trash that tunnelled through the terrain collider is put back on the floor instead of falling forever
// out of sight (TrashPickupHandler). Never removes trash — it only lifts it.
public static class TrashGroundRule
{
    // How far the pivot may sit below the sampled terrain height before it counts as fallen through
    // (pivots of resting objects sit at or above the floor, SampleHeight and the collider differ slightly).
    public const float FallThroughTolerance = 1f;
    // Put back this far above the floor so it settles again with physics.
    public const float LiftAboveGround = 0.5f;
    // Seconds between checks of one object.
    public const float CheckInterval = 1f;

    public static bool IsBelowGround(float y, float groundHeight) => y < groundHeight - FallThroughTolerance;

    // Height to put the object back to, or y itself when it is not below the ground.
    public static float Corrected(float y, float groundHeight) =>
        IsBelowGround(y, groundHeight) ? groundHeight + LiftAboveGround : y;

    // Trash that rolled off the terrain edge is put back this far inside, otherwise it would fall again.
    public const float EdgeInset = 1f;

    // x/z of a fallen piece moved back onto the terrain area (Rect in x/z); unchanged when already inside.
    public static Vector2 InsideArea(Vector2 xz, Rect area)
    {
        float inset = Mathf.Min(EdgeInset, area.width * 0.5f, area.height * 0.5f);
        return new Vector2(Mathf.Clamp(xz.x, area.xMin + inset, area.xMax - inset),
                           Mathf.Clamp(xz.y, area.yMin + inset, area.yMax - inset));
    }
}
