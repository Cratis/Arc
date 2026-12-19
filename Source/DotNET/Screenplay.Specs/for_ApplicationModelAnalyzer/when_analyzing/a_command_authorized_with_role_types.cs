// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis;
using Cratis.Arc.Screenplay.Model;

namespace Cratis.Arc.Screenplay.for_ApplicationModelAnalyzer.when_analyzing;

/// <summary>
/// A role can be named by its type, so a typo is a compile error. The analysis reads the name the type stands for.
/// </summary>
public class a_command_authorized_with_role_types : Specification
{
    const string Source = """
        using Cratis.Arc.Authorization;
        using Cratis.Arc.Commands.ModelBound;

        namespace Library.Inventory.Adding;

        public class Librarian : Role;

        [Role(Name = "archivist")]
        public class Archivist : Role;

        public class Curator : Role;

        [Command]
        [Roles<Librarian>]
        public record AddBookByRoleType(string Title)
        {
            public void Handle()
            {
            }
        }

        [Command]
        [Roles<Librarian, Archivist>]
        public record AddBookByEitherRoleType(string Title)
        {
            public void Handle()
            {
            }
        }

        [Command]
        [Roles<Librarian>(Roles = "Editor")]
        public record AddBookByNamedRole(string Title)
        {
            public void Handle() { }
        }

        [Command]
        [Roles<Librarian>(Roles = "")]
        public record AddBookWithNoRoles(string Title)
        {
            public void Handle() { }
        }

        [Command]
        [Roles<Librarian, Archivist, Curator>(Roles = "Editor")]
        public record AddBookByNamedRoleInsteadOfThreeRoleTypes(string Title)
        {
            public void Handle() { }
        }
        """;

    ApplicationModelAnalysis _analysis;

    void Establish() => _analysis = Analyzed.Source(Source);

    CommandModel Command(string name) => _analysis.Slice().Commands.First(_ => _.Name == name);

    [Fact] void should_compile_the_source_it_analyzed() => Analyzed.ErrorsIn(("Library/Feature/Slice/Slice.cs", Source)).ShouldBeEmpty();
    [Fact] void should_read_the_name_of_the_type() => Command("AddBookByRoleType").Authorization!.Roles.ShouldContainOnly(["Librarian"]);
    [Fact] void should_read_every_role_and_the_name_one_pins() => Command("AddBookByEitherRoleType").Authorization!.Roles.ShouldContainOnly(["Librarian", "archivist"]);
    [Fact] void should_report_nothing() => _analysis.Diagnostics.ShouldBeEmpty();

    [Theory]
    [InlineData("AddBookByNamedRole", "Editor")]
    [InlineData("AddBookWithNoRoles", "")]
    [InlineData("AddBookByNamedRoleInsteadOfThreeRoleTypes", "Editor")]
    void should_advertise_only_the_explicitly_named_roles(string command, string namedRoles)
    {
        var authorization = Command(command).Authorization!;
        authorization.RequiresAuthentication.ShouldBeTrue();
        authorization.Roles.ShouldContainOnly(namedRoles.Split(',', StringSplitOptions.RemoveEmptyEntries));
    }
}
