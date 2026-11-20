// Passive view of the zone name shown on entering a zone; ZoneEntryBannerPresenter drives text and fade.
public interface IZoneEntryBannerView
{
    void SetText(string zoneName, string subtitle);
    void SetAlpha(float alpha);
}
