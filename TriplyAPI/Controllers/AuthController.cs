using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using System.Text;
using TriplyApi.Auth;
using TriplyApi.Observability;

namespace TriplyApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly AppDbContext _db;
    private readonly IConfiguration _cfg;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<AuthController> _log;
    private readonly AuthMetrics _authMetrics;
    private readonly TriplyMetrics _metrics;
    private static readonly EmailAddressAttribute EmailValidator = new();

    public AuthController(
        UserManager<ApplicationUser> users,
        SignInManager<ApplicationUser> signIn,
        AppDbContext db,
        IConfiguration cfg,
        IWebHostEnvironment env,
        ILogger<AuthController> log,
        AuthMetrics authMetrics,
        TriplyMetrics metrics
    )
    {
        _users = users;
        _signIn = signIn;
        _db = db;
        _cfg = cfg;
        _env = env;
        _log = log;
        _authMetrics = authMetrics;
        _metrics = metrics;
    }

    public record RegisterDto(string Email, string Password, string ConfirmPassword);
    public record LoginDto(string Email, string Password);
    public sealed record ValidationIssue(string Field, string Code, string Description);

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterDto dto)
    {
        var issues = ValidateRegisterInput(dto);
        if (issues.Count > 0)
        {
            _metrics.RecordAuthEvent("register", "failure", "validation_failed");
            return BadRequest(new { message = "Validation failed", errors = issues });
        }

        var email = dto.Email.Trim();
        var user = new ApplicationUser { UserName = email, Email = email };
        var res = await _users.CreateAsync(user, dto.Password);

        if (!res.Succeeded)
        {
            _metrics.RecordAuthEvent("register", "failure", "identity_validation_failed");
            var mapped = res.Errors
                .Select(e => MapIdentityError(e.Code, e.Description))
                .ToList();

            return BadRequest(new
            {
                message = "Validation failed",
                errors = mapped
            });
        }

        _metrics.RecordAuthEvent("register", "success");
        return Ok(new { message = "Registered" });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginDto dto, CancellationToken ct)
    {
        var issues = ValidateLoginInput(dto);
        if (issues.Count > 0)
        {
            _metrics.RecordAuthEvent("login", "failure", "validation_failed");
            _log.LogWarning(
                "AuthLoginFailed Reason={Reason} TraceId={TraceId} IssueCount={IssueCount}",
                "validationFailed",
                HttpContext.TraceIdentifier,
                issues.Count
            );
            return BadRequest(new { message = "Validation failed", errors = issues });
        }

        var email = dto.Email.Trim();
        var user = await _users.FindByEmailAsync(email);
        if (user is null)
        {
            LogAuthUnauthorized("login", "invalidCredentials", null);
            return Unauthorized(BuildInvalidLoginResponse());
        }

        var ok = await _signIn.CheckPasswordSignInAsync(user, dto.Password, lockoutOnFailure: true);
        if (!ok.Succeeded)
        {
            var reason = GetSignInFailureReason(ok);
            LogAuthUnauthorized("login", reason, user.Id);
            return Unauthorized(BuildInvalidLoginResponse());
        }

        var now = DateTimeOffset.UtcNow;
        var accessTokenExpiresAt = now.Add(GetAccessTokenTtl());
        var refreshTokenExpiresAt = now.Add(GetRefreshTokenTtl());

        var accessToken = CreateJwt(user, accessTokenExpiresAt);
        var refreshTokenRaw = GenerateRefreshToken();
        var refreshTokenHash = HashToken(refreshTokenRaw);

        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = refreshTokenHash,
            CreatedAt = now,
            ExpiresAt = refreshTokenExpiresAt,
            CreatedByIp = HttpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent = Request.Headers.UserAgent.ToString()
        });

        await CleanupOldRefreshTokensAsync(user.Id, now, ct);
        await _db.SaveChangesAsync(ct);

        WriteAccessCookie(accessToken, accessTokenExpiresAt);
        WriteRefreshCookie(refreshTokenRaw, refreshTokenExpiresAt);

        _log.LogInformation(
            "AuthLoginSucceeded TraceId={TraceId} UserId={UserId}",
            HttpContext.TraceIdentifier,
            user.Id
        );
        _metrics.RecordAuthEvent("login", "success");

        return Ok(BuildAuthResponse("Logged in", accessToken, accessTokenExpiresAt));
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(CancellationToken ct)
    {
        if (!Request.Cookies.TryGetValue(AuthCookieNames.RefreshToken, out var refreshTokenRaw)
            || string.IsNullOrWhiteSpace(refreshTokenRaw))
        {
            ClearAuthCookies();
            LogAuthUnauthorized("refresh", "missingRefreshCookie", null);
            return Unauthorized(new { message = "Invalid session" });
        }

        var now = DateTimeOffset.UtcNow;
        var refreshTokenHash = HashToken(refreshTokenRaw);
        var existing = await _db.RefreshTokens
            .Include(t => t.User)
            .SingleOrDefaultAsync(t => t.TokenHash == refreshTokenHash, ct);

        if (existing is null || existing.User is null)
        {
            ClearAuthCookies();
            LogAuthUnauthorized("refresh", "invalidRefreshToken", null);
            return Unauthorized(new { message = "Invalid session" });
        }

        if (existing.RevokedAt is not null)
        {
            // Revoked token presented again => likely token reuse.
            await RevokeAllActiveRefreshTokensAsync(existing.UserId, now, ct);
            await _db.SaveChangesAsync(ct);
            ClearAuthCookies();
            _metrics.RecordSecurityEvent("refresh_token_reuse", "detected");
            LogAuthUnauthorized("refresh", "revokedTokenReuse", existing.UserId);
            return Unauthorized(new { message = "Invalid session" });
        }

        if (existing.ExpiresAt <= now)
        {
            existing.RevokedAt ??= now;
            await _db.SaveChangesAsync(ct);
            ClearAuthCookies();
            LogAuthUnauthorized("refresh", "refreshTokenExpired", existing.UserId);
            return Unauthorized(new { message = "Session expired" });
        }

        // Enforce current refresh-token policy even for older tokens issued under previous config.
        var refreshTtl = GetRefreshTokenTtl();
        if (existing.CreatedAt.Add(refreshTtl) <= now)
        {
            existing.RevokedAt ??= now;
            await _db.SaveChangesAsync(ct);
            ClearAuthCookies();
            LogAuthUnauthorized("refresh", "refreshPolicyExpired", existing.UserId);
            return Unauthorized(new { message = "Session expired" });
        }

        var accessTokenExpiresAt = now.Add(GetAccessTokenTtl());
        var newRefreshExpiresAt = now.Add(refreshTtl);
        var newRefreshRaw = GenerateRefreshToken();
        var newRefreshHash = HashToken(newRefreshRaw);

        existing.RevokedAt = now;
        existing.ReplacedByTokenHash = newRefreshHash;

        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = existing.UserId,
            TokenHash = newRefreshHash,
            CreatedAt = now,
            ExpiresAt = newRefreshExpiresAt,
            CreatedByIp = HttpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent = Request.Headers.UserAgent.ToString()
        });

        await CleanupOldRefreshTokensAsync(existing.UserId, now, ct);
        await _db.SaveChangesAsync(ct);

        var accessToken = CreateJwt(existing.User, accessTokenExpiresAt);
        WriteAccessCookie(accessToken, accessTokenExpiresAt);
        WriteRefreshCookie(newRefreshRaw, newRefreshExpiresAt);

        _log.LogInformation(
            "AuthRefreshSucceeded TraceId={TraceId} UserId={UserId}",
            HttpContext.TraceIdentifier,
            existing.UserId
        );
        _metrics.RecordAuthEvent("refresh", "success");

        return Ok(BuildAuthResponse("Refreshed", accessToken, accessTokenExpiresAt));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        if (Request.Cookies.TryGetValue(AuthCookieNames.RefreshToken, out var refreshTokenRaw)
            && !string.IsNullOrWhiteSpace(refreshTokenRaw))
        {
            var refreshTokenHash = HashToken(refreshTokenRaw);
            var existing = await _db.RefreshTokens
                .SingleOrDefaultAsync(t => t.TokenHash == refreshTokenHash, ct);
            if (existing is not null && existing.RevokedAt is null)
            {
                existing.RevokedAt = DateTimeOffset.UtcNow;
                await _db.SaveChangesAsync(ct);
            }
        }

        ClearAuthCookies();
        _metrics.RecordAuthEvent("logout", "success");
        return Ok(new { message = "Logged out" });
    }

    private string CreateJwt(ApplicationUser user, DateTimeOffset expiresAt)
    {
        var issuer = _cfg["Jwt:Issuer"]!;
        var audience = _cfg["Jwt:Audience"]!;
        var key = _cfg["Jwt:Key"]!;

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Email, user.Email ?? ""),
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };

        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);

        var jwt = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expiresAt.UtcDateTime,
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    private TimeSpan GetAccessTokenTtl()
    {
        var minutes = _cfg.GetValue("Jwt:AccessTokenMinutes", 15);
        return TimeSpan.FromMinutes(Math.Max(5, minutes));
    }

    private TimeSpan GetRefreshTokenTtl()
    {
        var minutes = _cfg.GetValue<int?>("Jwt:RefreshTokenMinutes");
        if (minutes.HasValue && minutes.Value > 0)
        {
            return TimeSpan.FromMinutes(Math.Max(5, minutes.Value));
        }

        var days = _cfg.GetValue("Jwt:RefreshTokenDays", 14);
        return TimeSpan.FromDays(Math.Max(1, days));
    }

    private CookieOptions BuildAccessCookieOptions(DateTimeOffset expiresAt)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = _cfg.GetValue("Auth:CookieSecure", !_env.IsDevelopment()),
            SameSite = ParseSameSite(_cfg["Auth:CookieSameSite"]),
            IsEssential = true,
            Path = "/",
            Expires = expiresAt
        };
    }

    private CookieOptions BuildRefreshCookieOptions(DateTimeOffset expiresAt)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = _cfg.GetValue("Auth:CookieSecure", !_env.IsDevelopment()),
            SameSite = ParseSameSite(_cfg["Auth:RefreshCookieSameSite"] ?? _cfg["Auth:CookieSameSite"]),
            IsEssential = true,
            Path = "/api/Auth",
            Expires = expiresAt
        };
    }

    private CookieOptions BuildDeleteAccessCookieOptions()
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = _cfg.GetValue("Auth:CookieSecure", !_env.IsDevelopment()),
            SameSite = ParseSameSite(_cfg["Auth:CookieSameSite"]),
            IsEssential = true,
            Path = "/"
        };
    }

    private CookieOptions BuildDeleteRefreshCookieOptions()
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = _cfg.GetValue("Auth:CookieSecure", !_env.IsDevelopment()),
            SameSite = ParseSameSite(_cfg["Auth:RefreshCookieSameSite"] ?? _cfg["Auth:CookieSameSite"]),
            IsEssential = true,
            Path = "/api/Auth"
        };
    }

    private object BuildAuthResponse(string message, string accessToken, DateTimeOffset accessTokenExpiresAt)
    {
        var returnAccessTokenInBody = _cfg.GetValue("Auth:ReturnAccessTokenInBody", false);
        if (!returnAccessTokenInBody)
        {
            return new
            {
                message,
                accessTokenExpiresAt = accessTokenExpiresAt.UtcDateTime
            };
        }

        return new
        {
            message,
            accessToken,
            token = accessToken,
            tokenType = "Bearer",
            accessTokenExpiresAt = accessTokenExpiresAt.UtcDateTime
        };
    }

    private void WriteAccessCookie(string accessToken, DateTimeOffset expiresAt)
    {
        Response.Cookies.Append(
            AuthCookieNames.AccessToken,
            accessToken,
            BuildAccessCookieOptions(expiresAt)
        );
    }

    private void WriteRefreshCookie(string refreshToken, DateTimeOffset expiresAt)
    {
        Response.Cookies.Append(
            AuthCookieNames.RefreshToken,
            refreshToken,
            BuildRefreshCookieOptions(expiresAt)
        );
    }

    private void ClearAuthCookies()
    {
        Response.Cookies.Delete(AuthCookieNames.AccessToken, BuildDeleteAccessCookieOptions());
        Response.Cookies.Delete(AuthCookieNames.RefreshToken, BuildDeleteRefreshCookieOptions());
    }

    private async Task RevokeAllActiveRefreshTokensAsync(string userId, DateTimeOffset now, CancellationToken ct)
    {
        var activeTokens = await _db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > now)
            .ToListAsync(ct);

        foreach (var token in activeTokens)
        {
            token.RevokedAt = now;
        }
    }

    private async Task CleanupOldRefreshTokensAsync(string userId, DateTimeOffset now, CancellationToken ct)
    {
        var cutoff = now.AddDays(-30);
        var oldTokens = await _db.RefreshTokens
            .Where(t =>
                t.UserId == userId
                && (t.ExpiresAt <= cutoff || (t.RevokedAt != null && t.RevokedAt <= cutoff)))
            .ToListAsync(ct);

        if (oldTokens.Count > 0)
        {
            _db.RefreshTokens.RemoveRange(oldTokens);
        }
    }

    private static string GenerateRefreshToken()
    {
        Span<byte> bytes = stackalloc byte[64];
        RandomNumberGenerator.Fill(bytes);
        return Convert
            .ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string HashToken(string rawToken)
    {
        var bytes = Encoding.UTF8.GetBytes(rawToken);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static SameSiteMode ParseSameSite(string? raw)
    {
        return raw?.Trim().ToLowerInvariant() switch
        {
            "none" => SameSiteMode.None,
            "strict" => SameSiteMode.Strict,
            _ => SameSiteMode.Lax
        };
    }

    private static List<ValidationIssue> ValidateRegisterInput(RegisterDto dto)
    {
        var issues = new List<ValidationIssue>();

        var email = dto.Email?.Trim() ?? "";
        var password = dto.Password ?? "";
        var confirmPassword = dto.ConfirmPassword ?? "";

        if (string.IsNullOrWhiteSpace(email))
        {
            issues.Add(new ValidationIssue("email", "EmailRequired", "Email is required"));
        }
        else if (!EmailValidator.IsValid(email))
        {
            issues.Add(new ValidationIssue("email", "InvalidEmail", "Please enter a valid email address"));
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            issues.Add(new ValidationIssue("password", "PasswordRequired", "Password is required"));
        }
        else
        {
            if (password.Length < 8)
                issues.Add(new ValidationIssue("password", "PasswordTooShort", "Password must be at least 8 characters"));
            if (!Regex.IsMatch(password, "[A-Z]"))
                issues.Add(new ValidationIssue("password", "PasswordRequiresUpper", "Password must include at least one uppercase letter"));
            if (!Regex.IsMatch(password, "[a-z]"))
                issues.Add(new ValidationIssue("password", "PasswordRequiresLower", "Password must include at least one lowercase letter"));
            if (!Regex.IsMatch(password, "[0-9]"))
                issues.Add(new ValidationIssue("password", "PasswordRequiresDigit", "Password must include at least one number"));
            if (!Regex.IsMatch(password, "[^A-Za-z0-9]"))
                issues.Add(new ValidationIssue("password", "PasswordRequiresNonAlphanumeric", "Password must include at least one special character"));
        }

        if (string.IsNullOrWhiteSpace(confirmPassword))
        {
            issues.Add(new ValidationIssue("confirmPassword", "ConfirmPasswordRequired", "Please confirm your password"));
        }
        else if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
        {
            issues.Add(new ValidationIssue("confirmPassword", "PasswordMismatch", "Confirm password does not match"));
        }

        return issues;
    }

    private static List<ValidationIssue> ValidateLoginInput(LoginDto dto)
    {
        var issues = new List<ValidationIssue>();

        var email = dto.Email?.Trim() ?? "";
        var password = dto.Password ?? "";

        if (string.IsNullOrWhiteSpace(email))
        {
            issues.Add(new ValidationIssue("email", "EmailRequired", "请输入邮箱"));
        }
        else if (!EmailValidator.IsValid(email))
        {
            issues.Add(new ValidationIssue("email", "InvalidEmail", "请输入有效的邮箱地址"));
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            issues.Add(new ValidationIssue("password", "PasswordRequired", "请输入密码"));
        }

        return issues;
    }

    private static object BuildInvalidLoginResponse()
    {
        const string message = "邮箱或密码不正确";
        return new
        {
            message,
            errors = new[]
            {
                new ValidationIssue("email", "InvalidCredentials", message),
                new ValidationIssue("password", "InvalidCredentials", message)
            }
        };
    }

    private static ValidationIssue MapIdentityError(string code, string description)
    {
        var safeCode = string.IsNullOrWhiteSpace(code) ? "IdentityError" : code;
        var safeDescription = string.IsNullOrWhiteSpace(description) ? "Invalid input" : description;
        var field =
            safeCode.Contains("Email", StringComparison.OrdinalIgnoreCase)
            || safeCode.Contains("UserName", StringComparison.OrdinalIgnoreCase) ? "email" :
            safeCode.StartsWith("Password", StringComparison.OrdinalIgnoreCase) ? "password" :
            "general";

        return new ValidationIssue(field, safeCode, safeDescription);
    }

    private static string GetSignInFailureReason(Microsoft.AspNetCore.Identity.SignInResult result)
    {
        if (result.IsLockedOut) return "lockedOut";
        if (result.IsNotAllowed) return "notAllowed";
        if (result.RequiresTwoFactor) return "requiresTwoFactor";
        return "invalidCredentials";
    }

    private void LogAuthUnauthorized(string action, string reason, string? userId)
    {
        var count401 = _authMetrics.IncrementUnauthorized();
        _metrics.RecordAuthEvent(action, "failure", reason);
        _log.LogWarning(
            "Auth{Action}Failed Reason={Reason} TraceId={TraceId} UserId={UserId} Count401={Count401}",
            action,
            reason,
            HttpContext.TraceIdentifier,
            userId,
            count401
        );
    }
}
