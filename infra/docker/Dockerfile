FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src/backend

COPY backend/FamilyNest.Api/FamilyNest.Api.csproj FamilyNest.Api/
COPY backend/FamilyNest.Application/FamilyNest.Application.csproj FamilyNest.Application/
COPY backend/FamilyNest.Domain/FamilyNest.Domain.csproj FamilyNest.Domain/
COPY backend/FamilyNest.Infrastructure/FamilyNest.Infrastructure.csproj FamilyNest.Infrastructure/
RUN dotnet restore FamilyNest.Api/FamilyNest.Api.csproj

COPY backend/ ./
RUN dotnet tool restore \
    && dotnet publish FamilyNest.Api/FamilyNest.Api.csproj -c Release -o /out/api --no-restore \
    && dotnet ef migrations bundle --project FamilyNest.Infrastructure --startup-project FamilyNest.Infrastructure \
       --configuration Release --output /out/efbundle

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /out/api/ ./
COPY --from=build /out/efbundle ./efbundle
USER $APP_UID
ENTRYPOINT ["dotnet", "FamilyNest.Api.dll"]
