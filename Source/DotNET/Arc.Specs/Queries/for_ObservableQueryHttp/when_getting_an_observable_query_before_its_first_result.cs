// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Reactive.Subjects;
using System.Text.Json;
using Cratis.Arc.Queries.ModelBound;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.for_ObservableQueryHttp;

[Collection("UsesCurrentDirectory")]
public class when_getting_an_observable_query_before_its_first_result
{
    const string Route = "/not-ready-spec/delayed";

    [Fact]
    public async Task should_name_the_query_string_key_that_waits_for_the_first_result()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.AddCratisArc(configureBuilder: arc => arc.WithoutControllers());
        RegisterQueries(builder.Services);
        await using var app = builder.Build();
        app.UseCratisArc();
        await app.StartAsync(global::Xunit.TestContext.Current.CancellationToken);
        try
        {
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var client = new HttpClient { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(10) };

            using var notReady = await client.GetAsync(Route, global::Xunit.TestContext.Current.CancellationToken);
            notReady.StatusCode.ShouldEqual(HttpStatusCode.Accepted);
            using var notReadyBody = JsonDocument.Parse(await notReady.Content.ReadAsStringAsync(global::Xunit.TestContext.Current.CancellationToken));
            notReadyBody.RootElement.GetProperty("isReady").GetBoolean().ShouldBeFalse();
            notReadyBody.RootElement.GetProperty("hasExceptions").GetBoolean().ShouldBeFalse();
            var hint = notReadyBody.RootElement.GetProperty("notReadyHint").GetString()!;
            var key = $"{ObservableQueryHttp.WaitForFirstResultQueryStringKey}=true";
            hint.ShouldContain(key);

            using var ready = await client.GetAsync($"{Route}?{key}", global::Xunit.TestContext.Current.CancellationToken);
            ready.StatusCode.ShouldEqual(HttpStatusCode.OK);
            using var readyBody = JsonDocument.Parse(await ready.Content.ReadAsStringAsync(global::Xunit.TestContext.Current.CancellationToken));
            readyBody.RootElement.GetProperty("isReady").GetBoolean().ShouldBeTrue();
            readyBody.RootElement.GetProperty("data").GetInt32().ShouldEqual(DelayedQueries.FirstResult);
            readyBody.RootElement.TryGetProperty("notReadyHint", out _).ShouldBeFalse();
        }
        finally
        {
            // Finish host teardown even when test-runner cancellation has fired.
#pragma warning disable xUnit1051
            await app.StopAsync();
#pragma warning restore xUnit1051
        }
    }

    static void RegisterQueries(IServiceCollection services) => services.AddSingleton<IQueryPerformerProviders>(provider =>
    {
        var method = typeof(DelayedQueries).GetMethod(nameof(DelayedQueries.Delayed))!;
        IQueryPerformer[] performers =
        [
            new ModelBoundQueryPerformer(
                method.DeclaringType!,
                method.DeclaringType!.FullName!,
                method,
                provider.GetRequiredService<IServiceProviderIsService>(),
                provider.GetRequiredService<Authorization.IAuthorizationEvaluator>())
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

    public record DelayedQueries
    {
        public const int FirstResult = 42;

        /// <summary>
        /// A subject without a readable current value: a request that does not wait gets no first result, while a
        /// waiting request receives the replayed value once it subscribes.
        /// </summary>
        /// <returns>The subject.</returns>
        [Authorization.AllowAnonymous]
        [Path(Route)]
        public static ISubject<int> Delayed()
        {
            var subject = new ReplaySubject<int>(1);
            subject.OnNext(FirstResult);
            return subject;
        }
    }
}
