using System.Net.Http.Headers;
using System.Net.Http.Json;
using EmployeeManagement.Application.Employees;
using FluentAssertions;

namespace EmployeeManagement.Tests.Integration.Fixtures;

/// <summary>HTTP helpers for /api/employees and /api/me.</summary>
public static class EmployeesApi
{
    private static int _sequence;

    /// <summary>A valid create request; every call gets a unique National ID and email.</summary>
    public static Dictionary<string, object?> NewEmployee(
        string firstName = "Sara",
        string lastName = "Ahmed",
        string role = "Employee",
        string? nationalId = null,
        string? email = null)
    {
        var n = Interlocked.Increment(ref _sequence);
        return new Dictionary<string, object?>
        {
            ["firstName"] = firstName,
            ["lastName"] = lastName,
            ["email"] = email ?? $"employee{n}.{Guid.NewGuid():N}@example.com",
            ["phoneNumber"] = "050 123 4567",
            ["nationalId"] = nationalId ?? $"784-1990-{n:D7}-{n % 10}",
            ["dateOfBirth"] = "1990-01-15",
            ["role"] = role,
            ["isActive"] = true,
        };
    }

    public static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string? token, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = body as HttpContent ?? JsonContent.Create(body);
        }

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client.SendAsync(request);
    }

    public static async Task<CreateEmployeeResponse> CreateAsync(HttpClient client, string adminToken, Dictionary<string, object?>? body = null)
    {
        using var response = await SendAsync(client, HttpMethod.Post, "/api/employees", adminToken, body ?? NewEmployee());
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<CreateEmployeeResponse>(Json.Options))!;
    }

    public static async Task<EmployeeDetails> GetAsync(HttpClient client, string adminToken, Guid id)
    {
        using var response = await SendAsync(client, HttpMethod.Get, $"/api/employees/{id}", adminToken);
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<EmployeeDetails>(Json.Options))!;
    }

    public static MultipartFormDataContent FileForm(byte[] content, string fileName, string contentType)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", fileName);
        return form;
    }

    /// <summary>Signs in as a created employee and completes the forced password change; returns the new access token.</summary>
    public static async Task<string> SignInNewEmployeeAsync(HttpClient client, CreateEmployeeResponse created)
    {
        var signedIn = await AuthApi.SignInAsync(client, created.Employee.UserName, created.TemporaryPassword);
        using var changed = await AuthApi.PostJsonAsync(
            client,
            "/api/auth/change-password",
            new { currentPassword = created.TemporaryPassword, newPassword = "Employee-New-Pa55!" },
            signedIn.AccessToken);
        changed.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        return (await changed.Content.ReadFromJsonAsync<EmployeeManagement.Application.Auth.AuthResponse>())!.AccessToken;
    }
}

/// <summary>JSON options matching the API (enums as strings).</summary>
public static class Json
{
    public static readonly System.Text.Json.JsonSerializerOptions Options = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };
}
