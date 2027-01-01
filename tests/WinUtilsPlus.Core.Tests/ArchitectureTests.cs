using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinUtilsPlus.Core.Tests;

[TestClass]
public class ArchitectureTests
{
    [TestMethod]
    public void Core_does_not_reference_any_ui_library()
    {
        string[] uiPrefixes = ["Microsoft.UI", "Microsoft.WinUI", "Microsoft.Windows", "PresentationFramework", "System.Windows.Forms"];

        string[] uiReferences = Assembly.Load("WinUtilsPlus.Core")
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? "")
            .Where(name => uiPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
            .ToArray();

        Assert.IsEmpty(uiReferences);
    }
}
