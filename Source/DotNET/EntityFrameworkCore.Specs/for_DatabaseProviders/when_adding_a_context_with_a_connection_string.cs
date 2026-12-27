// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.EntityFrameworkCore.for_DatabaseProviders;

public class when_adding_a_context_with_a_connection_string : Specification
{
    const string UserName = "not-for-logs";

    public class Accounts(DbContextOptions<Accounts> options) : DbContext(options);

    ServiceCollection _services;

    void Establish() => _services = [];

    void Because() => _services.AddDbContextWithConnectionString<Accounts>($"Host=localhost;Database=test;Username={UserName}");

    [Fact] void should_not_reveal_the_connection_string_in_a_service_description() =>
        _services.Any(_ => _.ToString().Contains(UserName)).ShouldBeFalse();
}
