// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Events;
using Cratis.Concepts;

namespace Cratis.Arc.Chronicle.ReadModels.for_CommandReadModelLookup;

[PerFactSpecificationLifecycle]
public class when_event_source_typed_keys_are_not_the_command_source : given.a_lookup
{
    [Fact]
    void should_allow_an_absent_event_source_id_next_to_an_explicit_key()
    {
        Configure(new Explicit("request", new OrganizationNumber(string.Empty)));

        Resolve(typeof(Explicit), nameof(Explicit.OrganizationModel)).ShouldBeNull();
    }

    [Fact]
    void should_allow_an_absent_optional_event_source_id_when_the_command_provides_its_own()
    {
        Configure(new Provided(new ConsultantId(Guid.Empty)));

        Resolve(typeof(Provided), nameof(Provided.ConsultantModel)).ShouldBeNull();
    }

    [Fact]
    void should_treat_an_empty_concept_guid_as_absent()
    {
        Configure(new Concept(new Identifier(Guid.Empty)));

        Resolve(typeof(Concept), nameof(Concept.Optional)).ShouldBeNull();
    }

    [Fact]
    void should_treat_a_not_set_concept_as_absent()
    {
        Configure(new Concept(Identifier.NotSet));

        Resolve(typeof(Concept), nameof(Concept.Optional)).ShouldBeNull();
    }

    [Fact]
    void should_still_refuse_a_blank_explicit_key()
    {
        Configure(new Explicit(string.Empty, new OrganizationNumber("org")));

        Catch.Exception(() => Resolve(typeof(Explicit), nameof(Explicit.RequestModel))).ShouldBeOfExactType<ProtectedReadModelDoesNotExist>();
    }

    [Fact]
    void should_still_refuse_a_blank_conventional_event_source()
    {
        Configure(new Conventional(new OrganizationNumber(string.Empty)));

        Catch.Exception(() => Resolve(typeof(Conventional), nameof(Conventional.OrganizationModel))).ShouldBeOfExactType<ProtectedReadModelDoesNotExist>();
    }

    [Fact]
    void should_still_refuse_a_blank_typed_source_declared_before_an_explicit_key()
    {
        Configure(new TypedFirst(new OrganizationNumber(string.Empty), "request", new ConsultantId(Guid.Empty)));

        Catch.Exception(() => Resolve(typeof(TypedFirst), nameof(TypedFirst.OrganizationModel))).ShouldBeOfExactType<ProtectedReadModelDoesNotExist>();
    }

    [Fact]
    void should_allow_a_blank_typed_id_after_the_selected_source()
    {
        Configure(new TypedFirst(new OrganizationNumber("org"), "request", new ConsultantId(Guid.Empty)));

        Resolve(typeof(TypedFirst), nameof(TypedFirst.ConsultantModel)).ShouldBeNull();
    }

    object? Resolve(Type command, string method) => CommandReadModelLookup.Resolve(
        _context,
        command.GetMethod(method)!.GetParameters()[0],
        ReadProtectionMode.On,
        ProtectedKeyTraversalForSpecs.Create(),
        out _);

    public record OrganizationNumber(string Value) : EventSourceId<string>(Value);

    public record ConsultantId(Guid Value) : EventSourceId<Guid>(Value);

    public record Identifier(Guid Value) : ConceptAs<Guid>(Value)
    {
        public static readonly Identifier NotSet = new(new Guid(0xFFFFFFFF, 0xFFFF, 0xFFFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF));
    }

    public record Explicit([property: Cratis.Chronicle.Keys.Key] string RequestId, OrganizationNumber Organization)
    {
        public void RequestModel([LookUpBy(nameof(RequestId))] Model? model) { }
        public void OrganizationModel([LookUpBy(nameof(Organization))] Model? model) { }
    }

    public record TypedFirst(OrganizationNumber Organization, [property: Cratis.Chronicle.Keys.Key] string RequestId, ConsultantId? Consultant)
    {
        public void OrganizationModel([LookUpBy(nameof(Organization))] Model? model) { }
        public void ConsultantModel([LookUpBy(nameof(Consultant))] Model? model) { }
    }

    public record Conventional(OrganizationNumber Organization)
    {
        public void OrganizationModel([LookUpBy(nameof(Organization))] Model? model) { }
    }

    public record Provided(ConsultantId Consultant) : ICanProvideEventSourceId
    {
        public EventSourceId GetEventSourceId() => EventSourceId.Unspecified;
        public void ConsultantModel([LookUpBy(nameof(Consultant))] Model? model) { }
    }

    public record Concept(Identifier? Id)
    {
        public void Optional([LookUpBy(nameof(Id))] Model? model) { }
    }

    public record Model(string Id);
}
