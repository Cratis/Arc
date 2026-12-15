// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries.ModelBound;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Cratis.Arc.Queries.ControllerBased;

/// <summary>
/// Rejects caller-identity parameters during MVC action discovery because MVC does not supply their values.
/// </summary>
internal sealed class RejectCallerIdentityOnControllerActions : IApplicationModelConvention
{
    /// <inheritdoc/>
    public void Apply(ApplicationModel application)
    {
        foreach (var action in application.Controllers.SelectMany(controller => controller.Actions))
        {
            var parameter = action.Parameters.FirstOrDefault(parameter => parameter.ParameterInfo.IsDefined(typeof(CallerIdentityAttribute), inherit: true));
            if (parameter is not null)
            {
                throw new InvalidOperationException(
                    $"Parameter '{parameter.ParameterName}' of controller action '{action.ActionMethod.DeclaringType}.{action.ActionMethod.Name}' is marked [CallerIdentity]. [CallerIdentity] is only supported on model-bound queries.");
            }
        }
    }
}
