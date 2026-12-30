// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Reactive.Subjects;
using System.Text;
using System.Text.Json;
using Cratis.Arc.Queries.ModelBound;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.given;

/// <summary>
/// Two replicas of one application behind a load balancer that sends each request to the next replica in turn, with no affinity.
/// Both read one data source, as replicas read one database.
/// </summary>
public class two_replicas : Specification, IAsyncDisposable
{
    /// <summary>The orders both replicas read.</summary>
    public static readonly BehaviorSubject<int[]> Orders = new([1]);

    /// <summary>The customers both replicas read.</summary>
    public static readonly BehaviorSubject<int[]> Customers = new([10]);

    /// <summary>The products both replicas read.</summary>
    public static readonly BehaviorSubject<int[]> Products = new([100]);

    protected readonly List<WebApplication> _replicas = [];
    protected readonly List<(string Replica, HttpStatusCode Status)> _answered = [];
    protected HttpClient _client = null!;
    protected JsonSerializerOptions _json = null!;
    protected string _orders = null!;
    protected string _customers = null!;
    protected string _products = null!;
    int _next;

    async Task Establish()
    {
        Orders.OnNext([1]);
        Customers.OnNext([10]);
        Products.OnNext([100]);
        for (var replica = 0; replica < 2; replica++)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.AddCratisArc(configureBuilder: arc => arc.WithoutControllers());
            RegisterQueries(builder.Services);
            var app = builder.Build();
            app.UseCratisArc();
            await app.StartAsync(global::Xunit.TestContext.Current.CancellationToken);
            _replicas.Add(app);
        }

        var addresses = _replicas.Select(app => new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single())).ToArray();
        _client = new HttpClient(new RoundRobin(addresses, _answered, () => _next++)) { BaseAddress = addresses[0], Timeout = Timeout.InfiniteTimeSpan };
        _json = _replicas[0].Services.GetRequiredService<IOptions<ArcOptions>>().Value.JsonSerializerOptions;
        var performers = _replicas[0].Services.GetRequiredService<IQueryPerformerProviders>().Performers.ToArray();
        string NameOf(string method) => performers.Single(performer => performer.Name.Value == method).FullyQualifiedName.Value;
        _orders = NameOf(nameof(SharedQueries.AllOrders));
        _customers = NameOf(nameof(SharedQueries.AllCustomers));
        _products = NameOf(nameof(SharedQueries.AllProducts));
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
#pragma warning disable xUnit1051 // Finish host teardown even when test-runner cancellation has fired.
        foreach (var app in _replicas)
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
#pragma warning restore xUnit1051
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Opens a stream with its subscriptions in the body, on whichever replica is next.
    /// </summary>
    /// <param name="subscriptions">The query identifiers and query names.</param>
    /// <returns>The stream.</returns>
    protected async Task<OpenStream> OpenStream(params (string QueryId, string QueryName)[] subscriptions)
    {
        var body = JsonSerializer.Serialize(new { subscriptions = subscriptions.Select((subscription, index) => new { queryId = subscription.QueryId, revision = index + 1, request = new { queryName = subscription.QueryName } }) });
        var request = new HttpRequestMessage(HttpMethod.Post, ObservableQueryDemultiplexerEndpointMapper.SseRoute) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, global::Xunit.TestContext.Current.CancellationToken);
        return new OpenStream(response, _json);
    }

    static void RegisterQueries(IServiceCollection services) => services.AddSingleton<IQueryPerformerProviders>(provider =>
    {
        IQueryPerformer[] performers =
        [
            .. new[] { nameof(SharedQueries.AllOrders), nameof(SharedQueries.AllCustomers), nameof(SharedQueries.AllProducts) }
                .Select(name => typeof(SharedQueries).GetMethod(name)!)
                .Select(method => new ModelBoundQueryPerformer(
                    method.DeclaringType!,
                    method.DeclaringType!.FullName!,
                    method,
                    provider.GetRequiredService<IServiceProviderIsService>(),
                    provider.GetRequiredService<Authorization.IAuthorizationEvaluator>()))
        ];
        var catalog = Substitute.For<IQueryPerformerProviders>();
        catalog.Performers.Returns(performers);
        catalog.TryGetPerformersFor(Arg.Any<FullyQualifiedQueryName>(), out Arg.Any<IQueryPerformer?>()).Returns(call =>
        {
            var found = performers.SingleOrDefault(performer => performer.FullyQualifiedName == (FullyQualifiedQueryName)call[0]);
            call[1] = found;
            return found is not null;
        });
        return catalog;
    });

    /// <summary>Queries over the data source both replicas read.</summary>
    public record SharedQueries
    {
        /// <summary>Observes the orders.</summary>
        /// <returns>The orders.</returns>
        [Path("/two-replicas/orders")]
        public static ISubject<int[]> AllOrders() => Orders;

        /// <summary>Observes the customers.</summary>
        /// <returns>The customers.</returns>
        [Path("/two-replicas/customers")]
        public static ISubject<int[]> AllCustomers() => Customers;

        /// <summary>Observes the products.</summary>
        /// <returns>The products.</returns>
        [Path("/two-replicas/products")]
        public static ISubject<int[]> AllProducts() => Products;
    }

    /// <summary>A load balancer without affinity: each request goes to the next replica.</summary>
    /// <param name="replicas">The addresses of the replicas.</param>
    /// <param name="answered">Where each answer is recorded.</param>
    /// <param name="next">Gives the number of the next request.</param>
    sealed class RoundRobin(Uri[] replicas, List<(string Replica, HttpStatusCode Status)> answered, Func<int> next) : DelegatingHandler(new SocketsHttpHandler())
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var replica = replicas[next() % replicas.Length];
            request.RequestUri = new Uri(replica, request.RequestUri!.PathAndQuery);
            var response = await base.SendAsync(request, cancellationToken);
            lock (answered) answered.Add((replica.ToString(), response.StatusCode));
            return response;
        }
    }
}
