// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Http;

/// <summary>
/// Log messages for <see cref="GeneratedProxyRoutes"/>.
/// </summary>
internal static partial class GeneratedProxyRoutesLogMessages
{
    [LoggerMessage(LogLevel.Warning, "{Kind} proxies generated from {Assembly} can call URLs this host does not map: {BuildProperty} is '{GeneratedValue}' in the build, but {Option} is '{HostedValue}' in this host. Change one to match the other")]
    internal static partial void ProxyRouteSettingDiffers(this ILogger logger, string kind, string assembly, string buildProperty, string generatedValue, string option, string hostedValue);
}
