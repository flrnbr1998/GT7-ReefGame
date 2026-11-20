using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class MapMarkerClustererTests
{
    private static readonly Vector2 MapSize = new Vector2(1000f, 1000f);

    private readonly MapMarkerClusterer _clusterer = new MapMarkerClusterer();
    private readonly List<MapCluster> _result = new List<MapCluster>();

    [Test]
    public void NoPoints_YieldsNoClusters()
    {
        _clusterer.Cluster(new List<Vector2>(), MapSize, 30f, _result);

        Assert.AreEqual(0, _result.Count);
    }

    [Test]
    public void PointsWithinRadius_MergeIntoOneClusterAtTheirMean()
    {
        var points = new List<Vector2> { new Vector2(0.50f, 0.50f), new Vector2(0.51f, 0.50f), new Vector2(0.50f, 0.51f) };

        _clusterer.Cluster(points, MapSize, 30f, _result);

        Assert.AreEqual(1, _result.Count);
        Assert.AreEqual(3, _result[0].count);
        Assert.AreEqual(0.5033f, _result[0].position.x, 0.001f);
        Assert.AreEqual(0.5033f, _result[0].position.y, 0.001f);
    }

    [Test]
    public void PointsFurtherApartThanRadius_StaySeparate()
    {
        var points = new List<Vector2> { new Vector2(0.2f, 0.2f), new Vector2(0.8f, 0.8f) };

        _clusterer.Cluster(points, MapSize, 30f, _result);

        Assert.AreEqual(2, _result.Count);
        Assert.AreEqual(1, _result[0].count);
        Assert.AreEqual(1, _result[1].count);
    }

    [Test]
    public void ZoomingIn_SplitsAClusterApart()
    {
        // 20 px apart at 1000 px, 80 px apart once the map is drawn four times larger.
        var points = new List<Vector2> { new Vector2(0.50f, 0.5f), new Vector2(0.52f, 0.5f) };

        _clusterer.Cluster(points, MapSize, 30f, _result);
        Assert.AreEqual(1, _result.Count);

        _clusterer.Cluster(points, MapSize * 4f, 30f, _result);
        Assert.AreEqual(2, _result.Count);
    }

    [Test]
    public void NeighbouringGridCells_StillMerge()
    {
        // Straddles a cell border (cell size = radius = 30 px → border at 0.03).
        var points = new List<Vector2> { new Vector2(0.029f, 0.1f), new Vector2(0.031f, 0.1f) };

        _clusterer.Cluster(points, MapSize, 30f, _result);

        Assert.AreEqual(1, _result.Count);
        Assert.AreEqual(2, _result[0].count);
    }

    [Test]
    public void ReusedBetweenCalls_DoesNotLeakPreviousClusters()
    {
        _clusterer.Cluster(new List<Vector2> { new Vector2(0.1f, 0.1f), new Vector2(0.9f, 0.9f) }, MapSize, 30f, _result);
        _clusterer.Cluster(new List<Vector2> { new Vector2(0.1f, 0.1f) }, MapSize, 30f, _result);

        Assert.AreEqual(1, _result.Count);
        Assert.AreEqual(1, _result[0].count);
    }
}
