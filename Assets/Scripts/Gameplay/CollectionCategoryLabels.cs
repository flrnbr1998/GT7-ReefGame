// German names of the collection categories, shared by the collection tab and its tooltips.
public static class CollectionCategoryLabels
{
    public static string Name(CollectionCategory category) => category switch
    {
        CollectionCategory.Trash => "Müll",
        CollectionCategory.Coral => "Korallen",
        _                        => "Alle",
    };

    public static string CountCaption(CollectionCategory category) =>
        category == CollectionCategory.Coral ? "gepflanzt" : "gesammelt";
}
