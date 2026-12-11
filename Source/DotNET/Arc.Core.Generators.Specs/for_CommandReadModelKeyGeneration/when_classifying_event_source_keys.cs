// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Generators.Specs.for_ModelGraphWalkerGenerator;

namespace Cratis.Arc.Generators.Specs.for_CommandReadModelKeyGeneration;

public class when_classifying_event_source_keys : Specification
{
    const string Models = """
        namespace Cratis.Chronicle.Keys
        {
            [System.AttributeUsage(System.AttributeTargets.Property | System.AttributeTargets.Parameter)]
            public sealed class KeyAttribute : System.Attribute { }
        }
        namespace Cratis.Chronicle.Events
        {
            public class EventSourceId { }
            public class EventSourceId<T> { }
            public interface ICanProvideEventSourceId { }
        }
        namespace Targets
        {
            public class AccountId : Cratis.Chronicle.Events.EventSourceId<AccountId> { }
            public class DerivedId : Cratis.Chronicle.Events.EventSourceId { }
            public class Base
            {
                [Cratis.Chronicle.Keys.Key]
                public string Inherited { get; set; } = "target";
            }
            [Cratis.Arc.Commands.ModelBound.Command]
            public class Change : Base
            {
                public Change([Cratis.Chronicle.Keys.Key] string Constructor) => this.Constructor = Constructor;
                public string Constructor { get; }
                [Cratis.Chronicle.Keys.Key]
                public string Property { get; set; } = "target";
                public Cratis.Chronicle.Events.EventSourceId Direct { get; set; } = new();
                public Cratis.Chronicle.Events.EventSourceId<AccountId> Generic { get; set; } = new();
                public AccountId Account { get; set; } = new();
                public DerivedId Derived { get; set; } = new();
                public string? Optional { get; set; }
            }
            [Cratis.Arc.Commands.ModelBound.Command]
            public class Convention
            {
                public Cratis.Chronicle.Events.EventSourceId First { get; set; } = new();
                public AccountId Second { get; set; } = new();
            }
            [Cratis.Arc.Commands.ModelBound.Command]
            public class HiddenKeys
            {
                [Cratis.Chronicle.Keys.Key]
                public string Private { private get; set; } = "target";
                [Cratis.Chronicle.Keys.Key]
                public static string Static { get; set; } = "target";
                public AccountId Account { get; set; } = new();
            }
            [Cratis.Arc.Commands.ModelBound.Command]
            public class TypedFirst
            {
                public AccountId Account { get; set; } = new();
                [Cratis.Chronicle.Keys.Key]
                public string Request { get; set; } = "target";
                public DerivedId Later { get; set; } = new();
            }
            [Cratis.Arc.Commands.ModelBound.Command]
            public class Provided : Cratis.Chronicle.Events.ICanProvideEventSourceId
            {
                [Cratis.Chronicle.Keys.Key]
                public string Request { get; set; } = "target";
                public AccountId Account { get; set; } = new();
            }
        }
        """;

    Dictionary<string, bool?> _classification;
    Dictionary<string, bool?> _convention;
    Dictionary<string, bool?> _provided;
    Dictionary<string, bool?> _typedFirst;
    Dictionary<string, bool?> _hidden;

    static Dictionary<string, bool?> Classify(System.Reflection.Assembly assembly, string type)
    {
        var registered = (Array)CommandKeyCompilation.Registered(assembly, "Commands")[assembly.GetType(type)!]!;
        return registered.Cast<object>().ToDictionary(
            property => (string)property.GetType().GetProperty("Name")!.GetValue(property)!,
            property => (bool?)property.GetType().GetProperty("IsEventSourceKey")!.GetValue(property));
    }

    void Because()
    {
        var (_, diagnostics, output) = CommandKeyCompilation.Compile("ClassifiedTargets", Models);
        diagnostics.ShouldBeEmpty();
        var assembly = ModelGraphWalkerCompilation.Load(output);
        _classification = Classify(assembly, "Targets.Change");
        _convention = Classify(assembly, "Targets.Convention");
        _provided = Classify(assembly, "Targets.Provided");
        _typedFirst = Classify(assembly, "Targets.TypedFirst");
        _hidden = Classify(assembly, "Targets.HiddenKeys");
    }

    [Fact] void should_classify_property_keys() => _classification["Property"].ShouldEqual(true);
    [Fact] void should_classify_matching_constructor_keys() => _classification["Constructor"].ShouldEqual(true);
    [Fact] void should_classify_inherited_keys() => _classification["Inherited"].ShouldEqual(true);
    [Fact] void should_not_classify_typed_ids_beside_explicit_keys() => new[] { "Direct", "Generic", "Account", "Derived" }.All(name => _classification[name] == false).ShouldBeTrue();
    [Fact] void should_classify_first_typed_property_by_convention() => _convention["First"].ShouldEqual(true);
    [Fact] void should_not_classify_later_typed_properties_by_convention() => _convention["Second"].ShouldEqual(false);
    [Fact] void should_keep_a_typed_property_declared_before_an_explicit_key_as_the_source() => _typedFirst["Account"].ShouldEqual(true);
    [Fact] void should_keep_the_explicit_key_after_a_typed_property() => _typedFirst["Request"].ShouldEqual(true);
    [Fact] void should_not_classify_typed_properties_after_the_selected_one() => _typedFirst["Later"].ShouldEqual(false);
    [Fact] void should_not_classify_later_ids_when_a_hidden_key_is_the_runtime_source() => _hidden["Account"].ShouldEqual(false);
    [Fact] void should_not_classify_keys_of_self_providing_commands() => _provided["Request"].ShouldEqual(false);
    [Fact] void should_not_classify_typed_properties_of_self_providing_commands() => _provided["Account"].ShouldEqual(false);
    [Fact] void should_allow_absence_for_non_target_keys() => _classification["Optional"].ShouldEqual(false);
}
