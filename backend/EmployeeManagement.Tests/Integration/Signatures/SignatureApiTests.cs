using System.Net;
using System.Net.Http.Json;
using EmployeeManagement.Application.Signatures;
using EmployeeManagement.Domain.Auditing;
using EmployeeManagement.Infrastructure.Persistence;
using EmployeeManagement.Tests.Integration.Fixtures;
using EmployeeManagement.Tests.Samples;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeManagement.Tests.Integration.Signatures;

/// <summary>Spec §12 "Invalid signature files are rejected" and the upload rules of PLAN D-10.</summary>
public sealed class SignatureApiTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    [Theory]
    [InlineData("signature.png", "image/png")]
    [InlineData("signature.jpg", "image/jpeg")]
    public async Task AdminUpload_ValidImage_IsStoredAsAFreshPng(string fileName, string contentType)
    {
        var (client, admin, employeeId) = await ArrangeAsync();
        var image = contentType == "image/png" ? TestImages.Png() : TestImages.Jpeg();

        using var upload = await UploadAsync(client, admin, $"/api/employees/{employeeId}/signature", image, fileName, contentType);

        upload.StatusCode.Should().Be(HttpStatusCode.OK, await upload.Content.ReadAsStringAsync());
        (await upload.Content.ReadFromJsonAsync<SignatureInfo>())!.HasSignature.Should().BeTrue();
        using var download = await AuthApi.GetAsync(client, $"/api/employees/{employeeId}/signature", admin);
        download.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        download.Headers.CacheControl!.NoStore.Should().BeTrue();
        TestImages.IsPng(await download.Content.ReadAsByteArrayAsync()).Should().BeTrue();

        var storedName = await SignaturePathAsync(employeeId);
        storedName.Should().MatchRegex("^[a-f0-9]{32}\\.png$", "files get random server-side names");
        storedName.Should().NotContain("signature");
    }

    [Theory]
    [InlineData("fake.png", "image/png", "text")]
    [InlineData("corrupt.png", "image/png", "corrupt")]
    [InlineData("signature.gif", "image/gif", "png")]
    [InlineData("signature.exe", "image/png", "png")]
    public async Task Upload_InvalidFile_Returns400(string fileName, string contentType, string kind)
    {
        var (client, admin, employeeId) = await ArrangeAsync();
        var content = kind switch { "text" => TestImages.TextFile(), "corrupt" => TestImages.CorruptPng(), _ => TestImages.Png() };

        using var response = await UploadAsync(client, admin, $"/api/employees/{employeeId}/signature", content, fileName, contentType);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await AuthApi.ProblemAsync(response);
        problem.GetProperty("code").GetString().Should().Be("signature.invalid_file");
        problem.GetProperty("detail").GetString().Should().Be("Signature must be a PNG or JPEG image.");
        (await SignaturePathAsync(employeeId)).Should().BeNull();
    }

    [Fact]
    public async Task Upload_OverOneMegabyte_Returns413()
    {
        var (client, admin, employeeId) = await ArrangeAsync();

        using var response = await UploadAsync(client, admin, $"/api/employees/{employeeId}/signature", TestImages.Oversized(1_100_000), "big.png", "image/png");

        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await AuthApi.ProblemAsync(response)).GetProperty("detail").GetString().Should().Be("Signature must be 1 MB or smaller.");
    }

    [Fact]
    public async Task Upload_OverThePixelLimit_Returns400()
    {
        var (client, admin, employeeId) = await ArrangeAsync();

        using var response = await UploadAsync(client, admin, $"/api/employees/{employeeId}/signature", TestImages.Png(2001, 50), "wide.png", "image/png");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await AuthApi.ProblemAsync(response)).GetProperty("detail").GetString().Should().Contain("2000 × 2000");
    }

    [Fact]
    public async Task EmployeeSelfUpload_FirstSucceeds_SecondReturns409()
    {
        using var client = Fixture.Api.CreateApiClient();
        var account = await AuthApi.CreateEmployeeAccountAsync(Fixture);
        var token = (await AuthApi.SignInAsync(client, account.UserName, account.Password)).AccessToken;

        using var first = await UploadAsync(client, token, "/api/me/signature", TestImages.Png(), "drawn.png", "image/png");
        using var second = await UploadAsync(client, token, "/api/me/signature", TestImages.Png(), "again.png", "image/png");

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await AuthApi.ProblemAsync(second)).GetProperty("detail").GetString().Should().Be("A signature is already on file. Contact the administrator to change it.");
        using var own = await AuthApi.GetAsync(client, "/api/me/signature", token);
        own.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AdminReplaceAndRemove_DeleteOldFilesAndAreAudited()
    {
        var (client, admin, employeeId) = await ArrangeAsync();
        using (var first = await UploadAsync(client, admin, $"/api/employees/{employeeId}/signature", TestImages.Png(), "a.png", "image/png"))
        {
            first.EnsureSuccessStatusCode();
        }

        var firstFile = await SignaturePathAsync(employeeId);
        using (var replace = await UploadAsync(client, admin, $"/api/employees/{employeeId}/signature", TestImages.Jpeg(), "b.jpg", "image/jpeg"))
        {
            replace.EnsureSuccessStatusCode();
        }

        var secondFile = await SignaturePathAsync(employeeId);
        File.Exists(Path.Combine(Fixture.SignatureStoragePath, firstFile!)).Should().BeFalse("the replaced file is deleted after commit");

        using var remove = await EmployeesApi.SendAsync(client, HttpMethod.Delete, $"/api/employees/{employeeId}/signature", admin);
        remove.StatusCode.Should().Be(HttpStatusCode.NoContent);
        File.Exists(Path.Combine(Fixture.SignatureStoragePath, secondFile!)).Should().BeFalse();
        using var gone = await AuthApi.GetAsync(client, $"/api/employees/{employeeId}/signature", admin);
        gone.StatusCode.Should().Be(HttpStatusCode.NotFound);

        await using var scope = Fixture.CreateScope();
        var actions = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditLogs
            .Where(l => l.EntityId == employeeId.ToString()).Select(l => l.Action).ToListAsync();
        actions.Should().Contain([AuditAction.SignatureChanged, AuditAction.SignatureRemoved]);
    }

    private async Task<(HttpClient Client, string AdminToken, Guid EmployeeId)> ArrangeAsync()
    {
        var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        var created = await EmployeesApi.CreateAsync(client, admin.AccessToken);
        return (client, admin.AccessToken, created.Employee.Id);
    }

    private static Task<HttpResponseMessage> UploadAsync(HttpClient client, string token, string path, byte[] content, string fileName, string contentType) =>
        EmployeesApi.SendAsync(client, HttpMethod.Post, path, token, EmployeesApi.FileForm(content, fileName, contentType));

    private async Task<string?> SignaturePathAsync(Guid employeeId)
    {
        await using var scope = Fixture.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Employees.AsNoTracking()
            .Where(e => e.Id == employeeId).Select(e => e.SignaturePath).SingleAsync();
    }
}
