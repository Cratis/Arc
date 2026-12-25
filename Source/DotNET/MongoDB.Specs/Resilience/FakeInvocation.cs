// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Castle.DynamicProxy;

namespace Cratis.Arc.MongoDB.Resilience;

/// <summary>
/// Represents a hand-written <see cref="IInvocation"/> that keeps the return value an interceptor assigns.
/// </summary>
/// <param name="target">The object the intercepted method is called on.</param>
/// <param name="method">The name of the intercepted method on <paramref name="target"/>.</param>
public class FakeInvocation(object target, string method) : IInvocation
{
#pragma warning disable CA1819 // IInvocation declares these properties as arrays
    /// <inheritdoc/>
    public object?[] Arguments { get; set; } = [];

    /// <inheritdoc/>
    public Type[] GenericArguments => [];
#pragma warning restore CA1819

    /// <inheritdoc/>
    public object InvocationTarget => target;

    /// <inheritdoc/>
    public MethodInfo Method { get; } = target.GetType().GetMethod(method)!;

    /// <inheritdoc/>
    public MethodInfo MethodInvocationTarget => Method;

    /// <inheritdoc/>
    public object Proxy => target;

    /// <inheritdoc/>
    public object? ReturnValue { get; set; }

    /// <inheritdoc/>
    public Type TargetType => target.GetType();

    /// <inheritdoc/>
    public IInvocationProceedInfo CaptureProceedInfo() => throw new NotSupportedException();

    /// <inheritdoc/>
    public object? GetArgumentValue(int index) => Arguments[index];

    /// <inheritdoc/>
    public MethodInfo GetConcreteMethod() => Method;

    /// <inheritdoc/>
    public MethodInfo GetConcreteMethodInvocationTarget() => Method;

    /// <inheritdoc/>
    public void Proceed() => ReturnValue = Method.Invoke(target, Arguments);

    /// <inheritdoc/>
    public void SetArgumentValue(int index, object? value) => Arguments[index] = value;
}
