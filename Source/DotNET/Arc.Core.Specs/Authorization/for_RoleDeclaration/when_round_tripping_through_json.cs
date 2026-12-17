// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Arc.Authorization.for_RoleDeclaration;

/// <summary>
/// A declaration reads back from the JSON it writes, and from 25.66 JSON without the system owner value, although it has more
/// than one public constructor.
/// </summary>
public class when_round_tripping_through_json : Specification
{
    static readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web);
    readonly RoleDeclaration _declaration = new("Owner", "Owns the solution", ["Approver"], OperatorOnly: true, SystemOwner: true);
    RoleDeclaration? _read;
    RoleDeclaration? _older;
    RoleDeclaration? _empty;

    void Because()
    {
        _read = JsonSerializer.Deserialize<RoleDeclaration>(JsonSerializer.Serialize(_declaration, _options), _options);
        _older = JsonSerializer.Deserialize<RoleDeclaration>("""{"name":"Approver","description":"","carries":["Reader"],"operatorOnly":true}""", _options);
        _empty = JsonSerializer.Deserialize<RoleDeclaration>("{}");
    }

    [Fact] void should_read_back_the_same_declaration() => _read.ShouldEqual(_declaration);
    [Fact] void should_read_a_25_66_declaration() => _older.ShouldEqual(new RoleDeclaration("Approver", string.Empty, ["Reader"], true));
    [Fact] void should_read_an_empty_object_with_no_carried_roles() => _empty!.Carries.ShouldBeEmpty();
}
