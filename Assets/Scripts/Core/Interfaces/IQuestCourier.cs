using UnityEngine;

// An animal that can present one procedural quest offer (QuestOffer) to the player. QuestCourierDispatch decides
// who carries which offer; the courier swims to the player, talks and gives thanks.
public interface IQuestCourier
{
    AnimalType AnimalType { get; }
    // "Schildkröte Selma" — shown as quest giver in the log and in notifications.
    string DisplayName { get; }
    Vector3 Position { get; }
    // false while talking, without dialog UI or when the animal cannot take an offer right now.
    bool CanCarry { get; }
    // The one offer it carries (pending or accepted); null when free.
    QuestOffer Offer { get; }

    void Carry(QuestOffer offer);
    // Frees the courier; a running dialog is not interrupted.
    void Release();

    // A thanks line in the courier's voice for a finished offer (placeholders filled).
    string ThanksLine(QuestOffer offer);
    // Shows a line above the animal for a few seconds (speech instead of a notification when the player is near);
    // false when it has nowhere to show it.
    bool Say(string line);
}
