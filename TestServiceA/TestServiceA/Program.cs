using Keycloak.AuthServices.Authentication;
using Keycloak.AuthServices.Sdk;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddKeycloakWebApiAuthentication(builder.Configuration);
builder.Services.AddAuthorization();

// Add KeyCloak SDK for token acquisition
builder.Services.AddKeycloakProtectionHttpClient(builder.Configuration);

// Add HTTP client for calling TestServiceB
builder.Services.AddHttpClient("TestServiceB", client =>
{
    client.BaseAddress = new Uri("http://localhost:5037");
});

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();


// Public endpoint (no authentication required)
app.MapGet("/public/health", () =>
{
    return Results.Ok(new { Status = "Healthy", Service = "TestServiceA", Timestamp = DateTime.UtcNow });
})
.WithName("GetHealth")
.WithOpenApi();

// Test endpoint - calls TestServiceB without requiring authentication
app.MapGet("/test", async (IHttpClientFactory httpClientFactory, IConfiguration configuration, ILogger<Program> logger) =>
{
    try
    {
        logger.LogInformation("=== STARTING TEST ENDPOINT ===");
        
        // Get TestServiceA's own configuration for authentication
        var keycloakConfig = configuration.GetSection("Keycloak");
        var authServerUrl = keycloakConfig["auth-server-url"];
        var realm = keycloakConfig["realm"];
        var clientId = keycloakConfig["resource"];
        var clientSecret = keycloakConfig["credentials:secret"];

        logger.LogInformation("Step 1: Retrieved configuration");
        logger.LogInformation("Auth Server URL: {AuthServerUrl}", authServerUrl);
        logger.LogInformation("Realm: {Realm}", realm);
        logger.LogInformation("Client ID: {ClientId}", clientId);
        logger.LogInformation("Client Secret Length: {SecretLength}", clientSecret?.Length ?? 0);

        if (string.IsNullOrEmpty(clientSecret))
        {
            logger.LogError("Client secret is null or empty!");
            return Results.BadRequest("TestServiceA client secret is not configured");
        }

        // Get access token as TestServiceA
        logger.LogInformation("Step 2: Preparing token request");
        using var tokenClient = httpClientFactory.CreateClient();
        var tokenRequest = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("grant_type", "client_credentials"),
            new KeyValuePair<string, string>("client_id", clientId!),
            new KeyValuePair<string, string>("client_secret", clientSecret!)
        });

        var tokenUrl = $"{authServerUrl}realms/{realm}/protocol/openid-connect/token";
        logger.LogInformation("Step 3: Making token request to: {TokenUrl}", tokenUrl);
        
        var tokenResponse = await tokenClient.PostAsync(tokenUrl, tokenRequest);
        logger.LogInformation("Step 4: Token response status: {StatusCode}", tokenResponse.StatusCode);
        
        if (!tokenResponse.IsSuccessStatusCode)
        {
            var errorContent = await tokenResponse.Content.ReadAsStringAsync();
            logger.LogError("Token request failed. Status: {StatusCode}, Content: {Content}", 
                tokenResponse.StatusCode, errorContent);
            return Results.BadRequest($"Failed to get token: {tokenResponse.StatusCode} - {errorContent}");
        }

        var tokenContent = await tokenResponse.Content.ReadAsStringAsync();
        logger.LogInformation("Step 5: Token response received, length: {ContentLength}", tokenContent.Length);
        
        var tokenData = System.Text.Json.JsonSerializer.Deserialize<JsonElement>(tokenContent);
        var accessToken = tokenData.GetProperty("access_token").GetString();
        logger.LogInformation("Step 6: Access token extracted, length: {TokenLength}", accessToken?.Length ?? 0);

        // Decode and log JWT claims
        if (!string.IsNullOrEmpty(accessToken))
        {
            try
            {
                var parts = accessToken.Split('.');
                if (parts.Length == 3)
                {
                    // Decode the payload (second part)
                    var payload = parts[1];
                    // Add padding if needed for Base64 decoding
                    while (payload.Length % 4 != 0)
                        payload += "=";
                    
                    var decodedBytes = Convert.FromBase64String(payload);
                    var decodedPayload = System.Text.Encoding.UTF8.GetString(decodedBytes);
                    var claims = System.Text.Json.JsonSerializer.Deserialize<JsonElement>(decodedPayload);
                    
                    logger.LogInformation("Step 6.1: JWT Token Claims:");
                    foreach (var claim in claims.EnumerateObject())
                    {
                        logger.LogInformation("  {ClaimType}: {ClaimValue}", claim.Name, claim.Value.ToString());
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning("Failed to decode JWT token for claims logging: {Error}", ex.Message);
            }
        }

        // Call TestServiceB SayB endpoint
        logger.LogInformation("Step 7: Preparing call to TestServiceB");
        using var serviceClient = httpClientFactory.CreateClient("TestServiceB");
        serviceClient.DefaultRequestHeaders.Authorization = 
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        var serviceUrl = "http://localhost:5037/SayB";
        logger.LogInformation("Step 8: Making request to TestServiceB: {ServiceUrl}", serviceUrl);
        
        var sayBResponse = await serviceClient.GetAsync("/SayB");
        logger.LogInformation("Step 9: TestServiceB response status: {StatusCode}", sayBResponse.StatusCode);
        
        if (!sayBResponse.IsSuccessStatusCode)
        {
            var errorContent = await sayBResponse.Content.ReadAsStringAsync();
            logger.LogError("TestServiceB call failed. Status: {StatusCode}, Content: {Content}", 
                sayBResponse.StatusCode, errorContent);
            return Results.BadRequest($"Failed to call TestServiceB: {sayBResponse.StatusCode} - {errorContent}");
        }

        var sayBContent = await sayBResponse.Content.ReadAsStringAsync();
        logger.LogInformation("Step 10: TestServiceB response received: {Content}", sayBContent);
        logger.LogInformation("=== TEST ENDPOINT COMPLETED SUCCESSFULLY ===");
        
        return Results.Ok(new { 
            Message = "Successfully called TestServiceB", 
            Result = sayBContent.Trim('"'), // Remove JSON quotes
            CalledBy = "TestServiceA"
        });
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Error in test endpoint: {Message}", ex.Message);
        return Results.BadRequest($"Error: {ex.Message}");
    }
})
.WithName("Test")
.WithOpenApi();

// SayA endpoint - returns "A"
app.MapGet("/SayA", () =>
{
    return Results.Ok("A");
})
.WithName("SayA")
.RequireAuthorization()
.WithOpenApi();

// Protected endpoint (requires authentication)
app.MapGet("/protected/data", () =>
{
    return Results.Ok(new { Message = "This is protected data", Service = "TestServiceA", Data = new[] { "Item1", "Item2", "Item3" } });
})
.WithName("GetProtectedData")
.RequireAuthorization()
.WithOpenApi();


// Endpoint that returns user claims (for debugging authentication)
app.MapGet("/protected/claims", (HttpContext context) =>
{
    var claims = context.User.Claims.Select(c => new { c.Type, c.Value }).ToArray();
    return Results.Ok(new { 
        IsAuthenticated = context.User.Identity?.IsAuthenticated ?? false,
        Name = context.User.Identity?.Name,
        Claims = claims 
    });
})
.WithName("GetUserClaims")
.RequireAuthorization()
.WithOpenApi();

app.Run();
