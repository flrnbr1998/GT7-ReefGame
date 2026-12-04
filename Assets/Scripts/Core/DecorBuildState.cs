using System;
using System.Collections.Generic;
using UnityEngine;

// Every key of the open decor build mode, read once per frame (IInputService.GetDecorBuildInput).
public readonly struct DecorBuildInput
{
    public readonly bool close;          // Esc
    public readonly Vector2 look;        // mouse, degrees (x = right, y = up)
    public readonly float zoom;          // wheel steps, + = towards the screen
    public readonly Vector2 move;        // W A S D: x = right, y = forward
    public readonly bool fine;           // Shift held
    // Held keys −1…+1 per axis: x = pitch (R + / F −), y = yaw (E + / Q −), z = roll (C + / X −).
    public readonly Vector3 rotateHeld;
    // The same keys pressed this frame (for the 15° steps with Shift).
    public readonly Vector3Int rotatePressed;
    public readonly float scale;         // + held = +1, − held = −1
    public readonly bool alignToggle;    // N
    public readonly bool resetRotation;  // Backspace
    public readonly int itemStep;        // ← −1 / → +1, Shift + wheel (WheelItemStep)
    public readonly int categoryStep;    // ↑ −1 / ↓ +1
    public readonly bool confirm;        // Space / left click
    public readonly bool delete;         // Delete
    public readonly bool editToggle;     // G
    // 1–9: the n-th piece of the current category (1-based, 0 = none, so default input selects nothing).
    public readonly int itemNumber;
    public readonly bool pickToggle;     // Tab: picking state on / off
    public readonly bool pickCancel;     // right click: ends the picking state

    public DecorBuildInput(bool close = false, Vector2 look = default, float zoom = 0f, Vector2 move = default,
        bool fine = false, Vector3 rotateHeld = default, Vector3Int rotatePressed = default, float scale = 0f,
        bool alignToggle = false, bool resetRotation = false, int itemStep = 0, int categoryStep = 0,
        bool confirm = false, bool delete = false, bool editToggle = false, int itemNumber = 0,
        bool pickToggle = false, bool pickCancel = false)
    {
        this.itemNumber = itemNumber;
        this.pickToggle = pickToggle;
        this.pickCancel = pickCancel;
        this.close = close;
        this.look = look;
        this.zoom = zoom;
        this.move = move;
        this.fine = fine;
        this.rotateHeld = rotateHeld;
        this.rotatePressed = rotatePressed;
        this.scale = scale;
        this.alignToggle = alignToggle;
        this.resetRotation = resetRotation;
        this.itemStep = itemStep;
        this.categoryStep = categoryStep;
        this.confirm = confirm;
        this.delete = delete;
        this.editToggle = editToggle;
    }

    // Wheel with Shift held steps the piece (up = previous, like the dialog options); without Shift it zooms.
    public static int WheelItemStep(float wheel, bool shift)
    {
        if (!shift) return 0;
        if (wheel > WheelThreshold) return -1;
        if (wheel < -WheelThreshold) return 1;
        return 0;
    }

    public static float WheelZoom(float wheel, bool shift) => shift ? 0f : wheel;

    private const float WheelThreshold = 0.01f;
}

public enum DecorBuildTransition
{
    None,
    Opened,
    Closed,
    // Esc while a piece is carried: put it back, the mode stays open.
    CancelCarry,
    // B with free movement but no decor in the catalog.
    NothingToPlace
}

public readonly struct DecorBuildStep
{
    public readonly DecorBuildTransition transition;
    public readonly bool selectionChanged;
    public readonly bool subModeChanged;
    public readonly bool pickingChanged;

    public DecorBuildStep(DecorBuildTransition transition, bool selectionChanged = false, bool subModeChanged = false,
        bool pickingChanged = false)
    {
        this.pickingChanged = pickingChanged;
        this.transition = transition;
        this.selectionChanged = selectionChanged;
        this.subModeChanged = subModeChanged;
    }
}

