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
    public void Puts_files_in_the_order_people_see()
    {
        LaunchRequest request = new("Convert", "Jpg", true, [@"C:\none\b 10.png", @"C:\none\B 2.png", @"C:\none\a.png"]);

        CollectionAssert.AreEqual(new[] { "a.png", "B 2.png", "b 10.png" }, request.ReadFiles().Select(file => file.Name).ToArray());
    }

    [TestMethod]
    public void Joins_only_the_same_action()
    {
        LaunchRequest jpg = new("Convert", "Jpg", true, ["a"]);

        Assert.IsTrue(jpg.CanJoin(jpg with { Files = ["b"] }));
        Assert.IsFalse(jpg.CanJoin(jpg with { Choice = "Pdf" }));
    }
}
