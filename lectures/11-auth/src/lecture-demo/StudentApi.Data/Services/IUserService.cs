using StudentApi.Data.Entities;

namespace StudentApi.Data.Services;

public interface IUserService
{
    Task<User?> RegisterAsync(string login, string password, string fullName);
    Task<User?> ValidateCredentialsAsync(string login, string password);
}