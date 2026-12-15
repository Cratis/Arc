// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Emission.Naming;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.Analysis.Screens;

/// <summary>
/// Withholds toolbar items that open a declared screen as a dialog when the requested executable version predates them
/// or when the parameters they bind are not the keys the target screen's emitted data is read by.
/// </summary>
internal static class ScreenDialogVersionAdmission
{
    /// <summary>
    /// Admits screen dialog items under the requested executable version.
    /// </summary>
    /// <param name="model">The application model.</param>
    /// <param name="cap">The requested executable version cap.</param>
    /// <param name="diagnostics">The diagnostic collector.</param>
    /// <returns>The model, with the screen dialog items that cannot be written withheld.</returns>
    internal static ApplicationModel Apply(ApplicationModel model, SemanticVersion? cap, ScreenplayDiagnostics diagnostics)
    {
        var admitsDialogs = cap is not { } version || version.IsAtLeast(SemanticVersion.V84);
        var targets = new Dictionary<string, ScreenModel>(StringComparer.Ordinal);
        foreach (var slice in model.Slices)
        {
            foreach (var screen in slice.Screens)
            {
                targets.TryAdd($"{slice.Namespace}\0{screen.Name}", screen);
            }
        }

        var naming = new ScreenplayNaming();

        string? Refusal(ScreenDialogModel dialog, string location)
        {
            if (!admitsDialogs)
            {
                return "a toolbar item can only open a dialog template below executable model version 84, so no item is written";
            }

            var dot = dialog.Screen.LastIndexOf('.');
            var key = dot < 0 ? $"{location}\0{dialog.Screen}" : $"{dialog.Screen[..dot]}\0{dialog.Screen[(dot + 1)..]}";
            if (!targets.TryGetValue(key, out var target))
            {
                return "the screen it opens is not part of the document, so no item is written";
            }

            var keys = target.Data.Select(_ => _.By).OfType<string>().Select(naming.ToPropertyName).ToHashSet(StringComparer.Ordinal);
            return keys.SetEquals(dialog.Parameters.Keys) ? null : "the keys that screen's data is read by in the document are not the ones it binds, so no item is written";
        }

        return model with
        {
            Slices = model.Slices.Select(slice => slice with
            {
                Screens = slice.Screens.Select(screen => screen with
                {
                    Toolbars = screen.Toolbars.Select(toolbar => toolbar with { Items = Admit(toolbar.Items, screen.Name, slice.Namespace, Refusal, diagnostics) })
                        .Where(toolbar => toolbar.Items.Any()).ToList()
                }).ToList()
            }).ToList()
        };
    }

    static List<ScreenToolbarItemModel> Admit(IEnumerable<ScreenToolbarItemModel> items, string screen, string location, Func<ScreenDialogModel, string, string?> refusal, ScreenplayDiagnostics diagnostics)
    {
        var admitted = new List<ScreenToolbarItemModel>();
        foreach (var item in items)
        {
            var reason = item.Dialog is null ? null : refusal(item.Dialog, location);
            if (item.Dialog is null || reason is null)
            {
                admitted.Add(item);
                continue;
            }

            diagnostics.Information(
                ScreenplayDiagnosticCodes.ScreenCompositionNotRepresentable,
                $"The screen '{screen}' opens {item.Dialog.Screen} as a dialog; {reason}",
                location);
        }

        return admitted;
    }
}
