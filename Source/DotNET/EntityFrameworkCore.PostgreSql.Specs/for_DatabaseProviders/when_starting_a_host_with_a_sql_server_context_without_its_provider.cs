// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace Cratis.Arc.EntityFrameworkCore.PostgreSql.for_DatabaseProviders;

/// <summary>
/// Nothing in this project may register the SQL Server provider; the registry is process-wide.
/// </summary>
public class when_starting_a_host_with_a_sql_server_context_without_its_provider : Specification
{
    public class Accounts(DbContextOptions<Accounts> options) : DbContext(options);

    IHost _host;
    Exception _exception;

    void Establish() => _host = new HostBuilder()
        .ConfigureServices(_ => _.AddDbContextWithConnectionString<Accounts>("Server=localhost;Database=test;Trusted_Connection=true"))
        .Build();

    async Task Because() => _exception = await Catch.Exception(() => _host.StartAsync());

    void Destroy() => _host.Dispose();

    [Fact] void should_fail_with_a_missing_database_provider() => _exception.ShouldBeOfExactType<MissingDatabaseProvider>();
    [Fact] void should_name_the_package_to_add() => _exception.Message.ShouldContain("Cratis.Arc.EntityFrameworkCore.SqlServer");
    [Fact] void should_name_the_call_to_make() => _exception.Message.ShouldContain("AddSqlServerDatabaseProvider");
    [Fact] void should_not_reveal_the_connection_string() => _exception.Message.ShouldNotContain("Server=localhost");
}
