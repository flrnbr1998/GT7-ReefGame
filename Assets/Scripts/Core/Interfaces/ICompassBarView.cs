using System.Collections.Generic;

// Passive view of the compass bar at the top of the screen (CompassBarPresenter decides everything).
public interface ICompassBarView
{
    // Pixels from the centre of the bar to either end; markers are placed in this range.
    float HalfWidth { get; }

    // Degrees between fine ticks (long ticks with letters stay on every 45°) and the edge fade of the arc.
    void Configure(float tickSpacing, float edgeFadeFraction);
    void SetVisible(bool visible);
    void SetAlpha(float alpha);
    // Degrees clockwise from north; the view lays out direction letters and ticks for the shown arc.
    void SetHeading(float heading, float fieldOfView);
    void SetMarkers(IReadOnlyList<CompassMarkerLine> markers);
}
