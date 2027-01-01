using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.Core.Tests;

[TestClass]
public class RouteMapTests
{
    private static readonly FileFormat[] Chain = [.. "ABCDEF".Select(letter => new FileFormat($"{letter}", $"{letter}", FormatGroup.Pictures, $".{letter}"))];

    [TestMethod]
    public void Goes_through_other_formats_when_there_is_no_direct_way()
    {
        RouteMap map = new([new CopyConverter(Chain[0], Chain[1]), new CopyConverter(Chain[1], Chain[2])]);

        IReadOnlyList<RouteStep>? route = map.Find(Chain[0], Chain[2]);

        Assert.IsNotNull(route);
        CollectionAssert.AreEqual(new[] { Chain[1], Chain[2] }, route.Select(step => step.To).ToArray());
    }

    [TestMethod]
    public void Takes_the_shortest_way_even_around_a_loop()
    {
        RouteMap map = new(
        [
            new CopyConverter(Chain[0], Chain[1]),
            new CopyConverter(Chain[1], Chain[0], Chain[2]),
            new CopyConverter(Chain[0], Chain[2]),
        ]);

        Assert.HasCount(1, map.Find(Chain[0], Chain[2])!);
        CollectionAssert.DoesNotContain(map.TargetsFor(Chain[0]).ToArray(), Chain[0]);
    }

    [TestMethod]
    public void Gives_up_when_the_way_is_missing_or_too_long()
    {
        RouteMap map = new([.. Enumerable.Range(0, 5).Select(number => new CopyConverter(Chain[number], Chain[number + 1]))]);

        Assert.IsNotNull(map.Find(Chain[0], Chain[3]));
        Assert.IsNull(map.Find(Chain[0], Chain[4]));
        Assert.IsNull(map.Find(Chain[5], Chain[0]));
    }

    [TestMethod]
    public void Lists_what_any_of_the_files_can_become()
    {
        RouteMap map = FileConverter.Default.Map;
        SelectedFile photo = new(@"C:\a.heic", "a.heic", 1, FileKind.Image);
        SelectedFile jpg = new(@"C:\b.jpg", "b.jpg", 1, FileKind.Image);

        Assert.HasCount(20, map.TargetsFor([photo]));
        CollectionAssert.DoesNotContain(map.TargetsFor([jpg]).ToArray(), Formats.Jpg);
        CollectionAssert.Contains(map.TargetsFor([jpg, photo]).ToArray(), Formats.Jpg);
        Assert.HasCount(20, map.TargetsFor([]));
    }
}
