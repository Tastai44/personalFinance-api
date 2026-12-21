using FluentValidation;

namespace PersonalFinance.API.Validators;

/// <summary>Rules shared by several validators, so they cannot drift apart.</summary>
public static class CommonRules
{
    // Length beats forced symbols (current NIST guidance). The maximum stops someone
    // sending megabytes of "password" for the server to hash.
    public static IRuleBuilderOptions<T, string> ValidNewPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MinimumLength(8).MaximumLength(128);

    public static IRuleBuilderOptions<T, string> CurrencyCode<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .Matches("^[A-Z]{3}$")
            .WithMessage("Currency must be a three-letter ISO 4217 code in upper case, for example AUD.");

    /// <summary>Optional: null passes, anything else must look like #1A2B3C.</summary>
    public static IRuleBuilderOptions<T, string?> HexColor<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Matches("^#[0-9A-Fa-f]{6}$")
            .WithMessage("Color must be a hex value such as #1A2B3C.");
}
