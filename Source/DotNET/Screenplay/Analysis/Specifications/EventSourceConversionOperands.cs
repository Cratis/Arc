// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Numerics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Reads the compiler's standard conversions around an event-source conversion operator.
/// </summary>
static class EventSourceConversionOperands
{
    /// <summary>
    /// Finds a nullable conversion or the numeric conversion that supplies an operator's parameter.
    /// </summary>
    /// <param name="expression">The event source.</param>
    /// <param name="model">The semantic model resolving the expression.</param>
    /// <returns>The conversion to validate, or null if there is none.</returns>
    internal static IConversionOperation? Find(ExpressionSyntax expression, SemanticModel model)
    {
        var operation = OperationOf(expression, model);
        while (operation?.Parent is IConversionOperation parent && expression.Span.Contains(parent.Syntax.Span))
        {
            operation = parent;
        }

        // Roslyn distinguishes nullable conversions from numeric ones. Stripping one could recover a different value.
        return NullableOperand(operation) ?? NumericOperatorOperand(operation);
    }

    /// <summary>
    /// Gets the portable numeric value folded by C#, or null when the conversion cannot be restated.
    /// </summary>
    /// <param name="conversion">The conversion to validate.</param>
    /// <returns>The exact converted scalar, or null.</returns>
    internal static object? ExactValue(IConversionOperation conversion) =>
        IsNumeric(conversion) && conversion.ConstantValue is { HasValue: true, Value: { } value } && IsPortable(conversion) && FitsLiteral(value) ? value : null;

    static IConversionOperation? NullableOperand(IOperation? operation) => operation switch
    {
        IConversionOperation conversion when conversion.GetConversion().IsNullable => conversion,
        IConversionOperation conversion => NullableOperand(conversion.Operand),
        IParenthesizedOperation parentheses => NullableOperand(parentheses.Operand),
        _ => null
    };

    static IConversionOperation? NumericOperatorOperand(IOperation? operation)
    {
        IConversionOperation? outerNumeric = null;
        for (; operation is IConversionOperation conversion; operation = conversion.Operand)
        {
            if (OperatorOperand(conversion) is { } operand)
            {
                // If a later numeric conversion was not folded, an earlier constant is not the final value.
                return outerNumeric ?? operand;
            }

            if (IsNumeric(conversion))
            {
                outerNumeric ??= conversion;
            }
        }

        return null;
    }

    static IOperation? OperationOf(ExpressionSyntax expression, SemanticModel model) => model.GetOperation(expression) ?? expression switch
    {
        CheckedExpressionSyntax overflow => OperationOf(overflow.Expression, model),
        ParenthesizedExpressionSyntax parentheses => OperationOf(parentheses.Expression, model),
        PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppress => OperationOf(suppress.Operand, model),
        _ => null
    };

    static IConversionOperation? OperatorOperand(IConversionOperation conversion) =>
        conversion is { Conversion.IsUserDefined: true, Operand: IConversionOperation operand } && IsNumeric(operand) ? operand : null;

    static bool IsNumeric(IConversionOperation operation)
    {
        var conversion = operation.GetConversion();
        return conversion.IsNumeric || conversion.IsEnumeration || conversion.IsConstantExpression;
    }

    /// <summary>
    /// Restricts numbers to values that can be stated through Screenplay's double representation.
    /// </summary>
    /// <param name="value">The converted scalar.</param>
    /// <returns>Whether the number is safe to state.</returns>
    static bool FitsLiteral(object value) => value switch
    {
        long number => number is >= -9_007_199_254_740_991L and <= 9_007_199_254_740_991L,
        ulong number => number <= 9_007_199_254_740_991UL,
        decimal number => number is >= -9_007_199_254_740_991m and <= 9_007_199_254_740_991m && decimal.Truncate(number) == number,
        _ => true
    };

    static bool IsPortable(IConversionOperation conversion) =>
        conversion.Type is { IsNativeIntegerType: false } &&
        (conversion.Operand is not IConversionOperation nested || !IsNumeric(nested) || IsPortable(nested)) &&
        conversion.ConstantValue is { HasValue: true, Value: { } value } && IsDefinedResult(conversion.Operand.ConstantValue, value);

    static bool IsDefinedResult(Optional<object?> operand, object value) => value switch
    {
        float single => float.IsFinite(single),
        double real => double.IsFinite(real),
        sbyte or byte or short or ushort or int or uint or long or ulong or char => IsExactInteger(operand, value),
        _ => true
    };

    static bool IsExactInteger(Optional<object?> operand, object value)
    {
        var floating = operand is { HasValue: true, Value: float or double };
        if (!floating)
        {
            return true;
        }

        // For floating-to-integer overflow, unchecked C# does not promise the compiler's folded result.
        var number = Convert.ToDouble(operand.Value, CultureInfo.InvariantCulture);
        var integer = value is char character ? character : Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        return double.IsFinite(number) && new BigInteger(number) == new BigInteger(integer);
    }
}
