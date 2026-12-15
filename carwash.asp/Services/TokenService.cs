using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace carwash.asp.Services
{
    public interface ITokenService
    {
        (string Token, DateTime ExpiresAtUtc) GenerateToken(IdentityUser user, IList<string> roles, IEnumerable<Claim>? extraClaims = null);
    }

    public class TokenService : ITokenService
    {
        private readonly IConfiguration _configuration;

        public TokenService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public (string Token, DateTime ExpiresAtUtc) GenerateToken(IdentityUser user, IList<string> roles, IEnumerable<Claim>? extraClaims = null)
        {
            var keyString = _configuration["Jwt:Key"] ?? "DefaultFallbackSecurityKey1234567890!@#$CarwashPlatformSecret";
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyString));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id),
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
                new Claim(ClaimTypes.Email, user.Email ?? string.Empty),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            if (!string.IsNullOrWhiteSpace(user.UserName))
            {
                claims.Add(new Claim(ClaimTypes.Name, user.UserName));
            }

            foreach (var role in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }

            if (extraClaims != null)
            {
                foreach (var c in extraClaims)
                {
                    if (!claims.Any(existing => existing.Type == c.Type))
                    {
                        claims.Add(c);
                    }
                }
            }

            var durationInMinutes = 60;
            if (int.TryParse(_configuration["Jwt:DurationInMinutes"], out var parsedDuration))
            {
                durationInMinutes = parsedDuration;
            }

            var expiresAtUtc = DateTime.UtcNow.AddMinutes(durationInMinutes);

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"] ?? "CarwashPlatform",
                audience: _configuration["Jwt:Audience"] ?? "CarwashPlatformUsers",
                claims: claims,
                expires: expiresAtUtc,
                signingCredentials: creds
            );

            var tokenString = new JwtSecurityTokenHandler().WriteToken(token);
            return (tokenString, expiresAtUtc);
        }
    }
}
