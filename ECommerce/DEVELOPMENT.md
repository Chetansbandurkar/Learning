# ECommerce Backend - Local Development Setup

## Prerequisites

- **.NET 10 SDK** - [Download](https://dotnet.microsoft.com/download/dotnet/10.0)
- **SQL Server** (local or Docker) - Port 1433
- **Redis** (optional, for caching) - Port 6379
- **Visual Studio 2026** or VS Code

## Quick Start - Local Development

### 1. Database Setup

The application uses Entity Framework Core migrations. On first run:

```powershell
cd "ECommerce/src/ECommerce.API"
dotnet ef database update --project ../ECommerce.Infrastructure
```

Or use SQL Server Management Studio to create the database:
```sql
CREATE DATABASE EcommerceDb;
```

### 2. Configure Secrets

Update `appsettings.Development.json`:
```json
{
  "ConnectionStrings": {
	"DefaultConnection": "Server=localhost;Database=EcommerceDb;Trusted_Connection=True;TrustServerCertificate=True;"
  },
  "Jwt": {
	"SecretKey": "your-secret-key-at-least-32-characters-long"
  }
}
```

### 3. Run the API

```powershell
cd "ECommerce/src/ECommerce.API"
dotnet run
```

The API will be available at: `https://localhost:7001` (development) or `http://localhost:5000`

## Docker Setup - Complete Stack

### Start Services

```bash
docker-compose up -d
```

Services:
- **SQL Server**: localhost:1433 (sa / LocalPassword123!)
- **Redis**: localhost:6379
- **API**: http://localhost:8080

### Initialize Database in Docker

```bash
docker-compose exec api dotnet ef database update --project ECommerce.Infrastructure
```

### Stop Services

```bash
docker-compose down
```

## Running Tests

```powershell
cd ECommerce
dotnet test
```

Run specific test class:
```powershell
dotnet test --filter "ClassName=ProductServiceTests"
```

## API Endpoints

### Authentication

**Register**
```http
POST /api/auth/register
Content-Type: application/json

{
  "email": "user@example.com",
  "password": "SecurePassword123!"
}
```

**Login**
```http
POST /api/auth/login
Content-Type: application/json

{
  "email": "user@example.com",
  "password": "SecurePassword123!"
}
```

**Refresh Token**
```http
POST /api/auth/refresh
Content-Type: application/json

{
  "refreshToken": "token-value"
}
```

**Logout**
```http
POST /api/auth/logout
Authorization: Bearer {accessToken}
Content-Type: application/json

{
  "refreshToken": "token-value"
}
```

### Products (Public Read, Admin Write)

**Get All Products**
```http
GET /api/products?page=1&pageSize=20&search=laptop&categoryId={id}&minPrice=100&maxPrice=2000&sortBy=price&sortOrder=asc
```

**Get Product**
```http
GET /api/products/{id}
```

**Create Product** (Admin)
```http
POST /api/products
Authorization: Bearer {adminToken}
Content-Type: application/json

{
  "name": "Laptop",
  "description": "High-performance laptop",
  "price": 1500,
  "stockQuantity": 10,
  "categoryId": "{categoryId}"
}
```

**Update Product** (Admin)
```http
PUT /api/products/{id}
Authorization: Bearer {adminToken}
Content-Type: application/json

{
  "name": "Laptop Pro",
  "description": "Updated description",
  "price": 1800,
  "stockQuantity": 8,
  "categoryId": "{categoryId}",
  "rowVersion": "{base64-encoded-row-version}"
}
```

**Delete Product** (Admin, Soft Delete)
```http
DELETE /api/products/{id}
Authorization: Bearer {adminToken}
```

### Orders (Authenticated)

**Create Order** (Idempotent)
```http
POST /api/orders
Authorization: Bearer {accessToken}
Idempotency-Key: {unique-key}
Content-Type: application/json

{
  "items": [
	{
	  "productId": "{productId}",
	  "quantity": 2
	}
  ]
}
```

**Get Order**
```http
GET /api/orders/{id}
Authorization: Bearer {accessToken}
```

**Get Customer Orders**
```http
GET /api/orders?page=1&pageSize=20
Authorization: Bearer {accessToken}
```

### AI Assistant (Requires AI Configuration)

**Chat**
```http
POST /api/ai/chat
Authorization: Bearer {accessToken}
Content-Type: application/json

{
  "message": "Show me laptops under $1500"
}
```

## Configuration

### appsettings.json

```json
{
  "ConnectionStrings": {
	"DefaultConnection": "connection-string"
  },
  "Jwt": {
	"Issuer": "ECommerce.Api",
	"Audience": "ECommerce.Client",
	"SecretKey": "min-32-characters",
	"AccessTokenMinutes": 15,
	"RefreshTokenDays": 7
  },
  "Cache": {
	"Enabled": false,
	"RedisConnection": "localhost:6379",
	"DefaultExpirationMinutes": 30
  },
  "AI": {
	"Enabled": false,
	"Provider": "openai",
	"ApiKey": "",
	"EmbeddingModel": "text-embedding-3-small",
	"ChatModel": "gpt-4o-mini",
	"SimilarityThreshold": 0.7,
	"MaxContextProducts": 5
  }
}
```

## Troubleshooting

### Database Connection Issues

- Verify SQL Server is running: `sqlcmd -S localhost -U sa -P password`
- Check connection string in `appsettings.json`
- Ensure database exists or migrations will create it

### Port Already in Use

Change ports in `appsettings.json` or `docker-compose.yml`:
```json
"ASPNETCORE_HTTP_PORTS": "5001"
```

### Redis Connection Issues

- Verify Redis is running: `redis-cli ping` (should return PONG)
- Set `Cache.Enabled` to `false` to disable caching

### JWT Token Issues

- Ensure `Jwt.SecretKey` is at least 32 characters
- Token lifetime is controlled by `Jwt.AccessTokenMinutes`
- Refresh token expiration by `Jwt.RefreshTokenDays`

## Database Migrations

Create a new migration:
```powershell
dotnet ef migrations add MigrationName `
  --project ECommerce/src/ECommerce.Infrastructure `
  --startup-project ECommerce/src/ECommerce.API
```

Apply pending migrations:
```powershell
dotnet ef database update `
  --project ECommerce/src/ECommerce.Infrastructure `
  --startup-project ECommerce/src/ECommerce.API
```

## Project Structure

```
ECommerce/
├── src/
│   ├── ECommerce.Domain/          # Entities, domain rules
│   ├── ECommerce.Application/     # Services, DTOs, interfaces
│   ├── ECommerce.Infrastructure/  # Database, external services
│   └── ECommerce.API/             # Controllers, HTTP layer
├── tests/
│   └── ECommerce.Tests/           # Unit and integration tests
├── docker-compose.yml             # Local stack
├── Dockerfile                     # API container
└── docs/                          # Documentation
```

## Development Guidelines

- Keep business logic in Application/Services
- Keep infrastructure details in Infrastructure
- Use DTOs for API contracts
- Add validation to request DTOs
- Log important operations
- Use async/await for I/O
- Handle exceptions with ProblemDetails
- Add CancellationToken to async methods
