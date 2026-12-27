namespace MentorCode.Api.DTOs;

public class LoginRequest
{
    public string Email { get; init; } = "";
    public string Password { get; init; } = "";
}

public class RegisterRequest : LoginRequest
{
    public string FirstName { get; init; } = "";
    public string LastName { get; init; } = "";
}
