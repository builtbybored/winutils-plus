using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinUtilsPlus.Core.Tests;

[TestClass]
public class LaunchRequestTests
{
    [TestMethod]
    public void Reads_back_what_the_menu_wrote()
    {
        string[] arguments = LaunchRequest.Arguments("Convert", "Jpg", startsNow: true).Split(' ');

        LaunchRequest request = LaunchRequest.Parse([.. arguments, @"C:\a --start & b.png"]);

        Assert.AreEqual(("Convert", "Jpg", true), (request.Tool, request.Choice, request.StartsNow));
        CollectionAssert.AreEqual(new[] { @"C:\a --start & b.png" }, request.Files.ToArray());
    }

    [TestMethod]
    public void Ignores_what_it_does_not_know()
    {
        LaunchRequest request = LaunchRequest.Parse(["--other", "relative.png", "--tool"]);

        Assert.IsNull(request.Tool);
        Assert.IsFalse(request.StartsNow);
        Assert.IsEmpty(request.Files);
    }

    [TestMethod]
    public void Joins_only_the_same_action()
    {
        LaunchRequest jpg = new("Convert", "Jpg", true, ["a"]);

        Assert.IsTrue(jpg.CanJoin(jpg with { Files = ["b"] }));
        Assert.IsFalse(jpg.CanJoin(jpg with { Choice = "Pdf" }));
    }
}
