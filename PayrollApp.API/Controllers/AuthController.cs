using Microsoft.AspNetCore.Mvc;
using PayrollApp.API.Models;
using PayrollApp.API.Services;

namespace PayrollApp.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly AuthService _authService;

        public AuthController(AuthService authService)
        {
            _authService = authService;
        }

        /// <summary>
        /// Login with email and password via Supabase Auth.
        /// </summary>
        [HttpPost("login")]
        public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request)
        {
            if (string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Password))
                return BadRequest(new AuthResponse { Success = false, ErrorMessage = "Email and password are required" });

            string? ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
            if (HttpContext.Request.Headers.ContainsKey("X-Forwarded-For"))
                ipAddress = HttpContext.Request.Headers["X-Forwarded-For"];

            string? userAgent = HttpContext.Request.Headers["User-Agent"];

            var result = await _authService.Login(request, ipAddress, userAgent);
            if (!result.Success)
                return Unauthorized(result);

            return Ok(result);
        }

        /// <summary>
        /// Register a new user via Supabase Auth.
        /// </summary>
        [HttpPost("register")]
        public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request)
        {
            if (string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Password))
                return BadRequest(new AuthResponse { Success = false, ErrorMessage = "Email and password are required" });

            if (request.Password.Length < 6)
                return BadRequest(new AuthResponse { Success = false, ErrorMessage = "Password must be at least 6 characters" });

            var result = await _authService.Register(request);
            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }

        /// <summary>
        /// Logout (invalidate token).
        /// </summary>
        [HttpPost("logout")]
        public async Task<ActionResult> Logout()
        {
            var token = HttpContext.Request.Headers["Authorization"].ToString().Replace("Bearer ", "");
            if (string.IsNullOrEmpty(token))
                return BadRequest(new { message = "No token provided" });

            var success = await _authService.Logout(token);
            return Ok(new { success, message = success ? "Logged out successfully" : "Logout failed" });
        }
    }
}
