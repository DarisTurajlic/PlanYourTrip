using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using Market.Application.Modules.Auth.Commands.Login;
using Market.Application.Modules.Auth.Commands.Register;

namespace Market.Tests.AuthTests.IntegrationTests;

/// <summary>
/// The application has two roles: administrator and regular user.
/// Administrator endpoints answer 401 without a token and 403 to a regular user.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class RoleIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public RoleIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Every endpoint that only the administrator may call.
    /// </summary>
    public static TheoryData<string, string> AdminEndpoints => new()
    {
        { "POST", "/Products" },
        { "PUT", "/Products/1" },
        { "DELETE", "/Products/1" },
        { "GET", "/Products/name-available?name=Test" },
        { "POST", "/Products/1/image" },
        { "DELETE", "/Products/1/image" },
        { "POST", "/ProductCategories" },
        { "PUT", "/ProductCategories/1" },
        { "DELETE", "/ProductCategories/1" },
        { "PUT", "/ProductCategories/1/disable" },
        { "PUT", "/ProductCategories/1/enable" }
    };

    [Theory]
    [MemberData(nameof(AdminEndpoints))]
    public async Task AdminEndpoint_RegularUser_ShouldReturnForbidden(string method, string url)
    {
        // Arrange
        var client = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.UserEmail,
            CustomWebApplicationFactory<Program>.UserPassword);

        // Act
        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(AdminEndpoints))]
    public async Task AdminEndpoint_Anonymous_ShouldReturnUnauthorized(string method, string url)
    {
        // Arrange
        var client = _factory.CreateClient(); // no Bearer token

        // Act
        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(CustomWebApplicationFactory<Program>.AdminEmail, CustomWebApplicationFactory<Program>.AdminPassword, "true")]
    [InlineData(CustomWebApplicationFactory<Program>.UserEmail, CustomWebApplicationFactory<Program>.UserPassword, "false")]
    public async Task Login_TokenContainsEmailAndRole(string email, string password, string expectedIsAdmin)
    {
        // Act
        var response = await _factory.CreateClient().PostAsJsonAsync("api/auth/login", new { Email = email, Password = password });
        var tokens = await response.Content.ReadFromJsonAsync<LoginCommandDto>();

        // Assert: the frontend reads exactly these claim names from the token
        var payload = new JwtSecurityTokenHandler().ReadJwtToken(tokens!.AccessToken).Payload;
        Assert.Equal(email, payload["email"]);
        Assert.Equal(expectedIsAdmin, payload["is_admin"]);
        Assert.DoesNotContain("is_manager", payload.Keys);
        Assert.DoesNotContain("is_employee", payload.Keys);
    }

    [Fact]
    public async Task Register_RequestWithIsAdmin_StillCreatesRegularUser()
    {
        // Act: "isAdmin" is not part of RegisterCommand, so the API must ignore it
        var response = await _factory.CreateClient().PostAsJsonAsync("api/auth/register", new
        {
            Firstname = "Lejla",
            Lastname = "Kovač",
            Email = $"user-{Guid.NewGuid():N}@test.local",
            Password = "Lozinka123",
            IsAdmin = true
        });
        var tokens = await response.Content.ReadFromJsonAsync<RegisterCommandDto>();

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = new JwtSecurityTokenHandler().ReadJwtToken(tokens!.AccessToken).Payload;
        Assert.Equal("false", payload["is_admin"]);
    }
}
