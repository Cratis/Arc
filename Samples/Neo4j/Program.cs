// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc;

var builder = WebApplication.CreateBuilder(args);
// This sample demonstrates graph views without a sign-in flow.
builder.AddCratisArc(options => options.RequireAuthenticationByDefault = false, configureBuilder: arc => arc.WithNeo4j().WithNeo4jGraphViews());

var app = builder.Build();
app.UseCratisArc();
await app.RunAsync();
