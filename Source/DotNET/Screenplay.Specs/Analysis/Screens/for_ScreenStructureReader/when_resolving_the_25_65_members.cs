// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Screenplay.Model;

namespace Cratis.Arc.Screenplay.Analysis.Screens.for_ScreenStructureReader;

/// <summary>
/// Callers compiled against 25.65 and earlier bind to Read without the dialog screen resolver and to MenuScreenDialog
/// without a reason. Removing them breaks those callers when the runtime resolves the method.
/// </summary>
public class when_resolving_the_25_65_members : Specification
{
    static readonly Type[] _readSignature =
    [
        typeof(string),
        typeof(string),
        typeof(string),
        typeof(IReadOnlyCollection<QueryModel>),
        typeof(IReadOnlyCollection<CommandModel>),
        typeof(ScreenProxyReferences),
        typeof(Func<string, ScreenNavigationModel?>)
    ];

    MethodInfo? _read;
    MethodInfo? _menuScreenDialog;

    void Because()
    {
        _read = typeof(ScreenStructureReader).GetMethod(nameof(ScreenStructureReader.Read), BindingFlags.Public | BindingFlags.Instance, _readSignature);
        _menuScreenDialog = typeof(UnreadScreenStructure).GetMethod(nameof(UnreadScreenStructure.MenuScreenDialog), BindingFlags.Public | BindingFlags.Instance, [typeof(string)]);
    }

    [Fact] void should_keep_read_without_the_dialog_screen_resolver() => _read.ShouldNotBeNull();
    [Fact] void should_keep_menu_screen_dialog_without_a_reason() => _menuScreenDialog.ShouldNotBeNull();
}
