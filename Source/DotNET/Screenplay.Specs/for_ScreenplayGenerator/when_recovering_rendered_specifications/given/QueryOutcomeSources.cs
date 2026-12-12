// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications.given;

static class QueryOutcomeSources
{
    public const string InvalidNumber = "Invoice number is too short";
    public const string InvalidCustomer = "Customer code is too short";
    public const string FilterQuery = "nameof(Invoice.ForCustomer)";
    public const string InvalidFilter = "new QueryArguments { [\"customer\"] = new CustomerCode(\"AB\") }";
    public const string KeyQuery = "nameof(Invoice.GetInvoice)";
    public const string InvalidKey = "new QueryArguments { [\"number\"] = new InvoiceNumber(\"A\") }";
    public const string Accepted = """
        [Fact] void should_accept_the_query() => _result.IsValid.ShouldBeTrue();
        [Fact] void should_return_no_data() => _result.Data.ShouldBeNull();
        """;
    public const string Rejected = """
        [Fact] void should_reject_the_query() => _result.IsValid.ShouldBeFalse();
        [Fact] void should_return_no_data() => _result.Data.ShouldBeNull();
        [Fact] void should_report_validation_failures() => _result.ValidationResults.ShouldNotBeEmpty();
        """;
    public const string EmptyRows = """
        [Fact] void should_accept_the_query() => _result.IsValid.ShouldBeTrue();
        [Fact] void should_return_no_rows() => (_result.Data is IEnumerable<object> rows && !Enumerable.Any(rows)).ShouldBeTrue();
        """;

    public const string Application = """
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading.Tasks;
        using Cratis.Arc.Queries.ModelBound;
        using Cratis.Arc.Validation;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.ReadModels;
        using Cratis.Concepts;
        using FluentValidation;

        namespace Lookup.Billing.Invoices.Lookup;

        public record InvoiceNumber(string Value) : EventSourceId<string>(Value)
        {
            public static implicit operator string(InvoiceNumber value) => value.Value;
        }
        public record CustomerCode(string Value) : ConceptAs<string>(Value);

        public class InvoiceNumberValidator : ConceptValidator<InvoiceNumber>
        {
            public InvoiceNumberValidator() => RuleFor(_ => _.Value).Must(value => value is null || value.Length >= 2m).WithMessage("Invoice number is too short");
        }

        public class CustomerCodeValidator : ConceptValidator<CustomerCode>
        {
            public CustomerCodeValidator() => RuleFor(_ => _.Value).Must(value => value is null || value.Length >= 3m).WithMessage("Customer code is too short");
        }

        [ReadModel]
        public record Invoice(CustomerCode Customer, InvoiceNumber Number)
        {
            public static async Task<Invoice?> GetInvoice(IReadModels readModels, InvoiceNumber number) =>
                await readModels.GetInstanceById<Invoice>((EventSourceId)number);

            public static async Task<IEnumerable<Invoice>> ForCustomer(IReadModels readModels, CustomerCode? customer = null) =>
                Enumerable.Where(await readModels.GetInstances<Invoice>(), instance => customer is null || EqualityComparer<CustomerCode?>.Default.Equals(instance.Customer, customer));

            internal static Task<Invoice?> Helper() => Task.FromResult<Invoice?>(null);
        }
        """;

    public const string QueryTestingApi = """
        using System;
        using System.Threading.Tasks;
        using Cratis.Arc.Queries;
        using Microsoft.Extensions.DependencyInjection;

        namespace Cratis.Arc.Testing.Queries;

        public class QueryScenario<TReadModel> : IDisposable
        {
            public IServiceCollection Services => throw new NotSupportedException();
            public Task<QueryResult> Perform(string methodName, QueryArguments? arguments = null) => throw new NotSupportedException();
            public void Dispose() => throw new NotSupportedException();
        }
        """;

    public static string Scenario(string query, string? args, string assertions, string name = "the_query_is_performed") => $$"""
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading.Tasks;
        using Cratis.Arc.Queries;
        using Cratis.Arc.Testing.Queries;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.ReadModels;
        using Cratis.Specifications;
        using Microsoft.Extensions.DependencyInjection;
        using NSubstitute;
        using Xunit;

        namespace Lookup.Billing.Invoices.Lookup.when_{{name}};

        public class when_{{name}} : Specification, IDisposable
        {
            readonly QueryScenario<Invoice> _scenario = new();
            QueryResult _result = null!;

            void Establish()
            {
                var readModels = Substitute.For<IReadModels>();
                readModels.GetInstanceById<Invoice>(Arg.Any<ReadModelKey>(), Arg.Any<ReadModelSessionId?>()).Returns(Task.FromResult<Invoice>(null!));
                readModels.GetInstances<Invoice>(Arg.Any<EventCount?>()).Returns(Task.FromResult<IEnumerable<Invoice>>([]));
                _scenario.Services.AddSingleton<IReadModels>(readModels);
            }

            async Task Because()
            {
                _result = await _scenario.Perform({{query}}{{(args is null ? "" : $", {args}")}});
            }

            [Fact] void should_be_authorized() => _result.IsAuthorized.ShouldBeTrue();
            [Fact] void should_not_have_exceptions() => _result.HasExceptions.ShouldBeFalse();
            {{assertions}}

            public void Dispose() => _scenario.Dispose();
        }
        """;

    public static (string Path, string Text)[] Sources(string scenario) =>
    [
        ("Library/Testing/QueryScenario.cs", QueryTestingApi),
        ("Library/Billing/Invoices/Lookup/Invoice.cs", Application),
        ("Library/Billing/Invoices/Lookup/when_the_query_is_performed.cs", scenario)
    ];
}
