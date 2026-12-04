using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentApi.Data.Data;
using StudentApi.Data.Entities;

namespace StudentApi.Data.Services;

public class UserService : IUserService
{
    private readonly AppDbContext _context;
    private readonly PasswordHasher<User> _passwordHasher = new();

    public UserService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<User?> RegisterAsync(string login, string password, string fullName)
    {
        if (await _context.Users.AnyAsync(u => u.Login == login))
            return null;

        var user = new User
        {
            Login = login,
            FullName = fullName,
            Role = "Student"
        };

        user.PasswordHash = _passwordHasher.HashPassword(user, password);

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        return user;
    }

    public async Task<User?> ValidateCredentialsAsync(string login, string password)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Login == login);
        if (user == null)
            return null;

        var result = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        
        return result == PasswordVerificationResult.Success ? user : null;
    }
}