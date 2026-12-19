// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable MA0136 // The fixture concatenates independently readable snippets.

using Cratis.Arc.Chronicle.CodeAnalysis.Specs.Testing;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Chronicle.CodeAnalysis.Specs.for_ReadModelWriteAnalyzer;

public class when_analyzing_writes
{
    /// <summary>
    /// Only the member identities matter; nothing here executes.
    /// </summary>
    const string Storage = """
        namespace MongoDB.Driver
        {
            public interface IMongoCollection<T> { void InsertOne(T document); void DeleteMany(object filter); object Find(object filter); }
            public class MongoCollectionBase<T> : IMongoCollection<T> { public void InsertOne(T document) { } public void DeleteMany(object filter) { } public object Find(object filter) => filter; }
            public static class IMongoCollectionExtensions { public static void ReplaceOne<T>(this IMongoCollection<T> collection, object filter, T replacement) { } }
        }

        namespace Microsoft.EntityFrameworkCore
        {
            public class DbSet<T> : System.Linq.IQueryable<T> where T : class
            {
                public void Add(T entity) { }
                public void Remove(T entity) { }
                public T? Find(object key) => default;
                public System.Collections.Generic.IEnumerator<T> GetEnumerator() => throw new NotImplementedException();
                System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => throw new NotImplementedException();
                public Type ElementType => typeof(T);
                public System.Linq.Expressions.Expression Expression => throw new NotImplementedException();
                public System.Linq.IQueryProvider Provider => throw new NotImplementedException();
            }

            public class DbContext { public void Add<T>(T entity) where T : class { } public void Update(object entity) { } public int SaveChanges() => 0; }
            public static class RelationalQueryableExtensions { public static int ExecuteDelete<T>(this System.Linq.IQueryable<T> source) => 0; }
        }
        """;

    [Theory]
    [InlineData("public void Write(MongoDB.Driver.IMongoCollection<State> states) { states.InsertOne(default!); }", "InsertOne")]
    [InlineData("public void Write(MongoDB.Driver.IMongoCollection<State> states) { states.DeleteMany(1); }", "DeleteMany")]
    [InlineData("public void Write(MongoDB.Driver.MongoCollectionBase<State> states) { states.InsertOne(default!); }", "InsertOne")]
    [InlineData("public void Write(MongoDB.Driver.IMongoCollection<State> states) { MongoDB.Driver.IMongoCollectionExtensions.ReplaceOne(states, 1, default!); }", "ReplaceOne")]
    [InlineData("public void Write(MongoDB.Driver.IMongoCollection<State> states) { MongoDB.Driver.IMongoCollectionExtensions.ReplaceOne(replacement: default!, filter: 1, collection: states); }", "ReplaceOne")]
    public async Task should_report_a_mongo_write_to_a_backed_model(string member, string method) =>
        await Verify($"public class Writer {{ {member} }}", Diagnostic().WithArguments(method, "State"));

    [Theory]
    [InlineData("public void Write(Microsoft.EntityFrameworkCore.DbSet<State> states) { states.Add(default!); }", "Add")]
    [InlineData("public void Write(Microsoft.EntityFrameworkCore.DbSet<State> states) { states.Remove(default!); }", "Remove")]
    [InlineData("public void Write(Microsoft.EntityFrameworkCore.DbContext context) { context.Add(new State(new OwnerId(Guid.NewGuid()))); }", "Add")]
    [InlineData("public void Write(Microsoft.EntityFrameworkCore.DbSet<State> states) { Microsoft.EntityFrameworkCore.RelationalQueryableExtensions.ExecuteDelete(states); }", "ExecuteDelete")]
    [InlineData("public void Write(Microsoft.EntityFrameworkCore.DbContext context, object value) { context.Update((State)value); }", "Update")]
    [InlineData("public void Write(Microsoft.EntityFrameworkCore.DbContext context) { context.Add(entity: new State(new OwnerId(Guid.NewGuid()))); }", "Add")]
    public async Task should_report_an_entity_framework_write_to_a_backed_model(string member, string method) =>
        await Verify($"public class Writer {{ {member} }}", Diagnostic().WithArguments(method, "State"));

    [Theory]
    [InlineData("public void Write(MongoDB.Driver.IMongoCollection<Plain> states) { states.InsertOne(default!); }")]
    [InlineData("public void Write(Microsoft.EntityFrameworkCore.DbSet<Plain> states) { states.Add(default!); }")]
    [InlineData("public void Write(Microsoft.EntityFrameworkCore.DbContext context) { context.Add(new Plain(new OwnerId(Guid.NewGuid()))); }")]
    [InlineData("public void Write(Microsoft.EntityFrameworkCore.DbSet<Plain> states) { Microsoft.EntityFrameworkCore.RelationalQueryableExtensions.ExecuteDelete(states); }")]
    public async Task should_ignore_a_write_to_a_model_chronicle_does_not_back(string member) =>
        await Verify($"public class Writer {{ {member} }}");

    [Theory]
    [InlineData("public object Read(MongoDB.Driver.IMongoCollection<State> states) => states.Find(1);")]
    [InlineData("public State? Read(Microsoft.EntityFrameworkCore.DbSet<State> states) => states.Find(1);")]
    [InlineData("public int Save(Microsoft.EntityFrameworkCore.DbContext context) => context.SaveChanges();")]
    public async Task should_ignore_reads(string member) =>
        await Verify($"public class Reader {{ {member} }}");

    [Theory]
    [InlineData("public void Keep(System.Collections.Generic.List<State> states, State state) { states.Add(state); }")]
    [InlineData("public void Drop(System.Collections.Generic.List<State> states, State state) { states.Remove(state); }")]
    public async Task should_ignore_a_same_named_write_on_a_receiver_that_is_not_storage(string member) =>
        await Verify($"public class Keeper {{ {member} }}");

    [Fact]
    public async Task should_ignore_a_same_named_method_an_application_adds_to_its_context() =>
        await Verify("""
            public class CachingContext : Microsoft.EntityFrameworkCore.DbContext
            {
                readonly System.Collections.Generic.Dictionary<string, State> _cache = new();
                public void Update(State state, string key) => _cache[key] = state;
            }
            public class Writer { public void Write(CachingContext context, State state) { context.Update(state, "key"); } }
            """);

    static DiagnosticBuilder Diagnostic() => AnalyzerVerifier<ReadModelWriteAnalyzer>.Diagnostic("ARCCHR0041").WithSeverity(DiagnosticSeverity.Warning);

    static Task Verify(string source, params ExpectedDiagnostic[] diagnostics) =>
        AnalyzerVerifier<ReadModelWriteAnalyzer>.VerifyAnalyzerAsync(DecisionAnalyzerSource.Definitions + Storage + source, diagnostics);
}
