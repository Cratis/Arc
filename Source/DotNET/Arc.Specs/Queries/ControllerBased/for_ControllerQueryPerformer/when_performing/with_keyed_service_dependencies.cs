// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Authorization;
using Cratis.Execution;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.ControllerBased.for_ControllerQueryPerformer.when_performing;

public class with_keyed_service_dependencies : Specification
{
    ControllerQueryPerformer _performer;
    ServiceProvider _services;
    QueryContext _context;
    object? _result;

    void Establish()
    {
        // The formal greeting is registered only by key; the casual greeting also has an unkeyed registration.
        _services = new ServiceCollection()
            .AddKeyedSingleton<IFormalGreeting>("formal", new FormalGreeting("Good day"))
            .AddKeyedSingleton<ICasualGreeting>("casual", new CasualGreeting("Hi"))
            .AddSingleton<ICasualGreeting>(new CasualGreeting("Hey"))
            .BuildServiceProvider();

        var descriptor = new ControllerActionDescriptor
        {
            ActionName = nameof(GreetingController.Greet),
            ControllerName = nameof(GreetingController),
            ControllerTypeInfo = typeof(GreetingController).GetTypeInfo(),
            MethodInfo = typeof(GreetingController).GetMethod(nameof(GreetingController.Greet))!
        };

        _performer = new ControllerQueryPerformer(descriptor, _services.GetRequiredService<IServiceProviderIsService>(), Substitute.For<IAuthorizationEvaluator>());
        _context = new QueryContext(
            _performer.FullyQualifiedName,
            CorrelationId.New(),
            Paging.NotPaged,
            Sorting.None,
            new QueryArguments { ["name"] = "Ada" },
            [_services]);
    }

    async Task Because() => _result = await _performer.Perform(_context);

    void Destroy() => _services.Dispose();

    [Fact] void should_expose_only_the_caller_supplied_parameter() => _performer.Parameters.Select(p => p.Name).ShouldContainOnly("name");
    [Fact] void should_resolve_each_dependency_by_its_key() => ((Greetings)_result!).ShouldEqual(new Greetings("Good day Ada", "Hi Ada"));

    public interface IFormalGreeting
    {
        string Text { get; }
    }

    public interface ICasualGreeting
    {
        string Text { get; }
    }

    public record FormalGreeting(string Text) : IFormalGreeting;

    public record CasualGreeting(string Text) : ICasualGreeting;

    public record Greetings(string Formal, string Casual);

    [Route("/api/greetings")]
    public class GreetingController : ControllerBase
    {
        [HttpGet]
        public Greetings Greet(
            [FromKeyedServices("formal")] IFormalGreeting formal,
            [FromKeyedServices("casual")] ICasualGreeting casual,
            string name) => new($"{formal.Text} {name}", $"{casual.Text} {name}");
    }
}
