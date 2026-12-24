// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Reflection.Emit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Authorization.for_ExemptFromAuthenticationByDefaultAttribute;

public class when_on_an_assembly : Specification
{
    static readonly AuthorizationDeclaration _undeclared = new(false, false, []);
    readonly List<string> _warnings = [];
    string[] _startupWarnings;
    Type _exempt;
    MethodInfo _exemptQuery;
    Type _other;
    MethodInfo _inheritedQuery;
    RequireAuthenticationByDefaultEvaluator _evaluator;

    void Establish()
    {
        _exempt = TypeInAssembly("ExemptLibrary", true);
        _exemptQuery = _exempt.GetMethod("Query")!;
        _other = TypeInAssembly("OtherLibrary", false);
        _inheritedQuery = TypeInAssembly("InheritingApplication", false, _exempt).GetMethod("Query")!;
        _evaluator = new(Options.Create(new ArcOptions { RequireAuthenticationByDefault = true }));
    }

    void Because()
    {
        using var services = new ServiceCollection()
            .AddOptions()
            .AddSingleton<ILogger<UndeclaredAuthorizationWarnings>>(new LoggerForSpecs<UndeclaredAuthorizationWarnings>(new RecordingLogger(_warnings)))
            .AddSingleton<UndeclaredAuthorizationWarnings>()
            .BuildServiceProvider();
        UndeclaredAuthorizationWarnings.WarnAtStartup(services, [("Exempt", _exempt, _undeclared), ("ExemptQuery", _exemptQuery, _undeclared), ("InheritedQuery", _inheritedQuery, _undeclared), ("Other", _other, _undeclared)]);
        _startupWarnings = [.. _warnings];
        _warnings.Clear();
        UndeclaredAuthorizationWarnings.WarnWhenUnauthenticated(services, _exempt, null);
        UndeclaredAuthorizationWarnings.WarnWhenUnauthenticated(services, _exemptQuery, null);
        UndeclaredAuthorizationWarnings.WarnWhenUnauthenticated(services, _other, null);
        UndeclaredAuthorizationWarnings.WarnWhenUnauthenticated(services, _inheritedQuery, null);
    }

    [Fact] void should_not_require_authentication_for_its_types() => _evaluator.GetAuthorizationRequirements(_exempt).ShouldBeEmpty();
    [Fact] void should_not_require_authentication_for_its_queries() => _evaluator.GetAuthorizationRequirements(_exemptQuery).ShouldBeEmpty();
    [Fact] void should_require_authentication_for_types_in_other_assemblies() => _evaluator.GetAuthorizationRequirements(_other).Count().ShouldEqual(1);
    [Fact] void should_require_authentication_for_a_query_another_assembly_inherits() => _evaluator.GetAuthorizationRequirements(_inheritedQuery).Count().ShouldEqual(1);
    [Fact] void should_name_only_targets_of_other_assemblies_at_startup() => _startupWarnings.Single().ShouldContain(": InheritedQuery, Other.");
    [Fact] void should_warn_only_when_targets_of_other_assemblies_run() => _warnings.Count.ShouldEqual(2);

    static Type TypeInAssembly(string name, bool exempt, Type? parent = null)
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new(name), AssemblyBuilderAccess.Run);
        if (exempt)
        {
            assembly.SetCustomAttribute(new(typeof(ExemptFromAuthenticationByDefaultAttribute).GetConstructor([])!, []));
        }

        var type = assembly.DefineDynamicModule(name).DefineType($"{name}.Target", TypeAttributes.Public, parent);
        if (parent is null)
        {
            type.DefineMethod("Query", MethodAttributes.Public, typeof(void), []).GetILGenerator().Emit(OpCodes.Ret);
        }

        return type.CreateType();
    }
}
