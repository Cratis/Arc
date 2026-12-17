// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.for_DatabaseProviders;

public class when_getting_providers : Specification
{
    DatabaseType[] _resolved;
    DbContextOptionsBuilder _builder;
    Exception _unknown;

    void Establish() => _builder = new DbContextOptionsBuilder();

    void Because()
    {
        _resolved = new[] { DatabaseType.Sqlite, DatabaseType.SqlServer, DatabaseType.PostgreSql }
            .Select(_ => DatabaseProviders.For(_).Type)
            .ToArray();
        DatabaseProviders.For(DatabaseType.Sqlite).Configure(_builder, "Data Source=:memory:");
        _unknown = Catch.Exception(() => DatabaseProviders.For(DatabaseType.Unknown));
    }

    [Fact] void should_resolve_the_three_built_in_providers_by_default() => _resolved.ShouldEqual(new[] { DatabaseType.Sqlite, DatabaseType.SqlServer, DatabaseType.PostgreSql });
    [Fact] void should_configure_the_options_builder_for_the_provider() => _builder.Options.Extensions.ShouldNotBeEmpty();
    [Fact] void should_refuse_an_unknown_database_type() => _unknown.ShouldBeOfExactType<UnsupportedDatabaseType>();
}
