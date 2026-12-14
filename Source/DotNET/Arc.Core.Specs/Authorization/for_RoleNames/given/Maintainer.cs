// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization.for_RoleNames.given;

[Role(Name = "workspace-maintainer", Description = "Runs the workspace", OperatorOnly = true)]
[Carries("cratis-identity:access-administrator")]
[Carries<Reader>]
public class Maintainer : Role;
