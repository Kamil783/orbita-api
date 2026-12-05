using Microsoft.Extensions.Options;
using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Gateways;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Commands.Auth;
using Orbita.Application.Models.Dto;
using Orbita.Application.Models.Results;
using Orbita.Contracts.ApiDto.User.Responses;
using Orbita.Contracts.Auth;

namespace Orbita.Application.Services;

public class AuthService(
    IIdentityAuthGateway gateway,
    IJwtTokenGenerator jwt,
    IRefreshTokenRepository refreshTokens,
    IUnitOfWork unitOfWork,
    IOptions<JwtOptions> jwtOptions) : IAuthService
{
    private readonly JwtOptions _jwtOptions = jwtOptions.Value;

    public async Task<Result<AuthResponse>> AuthenticateAsync(LoginCommand command, CancellationToken ct = default)
    {
        var user = await gateway.FindByEmailAsync(command.Email, ct);
        if (user is null)
            return Result<AuthResponse>.Unauthorized("Invalid credentials");

        var ok = await gateway.CheckPasswordAsync(user.UserId, command.Password, ct);
        if (!ok)
            return Result<AuthResponse>.Unauthorized("Invalid credentials");

        var accessToken = jwt.Generate(user);
        var refreshToken = jwt.GenerateRefreshToken();
        var expiresAt = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenLifetimeDays);

        await refreshTokens.AddAsync(refreshToken, user.UserId, expiresAt, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<AuthResponse>.Ok(new AuthResponse
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken
        });
    }

    public async Task<Result<AuthUserData>> RegisterAsync(RegisterCommand command, CancellationToken ct = default)
    {
        var user = await gateway.CreateUserAsync(command.Email, command.Password, command.Name, command.Role, ct);
        return Result<AuthUserData>.Ok(user);
    }

    public async Task<Result<AuthResponse>> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        var tokenData = await refreshTokens.GetByTokenAsync(refreshToken, ct);
        if (tokenData is null)
            return Result<AuthResponse>.Unauthorized("Invalid or expired refresh token");

        // Ротация в транзакции: старый токен гасится и новый сохраняется вместе,
        // иначе сбой на втором шаге разлогинил бы пользователя.
        return await unitOfWork.ExecuteAsync(async token =>
        {
            var revoked = await refreshTokens.TryRevokeAsync(refreshToken, token);
            if (!revoked)
                return Result<AuthResponse>.Unauthorized("Invalid or expired refresh token");

            var user = await gateway.FindByIdAsync(tokenData.UserId, token);
            if (user is null)
                return Result<AuthResponse>.Unauthorized("Invalid or expired refresh token");

            var accessToken = jwt.Generate(user);
            var newRefreshToken = jwt.GenerateRefreshToken();
            var expiresAt = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenLifetimeDays);

            await refreshTokens.AddAsync(newRefreshToken, user.UserId, expiresAt, token);

            return Result<AuthResponse>.Ok(new AuthResponse
            {
                AccessToken = accessToken,
                RefreshToken = newRefreshToken
            });
        }, ct);
    }
}
