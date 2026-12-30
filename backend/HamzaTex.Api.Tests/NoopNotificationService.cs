using HamzaTex.Api.Helpers;
using HamzaTex.Api.Models;
using HamzaTex.Api.Services;

namespace HamzaTex.Api.Tests;

/// <summary>Notifications are side effects outside these tests; this stand-in drops them.</summary>
internal sealed class NoopNotificationService : INotificationService
{
    public Task<Response<NotificationDto>> CreateAsync(CreateNotificationDto dto) =>
        Task.FromResult(Response<NotificationDto>.SuccessResponse(new NotificationDto(), "Skipped in tests"));

    public Task TryCreateAsync(CreateNotificationDto dto) => Task.CompletedTask;

    public Task CreateForAdminsAsync(string type, string title, string body, int? entityId = null) => Task.CompletedTask;

    public Task<Response<List<NotificationDto>>> GetAllAsync(int userId, bool unreadOnly = false, int? limit = null) =>
        Task.FromResult(Response<List<NotificationDto>>.SuccessResponse([], "Skipped in tests"));

    public Task<Response<UnreadCountDto>> GetUnreadCountAsync(int userId) =>
        Task.FromResult(Response<UnreadCountDto>.SuccessResponse(new UnreadCountDto(), "Skipped in tests"));

    public Task<Response> MarkAsReadAsync(int id, int userId) => Task.FromResult(Response.SuccessResponse("Skipped in tests"));

    public Task<Response> MarkAllReadAsync(int userId) => Task.FromResult(Response.SuccessResponse("Skipped in tests"));

    public Task<Response> DeleteAsync(int id, int userId) => Task.FromResult(Response.SuccessResponse("Skipped in tests"));
}
