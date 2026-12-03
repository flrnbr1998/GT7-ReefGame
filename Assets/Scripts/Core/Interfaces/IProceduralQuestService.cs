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
    // Offer left without being completed (QuestOffer.WithdrawReason): a pending one expired, lost its cause or was
    // declined; WithdrawAll also withdraws accepted ones.
    event Action<QuestOffer> OnOfferWithdrawn;
    // Accepted offer finished — by progress or because its zone became clean first.
    event Action<QuestOffer> OnOfferCompleted;

    // Starts the quest; false when the offer is no longer pending.
    bool Accept(QuestOffer offer);
    // Withdraws the offer and keeps its zone / trash type off the list for ProceduralQuestConfig.declineCooldown.
    void Decline(QuestOffer offer);
    // Pending or active offer of this quest, null otherwise.
    QuestOffer FindOffer(QuestDefinition quest);
    // Withdraws every pending and accepted offer without completing it or paying a reward — for anything that
    // removes trash other than collecting it (which would otherwise count as cleaned zones).
    void WithdrawAll(OfferWithdrawReason reason);
}