// The decor build mode's rules in one place: open only while the player can move, B / Esc close, the key that
// opened or closed does nothing else in that frame, Escape is held until the next frame, G switches Place / Edit,
// ←/→ (Shift + wheel) and ↑/↓ step through pieces and categories (wrapping, never skipping — pieces without stock
// are shown grey), 1–9 pick the n-th piece. Tab (placing, not carrying) starts the picking state: the cursor is free,
// camera and preview hold still, the strip takes clicks; a click on a piece, Tab, right click or Esc end it (Esc does
// not close the mode then), and neither in it nor in the frame it ended does Space / left click place.
public sealed class DecorBuildState : IDecorBuildMode
{
    private readonly List<int> _itemsPerCategory = new List<int>();
    private int _changedFrame = int.MinValue;
    private int _escapeFrame = int.MinValue;
    private int _pickEndedFrame = int.MinValue;

    public bool IsOpen { get; private set; }
    public bool IsPicking { get; private set; }
    public DecorBuildSubMode SubMode { get; private set; } = DecorBuildSubMode.Place;
    public int Category { get; private set; }
    public int Item { get; private set; }
    public int CategoryCount => _itemsPerCategory.Count;
    public bool HasItems => _itemsPerCategory.Count > 0;
    // Bumped on every visible change (open, close, sub-mode, selection).
    public int Version { get; private set; }

    public event Action<bool> OnOpenChanged;
    public event Action<DecorBuildSubMode> OnSubModeChanged;

    // Categories without pieces are dropped by the caller; a 0 here is kept as an empty category.
    public void SetLayout(IReadOnlyList<int> itemsPerCategory)
    {
        _itemsPerCategory.Clear();
        if (itemsPerCategory != null)
            foreach (int count in itemsPerCategory) _itemsPerCategory.Add(Mathf.Max(0, count));
        Category = HasItems ? Mathf.Clamp(Category, 0, _itemsPerCategory.Count - 1) : 0;
        Item = HasItems ? Mathf.Clamp(Item, 0, Mathf.Max(0, ItemCount(Category) - 1)) : 0;
        Version++;
    }

    public int ItemCount(int category) =>
        category >= 0 && category < _itemsPerCategory.Count ? _itemsPerCategory[category] : 0;

    public bool HoldsEscape(int frame) => IsOpen || frame == _escapeFrame;

    // Camera orbit, moving / turning / sizing the preview and placing wait while picking and in the frame it ended
    // (the click on a piece is also a left click this frame).
    public bool HoldsWorldInput(int frame) => IsPicking || frame == _pickEndedFrame;

    public DecorBuildStep Tick(int frame, bool movementFree, bool toggle, in DecorBuildInput input, bool carrying)
    {
        if (!IsOpen)
        {
            if (!toggle || !movementFree || frame == _changedFrame) return default;
            if (!HasItems) return new DecorBuildStep(DecorBuildTransition.NothingToPlace);
            Open(frame);
            return new DecorBuildStep(DecorBuildTransition.Opened);
        }

        if (frame == _changedFrame) return default;

        if (IsPicking)
        {
            if (input.close || input.pickToggle || input.pickCancel)
            {
                EndPicking(frame);
                return new DecorBuildStep(DecorBuildTransition.None, pickingChanged: true);
            }
            if (toggle)
            {
                Close(frame);
                return new DecorBuildStep(DecorBuildTransition.Closed, pickingChanged: true);
            }
            return new DecorBuildStep(DecorBuildTransition.None, StepSelection(input));
        }

        if (input.close)
        {
            if (carrying) return new DecorBuildStep(DecorBuildTransition.CancelCarry);
            Close(frame);
            _escapeFrame = frame;
            return new DecorBuildStep(DecorBuildTransition.Closed);
        }
        if (toggle)
        {
            Close(frame);
            return new DecorBuildStep(DecorBuildTransition.Closed);
        }

        bool subModeChanged = false;
        if (input.editToggle && !carrying)
        {
            SetSubMode(SubMode == DecorBuildSubMode.Place ? DecorBuildSubMode.Edit : DecorBuildSubMode.Place);
            subModeChanged = true;
        }

        bool selectionChanged = false;
        bool pickingChanged = false;
        if (SubMode == DecorBuildSubMode.Place && !carrying)
        {
            selectionChanged = StepSelection(input);
            if (input.pickToggle && !subModeChanged)
            {
                IsPicking = true;
                Version++;
                pickingChanged = true;
            }
        }
        return new DecorBuildStep(DecorBuildTransition.None, selectionChanged, subModeChanged, pickingChanged);
    }

