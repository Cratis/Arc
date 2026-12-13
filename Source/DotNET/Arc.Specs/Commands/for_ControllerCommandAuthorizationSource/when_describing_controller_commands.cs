// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Commands.for_ControllerCommandAuthorizationSource;

public class when_describing_controller_commands : Specification
{
    OperationAuthorization[] _result;

    void Because()
    {
        var anonymous = Substitute.For<IInstancesOf<IAnonymousEvaluator>>();
        anonymous.GetEnumerator().Returns(_ => new IAnonymousEvaluator[] { new AnonymousEvaluator(), new AspNetAnonymousEvaluator() }.AsEnumerable().GetEnumerator());
        var attributes = Substitute.For<IInstancesOf<IAuthorizationAttributeEvaluator>>();
        attributes.GetEnumerator().Returns(_ => new IAuthorizationAttributeEvaluator[] { new AuthorizationAttributeEvaluator(), new AspNetAuthorizationAttributeEvaluator() }.AsEnumerable().GetEnumerator());

        var actions = Substitute.For<IActionDescriptorCollectionProvider>();
        actions.ActionDescriptors.Returns(new ActionDescriptorCollection([ActionFor(nameof(DocumentsController.Rename)), ActionFor(nameof(DocumentsController.All))], 1));
        var services = new ServiceCollection().AddSingleton(actions).BuildServiceProvider();

        _result = [.. new ControllerCommandAuthorizationSource().OperationsFrom(services, new AuthorizationDeclarations(anonymous, attributes))];
    }

    [Fact] void should_describe_only_the_command() => _result.Select(operation => operation.Name).ShouldEqual([$"{typeof(DocumentsController).FullName}.{nameof(DocumentsController.Rename)}"]);
    [Fact] void should_describe_it_as_a_command() => _result[0].Kind.ShouldEqual(OperationAuthorization.CommandKind);
    [Fact] void should_name_the_roles_of_the_action() => _result[0].Roles.ShouldEqual<string>(["Editor"]);

    static ControllerActionDescriptor ActionFor(string method) => new()
    {
        ActionName = method,
        ControllerName = nameof(DocumentsController),
        ControllerTypeInfo = typeof(DocumentsController).GetTypeInfo(),
        MethodInfo = typeof(DocumentsController).GetMethod(method)!
    };

    public class DocumentsController : ControllerBase
    {
        [HttpPost("rename")]
        [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Editor")]
        public void Rename()
        {
        }

        [HttpGet]
        public IEnumerable<string> All() => [];
    }
}
