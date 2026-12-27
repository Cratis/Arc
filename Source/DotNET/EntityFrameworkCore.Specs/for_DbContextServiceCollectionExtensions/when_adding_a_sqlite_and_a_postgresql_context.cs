// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Json;
using Cratis.Types;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.EntityFrameworkCore.for_DbContextServiceCollectionExtensions;

public class when_adding_a_sqlite_and_a_postgresql_context : Specification
{
    public class Document
    {
        public Guid Id { get; set; }

        [Json]
        public List<string> Tags { get; set; } = [];
    }

    public class SqliteDocuments(DbContextOptions<SqliteDocuments> options) : BaseDbContext(options)
    {
        public DbSet<Document> Documents => Set<Document>();
    }

    public class PostgreSqlDocuments(DbContextOptions<PostgreSqlDocuments> options) : BaseDbContext(options)
    {
        public DbSet<Document> Documents => Set<Document>();
    }

    IServiceCollection _services;
    DbContext _sqlite;
    DbContext _postgreSql;

    void Establish()
    {
        _services = new ServiceCollection();
        _services.AddSingleton(Substitute.For<ITypes>());
        _services.AddDbContextWithConnectionString<SqliteDocuments>("Data Source=:memory:");
        _services.AddDbContextWithConnectionString<PostgreSqlDocuments>("Host=localhost;Database=test;Username=test");
    }

    void Because()
    {
        var serviceProvider = _services.BuildServiceProvider();
        _sqlite = serviceProvider.GetRequiredService<SqliteDocuments>();
        _postgreSql = serviceProvider.GetRequiredService<PostgreSqlDocuments>();
    }

    [Fact] void should_use_sqlite_for_the_sqlite_context() => _sqlite.Database.ProviderName.ShouldEqual("Microsoft.EntityFrameworkCore.Sqlite");
    [Fact] void should_use_postgresql_for_the_postgresql_context() => _postgreSql.Database.ProviderName.ShouldEqual("Npgsql.EntityFrameworkCore.PostgreSQL");
    [Fact] void should_store_json_as_text_in_sqlite() => ColumnTypeOfTags(_sqlite).ShouldEqual("TEXT");
    [Fact] void should_store_json_as_jsonb_in_postgresql() => ColumnTypeOfTags(_postgreSql).ShouldEqual("jsonb");

    static string? ColumnTypeOfTags(DbContext context) =>
        context.Model.FindEntityType(typeof(Document))!.FindProperty(nameof(Document.Tags))!.GetColumnType();
}