    // Click on a piece of the strip while picking: selects it (also one without stock) and ends the picking state.
    public bool ClickItem(int frame, int item)
    {
        if (!IsOpen || !IsPicking) return false;
        bool changed = Select(Category, item);
        EndPicking(frame);
        return changed;
    }

    // Click on a category tab / the sign's arrows while picking: shows that category (first piece), keeps picking.
    public bool ClickCategory(int category)
    {
        if (!IsOpen || !IsPicking) return false;
        return Select(category, 0);
    }

    // 1-based like the number keys; outside the category nothing happens.
    public bool SelectNumber(int number) => number > 0 && Select(Category, number - 1);

    public bool Close(int frame)
    {
        if (!IsOpen) return false;
        IsOpen = false;
        IsPicking = false;
        _changedFrame = frame;
        Version++;
        OnOpenChanged?.Invoke(false);
        return true;
    }

    public void SetSubMode(DecorBuildSubMode mode)
    {
        if (mode == SubMode) return;
        SubMode = mode;
        IsPicking = false;
        Version++;
        OnSubModeChanged?.Invoke(mode);
    }

    public bool StepItem(int step)
    {
        int count = ItemCount(Category);
        if (count <= 1 || step == 0) return false;
        return Select(Category, Wrap(Item + step, count));
    }

    // A new category starts at its first piece.
    public bool StepCategory(int step)
    {
        int count = _itemsPerCategory.Count;
        if (count <= 1 || step == 0) return false;
        return Select(Wrap(Category + step, count), 0);
    }

    public bool Select(int category, int item)
    {
        if (category < 0 || category >= _itemsPerCategory.Count) return false;
        int items = ItemCount(category);
        if (items == 0 || item < 0 || item >= items) return false;
        if (category == Category && item == Item) return false;
        Category = category;
        Item = item;
        Version++;
        return true;
    }

    // The current piece if available, else the next available one: first the rest of this category, then the
    // following categories in order. False when nothing is available (the selection stays).
    public bool SelectAvailable(Func<int, int, bool> available)
    {
        if (!HasItems || available == null) return false;
        if (available(Category, Item)) return true;
        int categories = _itemsPerCategory.Count;
        for (int c = 0; c <= categories; c++)
        {
            int category = Wrap(Category + c, categories);
            int items = ItemCount(category);
            int start = c == 0 ? Item + 1 : 0;
            int end = c == categories ? Item : items;
            for (int i = start; i < end && i < items; i++)
            {
                if (!available(category, i)) continue;
                Select(category, i);
                return true;
            }
        }
        return false;
    }

    private bool StepSelection(in DecorBuildInput input)
    {
        bool changed = false;
        if (input.categoryStep != 0) changed |= StepCategory(input.categoryStep);
        if (input.itemStep != 0) changed |= StepItem(input.itemStep);
        if (input.itemNumber != 0) changed |= SelectNumber(input.itemNumber);
        return changed;
    }

    private void EndPicking(int frame)
    {
        if (!IsPicking) return;
        IsPicking = false;
        _pickEndedFrame = frame;
        Version++;
    }

    private void Open(int frame)
    {
        IsOpen = true;
        _changedFrame = frame;
        SubMode = DecorBuildSubMode.Place;
        IsPicking = false;
        Version++;
        OnOpenChanged?.Invoke(true);
    }

    private static int Wrap(int value, int count) => ((value % count) + count) % count;
}
