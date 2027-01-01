using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinUtilsPlus.Core.Tests;

[TestClass]
public class FileSizeTests
{
    [TestMethod]
    [DataRow(0L, "0 bytes")]
    [DataRow(1L, "1 byte")]
    [DataRow(1023L, "1023 bytes")]
    [DataRow(1024L, "1 KB")]
    [DataRow(1536L, "1.5 KB")]
    [DataRow(1048575L, "1 MB")]
    [DataRow(25270682L, "24.1 MB")]
    [DataRow(155189248L, "148 MB")]
    [DataRow(5368709120L, "5 GB")]
    public void Format_uses_the_largest_unit_that_fits(long bytes, string expected)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        Assert.AreEqual(expected, FileSize.Format(bytes));
    }

    [TestMethod]
    public void Format_rejects_a_negative_size()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => FileSize.Format(-1));
    }
}
