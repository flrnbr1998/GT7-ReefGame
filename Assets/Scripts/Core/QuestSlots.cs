// How many quests may run at once: one story quest (the NPC chains) plus up to two procedural ones.
public static class QuestSlots
{
    public const int Story = 1;
    public const int Procedural = 2;
    public const int Total = Story + Procedural;

    public static int Capacity(QuestOrigin origin) => origin == QuestOrigin.Procedural ? Procedural : Story;
}
