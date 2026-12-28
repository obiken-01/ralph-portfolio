# See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

# This stage is used when running from VS in fast mode (Default for Debug configuration)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081


# This stage is used to build the service project
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Ralphy.Api/Ralphy.Api.csproj", "Ralphy.Api/"]
RUN dotnet restore "./Ralphy.Api/Ralphy.Api.csproj"
COPY . .
WORKDIR "/src/Ralphy.Api"
RUN dotnet build "./Ralphy.Api.csproj" -c $BUILD_CONFIGURATION -o /app/build

# This stage is used to publish the service project to be copied to the final stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Ralphy.Api.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
# Railway bills memory by the minute, so keep the heap small: workstation GC, a 4 MB (hex 400000)
# gen0 budget and no profile-guided recompiling. Workstation GC needs the budget: without it
# memory can go up, because the default follows the size of the CPU cache.
ENV DOTNET_gcServer=0 \
    DOTNET_GCgen0size=400000 \
    DOTNET_TieredPGO=0
ENTRYPOINT ["dotnet", "Ralphy.Api.dll"]