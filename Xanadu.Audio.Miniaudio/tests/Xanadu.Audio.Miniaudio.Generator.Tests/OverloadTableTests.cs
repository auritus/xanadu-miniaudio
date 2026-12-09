// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using Xanadu.Audio.Miniaudio.Generator.Writers;
using Xunit;

namespace Xanadu.Audio.Miniaudio.Generator.Tests;

public class OverloadTableTests
{
    [Fact]
    public void LinesAreParsedAndCommentsIgnored()
    {
        var table = OverloadTable.Parse(
            [
                "# comment",
                "",
                "ma_version pMajor=out pMinor=out",
                "ma_sound_init_from_file  pFilePath=string   flags=MaSoundFlags",
            ],
            "overloads.txt");

        Assert.Equal(2, table.Functions.Count);
        Assert.Equal("out", table.Functions["ma_version"]["pMinor"]);
        Assert.Equal("MaSoundFlags", table.Functions["ma_sound_init_from_file"]["flags"]);
    }

    [Theory]
    [InlineData("ma_version pMajor")]
    [InlineData("ma_version pMajor=")]
    [InlineData("ma_version =out")]
    [InlineData("ma_version pMajor=out pMajor=in")]
    public void MalformedChangeNamesTheLine(string line)
    {
        var e = Assert.Throws<GeneratorException>(() => OverloadTable.Parse(["# comment", line], "overloads.txt"));

        Assert.Contains("overloads.txt(2)", e.Message);
    }

    [Fact]
    public void DuplicateFunctionIsRejected()
    {
        var e = Assert.Throws<GeneratorException>(() => OverloadTable.Parse(["ma_version pMajor=out", "ma_version pMinor=out"], "overloads.txt"));

        Assert.Contains("ma_version is listed twice", e.Message);
    }
}
