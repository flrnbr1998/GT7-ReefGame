using NUnit.Framework;
using UnityEngine;

public class SpatialHashGridTests
{
    [Test]
    public void Query_ReturnsOnlyPointsWithinRadius()
    {
        var positions = new[]
        {
            new Vector3(500f, 20f, 500f),
            new Vector3(501f, 20f, 500f),
            new Vector3(503.9f, 20f, 500f),
            new Vector3(520f, 20f, 500f),
        };
        var grid = new SpatialHashGrid(positions.Length, 4f);
        var results = new int[8];

        grid.Build(positions, positions.Length);
        int found = grid.Query(positions[0], 4f, results);

        CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, Slice(results, found));
    }

    [Test]
    public void Query_FindsNeighboursAcrossCellBorders_WithoutDuplicates()
    {
        var positions = new[] { new Vector3(3.9f, 0f, 0f), new Vector3(4.1f, 0f, 0f), new Vector3(-0.1f, 0f, 0f) };
        var grid = new SpatialHashGrid(positions.Length, 4f, 16);
        var results = new int[8];

        grid.Build(positions, positions.Length);
        int found = grid.Query(new Vector3(4f, 0f, 0f), 4f, results);

        CollectionAssert.AreEquivalent(new[] { 0, 1 }, Slice(results, found));
    }

    [Test]
    public void Query_StopsAtResultCapacity()
    {
        var positions = new Vector3[10];
        var grid = new SpatialHashGrid(positions.Length, 2f);
        var results = new int[3];

        grid.Build(positions, positions.Length);

        Assert.AreEqual(3, grid.Query(Vector3.zero, 1f, results));
    }

    private static int[] Slice(int[] source, int count)
    {
        var result = new int[count];
        System.Array.Copy(source, result, count);
        return result;
    }
}
