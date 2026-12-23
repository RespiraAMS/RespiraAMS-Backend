using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace Respira.ServiceDefaults.Middlewares
{
    /// <summary>
    /// Extract identity from bearer token and downstream credential as request header from API gateway to service
    /// </summary>
    public class ClaimsPropagationMiddleware(RequestDelegate next)
    {
        public async Task InvokeAsync(HttpContext context)
        {
            // headers. Identity is optional: service tokens may carry roles without
            // a user id.
            var claims = new List<Claim>();
            var userId = context.Request.Headers["X-ID"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(userId))
            {
                claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));
                claims.Add(new Claim("sub", userId));
            }

            claims.AddRange(
                context
                    .Request.Headers["X-Role"]
                    .ToString()
                    .Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                    )
                    .Select(role => new Claim(ClaimTypes.Role, role))
            );

            var email = context.Request.Headers["X-Email"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(email))
                claims.Add(new Claim(ClaimTypes.Email, email));

            var fullName = context.Request.Headers["X-FullName"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(fullName))
            {
                var decodedFullName = TryDecodeBase64UrlUtf8(fullName);
                if (decodedFullName is not null)
                    claims.Add(new Claim("fullName", decodedFullName));
            }

            if (claims.Count > 0)
                context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));

            await next(context);
        }

        private static string? TryDecodeBase64UrlUtf8(string value)
        {
            try
            {
                var base64 = value.Replace('-', '+').Replace('_', '/');
                base64 = base64.PadRight(base64.Length + ((4 - base64.Length % 4) % 4), '=');
                return new UTF8Encoding(false, true).GetString(Convert.FromBase64String(base64));
            }
            catch (FormatException)
            {
                return null;
            }
            catch (DecoderFallbackException)
            {
                return null;
            }
        }
    }
}
