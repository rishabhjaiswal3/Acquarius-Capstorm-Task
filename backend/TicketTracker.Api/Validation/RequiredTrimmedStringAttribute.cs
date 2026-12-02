using System.ComponentModel.DataAnnotations;

namespace TicketTracker.Api.Validation;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class RequiredTrimmedStringAttribute : ValidationAttribute
{
    public int MaxLength { get; }

    public RequiredTrimmedStringAttribute(int maxLength)
    {
        MaxLength = maxLength;
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var name = validationContext.DisplayName;
        var members = validationContext.MemberName is null ? null : new[] { validationContext.MemberName };

        if (value is not string text || string.IsNullOrWhiteSpace(text))
        {
            return new ValidationResult($"{name} is required.", members);
        }

        if (text.Trim().Length > MaxLength)
        {
            return new ValidationResult($"{name} must be at most {MaxLength} characters.", members);
        }

        return ValidationResult.Success;
    }
}
