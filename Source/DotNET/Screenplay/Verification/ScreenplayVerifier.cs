// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.Verification;

/// <summary>
/// Represents an implementation of <see cref="IScreenplayVerifier"/>.
/// </summary>
/// <param name="compiler">The <see cref="IScreenplayCompiler"/> the printed document is read back with.</param>
/// <remarks>
/// The compiler used is the one the language ships, not a second reading of the grammar written here. Anything
/// less would prove that the document satisfies this package rather than that it satisfies Screenplay, which is
/// the only claim worth making.
/// </remarks>
public class ScreenplayVerifier(IScreenplayCompiler compiler) : IScreenplayVerifier
{
    /// <summary>The synthetic filename used to bind a generated document.</summary>
    internal const string DocumentPath = "application.play";

    /// <summary>
    /// Initializes a new instance of the <see cref="ScreenplayVerifier"/> class using the compiler the language ships.
    /// </summary>
    public ScreenplayVerifier()
        : this(new ScreenplayCompiler())
    {
    }

    /// <inheritdoc/>
    public ScreenplayVerification Verify(string source)
    {
        var verification = VerifySyntax(source);

        if (!verification.Compiles || verification.Application is null)
        {
            return verification;
        }

        const string ApplicationName = "Generated";
        const string Key = "application";
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create(ApplicationName));
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument(Key), Key, DocumentPath, source);
        var bound = new SemanticModelCompiler().Compile(ApplicationName, SemanticDocumentSet.Create([document], catalog));

        return verification with { BindingDiagnostics = [.. bound.Diagnostics] };
    }

    /// <inheritdoc/>
    public ScreenplayVerification VerifySyntax(string source)
    {
        var compilation = compiler.Compile(source);

        return new(source, compilation.Value, [.. compilation.Diagnostics]);
    }
}
