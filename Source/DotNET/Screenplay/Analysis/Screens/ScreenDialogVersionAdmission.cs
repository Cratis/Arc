// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.Analysis.Screens;

/// <summary>
/// Withholds toolbar items that open a declared screen as a dialog when the requested executable version predates them.
/// </summary>
internal static class ScreenDialogVersionAdmission
{
    /// <summary>
    /// Admits screen dialog items under the requested executable version.
    /// </summary>
    /// <param name="model">The application model.</param>
    /// <param name="cap">The requested executable version cap.</param>
    /// <param name="diagnostics">The diagnostic collector.</param>
    /// <returns>The model, with screen dialog items withheld below v84.</returns>
    internal static ApplicationModel Apply(ApplicationModel model, SemanticVersion? cap, ScreenplayDiagnostics diagnostics)
    {
        if (cap is not { } version || version.IsAtLeast(SemanticVersion.V84))
        {
            return model;
        }

        return model with
        {
            Slices = model.Slices.Select(slice => slice with
            {
                Screens = slice.Screens.Select(screen => screen with
                {
                    Toolbars = screen.Toolbars.Select(toolbar => toolbar with { Items = Admit(toolbar.Items, screen.Name, slice.Namespace, diagnostics) })
                        .Where(toolbar => toolbar.Items.Any()).ToList()
                }).ToList()
            }).ToList()
        };
    }

    static List<ScreenToolbarItemModel> Admit(IEnumerable<ScreenToolbarItemModel> items, string screen, string location, ScreenplayDiagnostics diagnostics)
    {
        var admitted = new List<ScreenToolbarItemModel>();
        foreach (var item in items)
        {
            if (item.Dialog is null)
            {
                admitted.Add(item);
                continue;
            }

            diagnostics.Information(
                ScreenplayDiagnosticCodes.ScreenCompositionNotRepresentable,
                $"The screen '{screen}' opens {item.Dialog.Screen} as a dialog; a toolbar item can only open a dialog template below executable model version 84, so no item is written",
                location);
        }

        return admitted;
    }
}
