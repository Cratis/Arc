// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay;

/// <summary>
/// Identifies why a recovered declaration did not contribute a generation fact.
/// </summary>
public enum ScreenplayReportOmissionReason
{
    /// <summary>The declaration could not be resolved to a source subject.</summary>
    UnresolvedSubject = 0,

    /// <summary>The specification did not have exactly one certain target that contributes a fact.</summary>
    NoCertainTarget = 1,

    /// <summary>Arc does not contribute facts for this kind of declaration.</summary>
    UnsupportedDeclaration = 2
}
