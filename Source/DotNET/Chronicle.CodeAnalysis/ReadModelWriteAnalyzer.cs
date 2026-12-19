// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Cratis.Arc.Chronicle.CodeAnalysis;

/// <summary>
/// Reports application code that writes to a Chronicle-backed read model through its storage collection or set.
/// </summary>
/// <remarks>
/// Read models are written by Chronicle projections and reducers only. The check recognizes the standard
/// MongoDB driver and Entity Framework Core types, so nothing about how the application accesses its
/// storage has to change.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReadModelWriteAnalyzer : DiagnosticAnalyzer
{
    const string MongoCollection = "MongoDB.Driver.IMongoCollection`1";
    const string EntityFrameworkSet = "Microsoft.EntityFrameworkCore.DbSet`1";
    const string EntityFrameworkContext = "Microsoft.EntityFrameworkCore.DbContext";
    const string Queryable = "System.Linq.IQueryable`1";

    static readonly ImmutableHashSet<string> _mongoWrites = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "InsertOne",
        "InsertOneAsync",
        "InsertMany",
        "InsertManyAsync",
        "ReplaceOne",
        "ReplaceOneAsync",
        "UpdateOne",
        "UpdateOneAsync",
        "UpdateMany",
        "UpdateManyAsync",
        "DeleteOne",
        "DeleteOneAsync",
        "DeleteMany",
        "DeleteManyAsync",
        "FindOneAndDelete",
        "FindOneAndDeleteAsync",
        "FindOneAndReplace",
        "FindOneAndReplaceAsync",
        "FindOneAndUpdate",
        "FindOneAndUpdateAsync",
        "BulkWrite",
        "BulkWriteAsync");

    static readonly ImmutableHashSet<string> _entityFrameworkSetWrites = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Add",
        "AddAsync",
        "AddRange",
        "AddRangeAsync",
        "Attach",
        "AttachRange",
        "Update",
        "UpdateRange",
        "Remove",
        "RemoveRange");

    static readonly ImmutableHashSet<string> _entityFrameworkContextWrites = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Add",
        "AddAsync",
        "Attach",
        "Update",
        "Remove");

    static readonly ImmutableHashSet<string> _entityFrameworkBulkWrites = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "ExecuteDelete",
        "ExecuteDeleteAsync",
        "ExecuteUpdate",
        "ExecuteUpdateAsync");

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [DiagnosticDescriptors.ARCCHR0041_WriteToReadModel];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var backedTypes = new Lazy<ImmutableHashSet<INamedTypeSymbol>>(() => ChronicleStateSymbols.BackedTypes(start.Compilation));
            start.RegisterOperationAction(operation => AnalyzeInvocation(operation, backedTypes), OperationKind.Invocation);
        });
    }

    static void AnalyzeInvocation(OperationAnalysisContext context, Lazy<ImmutableHashSet<INamedTypeSymbol>> backedTypes)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        var model = WrittenModel(invocation, method, context.Compilation);
        if (model is null || !ChronicleStateSymbols.IsBacked(model, context.Compilation, backedTypes))
        {
            return;
        }
        context.ReportDiagnostic(Diagnostic.Create(
            DiagnosticDescriptors.ARCCHR0041_WriteToReadModel,
            invocation.Syntax.GetLocation(),
            method.Name,
            model.Name));
    }

    static ITypeSymbol? WrittenModel(IInvocationOperation invocation, IMethodSymbol method, Compilation compilation)
    {
        var receiver = Receiver(invocation, method);
        if (receiver is null)
        {
            return null;
        }
        if (_mongoWrites.Contains(method.Name) && ElementOf(receiver, MongoCollection, compilation) is { } mongoModel)
        {
            return mongoModel;
        }
        if (_entityFrameworkSetWrites.Contains(method.Name) && IsEntityFrameworkMember(method) && BaseElementOf(receiver, EntityFrameworkSet, compilation) is { } setModel)
        {
            return setModel;
        }
        if (_entityFrameworkBulkWrites.Contains(method.Name) && IsEntityFrameworkMember(method) && ElementOf(receiver, Queryable, compilation) is { } queryModel)
        {
            return queryModel;
        }
        return _entityFrameworkContextWrites.Contains(method.Name) && IsEntityFrameworkMember(method) && IsContext(receiver, compilation) ? EntityArgument(invocation) : null;
    }

    static ITypeSymbol? Receiver(IInvocationOperation invocation, IMethodSymbol method)
    {
        if (invocation.Instance is not null)
        {
            return invocation.Instance.Type;
        }
        return method.IsExtensionMethod ? FirstParameterArgument(invocation) : null;
    }

    /// <summary>
    /// Gets the type of the argument bound to the first parameter. Arguments are listed in evaluation order, so with
    /// named arguments the first entry is not necessarily the first parameter.
    /// </summary>
    /// <param name="invocation">The invocation.</param>
    /// <returns>The argument type, or <see langword="null"/> when no argument binds the first parameter.</returns>
    static ITypeSymbol? FirstParameterArgument(IInvocationOperation invocation) =>
        invocation.Arguments.FirstOrDefault(argument => argument.Parameter?.Ordinal == 0) is { } argument ? Unwrap(argument.Value).Type : null;

    /// <summary>
    /// Removes implicit conversions to the parameter type. An explicit or user-defined conversion keeps its target type,
    /// because that is the type the storage receives.
    /// </summary>
    /// <param name="operation">The argument value.</param>
    /// <returns>The value without implicit conversions.</returns>
    static IOperation Unwrap(IOperation operation)
    {
        while (operation is IConversionOperation { Conversion.IsImplicit: true, Conversion.IsUserDefined: false } conversion)
        {
            operation = conversion.Operand;
        }
        return operation;
    }

    static ITypeSymbol? EntityArgument(IInvocationOperation invocation) => FirstParameterArgument(invocation);

    static ITypeSymbol? ElementOf(ITypeSymbol type, string metadataName, Compilation compilation) =>
        type.AllInterfaces.Concat(type is INamedTypeSymbol self ? [self] : [])
            .FirstOrDefault(candidate => RawGuidResponseAnalysis.IsType(candidate, metadataName, compilation))?.TypeArguments[0];

    static ITypeSymbol? BaseElementOf(ITypeSymbol type, string metadataName, Compilation compilation)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current is INamedTypeSymbol named && RawGuidResponseAnalysis.IsType(named, metadataName, compilation))
            {
                return named.TypeArguments[0];
            }
        }
        return null;
    }

    static bool IsContext(ITypeSymbol type, Compilation compilation)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (RawGuidResponseAnalysis.IsType(current, EntityFrameworkContext, compilation))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Checks whether Entity Framework declares the method, or the method overrides one it declares, so a same-named
    /// method an application adds to its own context or set is not taken for a write.
    /// </summary>
    /// <param name="method">The invoked method.</param>
    /// <returns>Whether Entity Framework declares the method.</returns>
    static bool IsEntityFrameworkMember(IMethodSymbol method)
    {
        for (var current = method; current is not null; current = current.OverriddenMethod)
        {
            if (current.ContainingNamespace?.ToDisplayString().StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) == true)
            {
                return true;
            }
        }
        return false;
    }
}
