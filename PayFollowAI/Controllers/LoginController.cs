using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using PayFollowAI.Data;
using PayFollowAI.Models;

namespace PayFollowAI.Controllers;

[AllowAnonymous]
public class LoginController(PayFollowAIDbContext dbContext) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            ModelState.AddModelError(string.Empty, "Enter your email and password.");
            return View(request);
        }

        var login = await dbContext.Logins.FirstOrDefaultAsync(item =>
            item.Email == request.Email.Trim() && item.IsActive);

        var passwordHasher = new PasswordHasher<Login>();
        if (login is null ||
            passwordHasher.VerifyHashedPassword(login, login.Password, request.Password) ==
                PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(string.Empty, "The email or password is incorrect.");
            return View(request);
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, login.Id.ToString()),
            new Claim(ClaimTypes.Name, login.Email),
            new Claim(ClaimTypes.Role, login.Role)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = false,
                AllowRefresh = true
            });

        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Register() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            ModelState.AddModelError(string.Empty, "Name, email and password are required.");
            return View(request);
        }

        var email = request.Email.Trim();
        if (await dbContext.Logins.AnyAsync(item => item.Email == email))
        {
            ModelState.AddModelError(string.Empty, "A user with this email already exists.");
            return View(request);
        }

        var login = new Login
        {
            Name = request.Name.Trim(),
            Email = email,
            Role = "User",
            IsActive = true
        };
        login.Password = new PasswordHasher<Login>().HashPassword(login, request.Password);
        dbContext.Logins.Add(login);
        await dbContext.SaveChangesAsync();

        TempData["LoginMessage"] = "Registration successful. Please sign in.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult ForgotPassword() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.NewPassword))
        {
            ModelState.AddModelError(string.Empty, "Email and new password are required.");
            return View(request);
        }

        var login = await dbContext.Logins.FirstOrDefaultAsync(item =>
            item.Email == request.Email.Trim() && item.IsActive);
        if (login is null)
        {
            ModelState.AddModelError(string.Empty, "No active account was found for this email.");
            return View(request);
        }

        login.Password = new PasswordHasher<Login>().HashPassword(login, request.NewPassword);
        await dbContext.SaveChangesAsync();

        TempData["LoginMessage"] = "Password reset successful. Please sign in.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        Response.Cookies.Delete(CookieAuthenticationDefaults.AuthenticationScheme);
        Response.Cookies.Delete(".AspNetCore.Cookies");
        return RedirectToAction(nameof(Index), "Login");
    }

    public sealed record LoginRequest(string Email, string Password);

    public sealed record RegisterRequest(string Name, string Email, string Password);

    public sealed record ForgotPasswordRequest(string Email, string NewPassword);
}
