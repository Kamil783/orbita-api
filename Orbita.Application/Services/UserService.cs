using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Gateways;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Dto;
using Orbita.Application.Models.Results;
using Orbita.Contracts.ApiDto.User.Responses;
using Orbita.Domain.Entities;

namespace Orbita.Application.Services;

public class UserService(
    IIdentityUserGateway gateway,
    IUserProfileRepository repository,
    IUnitOfWork unitOfWork) : IUserService
{
    public async Task<Result<UserDataResponse>> GetDataAsync(Guid userId, CancellationToken ct = default)
    {
        var userData = await gateway.GetDataByIdAsync(userId, ct);
        return BuildDataResult(userData);
    }

    public async Task<Result<UserDataResponse>> GetDataAsync(string email, CancellationToken ct = default)
    {
        var userData = await gateway.GetDataByEmailAsync(email, ct);
        return BuildDataResult(userData);
    }

    public async Task<Result> ChangeAvatarAsync(Guid userId, byte[] bytes, string contentType, CancellationToken ct = default)
    {
        var profile = await repository.GetByIdAsync(userId, ct);

        if (profile is null)
            return Result.NotFound();

        try
        {
            profile = profile.SetAvatar(bytes, contentType);
            await repository.UpdateAsync(profile, ct);
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message, ErrorType.Validation);
        }   

        return Result.Ok();
    }

    public async Task<Result> RemoveAvatarAsync(Guid userId, CancellationToken ct = default)
    {
        var profile = await repository.GetByIdAsync(userId, ct);

        if (profile is null)
            return Result.NotFound();

        try
        {
            profile = profile.RemoveAvatar();
            await repository.UpdateAsync(profile, ct);
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message, ErrorType.Validation);
        }

        return Result.Ok();
    }

    public async Task<Result<List<MemberDataResponse>>> GetTeamDataAsync(Guid userId, CancellationToken ct = default)
    {
        var profiles = await repository.GetTeamUserProfilesAsync(userId, ct);

        var result = profiles.Select(BuildMemberDataResult).ToList();

        return Result<List<MemberDataResponse>>.Ok(result);
    }

    private static Result<UserDataResponse> BuildDataResult(UserData? userData)
    {
        if (userData is null)
            return Result<UserDataResponse>.NotFound("User not found");

        var result = new UserDataResponse
        {
            Name = userData.Name,
            Email = userData.Email,
            Avatar = userData.Avatar,
            Role = userData.Role
        };

        return Result<UserDataResponse>.Ok(result);
    }

    private static MemberDataResponse BuildMemberDataResult(UserProfile userProfile)
    {
        return new MemberDataResponse
        {
            Id = userProfile.UserId.Id,
            Name = userProfile.Name,
            Avatar = userProfile.AvatarData
        };
    }


}
