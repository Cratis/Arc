// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;
using MongoDB.Driver;
using MongoDB.Driver.Core.Connections;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// The value-comparable settings that decide which cluster a client talks to and how: two clients with an equal
/// identity are interchangeable, two with different identities never are.
/// </summary>
/// <remarks>
/// <see cref="MongoClientSettings.ClusterConfigurator"/> is deliberately not part of the identity. Resolved scopes build
/// a new delegate on every resolution and the driver compares delegates by reference, so including it would create a
/// new client and connection pool per scope. Everything that changes the target cluster is covered by the fields here.
/// </remarks>
/// <param name="Servers">The formatted, order-insensitive server list.</param>
/// <param name="Credential">The credential the client authenticates with.</param>
/// <param name="UseTls">Whether TLS is used.</param>
/// <param name="AllowInsecureTls">Whether TLS validation is relaxed.</param>
/// <param name="TlsProtocols">The enabled TLS protocols.</param>
/// <param name="CheckCertificateRevocation">Whether certificate revocation is checked.</param>
/// <param name="ClientCertificates">The thumbprints of the client certificates and whether each has a private key.</param>
/// <param name="ReplicaSetName">The replica set name.</param>
/// <param name="DirectConnection">Whether the connection is direct.</param>
/// <param name="LoadBalanced">Whether the deployment is load balanced.</param>
/// <param name="ServerApi">The server API version.</param>
/// <param name="ReadPreference">The read preference.</param>
/// <param name="ReadConcern">The read concern.</param>
/// <param name="WriteConcern">The write concern.</param>
internal sealed record MongoClientIdentity(
    string Servers,
    MongoCredential? Credential,
    bool UseTls,
    bool AllowInsecureTls,
    int TlsProtocols,
    bool CheckCertificateRevocation,
    string ClientCertificates,
    string? ReplicaSetName,
    bool DirectConnection,
    bool LoadBalanced,
    ServerApi? ServerApi,
    ReadPreference? ReadPreference,
    ReadConcern? ReadConcern,
    WriteConcern? WriteConcern)
{
    /// <summary>
    /// Gets the TLS callback and proxy identity.
    /// </summary>
    internal TransportDetails Transport { get; private init; }

    /// <summary>
    /// Gets the identity of a set of settings, independent of later changes to them.
    /// </summary>
    /// <param name="settings">The <see cref="MongoClientSettings"/> to describe; none gives an empty identity.</param>
    /// <returns>The <see cref="MongoClientIdentity"/>.</returns>
    public static MongoClientIdentity From(MongoClientSettings? settings)
    {
        if (settings is null)
        {
            return new(string.Empty, null, false, false, 0, false, string.Empty, null, false, false, null, null, null, null);
        }

        var snapshot = settings.Clone();
        var proxy = snapshot.Socks5ProxySettings;

        // Freeze caches the driver's string representation. Keep the immutable proxy settings out of it.
        snapshot.Socks5ProxySettings = null;
        snapshot.Freeze();

        var ssl = snapshot.SslSettings;
        var certificates = ssl?.ClientCertificates is { } found
            ? string.Join(',', found.Select(CertificateKey).Order(StringComparer.Ordinal))
            : string.Empty;

        return new(
            snapshot.Servers is null ? string.Empty : MongoServerKey.Format(snapshot.Servers),
            snapshot.Credential,
            snapshot.UseTls,
            snapshot.AllowInsecureTls,
            (int?)ssl?.EnabledSslProtocols ?? 0,
            ssl?.CheckCertificateRevocation ?? false,
            certificates,
            snapshot.ReplicaSetName,
            snapshot.DirectConnection,
            snapshot.LoadBalanced,
            snapshot.ServerApi,
            snapshot.ReadPreference,
            snapshot.ReadConcern,
            snapshot.WriteConcern)
        {
            Transport = new(ssl?.ServerCertificateValidationCallback, ssl?.ClientCertificateSelectionCallback, proxy)
        };
    }

    static string CertificateKey(X509Certificate certificate) =>
        $"{certificate.GetCertHashString()}:{certificate is X509Certificate2 { HasPrivateKey: true }}";

    /// <summary>
    /// Compares TLS callbacks by reference and SOCKS5 proxy settings by value, without printing proxy credentials.
    /// </summary>
    /// <param name="serverCertificateValidation">The server certificate validation callback.</param>
    /// <param name="clientCertificateSelection">The client certificate selection callback.</param>
    /// <param name="proxy">The immutable SOCKS5 proxy settings.</param>
    internal readonly struct TransportDetails(
        Delegate? serverCertificateValidation,
        Delegate? clientCertificateSelection,
        Socks5ProxySettings? proxy) : IEquatable<TransportDetails>
    {
        readonly Delegate? _serverCertificateValidation = serverCertificateValidation;
        readonly Delegate? _clientCertificateSelection = clientCertificateSelection;
        readonly Socks5ProxySettings? _proxy = proxy;

        /// <inheritdoc/>
        public bool Equals(TransportDetails other) =>
            ReferenceEquals(_serverCertificateValidation, other._serverCertificateValidation) &&
            ReferenceEquals(_clientCertificateSelection, other._clientCertificateSelection) &&
            Equals(_proxy, other._proxy);

        /// <inheritdoc/>
        public override bool Equals(object? obj) => obj is TransportDetails other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(
            RuntimeHelpers.GetHashCode(_serverCertificateValidation),
            RuntimeHelpers.GetHashCode(_clientCertificateSelection),
            _proxy);

        /// <inheritdoc/>
        public override string ToString() => nameof(TransportDetails);
    }
}
