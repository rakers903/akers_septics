using System.Net.Http.Json;
using Microsoft.AspNetCore.Components;

namespace AkersSeptics.Web.Client.Staff;

public partial class StaffLogin
{
    private readonly LoginModel _model = new();
    private string? _error;
    private bool _submitting;

    private async Task SubmitAsync()
    {
        _submitting = true;
        _error = null;
        try
        {
            var response = await Http.PostAsJsonAsync("api/staff/auth/login", new LoginRequest(_model.Username, _model.Password));
            var result = await response.Content.ReadFromJsonAsync<LoginResponse>();
            if (result?.Success == true)
            {
                Nav.NavigateTo("/staff/inbox", forceLoad: true);
            }
            else
            {
                _error = "Invalid username or password.";
            }
        }
        catch (Exception)
        {
            _error = "Something went wrong signing in. Please try again.";
        }
        finally
        {
            _submitting = false;
        }
    }

    private sealed class LoginModel
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    private sealed record LoginRequest(string Username, string Password);

    private sealed record LoginResponse(bool Success, string? DisplayName, string? Role);
}
