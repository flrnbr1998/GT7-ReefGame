using System;

// Read side of the decor build mode (B): whether it is open and in which sub-mode. The compass bar hides, the
// cursor stays locked (free while picking from the strip) and the crosshair shows only while editing. Written by DecorBuildState.
public interface IDecorBuildMode
{
    bool IsOpen { get; }
    DecorBuildSubMode SubMode { get; }
    // Picking state (Tab while placing): the cursor is free for the item strip, camera and preview hold still.
    bool IsPicking { get; }
    // Escape belongs to the mode while it is open and in the frame it closed it.
    bool HoldsEscape(int frame);

    event Action<bool> OnOpenChanged;
    event Action<DecorBuildSubMode> OnSubModeChanged;
}
