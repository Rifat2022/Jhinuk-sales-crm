using System.Text.RegularExpressions;

namespace Jhinuk.WebApi.Infrastructure;

/// <summary>Turns [controller] tokens into kebab-case URLs, e.g. PurchaseOrders becomes purchase-orders.</summary>
public sealed partial class KebabCaseParameterTransformer : IOutboundParameterTransformer
{
    public string? TransformOutbound(object? value) =>
        value is null ? null : UpperBoundary().Replace(value.ToString()!, "$1-$2").ToLowerInvariant();

    [GeneratedRegex("([a-z0-9])([A-Z])")]
    private static partial Regex UpperBoundary();
}
