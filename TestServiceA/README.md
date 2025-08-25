# TestServiceA & TestServiceB - KeyCloak Authentication Demo

Two .NET 8 Web API projects configured for service-to-service authentication using KeyCloak. These services can call each other's endpoints using JWT tokens.

## Prerequisites

- KeyCloak server running on `http://localhost:5000`
- .NET 8 SDK

## Configuration

Both APIs are configured to use KeyCloak for authentication:

### TestServiceA
- **Port**: `5008`
- **Realm**: `platformservices`
- **Auth Server URL**: `http://localhost:5000/`
- **Resource/Client ID**: `testservice-a`

### TestServiceB
- **Port**: `5037`
- **Realm**: `platformservices` 
- **Auth Server URL**: `http://localhost:5000/`
- **Resource/Client ID**: `testservice-b`

## KeyCloak Client Setup

You need to create two clients in KeyCloak:

### Client 1: testservice-a
1. Go to KeyCloak Admin Console: `http://localhost:5000`
2. Select the `platformservices` realm
3. Create a new client:
   - **Client ID**: `testservice-a`
   - **Client Type**: `OpenID Connect`
   - **Client authentication**: `On` (confidential client)
4. Configure the client:
   - **Valid redirect URIs**: `http://localhost:5008/*`
   - **Web origins**: `http://localhost:5008`
5. Note down the client secret from the Credentials tab

### Client 2: testservice-b
1. Create another client:
   - **Client ID**: `testservice-b`
   - **Client Type**: `OpenID Connect` 
   - **Client authentication**: `On` (confidential client)
2. Configure the client:
   - **Valid redirect URIs**: `http://localhost:5037/*`
   - **Web origins**: `http://localhost:5037`
3. Note down the client secret from the Credentials tab

Update the respective `appsettings.Development.json` files with the actual client secrets.

**Important**: TestServiceA needs access to TestServiceB's client secret to demonstrate service-to-service authentication. Update the `TestServiceBClient` section in TestServiceA's `appsettings.Development.json` with TestServiceB's client secret.

## Endpoints

### TestServiceA (Port 5008)

#### Public Endpoints (No Authentication Required)
- `GET /public/health` - Health check endpoint
- `GET /test` - Demonstrates service-to-service authentication by calling TestServiceB's SayB endpoint

#### Protected Endpoints (Authentication Required)
- `GET /SayA` - Returns "A" (for inter-service testing)
- `GET /protected/data` - Returns protected data
- `GET /protected/claims` - Returns user claims (useful for debugging authentication)

### TestServiceB (Port 5037)

#### Public Endpoints (No Authentication Required)
- `GET /public/health` - Health check endpoint

#### Protected Endpoints (Authentication Required)
- `GET /SayB` - Returns "B" (for inter-service testing)

## Running the Applications

1. Update the client secrets in both `appsettings.Development.json` files
2. Run TestServiceA:
   ```bash
   cd TestServiceA
   dotnet run --launch-profile http
   ```
3. Run TestServiceB (in a separate terminal):
   ```bash
   cd TestServiceB
   dotnet run --launch-profile http
   ```
4. The APIs will be available at:
   - TestServiceA: `http://localhost:5008` (Swagger: `http://localhost:5008/swagger`)
   - TestServiceB: `http://localhost:5037` (Swagger: `http://localhost:5037/swagger`)

## Testing Authentication

### Testing Public Endpoints (No Token Required)
```bash
# TestServiceA health check
curl http://localhost:5008/public/health

# TestServiceB health check  
curl http://localhost:5037/public/health

# Test service-to-service authentication (TestServiceA calls TestServiceB)
curl http://localhost:5008/test
```

### Testing Protected Endpoints with Client Credentials Flow

1. Get an access token for TestServiceA:
   ```bash
   curl -X POST http://localhost:5000/realms/platformservices/protocol/openid-connect/token \
     -H "Content-Type: application/x-www-form-urlencoded" \
     -d "grant_type=client_credentials" \
     -d "client_id=testservice-a" \
     -d "client_secret=YOUR_TESTSERVICE_A_CLIENT_SECRET"
   ```

2. Get an access token for TestServiceB:
   ```bash
   curl -X POST http://localhost:5000/realms/platformservices/protocol/openid-connect/token \
     -H "Content-Type: application/x-www-form-urlencoded" \
     -d "grant_type=client_credentials" \
     -d "client_id=testservice-b" \
     -d "client_secret=YOUR_TESTSERVICE_B_CLIENT_SECRET"
   ```

3. Test the SayA and SayB endpoints:
   ```bash
   # Call SayA on TestServiceA
   curl -H "Authorization: Bearer YOUR_TESTSERVICE_A_TOKEN" \
     http://localhost:5008/SayA
   
   # Call SayB on TestServiceB
   curl -H "Authorization: Bearer YOUR_TESTSERVICE_B_TOKEN" \
     http://localhost:5037/SayB
   ```

### Inter-Service Communication Example
```bash
# ServiceA calling ServiceB (would require ServiceA to get a token for ServiceB)
# This demonstrates how services can authenticate with each other
curl -H "Authorization: Bearer YOUR_TESTSERVICE_B_TOKEN" \
  http://localhost:5037/SayB
```

## Package Dependencies

- `Keycloak.AuthServices.Authentication` (v2.6.1) - KeyCloak authentication integration
- Standard ASP.NET Core Web API packages

## Architecture Notes

This service uses:
- JWT Bearer token authentication via KeyCloak
- OpenID Connect for standards-based authentication
- Minimal APIs for lightweight endpoint definitions
- Swagger/OpenAPI for API documentation