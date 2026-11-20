using System;
using System.Collections.Generic;

// Quests generated from the reef state (ProceduralQuestDirector). The presentation — which animal asks, the dialog —
// listens here: an offer is pending until Accept, Decline or withdrawal; at most QuestSlots.Procedural offers are
// pending and active together.
public interface IProceduralQuestService
{
    IReadOnlyList<QuestOffer> PendingOffers { get; }
    // Accepted and still running.
    IReadOnlyList<QuestOffer> ActiveOffers { get; }

    event Action<QuestOffer> OnQuestOffered;
    event Action<QuestOffer> OnOfferAccepted;
    // Pending offer left without being accepted: expired, cause gone or declined (QuestOffer.WithdrawReason).
    event Action<QuestOffer> OnOfferWithdrawn;
    // Accepted offer finished — by progress or because its zone became clean first.
    event Action<QuestOffer> OnOfferCompleted;

    // Starts the quest; false when the offer is no longer pending.
    bool Accept(QuestOffer offer);
    // Withdraws the offer and keeps its zone / trash type off the list for ProceduralQuestConfig.declineCooldown.
    void Decline(QuestOffer offer);
    // Pending or active offer of this quest, null otherwise.
    QuestOffer FindOffer(QuestDefinition quest);
}
