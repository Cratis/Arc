// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Runtime.Loader;
using Cratis.Serialization;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.given;

/// <summary>
/// Runs MongoDB startup with fresh Arc and driver statics without loading the specification assembly again.
/// </summary>
public abstract class isolated_mongodb_defaults : Specification
{
    MongoDBLoadContext _loadContext;

    /// <summary>
    /// Gets or sets the current naming policy in the isolated copy of Arc.
    /// </summary>
    protected INamingPolicy NamingPolicy
    {
        get => (INamingPolicy)GetIsolatedType(typeof(DatabaseExtensions))
            .GetProperty(nameof(DatabaseExtensions.NamingPolicy), BindingFlags.Static | BindingFlags.NonPublic)!
            .GetValue(null)!;
        set => GetIsolatedType(typeof(DatabaseExtensions))
            .GetMethod(nameof(DatabaseExtensions.SetNamingPolicy), BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [value]);
    }

    /// <summary>
    /// Gets the isolated equivalent of a type from Arc MongoDB or the driver.
    /// </summary>
    /// <param name="type">The type in the default load context.</param>
    /// <returns>The isolated type.</returns>
    protected Type GetIsolatedType(Type type) => _loadContext
        .LoadFromAssemblyName(type.Assembly.GetName())
        .GetType(type.FullName!, throwOnError: true)!;

    /// <summary>
    /// Calls the public Arc startup extension on a new service collection in the isolated context.
    /// </summary>
    /// <param name="namingPolicy">The optional naming policy to configure on the builder.</param>
    /// <returns>The service collection configured by the isolated startup extension.</returns>
    protected IServiceCollection AddCratisMongoDB(INamingPolicy? namingPolicy = null)
    {
        var addMongoDB = GetIsolatedType(typeof(ServiceCollectionExtensions))
            .GetMethod(nameof(ServiceCollectionExtensions.AddCratisMongoDB))!;

        // Action<object> is contravariant, so it can configure a builder whose type was loaded in the isolated context.
        Action<object>? configureMongoDB = namingPolicy is null
            ? null
            : builder => GetIsolatedType(typeof(IMongoDBBuilder))
                .GetProperty(nameof(IMongoDBBuilder.NamingPolicy))!
                .SetValue(builder, namingPolicy);
        var services = new ServiceCollection();
        addMongoDB.Invoke(null, BindingFlags.DoNotWrapExceptions, null, [services, null, configureMongoDB, null], null);
        return services;
    }

    void Establish() => _loadContext = new();

    void Destroy() => _loadContext.Unload();

    sealed class MongoDBLoadContext() : AssemblyLoadContext(isCollectible: true)
    {
        /// <inheritdoc/>
        protected override Assembly? Load(AssemblyName assemblyName) => assemblyName.Name switch
        {
            "Cratis.Arc.MongoDB" => LoadFromAssemblyPath(typeof(MongoDBDefaults).Assembly.Location),
            "MongoDB.Bson" => LoadFromAssemblyPath(typeof(BsonSerializer).Assembly.Location),
            "MongoDB.Driver" => LoadFromAssemblyPath(typeof(MongoClient).Assembly.Location),
            _ => null
        };
    }
}
