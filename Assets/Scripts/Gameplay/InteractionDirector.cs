using VContainer.Unity;

// The only reader of the interact key (E): picks the focused interactable each frame via IInteractionService
// and uses it. Quest NPCs, courier animals (AnimalQuestGiver) and reef trade stations only register themselves.
public sealed class InteractionDirector : ITickable
{
    private readonly IInteractionService _interactions;
    private readonly IInputService _input;
    private readonly IDialogService _dialogs;
    private readonly IReefTradeService _trade;
    private readonly PlayerController _player;

    public InteractionDirector(IInteractionService interactions, IInputService input, IDialogService dialogs,
                               IReefTradeService trade, PlayerController player)
    {
        _interactions = interactions;
        _input = input;
        _dialogs = dialogs;
        _trade = trade;
        _player = player;
    }

    public void Tick()
    {
        if (_player == null) return;

        // Movement is locked by the inventory, dialogs and the trade menu (and for one frame after they close).
        bool allowed = _input.IsMovementEnabled && !_dialogs.IsActive && !_trade.IsOpen;
        _interactions.UpdateFocus(_player.transform.position, allowed);
        if (allowed && _input.IsInteractTriggered()) _interactions.InteractFocused();
    }
}
