// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally;

public class with_an_availability_tree : given.a_previous_generation
{
    protected override string AvailabilityTree => Path.Combine(OutputPath, "availability.ts");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    async Task should_restore_a_deleted_or_edited_tree(bool deleteTree)
    {
        var original = await File.ReadAllBytesAsync(AvailabilityTree, TestContext.Current.CancellationToken);
        if (deleteTree) File.Delete(AvailabilityTree);
        else await File.AppendAllTextAsync(AvailabilityTree, "// edited", TestContext.Current.CancellationToken);

        Result = await RunGenerator();

        Result.ExitCode.ShouldEqual(0);
        (await File.ReadAllBytesAsync(AvailabilityTree, TestContext.Current.CancellationToken)).ShouldEqual(original);
    }
}
