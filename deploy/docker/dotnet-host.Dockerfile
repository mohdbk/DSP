# syntax=docker/dockerfile:1
# One image recipe for every .NET host (build context: the repository root):
#   docker build -f deploy/docker/dotnet-host.Dockerfile --build-arg PROJECT=src/Hosts/Dsp.Delivery.Host/Dsp.Delivery.Host.csproj --build-arg APP=Dsp.Delivery.Host .
# Hosts: src/Hosts/Dsp.Platform.Host (Dsp.Platform.Host), src/Hosts/Dsp.Delivery.Host (Dsp.Delivery.Host),
#        src/Services/Workflow/Dsp.Workflow.Api (Dsp.Workflow.Api), src/Gateway/Dsp.Gateway (Dsp.Gateway).

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG PROJECT
WORKDIR /repo
COPY Directory.Build.props Directory.Packages.props ./
COPY src src
# The localization seed embeds src/Web/locales; nothing else from the web workspace is needed.
RUN dotnet publish "$PROJECT" -c Release -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
ARG APP
ENV APP_DLL=${APP}.dll \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_RUNNING_IN_CONTAINER=true
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["sh", "-c", "exec dotnet \"$APP_DLL\""]
