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

    [Fact]
    void should_not_let_a_key_with_a_private_getter_hide_the_real_source_from_later_ids()
    {
        Configure(new PrivateGetterKey { Request = "request", Consultant = new ConsultantId(Guid.Empty) });

        Resolve(typeof(PrivateGetterKey), nameof(PrivateGetterKey.ConsultantModel)).ShouldBeNull();
    }

    [Fact]
    void should_not_let_a_static_key_hide_the_real_source_from_later_ids()
    {
        Configure(new StaticKey { Consultant = new ConsultantId(Guid.Empty) });

        Resolve(typeof(StaticKey), nameof(StaticKey.ConsultantModel)).ShouldBeNull();
    }

    [Fact]
    void should_not_treat_a_key_as_the_source_when_the_command_provides_its_own()
    {
        Configure(new ProvidedWithKey(string.Empty));

        Resolve(typeof(ProvidedWithKey), nameof(ProvidedWithKey.RequestModel)).ShouldBeNull();
    }

    [Fact]
    void should_treat_an_inherited_not_set_concept_as_absent()
    {
        Configure(new Inherited(new InheritedDerived(new Guid(0xFFFFFFFF, 0xFFFF, 0xFFFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF))));

        Resolve(typeof(Inherited), nameof(Inherited.Optional)).ShouldBeNull();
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

    public class PrivateGetterKey
    {
        [Cratis.Chronicle.Keys.Key]
#pragma warning disable CA1044
        public string Request { private get; set; } = string.Empty;
#pragma warning restore CA1044

        public ConsultantId? Consultant { get; set; }

        public void ConsultantModel([LookUpBy(nameof(Consultant))] Model? model) { }
    }

    public class StaticKey
    {
        [Cratis.Chronicle.Keys.Key]
        public static string Request { get; set; } = "request";

        public ConsultantId? Consultant { get; set; }

        public void ConsultantModel([LookUpBy(nameof(Consultant))] Model? model) { }
    }

    public record ProvidedWithKey([property: Cratis.Chronicle.Keys.Key] string RequestId) : ICanProvideEventSourceId
    {
        public EventSourceId GetEventSourceId() => EventSourceId.Unspecified;
        public void RequestModel([LookUpBy(nameof(RequestId))] Model? model) { }
    }

    public record InheritedBase(Guid Value) : ConceptAs<Guid>(Value)
    {
        public static readonly InheritedDerived NotSet = new(new Guid(0xFFFFFFFF, 0xFFFF, 0xFFFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF));
    }

    public record InheritedDerived(Guid Value) : InheritedBase(Value);

    public record Inherited(InheritedDerived? Id)
    {
        public void Optional([LookUpBy(nameof(Id))] Model? model) { }
    }

    public record Model(string Id);
}
