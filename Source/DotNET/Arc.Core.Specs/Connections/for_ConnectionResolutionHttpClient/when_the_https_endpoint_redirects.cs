// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Cratis.Arc.Connections.for_ConnectionResolutionHttpClient;

public class when_the_https_endpoint_redirects : Specification
{
    HttpStatusCode _statusCode;
    bool _targetReceivedRequest;

    async Task Because()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var alternativeNames = new SubjectAlternativeNameBuilder();
        alternativeNames.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(alternativeNames.Build());
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(1));

        using var endpoint = new TcpListener(IPAddress.Loopback, 0);
        using var target = new TcpListener(IPAddress.Loopback, 0);
        endpoint.Start();
        target.Start();

        await RequestEndpoint(endpoint, target, certificate);
    }

    [Fact] void should_return_the_redirect_response() => _statusCode.ShouldEqual(HttpStatusCode.TemporaryRedirect);
    [Fact] void should_not_send_a_request_to_the_target() => _targetReceivedRequest.ShouldBeFalse();

    async Task RequestEndpoint(TcpListener endpoint, TcpListener target, X509Certificate2 certificate)
    {
        using var handler = ConnectionResolutionHttpClient.CreateStrictHandler();
        handler.UseProxy = false;
        handler.SslOptions.RemoteCertificateValidationCallback = (_, presented, _, errors) =>
            (errors is SslPolicyErrors.None or SslPolicyErrors.RemoteCertificateChainErrors) && certificate.Equals(presented);
        using var client = new HttpClient(handler, disposeHandler: false);

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(global::Xunit.TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromSeconds(10));
        var redirect = ServeRequest(endpoint, certificate, $"307 Temporary Redirect\r\nLocation: {AddressOf(target)}", cancellation.Token);
        var destination = ServeRequest(target, certificate, "200 OK", cancellation.Token);
        try
        {
            using var response = await client.GetAsync(AddressOf(endpoint), cancellation.Token);
            _statusCode = response.StatusCode;
        }
        finally
        {
            await cancellation.CancelAsync();
            await Task.WhenAll(redirect, destination);
            _targetReceivedRequest = await destination;
        }
    }

    static Uri AddressOf(TcpListener listener) => new($"https://{listener.LocalEndpoint}/");

    static async Task<bool> ServeRequest(TcpListener listener, X509Certificate2 certificate, string response, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = await listener.AcceptTcpClientAsync(cancellationToken);
            await using var stream = new SslStream(connection.GetStream());
            await stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate }, cancellationToken);
            using var reader = new StreamReader(stream, leaveOpen: true);
            while (await reader.ReadLineAsync(cancellationToken) is { Length: > 0 })
            {
            }

            await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {response}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), cancellationToken);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
