using System.ComponentModel.DataAnnotations;

namespace Libravoxen.Application.Common.Validation;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class NotEmptyGuidAttribute : ValidationAttribute
{
    public NotEmptyGuidAttribute()
        : base("{0} cannot be empty.")
    {
    }

    public override bool IsValid(object? value) =>
        value is Guid guid && guid != Guid.Empty;
}