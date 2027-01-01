using System.Diagnostics;
using CasaEngine.EditorServices.Scripting;
using Xunit;

namespace CasaEngine.Tests.Scripting;

public sealed class ChildProcessTests
{
    // The process of the tests already has these variables (TestTempRoot), and a child inherits them: starting from the
    // opposite values is what shows that the product sets them itself.
    [Fact]
    public void KeepFromBuildServers_TurnsTheBuildServersOff_WhateverTheParentHas()
    {
        var startInfo = new ProcessStartInfo("dotnet");
        startInfo.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "1";
        startInfo.Environment["MSBUILDDISABLENODEREUSE"] = "0";
        startInfo.Environment["UseSharedCompilation"] = "true";

        ChildProcess.KeepFromBuildServers(startInfo);

        Assert.Equal("0", startInfo.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"]);
        Assert.Equal("1", startInfo.Environment["MSBUILDDISABLENODEREUSE"]);
        Assert.Equal("false", startInfo.Environment["UseSharedCompilation"]);
    }
}
