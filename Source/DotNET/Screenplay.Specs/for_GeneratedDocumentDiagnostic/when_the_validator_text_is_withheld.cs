// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Verification;
using Cratis.Screenplay.Diagnostics;

namespace Cratis.Arc.Screenplay.for_GeneratedDocumentDiagnostic;

public abstract class when_the_validator_text_is_withheld(string source, SourceLocation? location) : Specification
{
    const string Code = "PLAY0001";
    const string Fixture = "synthetic-fixture";

    Diagnostic _diagnostic;
    string? _detail;

    void Establish() => _diagnostic = Diagnostic.Error(Code, $"Unexpected '{Fixture}'.", location!);

    void Because() => _detail = GeneratedDocumentDiagnostic.WithheldText(source, _diagnostic);

    [Fact] public void should_keep_the_validator_code() => _detail.ShouldContain(Code);
    [Fact] public void should_not_repeat_the_fixture() => _detail.ShouldNotContain(Fixture);

    public class inside_a_specification_with_crlf()
        : when_the_validator_text_is_withheld("slice StateChange Registration\r\n  specification Registering\r\n    then Done\r\n", new(3, 5));

    public class inside_an_unclosed_fence()
        : when_the_validator_text_is_withheld("slice StateChange Registration\n  description\n    ```text\n    unfinished", new(4, 5));

    public class without_a_location() : when_the_validator_text_is_withheld("domain Library", null);

    public class beyond_the_document() : when_the_validator_text_is_withheld("domain Library", new(2, 1));
}
