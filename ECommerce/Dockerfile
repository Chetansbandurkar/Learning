FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["ECommerce/src/ECommerce.Domain/ECommerce.Domain.csproj", "ECommerce/src/ECommerce.Domain/"]
COPY ["ECommerce/src/ECommerce.Application/ECommerce.Application.csproj", "ECommerce/src/ECommerce.Application/"]
COPY ["ECommerce/src/ECommerce.Infrastructure/ECommerce.Infrastructure.csproj", "ECommerce/src/ECommerce.Infrastructure/"]
COPY ["ECommerce/src/ECommerce.API/ECommerce.API.csproj", "ECommerce/src/ECommerce.API/"]

RUN dotnet restore "ECommerce/src/ECommerce.API/ECommerce.API.csproj"

COPY . .

WORKDIR "/src/ECommerce/src/ECommerce.API"
RUN dotnet build -c Release -o /app/build

FROM build AS publish
RUN dotnet publish -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=publish /app/publish .

EXPOSE 8080
EXPOSE 8443

ENTRYPOINT ["dotnet", "ECommerce.API.dll"]
