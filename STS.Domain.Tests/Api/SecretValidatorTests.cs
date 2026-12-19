using FluentAssertions;
using Sts.Api.Utils;
using Xunit;

namespace Sts.Domain.Tests.Api;

public sealed class SecretValidatorTests
{
    [Fact]
    public void Validate_Null_Throws()
    {
        var act = () => SecretValidator.Validate(null, "Jwt:Secret", isDevelopment: false, minLength: 32);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Jwt:Secret*");
    }

    [Fact]
    public void Validate_Empty_Throws()
    {
        var act = () => SecretValidator.Validate("", "Jwt:Secret", isDevelopment: false, minLength: 32);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Jwt:Secret*");
    }

    [Fact]
    public void Validate_ContainsChangeMe_Production_Throws()
    {
        var act = () => SecretValidator.Validate(
            "CHANGE_ME_IN_PRODUCTION", "Jwt:Secret", isDevelopment: false, minLength: 32);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Jwt:Secret*")
            .And.Message.Should().NotContain("CHANGE_ME_IN_PRODUCTION");
    }

    [Fact]
    public void Validate_Null_Development_Throws()
    {
        var act = () => SecretValidator.Validate(null, "Jwt:Secret", isDevelopment: true, minLength: 32);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Jwt:Secret*");
    }

    [Fact]
    public void Validate_Empty_Development_Throws()
    {
        var act = () => SecretValidator.Validate("", "Jwt:Secret", isDevelopment: true, minLength: 32);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Jwt:Secret*");
    }

    [Fact]
    public void Validate_ContainsChangeMe_Development_Passes()
    {
        var act = () => SecretValidator.Validate(
            "CHANGE_ME_IN_PRODUCTION", "Jwt:Secret", isDevelopment: true, minLength: 32);
        act.Should().NotThrow();
    }

    [Fact]
    public void Validate_TooShort_Production_Throws()
    {
        var act = () => SecretValidator.Validate(
            "short", "Jwt:Secret", isDevelopment: false, minLength: 32);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Jwt:Secret*");
    }

    [Fact]
    public void Validate_TooShort_Development_Passes()
    {
        var act = () => SecretValidator.Validate(
            "short", "Jwt:Secret", isDevelopment: true, minLength: 32);
        act.Should().NotThrow();
    }

    [Fact]
    public void Validate_ValidSecret_Passes()
    {
        var act = () => SecretValidator.Validate(
            "this-is-a-valid-secret-key-of-at-least-32-bytes", "Jwt:Secret", isDevelopment: false, minLength: 32);
        act.Should().NotThrow();
    }

    [Fact]
    public void Validate_ErrorMessage_DoesNotContainSecretValue()
    {
        var act = () => SecretValidator.Validate(
            "super-secret-value-123456789012345678901234567890", "Admin:Password", isDevelopment: false, minLength: 100);
        act.Should().Throw<InvalidOperationException>()
            .And.Message.Should().NotContain("super-secret-value");
    }
}
