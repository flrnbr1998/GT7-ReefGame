using System;
using System.Collections.Generic;

// Save slots across scenes. Lives in the project-wide scope; the game scene attaches its contributors
// (SaveGameDirector) so Save() can capture the running game and RestoreActive() can apply a loaded slot.
public interface ISaveGameService
{
    int MaxSlots { get; }
    // Player slots, newest played first; the dev slot (Riff.unity started without the menu) is not listed.
    IReadOnlyList<SaveSlotInfo> Slots { get; }
    bool CanCreate { get; }

    SaveSlotInfo ActiveSlot { get; }
    SaveGameData ActiveData { get; }

    event Action OnSlotsChanged;
    event Action<SaveSlotInfo> OnSaved;

    void RefreshSlots();
    // Writes a fresh slot and makes it active; null when all slots are taken.
    SaveSlotInfo Create(string playerName, PlayerAnimal animal, PlayerLook? look = null);
    // Reads a slot into ActiveData; false for missing or damaged files.
    bool Load(string slotId);
    bool Delete(string slotId);
    // The slot used when the game scene starts without one (direct Play Mode in the editor).
    SaveSlotInfo LoadOrCreateDevSlot();

    void Attach(IEnumerable<ISaveContributor> contributors);
    void Detach();
    void RestoreActive();
    // Captures the attached contributors into the active slot and writes it.
    bool Save();
}
