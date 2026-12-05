namespace ECommerce.Application.DTOs.Auth;

public sealed record AuthResponse(string AccessToken, string RefreshToken, DateTime AccessTokenExpiresAt);
