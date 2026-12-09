FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props global.json ./
COPY apps/api/src/LolAnalyzer.Domain/LolAnalyzer.Domain.csproj apps/api/src/LolAnalyzer.Domain/
COPY apps/api/src/LolAnalyzer.Application/LolAnalyzer.Application.csproj apps/api/src/LolAnalyzer.Application/
COPY apps/api/src/LolAnalyzer.Infrastructure/LolAnalyzer.Infrastructure.csproj apps/api/src/LolAnalyzer.Infrastructure/
COPY apps/api/src/LolAnalyzer.Api/LolAnalyzer.Api.csproj apps/api/src/LolAnalyzer.Api/
RUN dotnet restore apps/api/src/LolAnalyzer.Api/LolAnalyzer.Api.csproj
COPY apps/api/src apps/api/src
RUN dotnet publish apps/api/src/LolAnalyzer.Api/LolAnalyzer.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS roles-anywhere-helper
ARG TARGETARCH
# Official AWS Linux artifacts, pinned independently for each architecture.
RUN set -eu; \
    case "$TARGETARCH" in \
        amd64) aws_arch=X86_64; checksum=3553fdc515e5682541a9ebdd37031ec7f461169aa13ccbb6fbd5b7259644113d ;; \
        arm64) aws_arch=Aarch64; checksum=b8a1800a9f483674a376170e1eabc0796a4ad3b7ac048670de9346975e9925dc ;; \
        *) echo "Unsupported AWS signing helper architecture: $TARGETARCH" >&2; exit 1 ;; \
    esac; \
    wget -q -O /aws_signing_helper "https://rolesanywhere.amazonaws.com/releases/1.8.6/$aws_arch/Linux/Amzn2023/aws_signing_helper"; \
    echo "$checksum  /aws_signing_helper" | sha256sum -c -; \
    chmod 0755 /aws_signing_helper

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble AS roles-anywhere-runtime
WORKDIR /app
COPY --from=build /app/publish ./
COPY --from=roles-anywhere-helper /aws_signing_helper /usr/local/bin/aws_signing_helper
COPY --chmod=0755 infrastructure/docker/build-intel-readiness.sh /usr/local/bin/build-intel-readiness
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "LolAnalyzer.Api.dll"]

# Explicit test target, separate from the API image and used only for F4C.2.
FROM build AS roles-anywhere-test-build
COPY apps/api/tests/LolAnalyzer.IntegrationTests apps/api/tests/LolAnalyzer.IntegrationTests
COPY apps/api/tests/LolAnalyzer.UnitTests/StatelessFixture.cs apps/api/tests/LolAnalyzer.UnitTests/
RUN dotnet publish apps/api/tests/LolAnalyzer.IntegrationTests/LolAnalyzer.IntegrationTests.csproj \
    --configuration Release --output /app/tests

FROM roles-anywhere-runtime AS roles-anywhere-runtime-test
WORKDIR /tests
COPY --from=roles-anywhere-test-build /app/tests ./
ENTRYPOINT ["dotnet", "LolAnalyzer.IntegrationTests.dll", "-class", "LolAnalyzer.IntegrationTests.BuildRuntimeAwsTests"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app
COPY --from=build --chown=app:app /app/publish ./
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "LolAnalyzer.Api.dll"]
