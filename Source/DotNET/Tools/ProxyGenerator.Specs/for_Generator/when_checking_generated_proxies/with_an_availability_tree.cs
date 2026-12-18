// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_checking_generated_proxies;

public class with_an_availability_tree : given.a_generated_output
{
    protected override string AvailabilityTree => Path.Combine(Folder, "availability.ts");

    [Theory]
    [InlineData(null, 0)]
    [InlineData("missing", 2)]
    [InlineData("changed", 2)]
    async Task should_report_drift_only_when_the_tree_differs(string? drift, int expectedExitCode)
    {
        if (drift == "missing") File.Delete(AvailabilityTree);
        if (drift == "changed") await File.AppendAllTextAsync(AvailabilityTree, "// edited", TestContext.Current.CancellationToken);

        await RunCheck();

        Result.ExitCode.ShouldEqual(expectedExitCode);
        if (drift is not null) Result.Output.ShouldContain($"{drift}: {Path.GetRelativePath(OutputPath, AvailabilityTree).Replace('\\', '/')}");
        VerifyUnchanged();
    }
}
