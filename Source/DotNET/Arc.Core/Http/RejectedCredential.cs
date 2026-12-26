// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;

namespace Cratis.Arc.Http;

/// <summary>Preserves the distinction between missing and rejected credentials through request admission.</summary>
internal static class RejectedCredential
{
    static readonly object _itemKey = new();
    static readonly object _deferredCheckKey = new();
    static readonly object _checkFailureKey = new();

    /// <summary>Records a rejection without changing the selected principal.</summary>
    /// <param name="context">The request context.</param>
    internal static void Mark(IHttpRequestContext context) => context.Items[_itemKey] = true;

    /// <summary>Defers checks of handlers that do not authenticate the anonymous hub transport.</summary>
    /// <param name="context">The transport request.</param>
    /// <param name="check">The credential check, performed at most once for protected operations on the request.</param>
    internal static void DeferCheck(IHttpRequestContext context, Func<Task<bool>> check) =>
        context.Items[_deferredCheckKey] = new Lazy<Task<bool>>(check);

    /// <summary>Records that the check could not be completed, so the operation must be refused in its own response format.</summary>
    /// <param name="context">The request context.</param>
    /// <param name="exception">The failure that prevented the check.</param>
    internal static void MarkCheckFailed(IHttpRequestContext context, Exception exception) => context.Items[_checkFailureKey] = exception;

    /// <summary>Gets the failure that prevented the credential check, if any.</summary>
    /// <param name="context">The request context.</param>
    /// <returns>The failure, or <see langword="null"/> when the check completed.</returns>
    internal static Exception? CheckFailure(IHttpRequestContext context) =>
        context.Items?.TryGetValue(_checkFailureKey, out var failure) == true ? failure as Exception : null;

    /// <summary>Checks the request for a credential rejection relevant to the operation.</summary>
    /// <param name="context">The request context.</param>
    /// <param name="target">The operation under admission.</param>
    /// <param name="hostPolicyOnly">Whether only the host's policy requires authorization.</param>
    /// <param name="cancellationToken">The cancellation token for the check.</param>
    /// <returns>Whether an applicable credential was rejected.</returns>
    internal static Task<bool> IsPresent(IHttpRequestContext context, MemberInfo target, bool hostPolicyOnly, CancellationToken cancellationToken) =>
        context is ICheckRejectedCredential host
            ? host.HasRejectedCredential(target, hostPolicyOnly, cancellationToken)
            : IsMarked(context)
                ? Task.FromResult(true)
                : CheckDeferred(context, cancellationToken);

    /// <summary>Checks whether standalone authentication recorded a rejection.</summary>
    /// <param name="context">The request context.</param>
    /// <returns>Whether a rejection was recorded.</returns>
    internal static bool IsMarked(IHttpRequestContext context) => context.Items?.ContainsKey(_itemKey) == true;

    /// <summary>Distinguishes a failed authentication attempt from request cancellation or an unrecoverable fault.</summary>
    /// <param name="exception">The exception from the authentication attempt.</param>
    /// <returns>Whether to refuse the request instead of propagating the exception.</returns>
    internal static bool CanRefuse(Exception exception) => exception is not (OperationCanceledException or
        OutOfMemoryException or StackOverflowException or AccessViolationException or AppDomainUnloadedException or
        BadImageFormatException or CannotUnloadAppDomainException or InvalidProgramException);

    static Task<bool> CheckDeferred(IHttpRequestContext context, CancellationToken cancellationToken) =>
        context.Items?.TryGetValue(_deferredCheckKey, out var deferred) == true && deferred is Lazy<Task<bool>> check
            ? check.Value.WaitAsync(cancellationToken)
            : Task.FromResult(false);
}
