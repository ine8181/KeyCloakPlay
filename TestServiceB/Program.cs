using Keycloak.AuthServices.Authentication;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddKeycloakWebApiAuthentication(builder.Configuration);
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("TestServiceBClient", policy =>
        policy.RequireAssertion(context =>
        {
            var resourceAccessClaim = context.User.FindFirst("resource_access");
            if (resourceAccessClaim?.Value == null) return false;
            
            try
            {
                var resourceAccess = JsonSerializer.Deserialize<JsonElement>(resourceAccessClaim.Value);
                if (resourceAccess.TryGetProperty("testserviceB", out var testServiceB) &&
                    testServiceB.TryGetProperty("roles", out var roles))
                {
                    foreach (var role in roles.EnumerateArray())
                    {
                        if (role.GetString() == "testserviceB-client")
                            return true;
                    }
                }
            }
            catch (JsonException)
            {
                return false;
            }
            
            return false;
        }));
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
    return Results.Ok(new { Status = "Healthy", Service = "TestServiceB", Timestamp = DateTime.UtcNow });
})
.WithName("GetHealth")
.WithOpenApi();

// SayB endpoint - returns "B" (requires testserviceB-client role)
app.MapGet("/SayB", () =>
{
    return Results.Ok("B");
})
.WithName("SayB")
.RequireAuthorization("TestServiceBClient")
.WithOpenApi();


app.Run();
