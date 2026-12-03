using FluentValidation;
using Jhinuk.Application.Common.Interfaces;
using MediatR;

namespace Jhinuk.Application.Auth;

public sealed record LoginCommand(string Login, string Password) : IRequest<AuthResult>;
public sealed record RegisterCommand(string FullName, string? Email, string? Phone, string Password) : IRequest<AuthResult>;
public sealed record RequestOtpCommand(string Phone) : IRequest<OtpChallengeDto>;
public sealed record VerifyOtpCommand(string Phone, string Code, string? FullName) : IRequest<AuthResult>;
public sealed record ExternalLoginCommand(string Provider, string Token) : IRequest<AuthResult>;
public sealed record RefreshTokenCommand(string RefreshToken) : IRequest<AuthResult>;
public sealed record LogoutCommand(string? RefreshToken) : IRequest;
public sealed record ForgotPasswordCommand(string Login) : IRequest<OtpChallengeDto?>;
public sealed record ResetPasswordCommand(string Login, string Token, string NewPassword) : IRequest;
public sealed record ChangePasswordCommand(string? CurrentPassword, string NewPassword) : IRequest;
public sealed record GetMeQuery : IRequest<CurrentUserDto>;
public sealed record GetLoginOptionsQuery : IRequest<SocialLoginOptionsDto>;

public static class ValidationPatterns
{
    /// <summary>Bangladeshi mobile: 01XXXXXXXXX with optional +88 / 88 prefix.</summary>
    public const string BangladeshMobile = @"^(?:\+?88)?01[3-9]\d{8}$";
}

public sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(x => x.Login).NotEmpty().MaximumLength(256).WithName("Email or mobile");
        RuleFor(x => x.Password).NotEmpty();
    }
}

public sealed class RegisterValidator : AbstractValidator<RegisterCommand>
{
    public RegisterValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).Matches(ValidationPatterns.BangladeshMobile).When(x => !string.IsNullOrWhiteSpace(x.Phone))
            .WithMessage("Enter a valid mobile number (e.g. 01712345678).");
        RuleFor(x => x).Must(x => !string.IsNullOrWhiteSpace(x.Email) || !string.IsNullOrWhiteSpace(x.Phone))
            .WithName("email").WithMessage("Enter an email address or a mobile number.");
        RuleFor(x => x.Password).NotEmpty().MinimumLength(6).MaximumLength(128);
    }
}

public sealed class RequestOtpValidator : AbstractValidator<RequestOtpCommand>
{
    public RequestOtpValidator() =>
        RuleFor(x => x.Phone).NotEmpty().Matches(ValidationPatterns.BangladeshMobile).WithMessage("Enter a valid mobile number (e.g. 01712345678).");
}

public sealed class VerifyOtpValidator : AbstractValidator<VerifyOtpCommand>
{
    public VerifyOtpValidator()
    {
        RuleFor(x => x.Phone).NotEmpty().Matches(ValidationPatterns.BangladeshMobile);
        RuleFor(x => x.Code).NotEmpty().Matches(@"^\d{4,8}$").WithMessage("Enter the code we sent you.");
        RuleFor(x => x.FullName).MaximumLength(120);
    }
}

public sealed class ExternalLoginValidator : AbstractValidator<ExternalLoginCommand>
{
    public ExternalLoginValidator()
    {
        RuleFor(x => x.Provider).NotEmpty().Must(p => p is "Google" or "Facebook").WithMessage("Unsupported provider.");
        RuleFor(x => x.Token).NotEmpty().MaximumLength(8000);
    }
}

public sealed class ResetPasswordValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordValidator()
    {
        RuleFor(x => x.Login).NotEmpty();
        RuleFor(x => x.Token).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(6).MaximumLength(128);
    }
}

public sealed class ChangePasswordValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordValidator() =>
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(6).MaximumLength(128)
            .NotEqual(x => x.CurrentPassword).WithMessage("The new password must be different from the current one.");
}

public sealed class AuthHandlers(IAuthService auth, ICurrentUser currentUser) :
    IRequestHandler<LoginCommand, AuthResult>,
    IRequestHandler<RegisterCommand, AuthResult>,
    IRequestHandler<RequestOtpCommand, OtpChallengeDto>,
    IRequestHandler<VerifyOtpCommand, AuthResult>,
    IRequestHandler<ExternalLoginCommand, AuthResult>,
    IRequestHandler<RefreshTokenCommand, AuthResult>,
    IRequestHandler<LogoutCommand>,
    IRequestHandler<ForgotPasswordCommand, OtpChallengeDto?>,
    IRequestHandler<ResetPasswordCommand>,
    IRequestHandler<ChangePasswordCommand>,
    IRequestHandler<GetMeQuery, CurrentUserDto>,
    IRequestHandler<GetLoginOptionsQuery, SocialLoginOptionsDto>
{
    public Task<AuthResult> Handle(LoginCommand request, CancellationToken ct) => auth.LoginAsync(request.Login, request.Password, ct);

    public Task<AuthResult> Handle(RegisterCommand request, CancellationToken ct) =>
        auth.RegisterCustomerAsync(request.FullName, request.Email, request.Phone, request.Password, ct);

    public Task<OtpChallengeDto> Handle(RequestOtpCommand request, CancellationToken ct) => auth.RequestLoginOtpAsync(request.Phone, ct);

    public Task<AuthResult> Handle(VerifyOtpCommand request, CancellationToken ct) =>
        auth.VerifyLoginOtpAsync(request.Phone, request.Code, request.FullName, ct);

    public Task<AuthResult> Handle(ExternalLoginCommand request, CancellationToken ct) => auth.ExternalLoginAsync(request.Provider, request.Token, ct);

    public Task<AuthResult> Handle(RefreshTokenCommand request, CancellationToken ct) => auth.RefreshAsync(request.RefreshToken, ct);

    public Task Handle(LogoutCommand request, CancellationToken ct) => auth.LogoutAsync(request.RefreshToken, currentUser.SessionId, ct);

    public Task<OtpChallengeDto?> Handle(ForgotPasswordCommand request, CancellationToken ct) => auth.ForgotPasswordAsync(request.Login, ct);

    public Task Handle(ResetPasswordCommand request, CancellationToken ct) =>
        auth.ResetPasswordAsync(request.Login, request.Token, request.NewPassword, ct);

    public Task Handle(ChangePasswordCommand request, CancellationToken ct) =>
        auth.ChangePasswordAsync(currentUser.RequireUserId(), request.CurrentPassword, request.NewPassword, ct);

    public Task<CurrentUserDto> Handle(GetMeQuery request, CancellationToken ct) => auth.GetCurrentUserAsync(currentUser.RequireUserId(), ct);

    public Task<SocialLoginOptionsDto> Handle(GetLoginOptionsQuery request, CancellationToken ct) => auth.GetLoginOptionsAsync(ct);
}
