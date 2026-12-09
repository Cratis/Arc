// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.ProxyGenerator.Templates;

namespace Cratis.Arc.ProxyGenerator.for_TypeExtensions.when_converting_to_enum_descriptor;

public class and_enum_members_are_declared_out_of_numeric_order : Specification
{
    MetadataLoadContext _context;
    EnumDescriptor _result;

    void Establish()
    {
        var runtimeDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var paths = Directory.GetFiles(runtimeDirectory, "*.dll").Append(typeof(and_enum_members_are_declared_out_of_numeric_order).Assembly.Location);
        _context = new MetadataLoadContext(new PathAssemblyResolver(paths), typeof(object).Assembly.GetName().Name);
    }

    void Because()
    {
        var type = _context.LoadFromAssemblyPath(typeof(and_enum_members_are_declared_out_of_numeric_order).Assembly.Location).GetType(typeof(OutOfOrderEnum).FullName!)!;
        _result = type.ToEnumDescriptor();
    }

    void Destroy() => _context.Dispose();

    [Fact] void should_pair_a_with_its_value() => ValueOf("A").ShouldEqual(108L);
    [Fact] void should_pair_b_with_its_value() => ValueOf("B").ShouldEqual(109L);
    [Fact] void should_pair_e_with_its_value() => ValueOf("E").ShouldEqual(104L);
    [Fact] void should_pair_f_with_its_value() => ValueOf("F").ShouldEqual(105L);

    long ValueOf(string name) => Convert.ToInt64(_result.Values.Single(_ => _.Name == name).Value);

    // The members are deliberately not in numeric order: that is what the spec is about.
#pragma warning disable RCS1154 // Sort enum members
    public enum OutOfOrderEnum
    {
        A = 108,
        B = 109,
        E = 104,
        F = 105
    }
#pragma warning restore RCS1154 // Sort enum members
}
